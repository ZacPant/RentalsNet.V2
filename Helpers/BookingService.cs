using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class BookingService
    {
        public const string Stay = "House reservation";
        public const string Closed = "CLOSED - Not available";
        // Existing calendar / blocked-period guest. Contact information comes from RentalGuest.
        public const int CalendarGuest = 129;

        public static IQueryable<RentalBookTemp> Overlaps(PLweb2Entities db, int house, int except,
            DateTime start, DateTime end)
        {
            return db.RentalBookTemp.Where(x => x.HouseId == house && x.Id != except &&
                x.Confirmed && !x.Canceled && x.StartDate < end &&
                (x.Details == Closed ? x.EndDate >= start : x.EndDate > start));
        }

        public static async Task<bool> DeleteStay(PLweb2Entities db, int house, int id)
        {
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var book = await db.RentalBookTemp.SingleOrDefaultAsync(x => x.HouseId == house && x.Id == id);
                if (book == null) return false;
                var requests = await db.RentalTemporary.Where(x => x.HouseId == house && x.Bookid == id).ToListAsync();
                var ids = requests.Select(x => x.Id).ToList();
                db.LogEmails.RemoveRange(db.LogEmails.Where(x => x.BookId == id));
                db.RentalServices.RemoveRange(db.RentalServices.Where(x => x.House == house && x.BookId == id));
                db.RentalPaymentData.RemoveRange(db.RentalPaymentData.Where(x => x.HouseId == house &&
                    x.TempId.HasValue && ids.Contains(x.TempId.Value)));
                db.RentalTemporary.RemoveRange(requests);
                db.RentalBookTemp.Remove(book);
                await db.SaveChangesAsync();
                tx.Commit();
                return true;
            }
        }

        public static async Task<int> CreateServiceRequest(PLweb2Entities db, int house, IEnumerable<RentalServices> group)
        {
            var first = group.First();
            if (db.Database.CurrentTransaction == null || !first.BookId.HasValue ||
                group.Any(x => x.House != house || x.BookId != first.BookId || x.GuestId != first.GuestId ||
                x.Refer.HasValue || !x.Amount.HasValue || x.Amount < 0 ||
                x.StatusId == 3 || (x.Paid ?? 0m) != 0m) || group.Sum(x => x.Amount) <= 0 ||
                !await db.RentalBookTemp.AnyAsync(x => x.Id == first.BookId && x.HouseId == house && !x.Canceled))
                throw new InvalidOperationException("The selected services cannot be billed together.");

            var request = new RentalTemporary
            {
                StartDate = group.Min(x => x.StartDate),
                EndDate = group.Max(x => x.EndDate),
                Amount = group.Sum(x => x.Amount.Value),
                Nights = 0,
                GuestId = first.GuestId,
                GuestName = first.RentalGuest.Name,
                HouseId = house,
                Paid = 0,
                PaymentId = Payments.Card,
                IsValid = true,
                Person = first.Person,
                Adults = (short)(first.Person - (first.Children ?? 0)),
                Children = first.Children,
                CountryId = first.RentalGuest.CountryId,
                Email = first.RentalGuest.Email,
                tel = PhoneSanitizer.SanitizeToDbLength(first.RentalGuest.tel1, 14),
                Bookid = first.BookId,
                ReservationType = "service"
            };
            db.RentalTemporary.Add(request);
            await db.SaveChangesAsync();
            foreach (var item in group)
            {
                item.Active = true;
                item.Refer = request.Id;
            }
            await Payments.CreatePayments(db, request);
            return request.Id;
        }

        private static async Task<string> NextReference(PLweb2Entities db)
        {
            // Refer is a fixed-width text column. MAX on text puts "9" after "10".
            var last = await db.Database.SqlQuery<long>(
                "SELECT COALESCE(MAX(TRY_CONVERT(bigint, Refer)), 0) FROM dbo.RentalBookTemp WITH (UPDLOCK,HOLDLOCK)")
                .SingleAsync();
            return checked(last + 1).ToString();
        }

        private static async Task<RentalTemporary> ForStay(PLweb2Entities db, int house, int bookId)
        {
            var id = await db.RentalTemporary.Where(x => x.HouseId == house && x.Bookid == bookId &&
                x.ReservationType == "reservation").Select(x => (int?)x.Id).SingleOrDefaultAsync();
            return id.HasValue ? await Payments.LockCheckout(db, house, id.Value) : null;
        }

        // All writers supply one transaction for stay, contact, temporary record and schedule.
        private static async Task SaveStay(PLweb2Entities db, RentalBookTemp book, RentalTemporary temp,
            bool calendar, NewReservation quote = null, bool checkout = false)
        {
            if (db.Database.CurrentTransaction == null || book.HouseId != temp.HouseId ||
                temp.ReservationType != "reservation" || (temp.Bookid.HasValue && temp.Bookid != book.Id) ||
                (temp.Id > 0 && !temp.Bookid.HasValue && book.Id > 0))
                throw new InvalidOperationException("Invalid stay link.");

            var closed = book.Details == Closed;
            book.StartDate = book.StartDate.Date;
            book.EndDate = book.EndDate.Date;
            if (book.EndDate < book.StartDate || (!closed && book.EndDate == book.StartDate))
                throw new InvalidOperationException("Invalid stay dates.");
            book.Nights = closed ? 0 : (book.EndDate - book.StartDate).Days;
            book.Active = !book.Canceled;
            if (closed || calendar)
            {
                book.Confirmed = !book.Canceled;
                if (closed) book.StatusId = book.Canceled ? 4 : 3;
                else if (book.Id == 0) book.StatusId = 1;
                else if (book.Canceled) book.StatusId = 4;
            }
            else
            {
                if (!Payments.ValidAmounts(book.Amount ?? 0m, book.Paid))
                    throw new InvalidOperationException("Invalid booking amount.");
                Payments.SetBookingStatus(book);
            }

            if (book.Id == 0)
            {
                book.Refer = await NextReference(db);
                db.RentalBookTemp.Add(book);
            }
            await db.SaveChangesAsync();

            temp.Bookid = book.Id;
            temp.StartDate = book.StartDate;
            temp.EndDate = book.EndDate;
            temp.Nights = book.Nights;
            temp.Amount = book.Amount ?? 0m;
            temp.Paid = book.Paid;
            temp.PaymentId = book.PaymentId;
            temp.Person = book.Person;
            temp.Adults = book.Adults;
            temp.Children = book.Children;
            temp.GuestId = book.GuestId;
            temp.IsValid = book.Confirmed;
            if (temp.Id == 0) db.RentalTemporary.Add(temp);
            await db.SaveChangesAsync();

            if (book.Canceled || closed)
                await Payments.StopReminders(db, temp);
            else if (checkout)
                await Payments.PrepareCheckout(db, temp, quote);
            else if (!calendar)
                await Payments.PreparePayments(db, null, temp);
        }

        private static RentalBookTemp FromRequest(RentalTemporary temp, int media)
        {
            return new RentalBookTemp
            {
                HouseId = temp.HouseId, GuestId = temp.GuestId.Value, MediaId = media,
                StartDate = temp.StartDate, EndDate = temp.EndDate, Amount = temp.Amount,
                Paid = temp.Paid, PaymentId = temp.PaymentId, Person = temp.Person,
                Adults = temp.Adults, Children = temp.Children, Details = Stay, SendEmail = true
            };
        }

        public static async Task CreateGuestStay(RentalTemporary temp, NewReservation quote, int media)
        {
            using (var db = new PLweb2Entities())
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if (temp.HouseId != quote.HouseId || temp.Amount != quote.Amount || temp.Id != 0 ||
                    temp.Bookid.HasValue || media <= 0 ||
                    await Overlaps(db, temp.HouseId, 0, temp.StartDate, temp.EndDate).AnyAsync())
                    throw new InvalidOperationException("The selected stay is unavailable.");
                temp.GuestId = await Global.ResolveReservationGuestAsync(db, temp);
                await SaveStay(db, FromRequest(temp, media), temp, false, quote, true);
                tx.Commit();
            }
        }

        public static async Task PrepareStay(PLweb2Entities db, RentalTemporary temp, bool confirm)
        {
            RentalBookTemp book;
            if (temp.Bookid.HasValue)
            {
                book = await db.RentalBookTemp.SingleOrDefaultAsync(x => x.Id == temp.Bookid &&
                    x.HouseId == temp.HouseId);
                if (!Payments.MatchesStay(temp, book) || book.Details == Closed)
                    throw new InvalidOperationException("The stay changed.");
            }
            else
            {
                if (!confirm || !temp.GuestId.HasValue)
                    throw new InvalidOperationException("Missing reservation.");
                book = FromRequest(temp, Global.currentMedia);
            }
            if (await Overlaps(db, book.HouseId, book.Id, book.StartDate, book.EndDate).AnyAsync())
                throw new InvalidOperationException("The stay is no longer available.");
            book.PaymentId = temp.PaymentId;
            if (confirm)
            {
                book.Person = temp.Person;
                book.Adults = temp.Adults;
                book.Children = temp.Children;
            }
            await SaveStay(db, book, temp, false, null, true);
        }

        private static async Task<RentalTemporary> Contact(PLweb2Entities db, RentalBookTemp book,
            RentalTemporary temp, string uid)
        {
            var guest = await db.RentalGuest.SingleAsync(x => x.GuestId == book.GuestId);
            if (temp == null)
                temp = new RentalTemporary { HouseId = book.HouseId, ReservationType = "reservation", Uid = uid };
            temp.GuestName = guest.Name ?? string.Empty;
            temp.Email = guest.Email ?? string.Empty;
            temp.CountryId = guest.CountryId;
            temp.tel = PhoneSanitizer.SanitizeToDbLength(guest.tel1, 14);
            return temp;
        }

        public static async Task SaveAdmin(PLweb2Entities db, RentalBookTemp input, int house,
            bool create, bool closed, decimal? originalPaid)
        {
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var temp = create ? null : await ForStay(db, house, input.Id);
                var book = create ? new RentalBookTemp { HouseId = house, SendEmail = true }
                    : await db.RentalBookTemp.SingleAsync(x => x.HouseId == house && x.Id == input.Id);
                if (!create && originalPaid != (book.Paid ?? 0m))
                    throw new InvalidOperationException("Payment changed while the form was open.");
                if (!await db.RentalMedia.AnyAsync(x => x.HouseId == house && x.MediaId == input.MediaId))
                    throw new InvalidOperationException("Invalid channel for this house.");

                var checkDates = create || book.Canceled || !book.Confirmed || book.StartDate != input.StartDate.Date ||
                    book.EndDate != input.EndDate.Date;
                if (checkDates && !input.Canceled && (closed || input.Paid > 0m) &&
                    await Overlaps(db, house, book.Id, input.StartDate.Date,
                        closed ? input.EndDate.Date.AddDays(1) : input.EndDate.Date).AnyAsync())
                    throw new InvalidOperationException("The selected stay is unavailable.");

                book.StartDate = input.StartDate;
                book.EndDate = input.EndDate;
                book.MediaId = input.MediaId;
                book.GuestId = closed ? CalendarGuest : input.GuestId;
                book.PaymentId = closed ? Payments.Card : input.PaymentId;
                book.Person = input.Person;
                book.Children = input.Children;
                book.Adults = input.Adults;
                book.Canceled = input.Canceled;
                book.Details = closed ? Closed : Stay;
                book.Amount = input.Amount;
                book.Paid = input.Paid;
                if (closed) book.EmlSent = 3;

                temp = await Contact(db, book, temp, Guid.NewGuid().ToString("N"));
                var external = !closed && (book.Amount ?? 0m) == 0m &&
                    await db.RentalMedia.AnyAsync(x => x.MediaId == book.MediaId && x.HouseId == house && x.SyncIcal);
                await SaveStay(db, book, temp, external);
                tx.Commit();
                input.Id = book.Id;
                input.GuestId = book.GuestId;
            }
        }

        // The channel is the configured feed. A shared date or the UID domain does not identify a stay.
        internal static async Task<bool> ImportEvent(PLweb2Entities db, IcalImports entry)
        {
            if (string.IsNullOrWhiteSpace(entry.Uids) || entry.Uids.Length > 250)
                throw new InvalidOperationException("Invalid calendar UID.");
            var temp = await db.RentalTemporary.SingleOrDefaultAsync(x => x.HouseId == entry.HouseId &&
                x.ReservationType == "reservation" && x.Uid == entry.Uids);
            RentalBookTemp book;
            if (temp != null)
            {
                book = await db.RentalBookTemp.SingleAsync(x => x.HouseId == entry.HouseId &&
                    x.MediaId == entry.MediaId && x.Id == temp.Bookid);
                if (book.Details == Closed || temp.Uid != entry.Uids ||
                    (entry.Cancelled && book.GuestId != CalendarGuest))
                    throw new InvalidOperationException("Calendar UID is already in use.");
                if (entry.Cancelled)
                {
                    if (book.Canceled) return false;
                    book.Canceled = true;
                    await SaveStay(db, book, temp, true);
                    return false;
                }
                if (!book.Canceled && book.Confirmed && book.StartDate == entry.Dstart && book.EndDate == entry.Dend)
                    return false;
                if (book.Canceled)
                {
                    book.Canceled = false;
                    Payments.SetBookingStatus(book);
                }
            }
            else
            {
                if (entry.Cancelled) return false;
                // iCal describes availability. It supplies neither a charge nor a receipt.
                book = new RentalBookTemp
                {
                    HouseId = entry.HouseId, MediaId = entry.MediaId, GuestId = CalendarGuest,
                    Person = 1, Adults = 1, Children = 0, Details = Stay, Amount = 0m, Paid = 0m,
                    PaymentId = Payments.Card, StatusId = 1, SendEmail = false
                };
                temp = await Contact(db, book, null, entry.Uids);
            }

            var conflict = await Overlaps(db, entry.HouseId, book.Id, entry.Dstart, entry.Dend).AnyAsync();
            book.StartDate = entry.Dstart;
            book.EndDate = entry.Dend;
            await SaveStay(db, book, temp, true);
            return conflict;
        }
    }
}
