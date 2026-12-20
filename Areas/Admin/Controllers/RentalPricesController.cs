using System;
using System.Data;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalPricesController : AdminController
    {

        // GET: Admin/RentalPrices
        public async Task<ActionResult> Index()
        {
            var rentalPrice = db.RentalPrice.Where(x => x.HouseId == Global.House && x.WeekEndDate > DateTime.Now).
                Include(r => r.RentalHouses).OrderBy(x => x.WeekStartDate);

            return View(await rentalPrice.ToListAsync());
        }

        // GET: Admin/RentalPrices/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPrice = await db.RentalPrice.FindAsync(id);
            return rentalPrice == null ? HttpNotFound() : (ActionResult)View(rentalPrice);
        }

        // GET: Admin/RentalPrices/Create
        public ActionResult Create()
        {
            ViewBag.HouseId = new SelectList(db.RentalHouses.Where(x => x.HouseId == Global.House), "HouseId", "Name");
            return View();
        }

        // POST: Admin/RentalPrices/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,WeekNo,WeekStartDate,WeekEndDate,WeekDays,WeekEnds,Discount,Offer,Years,BoWdays,BoWends,HouseId,Blocked")] RentalPrice rentalPrice)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalPrice.Add(rentalPrice);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.HouseId = new SelectList(db.RentalHouses.Where(x => x.HouseId == Global.House), "HouseId", "Name", rentalPrice.HouseId);
            return View(rentalPrice);
        }

        // GET: Admin/RentalPrices/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPrice = await db.RentalPrice.FindAsync(id);
            if (rentalPrice == null)
            {
                return HttpNotFound();
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses.Where(x => x.HouseId == Global.House), "HouseId", "Name", rentalPrice.HouseId);
            return View(rentalPrice);
        }

        // POST: Admin/RentalPrices/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,WeekNo,WeekStartDate,WeekEndDate,WeekDays,WeekEnds,Discount,Offer,Years,BoWdays,BoWends,HouseId,Blocked")] RentalPrice rentalPrice)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalPrice).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                var pc = 100 / (100 - (decimal)db.RentalMedia.First(x => x.HouseId == rentalPrice.HouseId && x.Name == "booking.com").Commision);

                if (rentalPrice.Offer > 0)
                {
                    rentalPrice.BoWdays = Math.Ceiling((decimal)rentalPrice.Offer * pc);
                    rentalPrice.BoWends = Math.Ceiling((decimal)rentalPrice.Offer * pc);
                }
                else
                {
                    rentalPrice.BoWdays = Math.Ceiling((decimal)rentalPrice.WeekDays * (1 - ((decimal)rentalPrice.Discount / 100)) * pc);
                    rentalPrice.BoWends = Math.Ceiling((decimal)rentalPrice.WeekEnds * (1 - ((decimal)rentalPrice.Discount / 100)) * pc);
                }
                db.Entry(rentalPrice).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                return RedirectToAction("Index");
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses.Where(x => x.HouseId == Global.House), "HouseId", "Name", rentalPrice.HouseId);
            return View(rentalPrice);
        }

        // GET: Admin/RentalPrices/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPrice = await db.RentalPrice.FindAsync(id);
            return rentalPrice == null ? HttpNotFound() : (ActionResult)View(rentalPrice);
        }

        // POST: Admin/RentalPrices/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalPrice = await db.RentalPrice.FindAsync(id);
            _ = db.RentalPrice.Remove(rentalPrice);
            _ = await db.SaveChangesAsync();
            return RedirectToAction("Index");
        }


        public ActionResult InsertWeeks(int? nweeks)
        {
            var message = "";
            var firstday = DateTime.Now;
            var cal = new CultureInfo("en-US").Calendar;
            if (db.RentalPrice.Any(x => x.HouseId == Global.House))
            {
                var lastday = (DateTime)db.RentalPrice
                    .Where(x => x.HouseId == Global.House)
                    .OrderByDescending(o => o.WeekEndDate)
                    .FirstOrDefault().WeekEndDate;

                firstday = lastday.AddDays(1);
                var lastyear = firstday.AddYears(-1).Year.ToString();
                var isoweek = cal.GetWeekOfYear(firstday, CalendarWeekRule.FirstDay, DayOfWeek.Monday);
                if (!db.RentalPrice.Any(x => x.HouseId == Global.House && x.Years == lastyear && x.WeekNo == isoweek))
                {
                    message = "Δεν υπάρχει αντίστοιχη εβδομάδα προηγούμενου έτους. Δώσε τιμές. ";
                }
                else
                {
                    if (nweeks > 0)
                    {
                        CreateWeeks(firstday, (int)nweeks, cal);
                        return RedirectToAction("Index");
                    }
                }
            }
            else
            {
                if (nweeks > 0)
                {
                    CreateWeeks(firstday, (int)nweeks, cal);
                }
                message = "Δεν υπάρχει αντίστοιχη εβδομάδα προηγούμενου έτους. Δώσε τιμές. ";
            }

            ViewBag.fDay = firstday;
            ViewBag.message = message;
            return PartialView("InsertWeeks");
        }

        public void CreateWeeks(DateTime firstday, int nweeks, Calendar cal)
        {

            for (var i = 0; i < nweeks; i++)
            {
                var fday = firstday.AddDays(7 * i);
                var weekno = cal.GetWeekOfYear(fday, CalendarWeekRule.FirstDay, DayOfWeek.Monday);
                var oldyears = fday.Year.ToString();
                var oldweekno = weekno;
                var _lastyear = fday.AddYears(-1).Year.ToString();
                if (!db.RentalPrice.Any(x => x.HouseId == Global.House && x.WeekNo == weekno && x.Years == _lastyear))
                {
                    if (weekno == 1)
                    {
                        oldweekno = 2;
                    }
                    else if (weekno == 53)
                    {
                        oldweekno = 52;
                    }
                }
                var lastyearsdata =
                    db.RentalPrice
                     .Any(x => x.HouseId == Global.House && x.WeekNo == oldweekno && x.Years == _lastyear) ?
                     db.RentalPrice
                     .Where(x => x.HouseId == Global.House && x.WeekNo == oldweekno && x.Years == _lastyear)
                     .FirstOrDefault() : null;
                var newweeks = new RentalPrice
                {
                    WeekStartDate = fday,
                    WeekEndDate = fday.AddDays(6),
                    WeekNo = weekno,
                    Years = fday.Year.ToString(),
                    HouseId = Global.House,
                    WeekDays = lastyearsdata != null ? lastyearsdata.WeekDays : 0,
                    WeekEnds = lastyearsdata != null ? lastyearsdata.WeekEnds : 0,
                    BoWdays = lastyearsdata != null ? lastyearsdata.BoWdays : 0,
                    BoWends = lastyearsdata != null ? lastyearsdata.BoWends : 0,
                    Discount = 0,
                    Offer = 0
                };
                _ = db.RentalPrice.Add(newweeks);
                _ = db.SaveChanges();
            }

        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UpdateWeeks(DateTime From, DateTime To, decimal? Weekdays, decimal? Weekends, decimal? Discount, decimal? Offer, decimal? percent)
        {
            decimal pr = 0; decimal wd = 0; decimal we = 0;
            if (percent != null)
            {
                pr = (decimal)percent;
            }
            else
            {
                wd = (decimal)Weekdays; we = (decimal)Weekends;
            }
            var weekstart = db.RentalPrice.Where(x => x.HouseId == Global.House && x.WeekStartDate <= From && x.WeekEndDate >= From).First();
            var weekend = db.RentalPrice.Where(x => x.HouseId == Global.House && x.WeekStartDate <= To && x.WeekEndDate >= To).First();
            var rprices = db.RentalPrice.Where(x => x.HouseId == Global.House && x.WeekStartDate >= weekstart.WeekStartDate && x.WeekEndDate <= weekend.WeekEndDate).OrderBy(o => o.WeekStartDate).ToList();
            var pc = 100 / (100 - (decimal)db.RentalMedia.First(x => x.HouseId == Global.House && x.Name == "booking.com").Commision);

            rprices.ForEach(x =>
            {
                x.WeekDays = !percent.HasValue ? wd : Math.Floor((decimal)x.WeekDays * (100 + pr) / 100);
                x.WeekEnds = !percent.HasValue ? we : Math.Floor((decimal)x.WeekEnds * (100 + pr) / 100);
                x.Discount = Discount.HasValue ? Discount : 0;
                x.Offer = Offer.HasValue ? Offer : 0;
                x.BoWdays = !percent.HasValue ? Math.Floor(wd * pc) : Math.Floor((decimal)x.WeekDays * (100 + pr) / 100 * pc);
                x.BoWends = !percent.HasValue ? Math.Floor(we * pc) : Math.Floor((decimal)x.WeekEnds * (100 + pr) / 100 * pc);
            });
            _ = db.SaveChanges();
            return RedirectToAction("Index");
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
