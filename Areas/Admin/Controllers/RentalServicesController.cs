using System;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalServicesController : AdminController
    {

        // GET: Admin/RentalServices
        public async Task<ActionResult> Index(DateTime? fday, DateTime? tday)
        {
            var rentalServices = await db.RentalServices.Where(x => x.House == Global.House).Include(r => r.RentalGuest).Include(r => r.RentalHouses).
                Include(r => r.RentalMedia).Include(r => r.RentalPayment).Include(r => r.RentalServiceList).
                Include(r => r.RentalStatus).Include(r => r.EmailStatus).Include(r => r.RentalBookTemp).OrderBy(o => o.StartDate).ToListAsync();


            rentalServices = rentalServices.Where(x => fday != null ? x.StartDate >= fday && (tday == null || x.StartDate <= tday) : x.EndDate >= DateTime.Now.AddDays(-1)).ToList();

            ViewBag.income = rentalServices.Where(x => x.Confirmed).Sum(s => s.Amount);
            return View(rentalServices);
        }

        // GET: Admin/RentalServices/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServices = await db.RentalServices.FindAsync(id);
            return rentalServices == null ? HttpNotFound() : (ActionResult)View(rentalServices);
        }

        // GET: Admin/RentalServices/Create
        public ActionResult Create(int? book)
        {
            if (book == null)
            {
                return RedirectToAction("Index", "RentalBookTemp");
            }
            var rentalBook = db.RentalBookTemp.Find(book);

            var newservice = new RentalServices
            {
                RentalBookTemp = rentalBook,
                BookId = book,
                GuestId = rentalBook.GuestId,
                Person = rentalBook.Person,
                Adults = rentalBook.Adults,
                Children = rentalBook.Children,
                RentalGuest = db.RentalGuest.Find(rentalBook.GuestId),
                House = rentalBook.HouseId,
                StartDate = DateTime.Now,
                EndDate = DateTime.Now,
            };

            ViewBag.ServiceId = new SelectList(db.RentalServiceList, "Id", "Name");
            return View(newservice);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalServices rentalServices)
        {
            if (ModelState.IsValid)
            {
                var rentalBook = await db.RentalBookTemp.FindAsync(rentalServices.BookId);
                if (rentalBook != null)
                {
                    rentalServices.Active = false;
                    rentalServices.Confirmed = false;
                    rentalServices.GuestId = rentalBook.GuestId;
                    rentalServices.MediaId = rentalBook.MediaId;
                    rentalServices.House = rentalBook.HouseId;
                    rentalServices.PaymentId = rentalBook.PaymentId;
                    rentalServices.StatusId = 1;
                    rentalServices.SendEmail = true;
                    rentalServices.EmlSent = null;
                    rentalServices.Paid = 0;
                    rentalServices.Refer = null;

                    _ = db.RentalServices.Add(rentalServices);
                    _ = await db.SaveChangesAsync();
                    return RedirectToAction("Index");
                }
            }

            ViewBag.ServiceId = new SelectList(db.RentalServiceList, "Id", "Name", rentalServices.ServiceId);
            return View(rentalServices);
        }

        // GET: Admin/RentalServices/Edit/5
        public async Task<ActionResult> Edit(int? id, string returnUrl)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServices = await db.RentalServices.FindAsync(id);
            if (rentalServices == null)
            {
                return HttpNotFound();
            }

            ViewBag.ServiceId = new SelectList(db.RentalServiceList, "Id", "Name", rentalServices.ServiceId);
            ViewBag.Language = db.RentalLanguage.Find(db.RentalGuest.Find(rentalServices.GuestId).Language).Id;
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalServices);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(RentalServices rentalServices, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalServices).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                var tempo = db.RentalTemporary.Find(rentalServices.Refer);
                await Task.Run(() => Payments.PreparePayments(null, tempo));

                return returnUrl != null ? Redirect(returnUrl) : (ActionResult)RedirectToAction("Index");
            }

            ViewBag.ServiceId = new SelectList(db.RentalServiceList, "Id", "Name", rentalServices.ServiceId);
            //ViewBag.Language = db.RentalLanguage.Find(db.RentalGuest.Find(rentalServices.GuestId).Language).Id;
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalServices);
        }

        // GET: Admin/RentalServices/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServices = await db.RentalServices.FindAsync(id);
            return rentalServices == null ? HttpNotFound() : (ActionResult)View(rentalServices);
        }

        // POST: Admin/RentalServices/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalServices = await db.RentalServices.FindAsync(id);
            _ = db.RentalServices.Remove(rentalServices);
            _ = await db.SaveChangesAsync();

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
