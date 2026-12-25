using System;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public class UtilitiesController : Controller
    {
        [HttpPost]
        public async Task RemoteUtilities(string pwd)
        {
            if (pwd == "ZacPant")
            {
                await RecurringPayments(pwd);
                await IcalImports(pwd, Global.House);
            }
        }

        [HttpPost]
        public async Task IcalImports(string pwd, int house)
        {
            if (pwd == "ZacPant" && house == Global.House)
                await CalendarImport.Refresh(house);
        }

        [HttpPost]
        public async Task RecurringPayments(string pwd)
        {
            if (pwd == "ZacPant")
            {
                using (var db = new PLweb2Entities())
                {
                    var _pdata = await Payments.Due(db, Global.House)
                        .Where(x => x.IsActive && x.IsReccuring && !string.IsNullOrEmpty(x.OrderId)).ToListAsync();
                    if (_pdata.Count > 0)
                    {
                        foreach (var pd in _pdata)
                        {
                            var temp = db.RentalTemporary.Find(pd.TempId);
                            if (temp == null || temp.HouseId != pd.HouseId || temp.ReservationType != "reservation") continue;
                            if (pd.PaymentId == Payments.Card)
                            {
                                Emails.BalanceReminder(pd);

                            }
                            else if (pd.PaymentId == Payments.Transfer)
                            {
                                Emails.TransferReminder(pd);
                            }
                        }
                    }
                }
                return;
            }
        }

        [HttpPost]
        public async Task SendWelcomeEmail(string pwd)
        {
            if (pwd == "ZacPant")
            {
                var today = DateTime.Today;
                using (var db = new PLweb2Entities())
                {
                    var DailyEntries = await db.RentalBookTemp
                    .Where(x => x.StartDate == today && x.Active && x.Confirmed && !x.Canceled && x.SendEmail && x.GuestId != BookingService.CalendarGuest && x.HouseId == Global.House)
                    .ToListAsync();
                    if (DailyEntries.Any())
                    {
                        foreach (var de in DailyEntries)
                        {
                            if (!db.LogEmails.Any(x => x.BookId == de.Id && x.Subject == "Welcome"))
                            {
                                Emails.EmailWelcomeTips(de.Id);
                            }
                        }
                    }
                }
            }
        }

        [HttpPost]
        public async Task SendGoodbyeEmail(string pwd)
        {
            if (pwd == "ZacPant")
            {
                var today = DateTime.Today;
                using (var db = new PLweb2Entities())
                {
                    var DailyEntries = await db.RentalBookTemp
                    .Where(x => DbFunctions.TruncateTime(x.EndDate) == today && x.Active && x.Confirmed && !x.Canceled && x.SendEmail && x.GuestId != BookingService.CalendarGuest && x.HouseId == Global.House)
                    .ToListAsync();
                    if (DailyEntries.Any())
                    {
                        foreach (var de in DailyEntries)
                        {
                            if (!db.LogEmails.Any(x => x.BookId == de.Id && x.Subject == "Goodbye"))
                            {
                                Emails.EmailGoodBye(de.Id);
                            }
                        }
                    }
                }
            }
        }
    }
}
