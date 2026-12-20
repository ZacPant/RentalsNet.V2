using System.Data.Entity;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalTemporaryController : AdminController
    {

        // GET: Admin/RentalTemporary
        public async Task<ActionResult> Index()
        {
            var rentalTemporary = db.RentalTemporary.Include(r => r.RentalBookTemp).Include(r => r.RentalCountry).Include(r => r.RentalHouses).Include(r => r.RentalPayment);
            return View(await rentalTemporary.ToListAsync());
        }

        // GET: Admin/RentalTemporary/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalTemporary = await db.RentalTemporary.FindAsync(id);
            return rentalTemporary == null ? HttpNotFound() : (ActionResult)View(rentalTemporary);
        }

        // GET: Admin/RentalTemporary/Create
        public ActionResult Create()
        {
            ViewBag.Bookid = new SelectList(db.RentalBookTemp, "Id", "Refer");
            ViewBag.CountryId = SelectLists.GetCountries(null);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name");
            return View();
        }

        // POST: Admin/RentalTemporary/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,StartDate,EndDate,Nights,PaymentId,Amount,Paid,Person,Adults,Children,GuestName,Email,RepeaterId,HouseId,tel,CountryId,IsValid,Bookid,ReservationType,GuestId,Uid")] RentalTemporary rentalTemporary)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalTemporary.Add(rentalTemporary);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.Bookid = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalTemporary.Bookid);
            ViewBag.CountryId = SelectLists.GetCountries(rentalTemporary.CountryId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalTemporary.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalTemporary.PaymentId);
            return View(rentalTemporary);
        }

        // GET: Admin/RentalTemporary/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalTemporary = await db.RentalTemporary.FindAsync(id);
            if (rentalTemporary == null)
            {
                return HttpNotFound();
            }
            ViewBag.Bookid = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalTemporary.Bookid);
            ViewBag.CountryId = SelectLists.GetCountries(rentalTemporary.CountryId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalTemporary.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalTemporary.PaymentId);
            return View(rentalTemporary);
        }

        // POST: Admin/RentalTemporary/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,StartDate,EndDate,Nights,PaymentId,Amount,Paid,Person,Adults,Children,GuestName,Email,RepeaterId,HouseId,tel,CountryId,IsValid,Bookid,ReservationType,GuestId,Uid")] RentalTemporary rentalTemporary)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalTemporary).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.Bookid = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalTemporary.Bookid);
            ViewBag.CountryId = SelectLists.GetCountries(rentalTemporary.CountryId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalTemporary.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalTemporary.PaymentId);
            return View(rentalTemporary);
        }

        // GET: Admin/RentalTemporary/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalTemporary = await db.RentalTemporary.FindAsync(id);
            return rentalTemporary == null ? HttpNotFound() : (ActionResult)View(rentalTemporary);
        }

        // POST: Admin/RentalTemporary/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalTemporary = await db.RentalTemporary.FindAsync(id);
            _ = db.RentalTemporary.Remove(rentalTemporary);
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
