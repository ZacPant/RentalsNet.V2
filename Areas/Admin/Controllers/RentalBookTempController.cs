using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.UI.WebControls;

using RentalsNet.Areas.Admin.Data;
using RentalsNet.Helpers;
using RentalsNet.Models;


namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalBookTempController : AdminController
    {

        // GET: Admin/RentalBookTemp && x.EndDate > DateTime.Now
        public ActionResult Index(string fday, string tday)
        {
            //Helpers.CultureConfig.SetCulture("el");
            var dateTimes = FromToDay(fday, tday);
            var fromDt = dateTimes[0];
            var toDt = dateTimes[1];

            var query = db.RentalBookTemp
                .Where(x => x.HouseId == Global.House
                         && x.StartDate >= fromDt
                         && x.EndDate <= toDt)
                .Include(r => r.EmailStatus)
                .Include(r => r.RentalGuest)
                .Include(r => r.RentalHouses)
                .Include(r => r.RentalMedia)
                .Include(r => r.RentalPayment)
                .Include(r => r.RentalStatus)
                .OrderBy(x => x.StartDate)
                .AsNoTracking();

            var rentalBookTemp = query.ToList();

            // Single pass aggregation to avoid multiple enumerations / LINQ passes.
            var income = 0m;
            var paid = 0m;
            var nights = 0;
            for (var i = 0; i < rentalBookTemp.Count; i++)
            {
                var item = rentalBookTemp[i];
                if (item.Active && item.Confirmed)
                {
                    income += item.Amount ?? 0m;
                    paid += item.Paid ?? 0m;
                    nights += (int)item.Nights;
                }
            }

            ViewBag.income = income;
            ViewBag.paid = paid;
            ViewBag.nights = nights;
            ViewBag.Fday = fday;
            ViewBag.Tday = tday;

            return View(rentalBookTemp);
        }

        [HttpPost]
        public JsonResult GuestIndex(string Prefix)
        {
            var Guest = db.RentalGuest.Where(x => x.Name.StartsWith(Prefix)).Select(s => new { gname = s.Name, gId = s.GuestId }).FirstOrDefault();
            return Json(new { gn = Guest.gname, gi = Guest.gId }, JsonRequestBehavior.AllowGet);
        }

        public DateTime[] FromToDay(string from, string to)
        {
            var From = DateTime.Now;
            var To = DateTime.Now.AddYears(2);
            if (!string.IsNullOrEmpty(from))
            {
                From = DateTime.ParseExact(from, "dd/MM/yyyy", null);
                To = !string.IsNullOrEmpty(to) ? DateTime.ParseExact(to, "dd/MM/yyyy", null) : To;
            }
            var returnDates = new DateTime[]
            {
                From,
                To,
            };
            return returnDates;
        }

        // GET: Admin/RentalBookTemp/Details/5
        public async Task<ActionResult> Details(int? id, string fday, string tday)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var retUrl = Request.UrlReferrer.Query?.ToString();
            var rentalBookTemp = await db.RentalBookTemp.FindAsync(id);
            if (rentalBookTemp == null)
            {
                return HttpNotFound();
            }
            //DateTime fr = DateTime.Parse(System.Web.HttpUtility.ParseQueryString(retUrl).GetValues("fday").ToString());
            ViewBag.Fday = fday;
            ViewBag.Tday = tday;

            return View(rentalBookTemp);
        }

        public ActionResult Create()
        {
            ViewBag.GuestId = new SelectList(db.RentalGuest.OrderBy(o => o.Name), "GuestId", "Name");
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name");
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalBookTemp rentalBookTemp, bool isBlocked)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.GuestId = new SelectList(db.RentalGuest.OrderBy(o => o.Name), "GuestId", "Name", rentalBookTemp.GuestId);
                ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name", rentalBookTemp.MediaId);
                ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalBookTemp.PaymentId);
                return View(rentalBookTemp);
            }

            if (isBlocked)
            {
                rentalBookTemp.Details = "CLOSED - Not available";
                rentalBookTemp.GuestId = 129;
                rentalBookTemp.StatusId = 3;
                rentalBookTemp.EmlSent = 3;
                rentalBookTemp.PaymentId = 1;
                rentalBookTemp.Nights = 0;
            }
            else
            {
                rentalBookTemp.Details = "House reservation";

                // Ensure we only use date parts and never produce negative nights.
                var start = rentalBookTemp.StartDate.Date;
                var end = rentalBookTemp.EndDate.Date;
                rentalBookTemp.Nights = Math.Max(0, (end - start).Days);

                rentalBookTemp.StatusId = Global.BookGetStatus(rentalBookTemp);
            }

            rentalBookTemp.Confirmed = !rentalBookTemp.Canceled && rentalBookTemp.Paid.GetValueOrDefault() > 0m;
            rentalBookTemp.MediaId = Global.currentMedia;
            rentalBookTemp.HouseId = Global.House;

            // Safely compute next numeric refer stored as string.
            // Handle empty DB and non-numeric existing values.
            var maxReferStr = await db.RentalBookTemp.MaxAsync(r => r.Refer).ConfigureAwait(false) ?? "0";
            if (!int.TryParse(maxReferStr, out var maxRefer))
            {
                // If existing max isn't numeric, fall back to 0.
                maxRefer = 0;
            }
            rentalBookTemp.Refer = (maxRefer + 1).ToString();

            _ = db.RentalBookTemp.Add(rentalBookTemp);
            _ = await db.SaveChangesAsync().ConfigureAwait(false);

            // Run longer-running side work in parallel without blocking request flow.
            _ = Task.Run(() => BookingService.UpsertTemporaryFromBookAsync(rentalBookTemp));
            BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
            return RedirectToAction("Index");
        }

        public async Task<ActionResult> Edit(int? id, string fday, string tday)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            var rentalBookTemp = await db.RentalBookTemp.FindAsync(id);

            if (rentalBookTemp == null)
            {
                return HttpNotFound();
            }

            ViewBag.GuestId = new SelectList(db.RentalGuest.OrderBy(o => o.Name), "GuestId", "Name", rentalBookTemp.GuestId);
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House).OrderBy(o => o.Name), "MediaId", "Name", rentalBookTemp.MediaId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment.OrderBy(o => o.Name), "PaymentId", "Name", rentalBookTemp.PaymentId);

            ViewData["paymentData"] = GetPaymentDatas(rentalBookTemp.Id);

            ViewBag.Fday = fday;
            ViewBag.Tday = tday;
            return View(rentalBookTemp);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(RentalBookTemp rentalBookTemp, string fday, string tday)
        {
            if (ModelState.IsValid)
            {
                // Normalize dates to date-only and recompute state flags
                rentalBookTemp.StartDate = rentalBookTemp.StartDate.Date;
                rentalBookTemp.EndDate = rentalBookTemp.EndDate.Date;
                rentalBookTemp.Active = !rentalBookTemp.Canceled;
                rentalBookTemp.Confirmed = rentalBookTemp.Paid > 0 && !rentalBookTemp.Canceled;
                rentalBookTemp.StatusId = Global.BookGetStatus(rentalBookTemp);

                if (rentalBookTemp.GuestId == 129)
                {
                    rentalBookTemp.Details = "CLOSED - Not available";
                    rentalBookTemp.GuestId = 129;
                    rentalBookTemp.StatusId = 3;
                    rentalBookTemp.EmlSent = 3;
                    rentalBookTemp.PaymentId = 1;
                    rentalBookTemp.Nights = 0;
                }

                try
                {
                    db.Entry(rentalBookTemp).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "RentalBookTemp Controller - Edit rentalBookTemp");
                    // If save fails, fall back to returning the view so user can retry/correct.
                    // Re-populate view data below (same as original behavior after invalid ModelState).
                    rentalBookTemp.RentalGuest = db.RentalGuest.Find(rentalBookTemp.GuestId);
                    ViewBag.GuestId = new SelectList(db.RentalGuest.OrderBy(o => o.Name), "GuestId", "Name", rentalBookTemp.GuestId);
                    ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name", rentalBookTemp.MediaId);
                    ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalBookTemp.PaymentId);
                    ViewData["paymentData"] = GetPaymentDatas(rentalBookTemp.Id);
                    ViewBag.Fday = fday;
                    ViewBag.Tday = tday;
                    return View(rentalBookTemp);
                }

                _ = Task.Run(() => BookingService.UpsertTemporaryFromBookAsync(rentalBookTemp));
                BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");

                var sendEmail = await db.RentalMedia.Where(rm => rm.MediaId == rentalBookTemp.MediaId).Select(rm => rm.SendEmail).FirstOrDefaultAsync();

                if (sendEmail)
                {
                    BackgroundJobs.Enqueue(() => Emails.StatusChanged(rentalBookTemp.Id), "Emails.StatusChangedById");
                }
                else
                {
                    // Update client AcceptsEmail flag asynchronously
                    var client = await db.RentalGuest.FindAsync(rentalBookTemp.GuestId).ConfigureAwait(false);
                    if (client != null)
                    {
                        client.AcceptsEmail = false;
                        try
                        {
                            db.Entry(client).State = EntityState.Modified;
                            _ = await db.SaveChangesAsync().ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogException(ex, "RentalBookTemp Controller - Edit client");
                        }
                    }
                }

                return RedirectToAction("Index", new { fday, tday });
            }

            // On invalid model state re-populate the view as before
            rentalBookTemp.RentalGuest = db.RentalGuest.Find(rentalBookTemp.GuestId);
            ViewBag.GuestId = new SelectList(db.RentalGuest.OrderBy(o => o.Name), "GuestId", "Name", rentalBookTemp.GuestId);
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House).OrderBy(o => o.Name), "MediaId", "Name", rentalBookTemp.MediaId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment.OrderBy(o => o.Name), "PaymentId", "Name", rentalBookTemp.PaymentId);
            ViewData["paymentData"] = GetPaymentDatas(rentalBookTemp.Id);
            ViewBag.Fday = fday;
            ViewBag.Tday = tday;
            return View(rentalBookTemp);
        }

        // GET: Admin/RentalBookTemp/Delete/5
        public async Task<ActionResult> Delete(int? id, string fday, string tday)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }

            var rentalBookTemp = await db.RentalBookTemp.FindAsync(id);
            if (rentalBookTemp == null)
            {
                return HttpNotFound();
            }
            ViewBag.Fday = fday;
            ViewBag.Tday = tday;
            return View(rentalBookTemp);
        }

        // POST: Admin/RentalBookTemp/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id, string fday, string tday)
        {
            using (var transaction = db.Database.BeginTransaction())
            {
                try
                {
                    var emailLogs = db.LogEmails.Where(x => x.BookId == id);
                    if (emailLogs.Any())
                    {
                        _ = db.LogEmails.RemoveRange(emailLogs);
                        _ = await db.SaveChangesAsync();
                    }

                    var rentalBookTemp = await db.RentalBookTemp.FindAsync(id);
                    if (rentalBookTemp == null)
                    {
                        return HttpNotFound();
                    }

                    var rentTemp = db.RentalTemporary.Where(x => x.Bookid == id);
                    if (rentTemp.Any())
                    {
                        var tempIds = rentTemp.Select(rt => rt.Id).ToList();
                        var payments = db.RentalPaymentData.Where(x => tempIds.Contains(x.TempId ?? 0));
                        if (payments.Any())
                        {
                            _ = db.RentalPaymentData.RemoveRange(payments);
                            _ = await db.SaveChangesAsync();
                        }
                        _ = db.RentalTemporary.RemoveRange(rentTemp);
                        _ = await db.SaveChangesAsync();
                    }

                    var services = db.RentalServices.Where(x => x.BookId == id);
                    if (services.Any())
                    {
                        _ = db.RentalServices.RemoveRange(services);
                        _ = await db.SaveChangesAsync();
                    }

                    _ = db.RentalBookTemp.Remove(rentalBookTemp);
                    _ = await db.SaveChangesAsync();

                    transaction.Commit();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    Logger.LogException(ex, "RentalBookTemp Controller - Deleting rentalBookTemp");
                    return new HttpStatusCodeResult(HttpStatusCode.InternalServerError);
                }
            }
            return RedirectToAction("Index", new { fday, tday });
        }


        public ActionResult Actions(int? id, string fday, string tday)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rental = db.RentalBookTemp.Find(id);
            if (rental == null)
            {
                return HttpNotFound();
            }
            var _service = db.RentalServices.Where(x => x.BookId == id).ToList();
            decimal income = 0; decimal paid = 0;

            if (_service.Count > 0)
            {
                income = _service.Sum(s => s.Amount ?? 0);
                paid = _service.Sum(s => s.Paid ?? 0);
            }

            ViewData["services"] = _service;
            ViewBag.Totals = new decimal[2] { income, paid };
            ViewBag.Fday = fday;
            ViewBag.Tday = tday;

            ViewData["sentemails"] = db.LogEmails.Where(x => x.BookId == id).ToList();
            return View(rental);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ResendEmail(int id, string actn)
        {
            if (!string.IsNullOrWhiteSpace(actn))
            {
                var book = await db.RentalBookTemp.FindAsync(id);
                Emails.ResendEmail(book, actn);
                return Json("ok");
            }
            return null;
        }

        public List<RentalPaymentData> GetPaymentDatas(int bookId)
        {
            var temp = db.RentalTemporary.FirstOrDefault(x => x.Bookid == bookId && x.ReservationType != "service");
            var _paym = new List<RentalPaymentData>();
            if (db.RentalPaymentData.Any(x => x.TempId == temp.Id && (!x.Paid.HasValue || x.Paid == 0) && x.IsActive))
            {
                _paym = db.RentalPaymentData.Where(x => x.TempId == temp.Id && (!x.Paid.HasValue || x.Paid == 0) && x.IsActive).ToList();
            }
            return _paym;

        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }

    }
}
