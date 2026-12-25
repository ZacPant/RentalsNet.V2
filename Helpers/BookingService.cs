using System;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class BookingService
    {
        public static async Task<int> UpsertBookFromTemporaryAsync(RentalTemporary newtemp, int? media, string details, PLweb2Entities externalDb = null)
        {
            if (newtemp == null) throw new ArgumentNullException(nameof(newtemp));

            var dispose = false;
            var db = externalDb;
            if (db == null)
            {
                db = new PLweb2Entities();
                dispose = true;
            }

            try
            {
                RentalBookTemp book;
                var _details = newtemp.ReservationType == "reservation" ? "House reservation" : newtemp.ReservationType;

                if (newtemp.Bookid != null)
                {
                    book = await db.RentalBookTemp.FindAsync(newtemp.Bookid).ConfigureAwait(false);
                    if (book == null)
                    {
                        book = await CreateNewBookInternalAsync(db, newtemp, media, details ?? _details).ConfigureAwait(false);
                    }
                    else
                    {
                        book.StartDate = newtemp.StartDate;
                        book.EndDate = newtemp.EndDate;
                        book.Amount = newtemp.Amount;
                        book.Paid = newtemp.Paid;
                        book.Nights = newtemp.Nights;
                        book.HouseId = newtemp.HouseId;
                        book.PaymentId = newtemp.PaymentId;
                        book.Confirmed = (newtemp.Paid.GetValueOrDefault() > 0);
                        book.Person = newtemp.Person;
                        book.Adults = newtemp.Adults;
                        book.Children = newtemp.Children;
                        book.Details = !string.IsNullOrEmpty(details) ? details : _details;

                        try
                        {
                            db.Entry(book).State = EntityState.Modified;
                            await db.SaveChangesAsync().ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogException(ex, "BookingService - UpdateBookFromTemporary (save)");
                            throw;
                        }

                        book.StatusId = Global.BookGetStatus(book);
                        try
                        {
                            db.Entry(book).State = EntityState.Modified;
                            await db.SaveChangesAsync().ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogException(ex, "BookingService - UpdateBookFromTemporary (status save)");
                            throw;
                        }
                    }
                }
                else
                {
                    book = await CreateNewBookInternalAsync(db, newtemp, media, details ?? _details).ConfigureAwait(false);
                }

                return book.Id;
            }
            finally
            {
                if (dispose)
                {
                    db.Dispose();
                }
            }
        }

        public static async Task UpsertTemporaryFromBookAsync(RentalBookTemp book, PLweb2Entities externalDb = null)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));

            var dispose = false;
            var db = externalDb;
            if (db == null)
            {
                db = new PLweb2Entities();
                dispose = true;
            }

            try
            {
                try
                {
                    var guest = await db.RentalGuest.FindAsync(book.GuestId).ConfigureAwait(false);
                    var existingTemp = db.RentalTemporary.FirstOrDefault(x => x.Bookid == book.Id);

                    if (existingTemp != null)
                    {
                        existingTemp.Email = guest?.Email;
                        existingTemp.GuestName = guest?.Name;
                        existingTemp.StartDate = book.StartDate;
                        existingTemp.EndDate = book.EndDate;
                        existingTemp.GuestId = book.GuestId;
                        existingTemp.CountryId = guest?.CountryId ?? existingTemp.CountryId;
                        existingTemp.Amount = book.Amount ?? existingTemp.Amount;
                        existingTemp.Paid = book.Paid;
                        existingTemp.PaymentId = book.PaymentId;
                        existingTemp.Person = book.Person;
                        existingTemp.Children = book.Children;
                        existingTemp.Nights = book.Nights;
                        existingTemp.IsValid = book.Confirmed;

                        db.Entry(existingTemp).State = EntityState.Modified;
                        await db.SaveChangesAsync().ConfigureAwait(false);

                        _ = Task.Run(() => Payments.PreparePayments(null, existingTemp));
                    }
                    else
                    {
                        var serverPath = Global.HouseData().Website;
                        var fin = "@" + serverPath.Replace("/", "").Split(':')[1];

                        var tempo = new RentalTemporary
                        {
                            Bookid = book.Id,
                            HouseId = book.HouseId,
                            StartDate = book.StartDate,
                            EndDate = book.EndDate,
                            GuestId = book.GuestId,
                            CountryId = guest?.CountryId ?? 1,
                            Person = book.Person,
                            Adults = book.Adults,
                            Children = book.Children,
                            Nights = book.Nights,
                            Amount = book.Amount ?? 0,
                            Paid = book.Paid,
                            PaymentId = book.PaymentId,
                            GuestName = guest?.Name ?? string.Empty,
                            Email = guest?.Email ?? string.Empty,
                            IsValid = book.Confirmed,
                            Uid = Guid.NewGuid().ToString("N") + fin,
                            ReservationType = "reservation"
                        };

                        db.RentalTemporary.Add(tempo);
                        await db.SaveChangesAsync().ConfigureAwait(false);

                        _ = Task.Run(() => Payments.PreparePayments(null, tempo));
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "BookingService - UpsertTemporaryFromBook");
                }
            }
            finally
            {
                if (dispose)
                {
                    db.Dispose();
                }
            }
        }

        private static async Task<RentalBookTemp> CreateNewBookInternalAsync(PLweb2Entities db, RentalTemporary newtemp, int? media, string details)
        {
            string refer = "1";
            try
            {
                var maxReferStr = await db.RentalBookTemp.MaxAsync(r => r.Refer).ConfigureAwait(false) ?? "0";
                if (!int.TryParse(maxReferStr, out var maxRefer))
                {
                    maxRefer = 0;
                }

                refer = (maxRefer + 1).ToString();
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, $"BookingService - CreateNewBookInternal compute refer | tempId={newtemp?.Id}");
                refer = "1";
            }

            Logger.LogException(
                new Exception($"CreateNewBookInternal BEFORE CREATE | tempId={newtemp?.Id} | houseId={newtemp?.HouseId} | guestId={newtemp?.GuestId} | media={media} | currentMedia={Global.currentMedia} | refer={refer}"),
                "BookingService - CreateNewBookInternal"
            );

            var newBook = new RentalBookTemp
            {
                StartDate = newtemp.StartDate,
                EndDate = newtemp.EndDate,
                Amount = newtemp.Amount,
                Nights = newtemp.Nights,
                HouseId = newtemp.HouseId,
                Paid = newtemp.Paid,
                PaymentId = newtemp.PaymentId,
                Person = newtemp.Person,
                Adults = newtemp.Adults,
                Children = newtemp.Children,
                Refer = refer,
                Active = true,
                Confirmed = (newtemp.Paid.GetValueOrDefault() > 0),
                MediaId = media ?? Global.currentMedia,
                StatusId = (newtemp.Paid.GetValueOrDefault() > 0) ? 2 : 1,
                SendEmail = true,
                GuestId = (int)newtemp.GuestId,
                Canceled = false,
                Details = !string.IsNullOrEmpty(details)
                    ? details
                    : (newtemp.ReservationType == "reservation" ? "House reservation" : newtemp.ReservationType),
            };

            try
            {
                db.RentalBookTemp.Add(newBook);
                await db.SaveChangesAsync().ConfigureAwait(false);

                Logger.LogException(
                    new Exception($"CreateNewBookInternal AFTER SAVE | tempId={newtemp?.Id} | newBookId={newBook.Id} | refer={refer}"),
                    "BookingService - CreateNewBookInternal"
                );
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, $"BookingService - CreateNewBookInternal Add bookTemp | tempId={newtemp?.Id} | refer={refer}");
            }

            return newBook;
        }

        
    }
}