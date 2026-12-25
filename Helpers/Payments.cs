using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class Payments
    {
        // --- Compatibility overloads (create context internally if not provided) ---
        public static Task PreparePayments(NewReservation newres, RentalTemporary temp)
        {
            return WithDb(db => PreparePayments(db, newres, temp));
        }

        public static Task CreatePayments(RentalTemporary temp)
        {
            return WithDb(db => CreatePayments(db, temp));
        }

        private static async Task WithDb(Func<PLweb2Entities, Task> action)
        {
            using (var db = new PLweb2Entities())
            {
                await action(db);
            }
        }

        // ----------------------- New API (pass db) -----------------------
        public static async Task PreparePayments(PLweb2Entities db, NewReservation newres, RentalTemporary temp)
        {
            if (temp == null)
            {
                return;
            }

            var existing = await db.RentalPaymentData
                .Where(x => x.TempId == temp.Id)
                .OrderBy(x => x.Counter)
                .ToListAsync();

            if (newres == null)
            {
                if (existing.Count == 0)
                {
                    await CreatePayments(db, temp);
                    return;
                }

                var pdSum = existing.Sum(x => x.Amount);
                if (pdSum >= temp.Amount)
                {
                    await HandleExistingPayments(db, temp, existing);
                }
                else
                {
                    await HandleValueChanged(db, temp, existing);
                }

                // keep payment method aligned
                foreach (var p in existing)
                {
                    p.PaymentId = temp.PaymentId;
                }

                _ = await db.SaveChangesAsync();
            }
            else
            {
                await HandleNewReservation(db, newres, temp);
            }
        }

        private static async Task HandleExistingPayments(PLweb2Entities db, RentalTemporary temp, List<RentalPaymentData> exis)
        {
            var amount = temp.Amount;
            var paid = temp.Paid ?? 0m;

            if (amount > paid)
            {
                if (paid > 0)
                {
                    // ensure second exists if needed
                    if (exis.Count == 1)
                    {
                        await CreateSecondPayment(db, temp, exis[0]?.OrderId);
                    }

                    // first row = paid portion, second = balance
                    for (var i = 0; i < exis.Count; i++)
                    {
                        var row = exis[i];
                        row.Amount = (i == 0) ? paid : (amount - paid);
                        row.Paid = (i == 0) ? paid : 0;
                        row.IsReccuring = i != 0;
                        row.IsActive = i != 0;
                        db.Entry(row).State = EntityState.Modified;
                    }
                    _ = await db.SaveChangesAsync();
                }
                else
                {
                    // all inactive/unpaid
                    foreach (var row in exis) { row.Paid = 0; row.IsActive = false; db.Entry(row).State = EntityState.Modified; }
                    _ = await db.SaveChangesAsync();
                }
            }
            else
            {
                // fully covered already
                foreach (var row in exis) { row.Paid = row.Amount; row.IsActive = false; db.Entry(row).State = EntityState.Modified; }
                _ = await db.SaveChangesAsync();
            }
        }

        private static async Task CreateSecondPayment(PLweb2Entities db, RentalTemporary temp, string orderId)
        {
            try
            {
                var paydata = new RentalPaymentData
                {
                    PaymentDate = temp.StartDate.AddDays(-40) > DateTime.Now ? temp.StartDate.AddDays(-40) : DateTime.Now,
                    Amount = temp.Amount - (temp.Paid ?? 0),
                    IsReccuring = true,
                    HouseId = temp.HouseId,
                    PaymentId = temp.PaymentId,
                    TempId = temp.Id,
                    OrderId = orderId,
                    IsActive = true,
                    Counter = 2,
                };
                _ = db.RentalPaymentData.Add(paydata);
                _ = await db.SaveChangesAsync();
            }
            catch (SqlException sqex)
            {
                Logger.LogException(sqex, "Payments - CreateSecondPayment");
            }
        }

        private static async Task HandleValueChanged(PLweb2Entities db, RentalTemporary temp, List<RentalPaymentData> exis)
        {
            var amt = temp.Amount;
            var paid = temp.Paid ?? 0m;
            var adv = Math.Floor(amt / 3m);
            var bal = amt - adv;

            var rep = exis.Count > 1 ? exis.Count : ((amt > paid && paid > 0) ? 2 : 1);

            for (var i = 0; i < rep; i++)
            {
                var row = exis.FirstOrDefault(x => x.Counter == i + 1);
                if (row != null)
                {
                    row.Amount = (i == 0) ? (rep == 1 ? amt : adv) : bal;
                    row.Paid = (i == 0) ? (rep == 1 ? (decimal?)paid : 0) : 0;
                    db.Entry(row).State = EntityState.Modified;
                }
                else
                {
                    await CreateSecondPayment(db, temp, exis.FirstOrDefault()?.OrderId);
                }
            }
            _ = await db.SaveChangesAsync();
        }

        private static async Task HandleNewReservation(PLweb2Entities db, NewReservation newres, RentalTemporary temp)
        {
            var isRec = newres.AcceptRecurring;
            var count = isRec ? 2 : 1;
            var oid = $"{newres.HouseId}{DateTime.Now:yyyyMMddHHmm}";

            for (var i = 0; i < count; i++)
            {
                try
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
                        IsActive = true,
                        Counter = i + 1,
                    };
                    _ = db.RentalPaymentData.Add(row);
                }
                catch (SqlException sqex)
                {
                    Logger.LogException(sqex, "Payments - HandleNewReservation (SQL)");
                }
            }
            _ = await db.SaveChangesAsync();
        }

        public static async Task CreatePayments(PLweb2Entities db, RentalTemporary temp)
        {
            try
            {
                var row = new RentalPaymentData
                {
                    PaymentDate = DateTime.Now,
                    Amount = temp.Amount,
                    Paid = temp.Paid ?? 0,
                    IsReccuring = false,
                    HouseId = temp.HouseId,
                    PaymentId = temp.PaymentId,
                    TempId = temp.Id,
                    OrderId = $"{temp.HouseId}{DateTime.Now:yyyyMMddHHmm}",
                    IsActive = true,
                    Counter = 1,
                };
                _ = db.RentalPaymentData.Add(row);
                _ = await db.SaveChangesAsync();
            }
            catch (SqlException sqex)
            {
                Logger.LogException(sqex, "Payments - CreatePayments (SQL)");
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Payments - CreatePayments");
            }

            await PreparePayments(db, null, temp);
        }

        // The caller commits the card response and all updates before scheduling notifications.
        internal static async Task PaymentSuccess(PLweb2Entities db, RentalPaymentData payment)
        {
            var temp = await db.RentalTemporary.FindAsync(payment.TempId);
            payment.Paid = payment.Amount;
            payment.IsActive = false;
            await db.SaveChangesAsync();

            temp.Paid = await db.RentalPaymentData.Where(x => x.TempId == temp.Id).SumAsync(x => x.Paid) ?? 0m;
            await db.SaveChangesAsync();
            temp.Bookid = await BookingService.UpsertBookFromTemporaryAsync(temp, Global.currentMedia, null, db);
            await db.SaveChangesAsync();
        }
    }
}
