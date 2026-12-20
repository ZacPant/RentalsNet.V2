using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public class UtilitiesController : Controller
    {
        //private readonly PLweb2Entities db = new PLweb2Entities();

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
            if (pwd == "ZacPant")
            {
                var icals = new List<Tuple<int, string>>();
                using (var db = new PLweb2Entities())
                {

                    var ilist = db.RentalMedia.Where(x => x.HouseId == house && x.SyncIcal && x.iCal != null).ToList();
                    foreach (var il in ilist)
                    {
                        icals.Add(Tuple.Create(il.MediaId, il.iCal));
                    }
                    await IcalReading(icals, house);
                }
            }
        }

        public async Task IcalReading(List<Tuple<int, string>> _ical, int house)
        {
            foreach (var line in _ical)
            {
                var fileReq = (HttpWebRequest)WebRequest.Create(line.Item2);
                using (var fileResp = (HttpWebResponse)fileReq.GetResponse())
                using (var _sr = new StreamReader(fileResp.GetResponseStream()))
                {
                    var ical = _sr.ReadToEnd();
                    var imports = new List<IcalImports>();
                    char[] delim = { '\n' };
                    char[] papi = { '@' };
                    var lines = ical.Split(delim);
                    delim[0] = ':';
                    for (var i = 0; i < lines.Length; i++)
                    {
                        if (!lines[i].Contains("BEGIN:VEVENT")) continue;

                        var eventData = new List<string>();
                        for (var j = 0; j < 8; j++)
                        {
                            if (i + j + 1 >= lines.Length) break;
                            eventData.Add(lines[i + j + 1]);
                            if (eventData.Any(x => x.StartsWith("END:VEVENT"))) break;
                        }

                        if (!eventData.Any()) continue;

                        var uidLine = eventData.FirstOrDefault(x => x.StartsWith("UID"));
                        var startLine = eventData.FirstOrDefault(x => x.StartsWith("DTSTART"));
                        var endLine = eventData.FirstOrDefault(x => x.StartsWith("DTEND"));
                        var summLine = eventData.FirstOrDefault(x => x.StartsWith("SUMMARY"));
                        if (uidLine == null || startLine == null || endLine == null || summLine == null) continue;

                        var _uid = uidLine.Split(':')[1].Replace("\r", "");
                        var _start = startLine.Split(':')[1].Replace("\r", "");
                        var _end = endLine.Split(':')[1].Replace("\r", "");
                        var _summ = summLine.Split(':')[1].Replace("\r", "");
                        var _provider = _uid.Split('@').ElementAtOrDefault(1) ?? string.Empty;

                        if (!DateTime.TryParseExact(_start.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime Start)
                            || !DateTime.TryParseExact(_end.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime End))
                        {
                            continue;
                        }

                        if ((End - Start).TotalDays > 35) continue; // skip this event only

                        if ((_provider == "airbnb.com" || _provider == "Rhodes Holidays") && !_summ.StartsWith("Reserved")) continue;

                        int mediaId;
                        using (var db = new PLweb2Entities())
                        {
                            mediaId = db.RentalMedia.AsNoTracking().Any(x => x.Name == _provider) ? db.RentalMedia.First(x => x.Name == _provider).MediaId : 7;
                        }

                        // add to imports...
                        imports.Add(new IcalImports()
                        {
                            HouseId = house,
                            MediaId = mediaId,
                            Dstart = Start,
                            Dend = End,
                            Uids = _uid,
                            Summary = "House reservation",
                        });
                    }

                    // Only clear Confirmed flags if we actually parsed events for this feed.
                    if (imports.Any())
                    {
                        using (var db = new PLweb2Entities())
                        {
                            var _finList = db.RentalBookTemp
                                .Where(x => x.MediaId == line.Item1 && x.StartDate >= DateTime.Now && x.HouseId == house)
                                .ToList();
                            _finList.ForEach(x => x.Confirmed = false);
                            _ = await db.SaveChangesAsync();
                        }
                    }

                    // process imports (creates/updates RentalTemporary and RentalBookTemp)
                    await IcalImport(imports);
                }
            }
        }

        public async Task IcalImport(List<IcalImports> icals)
        {
            var rblist = HttpRuntime.Cache["rbList"] as List<DateTime> ?? SplitBookToDays();
            foreach (var ical in icals)
            {
                if (ical.Dstart > DateTime.Now.AddDays(-1))
                {
                    using (var db = new PLweb2Entities())
                    {
                        var existing = db.RentalTemporary.AsNoTracking().FirstOrDefault(x => x.Uid == ical.Uids && x.HouseId == ical.HouseId);
                        if (existing != null) // exists UID
                        {
                            await ExistingTemporary(existing, ical);
                            continue;
                        }
                    }

                    // check for common dates
                    var days = (ical.Dend - ical.Dstart).Days;
                    var daylist = new List<DateTime>();

                    for (var i = 0; i <= days; i++)
                    {
                        daylist.Add(ical.Dstart.AddDays(i));
                    }
                    var commonDays = daylist.Intersect(rblist).ToList();
                    if (commonDays.Any())
                    {
                        Emails.DoubleBookingAlert(ical);
                        await AddNewTemporary(ical);
                    }
                    else
                    {
                        await AddNewTemporary(ical);
                    }
                }
            }

            BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
        }

        public async Task ExistingTemporary(RentalTemporary temp, IcalImports ical)
        {
            using (var db = new PLweb2Entities())
            {
                // load the entity in the current context (tracked)
                var tracked = db.RentalTemporary.FirstOrDefault(x => x.Uid == ical.Uids || (x.StartDate == ical.Dstart && x.EndDate == ical.Dend));
                if (tracked == null)
                {
                    // nothing to update (or choose to add new)
                    return;
                }

                // update the tracked entity
                tracked.StartDate = ical.Dstart;
                tracked.EndDate = ical.Dend;
                tracked.Uid = ical.Uids;

                try
                {
                    _ = await db.SaveChangesAsync();

                    tracked.Bookid = await BookingService.UpsertBookFromTemporaryAsync(tracked, ical.MediaId, ical.Summary, db);

                    // persist BookId change
                    db.Entry(tracked).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Utilities - edit existing temporary");
                }
            }
        }

        public async Task AddNewTemporary(IcalImports ical)
        {
            var temp = new RentalTemporary
            {
                Uid = ical.Uids,
                StartDate = ical.Dstart.Date,
                EndDate = ical.Dend.Date,
                Amount = 1,
                Paid = 1,
                Nights = (int)(ical.Dend - ical.Dstart).TotalDays,
                HouseId = ical.HouseId,
                PaymentId = 1,
                Person = 1,
                Children = 0,
                GuestId = 129,
                GuestName = ical.Summary,
                CountryId = 1,
                Email = "evacastrouni@gmail.com",
                tel = "",
                ReservationType = "reservation",
                IsValid = true,
            };
            try
            {
                using (var db = new PLweb2Entities())
                {
                    _ = db.RentalTemporary.Add(temp);
                    _ = await db.SaveChangesAsync();

                    await Payments.PreparePayments(null, temp);
                    temp.Bookid = await BookingService.UpsertBookFromTemporaryAsync(temp, ical.MediaId, ical.Summary, db);
                    db.Entry(temp).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Utilities - Add existing temporary");
            }
            BackgroundJobs.Enqueue(() => Emails.StatusChanged(temp.Bookid), "Emails.StatusChangedById");
        }

        [HttpPost]
        public async Task RecurringPayments(string pwd)
        {
            if (pwd == "ZacPant")
            {
                using (var db = new PLweb2Entities())
                {
                    var _pdata = await db.RentalPaymentData.Where(x => (!x.Paid.HasValue || x.Paid == 0) && x.HouseId == Global.House && x.PaymentDate <= DateTime.Now && x.TempId != null && x.IsActive && x.IsReccuring && !string.IsNullOrEmpty(x.OrderId)).ToListAsync();
                    if (_pdata.Count > 0)
                    {
                        foreach (var pd in _pdata)
                        {
                            var temp = db.RentalTemporary.Find(pd.TempId);
                            var _lang = Global.GetGuestLanguage(temp);
                            if (pd.PaymentId == 1)
                            {
                                Emails.BalanceReminder(pd);

                            }
                            else if (pd.PaymentId == 2)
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
                    .Where(x => x.StartDate == today && x.Active && x.HouseId == Global.House)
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
                    .Where(x => DbFunctions.TruncateTime(x.EndDate) == today && x.Active && x.HouseId == Global.House)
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

        public List<DateTime> SplitBookToDays()
        {
            var rbList = new List<DateTime>();
            using (var db = new PLweb2Entities())
            {
                foreach (var rb in db.RentalBookTemp.Where(x => x.HouseId == Global.House && x.EndDate >= DateTime.Now && x.Active && x.Confirmed))
                {
                    var days = rb.Nights == 1 && rb.Details == "CLOSED - Not available"
                        ? (rb.EndDate.Date.AddDays(-1) - rb.StartDate.Date).Days
                        : (int)rb.Nights;
                    for (var i = 0; i < days; i++)
                    {
                        rbList.Add(rb.StartDate.Date.AddDays(i));
                    }
                }
                rbList = rbList.OrderBy(o => o.Date).ToList();
                HttpRuntime.Cache.Insert("rbList", rbList, null, DateTime.Now.AddHours(1), System.Web.Caching.Cache.NoSlidingExpiration);
                return rbList;
            }
        }
    }
}