using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using System.Web;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    // ASP.NET MVC serializes writes to a session. Each rendered form has its own key.
    public static class CheckoutSubmission
    {
        public static string Issue(HttpSessionStateBase session)
        {
            var token = Guid.NewGuid().ToString("N");
            session["checkout:" + token] = true;
            return token;
        }

        internal static bool Consume(HttpSessionStateBase session, string token)
        {
            Guid id;
            if (!Guid.TryParseExact(token, "N", out id)) return false;
            var key = "checkout:" + token;
            if (!(session[key] is bool)) return false;
            session.Remove(key);
            return true;
        }
    }

    public static class Payments
    {
        public const int Card = 1;
        public const int Transfer = 2;

        public static bool ValidMethod(int method) => method == Card || method == Transfer;

        private static string ScheduleReference(int house) => $"{house}{DateTime.Now:yyyyMMddHHmm}";
        private static decimal Deposit(decimal amount) => Math.Ceiling(amount / 3m);
        private static DateTime BalanceDate(DateTime arrival) => arrival.AddDays(-40);

        public static void SetQuote(NewReservation quote)
        {
            quote.Amount = decimal.Round(quote.Amount, 2);
            quote.IsRecurring = quote.Amount > 500m && quote.StartDate > DateTime.UtcNow.AddDays(90);
            quote.PaymentDate = quote.IsRecurring ? BalanceDate(quote.StartDate) : DateTime.UtcNow;
            quote.RecurringAdvance = quote.IsRecurring ? Deposit(quote.Amount) : 0m;
            quote.RecurringBalance = quote.IsRecurring ? quote.Amount - quote.RecurringAdvance : 0m;
        }

        public static bool ValidAmounts(decimal total, decimal? paid)
        {
            return total > 0m && (paid ?? 0m) >= 0m && (paid ?? 0m) <= total;
        }

        public static decimal Remaining(RentalTemporary request) => request.Amount - (request.Paid ?? 0m);
        public static bool IsSettled(RentalTemporary request) => request.Amount > 0m && Remaining(request) == 0m;

        public static void SetBookingStatus(RentalBookTemp book)
        {
            book.Confirmed = !book.Canceled && book.Paid > 0m;
            book.StatusId = book.Canceled ? 4 : !book.Confirmed ? 1 : book.Paid == book.Amount ? 3 : 2;
        }

        public static IQueryable<RentalPaymentData> Pending(PLweb2Entities db, int houseId)
        {
            return db.RentalPaymentData.Where(x => x.HouseId == houseId && x.TempId != null &&
                x.Amount > 0m && (x.Paid == null || x.Paid == 0m)).OrderBy(x => x.Counter);
        }

        public static IQueryable<RentalPaymentData> Due(PLweb2Entities db, int houseId)
        {
            return Pending(db, houseId).Where(x => x.PaymentDate <= DateTime.Now);
        }

        // Public checkout only uses the agreed schedule. Admin changes can reconcile the amounts.
        internal static async Task PrepareCheckout(PLweb2Entities db, RentalTemporary temp, NewReservation quote)
        {
            if (quote != null || !await db.RentalPaymentData.AnyAsync(x => x.TempId == temp.Id))
                await PreparePayments(db, quote, temp);
            var rows = await db.RentalPaymentData.Where(x => x.TempId == temp.Id).ToListAsync();
            if (!ValidSchedule(temp, rows))
                throw new InvalidOperationException("The schedule does not match the booking.");
            foreach (var row in rows.Where(x => (x.Paid ?? 0m) == 0m))
                row.PaymentId = temp.PaymentId;
            if (temp.PaymentId == Transfer) ActivateUnpaid(rows);
            await db.SaveChangesAsync();
        }

        internal static async Task<bool> TransferRequested(PLweb2Entities db, RentalTemporary request, int method)
        {
            return request.PaymentId == Transfer && method == Transfer &&
                await Pending(db, request.HouseId).AnyAsync(x => x.TempId == request.Id &&
                    x.PaymentId == Transfer && x.IsActive);
        }

        internal static async Task<RentalPaymentData> NextCardPayment(PLweb2Entities db, RentalTemporary request)
        {
            return await Due(db, request.HouseId).AsNoTracking()
                .FirstOrDefaultAsync(x => x.TempId == request.Id && x.PaymentId == Card);
        }

        internal static async Task<bool> AssignOrder(PLweb2Entities db, RentalTemporary request,
            RentalPaymentData due, string order)
        {
            var current = await LockCheckout(db, request.HouseId, request.Id);
            if (current == null || current.PaymentId != Card || current.Amount != request.Amount ||
                current.Bookid != request.Bookid || current.ReservationType != request.ReservationType)
                return false;
            var row = await Due(db, current.HouseId).SingleOrDefaultAsync(x => x.Id == due.Id &&
                x.TempId == current.Id && x.PaymentId == Card);
            if (row == null || row.Amount != due.Amount || row.OrderId != due.OrderId) return false;
            row.OrderId = order;
            return true;
        }

        public static async Task PreparePayments(PLweb2Entities db, NewReservation newres, RentalTemporary temp)
        {
            if (temp == null) throw new ArgumentNullException(nameof(temp));

            var existing = await db.RentalPaymentData
                .Where(x => x.TempId == temp.Id)
                .OrderBy(x => x.Counter)
                .ToListAsync();

            if (existing.Any(x => x.HouseId != temp.HouseId))
                throw new InvalidOperationException("Payment belongs to a different house.");

            if (newres == null)
            {
                if (existing.Count == 0)
                {
                    await CreatePayments(db, temp);
                    return;
                }

                HandleExistingPayments(db, temp, existing);

                // keep payment method aligned
                foreach (var p in existing.Where(x => (x.Paid ?? 0m) == 0m))
                {
                    p.PaymentId = temp.PaymentId;
                }

                _ = await db.SaveChangesAsync();
            }
            else
            {
                if (existing.Count != 0) throw new InvalidOperationException("Payment schedule already exists.");
                await HandleNewReservation(db, newres, temp);
            }
        }

        private static void HandleExistingPayments(PLweb2Entities db, RentalTemporary temp, List<RentalPaymentData> exis)
        {
            var amount = temp.Amount;
            var paid = temp.Paid ?? 0m;

            if (!ValidAmounts(amount, paid))
                throw new InvalidOperationException("Inconsistent payment schedule.");

            // Keep a valid deposit/balance split, including its original due dates.
            if (ValidSchedule(temp, exis))
            {
                foreach (var row in exis)
                    if (row.Paid > 0) row.IsActive = false;
                return;
            }

            if (exis.Count > 2)
                throw new InvalidOperationException("Cannot redistribute an extended payment schedule.");
            var first = exis[0];
            if (paid > 0 && paid < amount && exis.Count == 1)
            {
                var due = temp.ReservationType == "service" ? DateTime.Now : BalanceDate(temp.StartDate);
                var balance = new RentalPaymentData
                {
                    PaymentDate = due > DateTime.Now ? due : DateTime.Now,
                    HouseId = temp.HouseId, TempId = temp.Id, OrderId = first.OrderId,
                    Counter = 2, IsReccuring = temp.ReservationType == "reservation"
                };
                db.RentalPaymentData.Add(balance);
                exis.Add(balance);
            }

            if (exis.Count == 2 && ((paid == amount && first.Amount >= amount) ||
                (paid == 0m && Deposit(amount) >= amount)))
                throw new InvalidOperationException("Invalid instalment split.");
            first.Amount = exis.Count == 1 ? amount :
                paid == amount ? first.Amount : paid > 0 ? paid : Deposit(amount);
            first.Paid = Math.Min(first.Amount, paid);
            first.IsActive = false;
            if (exis.Count == 2)
            {
                var last = exis[1];
                last.Amount = amount - first.Amount;
                last.Paid = paid - first.Paid;
                last.IsActive = paid > 0 && last.Paid < last.Amount;
            }
        }

        private static async Task HandleNewReservation(PLweb2Entities db, NewReservation newres, RentalTemporary temp)
        {
            var isRec = newres.AcceptRecurring;
            if (isRec && (!newres.IsRecurring || !(newres.RecurringAdvance > 0m) ||
                !(newres.RecurringBalance > 0m) || newres.RecurringAdvance + newres.RecurringBalance != newres.Amount))
                throw new InvalidOperationException("Invalid instalment amounts.");
            var count = isRec ? 2 : 1;
            var oid = ScheduleReference(newres.HouseId);

            for (var i = 0; i < count; i++)
            {
                var row = new RentalPaymentData
                {
                    PaymentDate = (i == 0) ? DateTime.Now : newres.PaymentDate,
                    Amount = isRec ? (i == 0 ? (newres.RecurringAdvance ?? 0) : (newres.RecurringBalance ?? 0)) : newres.Amount,
                    HouseId = newres.HouseId,
                    IsReccuring = isRec,
                    PaymentId = newres.PaymentId,
                    TempId = temp.Id,
                    OrderId = oid,
                    IsActive = false,
                    Counter = i + 1,
                };
                _ = db.RentalPaymentData.Add(row);
            }
            _ = await db.SaveChangesAsync();
        }

        public static async Task CreatePayments(PLweb2Entities db, RentalTemporary temp)
        {
            var row = new RentalPaymentData
            {
                PaymentDate = DateTime.Now,
                Amount = temp.Amount,
                Paid = temp.Paid ?? 0,
                HouseId = temp.HouseId,
                PaymentId = temp.PaymentId,
                TempId = temp.Id,
                OrderId = ScheduleReference(temp.HouseId),
                Counter = 1
            };
            var schedule = new List<RentalPaymentData> { row };
            db.RentalPaymentData.Add(row);
            HandleExistingPayments(db, temp, schedule);
            foreach (var item in schedule) item.PaymentId = temp.PaymentId;
            await db.SaveChangesAsync();
        }

        // Every change to a checkout starts by locking the same temporary record.
        // UPDLOCK serializes callbacks across IIS workers until commit or rollback.
        internal static async Task<RentalTemporary> LockCheckout(PLweb2Entities db, int houseId, int id)
        {
            if (db.Database.CurrentTransaction == null)
                throw new InvalidOperationException("Checkout requires a transaction.");
            var rows = await db.RentalTemporary.SqlQuery(
                "SELECT * FROM dbo.RentalTemporary WITH (UPDLOCK, HOLDLOCK) WHERE HouseId = @p0 AND Id = @p1",
                houseId, id).ToListAsync();
            return rows.SingleOrDefault();
        }

        internal static bool ValidSchedule(RentalTemporary temp, IList<RentalPaymentData> rows)
        {
            return temp.Amount > 0m && rows.Count > 0 &&
                rows.All(x => x.HouseId == temp.HouseId && x.TempId == temp.Id &&
                    x.Amount > 0m && ((x.Paid ?? 0m) == 0m || x.Paid == x.Amount)) &&
                rows.Sum(x => x.Amount) == temp.Amount &&
                rows.Sum(x => x.Paid ?? 0m) == (temp.Paid ?? 0m);
        }

        internal static bool MatchesStay(RentalTemporary temp, RentalBookTemp book)
        {
            return book != null && book.Id == temp.Bookid && book.HouseId == temp.HouseId &&
                !book.Canceled && book.Amount == temp.Amount && (book.Paid ?? 0m) == (temp.Paid ?? 0m) &&
                book.StartDate == temp.StartDate && book.EndDate == temp.EndDate;
        }

        internal static async Task EnableReminders(PLweb2Entities db, int house, int bookId)
        {
            var id = await db.RentalTemporary.Where(x => x.HouseId == house && x.Bookid == bookId &&
                x.ReservationType == "reservation").Select(x => (int?)x.Id).SingleOrDefaultAsync();
            if (!id.HasValue) return;
            using (var tx = db.Database.BeginTransaction())
            {
                var temp = await LockCheckout(db, house, id.Value);
                if (temp == null || temp.Bookid != bookId || IsSettled(temp)) return;
                var rows = await Pending(db, house).Where(x => x.TempId == temp.Id &&
                    string.IsNullOrEmpty(x.OrderId)).ToListAsync();
                foreach (var row in rows) row.OrderId = ScheduleReference(house);
                await db.SaveChangesAsync();
                tx.Commit();
            }
        }

        internal static async Task StopReminders(PLweb2Entities db, RentalTemporary temp)
        {
            var rows = await Pending(db, temp.HouseId).Where(x => x.TempId == temp.Id && x.IsActive).ToListAsync();
            foreach (var row in rows) row.IsActive = false;
            if (rows.Count > 0) await db.SaveChangesAsync();
        }

        internal static void ActivateUnpaid(IEnumerable<RentalPaymentData> rows)
        {
            foreach (var row in rows)
                row.IsActive = row.Amount > 0m && (row.Paid ?? 0m) == 0m;
        }

        internal static async Task<List<RentalServices>> ServiceItems(PLweb2Entities db, RentalTemporary temp)
        {
            var services = await db.RentalServices.Where(x => x.Refer == temp.Id &&
                x.House == temp.HouseId && x.BookId == temp.Bookid).ToListAsync();
            if (temp.ReservationType != "service" || !temp.Bookid.HasValue || services.Count == 0 ||
                !await db.RentalBookTemp.AnyAsync(x => x.Id == temp.Bookid && x.HouseId == temp.HouseId && !x.Canceled) ||
                services.Any(x => !x.Active || !x.Amount.HasValue || x.Amount < 0 || x.Paid < 0 || x.Paid > x.Amount ||
                    (x.StatusId == 3 && x.Paid != x.Amount)) ||
                services.Sum(x => x.Amount) != temp.Amount ||
                services.Sum(x => x.Paid ?? 0m) != (temp.Paid ?? 0m))
                throw new InvalidOperationException("Service items do not match the payment request.");
            return services;
        }

        internal static void SetServiceStatus(RentalServices item)
        {
            item.Confirmed = item.Paid > 0m;
            item.StatusId = item.Paid == item.Amount ? 3 : item.Confirmed ? 2 : 1;
        }

        private static void SettleService(RentalServices item)
        {
            item.Paid = item.Amount;
            SetServiceStatus(item);
        }

        public static async Task ReconcileServices(PLweb2Entities db, RentalTemporary request, List<RentalServices> items)
        {
            if (request.ReservationType != "service" || items.Count == 0 ||
                items.Any(x => x.House != request.HouseId || x.BookId != request.Bookid ||
                    x.Refer != request.Id || !x.Amount.HasValue || x.Amount < 0 || x.Paid < 0 || x.Paid > x.Amount))
                throw new InvalidOperationException("Invalid service request.");
            request.Amount = items.Sum(x => x.Amount.Value);
            request.Paid = items.Sum(x => x.Paid ?? 0m);
            await PreparePayments(db, null, request);
        }

        internal static async Task<bool> SettleServices(PLweb2Entities db, RentalTemporary request, List<int> ids)
        {
            var items = await ServiceItems(db, request);
            var selected = items.Where(x => ids.Contains(x.Id) && x.StatusId != 3).ToList();
            if (selected.Count == 0) return false;
            foreach (var item in selected) SettleService(item);
            await ReconcileServices(db, request, items);
            return true;
        }

        internal static async Task RecordCardPayment(PLweb2Entities db, RentalTemporary temp,
            int paymentId, RentalCardSentData sent)
        {
            var rows = await db.RentalPaymentData.Where(x => x.TempId == temp.Id).ToListAsync();
            var payment = rows.SingleOrDefault(x => x.Id == paymentId);
            if (payment == null || payment.Amount != sent.orderAmount || payment.OrderId != sent.Orderid ||
                payment.PaymentId != Card || temp.PaymentId != Card || sent.HouseId != temp.HouseId || sent.rid != temp.Id)
                throw new InvalidOperationException("Payment changed for verified order " + sent.Orderid);
            await RecordPayment(db, temp, rows, payment);
        }

        // Called from the administrator's explicit payment confirmation.
        internal static async Task<decimal> RecordManualPayment(PLweb2Entities db, int houseId, int id)
        {
            var payment = await db.RentalPaymentData.AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == id && x.HouseId == houseId);
            if (payment == null || !payment.TempId.HasValue)
                throw new InvalidOperationException("Unknown instalment.");

            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                var temp = await LockCheckout(db, houseId, payment.TempId.Value);
                if (temp == null || temp.ReservationType != "reservation")
                    throw new InvalidOperationException("Missing reservation.");
                var rows = await db.RentalPaymentData.Where(x => x.TempId == temp.Id).ToListAsync();
                var current = rows.Single(x => x.Id == id);
                if (current.Paid == current.Amount) return temp.Paid ?? 0m;
                if (!current.IsActive || current.Amount != payment.Amount)
                    throw new InvalidOperationException("Instalment changed.");
                await RecordPayment(db, temp, rows, current);
                await db.SaveChangesAsync();
                tx.Commit();
                return temp.Paid.Value;
            }
        }

        // Card and manual payments share validation, allocation and status changes.
        private static async Task RecordPayment(PLweb2Entities db, RentalTemporary temp,
            IList<RentalPaymentData> rows, RentalPaymentData payment)
        {
            if (!ValidSchedule(temp, rows) || !rows.Contains(payment) || (payment.Paid ?? 0m) != 0m ||
                !payment.PaymentId.HasValue || rows.Any(x => x.Counter < payment.Counter && (x.Paid ?? 0m) == 0m))
                throw new InvalidOperationException("Payment is no longer due.");

            var paid = (temp.Paid ?? 0m) + payment.Amount;
            if (temp.ReservationType == "service")
            {
                var services = await ServiceItems(db, temp);
                if (paid != temp.Amount)
                    throw new InvalidOperationException("Incomplete service payment.");
                foreach (var service in services.Where(x => x.StatusId != 3))
                {
                    service.PaymentId = payment.PaymentId.Value;
                    SettleService(service);
                }
            }
            else if (temp.ReservationType == "reservation")
            {
                var book = await db.RentalBookTemp.SingleOrDefaultAsync(x => x.Id == temp.Bookid &&
                    x.HouseId == temp.HouseId);
                if (!MatchesStay(temp, book) || book.Details == BookingService.Closed)
                    throw new InvalidOperationException("Stay no longer matches the order.");
                if (await BookingService.Overlaps(db, temp.HouseId, book.Id, book.StartDate, book.EndDate).AnyAsync())
                    throw new InvalidOperationException("Booking conflict during payment.");
                book.Paid = paid;
                book.PaymentId = payment.PaymentId.Value;
                SetBookingStatus(book);
                temp.IsValid = book.Confirmed;
            }
            else
                throw new InvalidOperationException("Unknown payment purpose.");

            payment.Paid = payment.Amount;
            temp.Paid = paid;
            ActivateUnpaid(rows);
        }
    }
}