using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalReviewsController : AdminController
    {

        // GET: Admin/RentalReviews
        public async Task<ActionResult> Index()
        {
            var rentalReviews = db.RentalReviews.Where(x => x.HouseId == Global.House).Include(r => r.RentalBookTemp).Include(r => r.RentalGuest).Include(r => r.RentalHouses).Include(r => r.RentalMedia);
            return View(await rentalReviews.ToListAsync());
        }

        // GET: Admin/RentalReviews/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalReviews = await db.RentalReviews.FindAsync(id);
            return rentalReviews == null ? HttpNotFound() : (ActionResult)View(rentalReviews);
        }

        // GET: Admin/RentalReviews/Create
        public ActionResult Create()
        {
            ViewBag.BookId = new SelectList(db.RentalBookTemp, "Id", "Refer");
            ViewBag.GuestId = new SelectList(db.RentalGuest, "GuestId", "Name");
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name");
            return View();
        }

        // POST: Admin/RentalReviews/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "ReviewId,Comment,ComDate,MediaId,GuestId,Active,GuestName,Rating,BookId,HouseId,Refer")] RentalReviews rentalReviews)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalReviews.Add(rentalReviews);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.BookId = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalReviews.BookId);
            ViewBag.GuestId = new SelectList(db.RentalGuest, "GuestId", "Name", rentalReviews.GuestId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalReviews.HouseId);
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name", rentalReviews.MediaId);
            return View(rentalReviews);
        }

        // GET: Admin/RentalReviews/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalReviews = await db.RentalReviews.FindAsync(id);
            if (rentalReviews == null)
            {
                return HttpNotFound();
            }
            ViewBag.BookId = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalReviews.BookId);
            ViewBag.GuestId = new SelectList(db.RentalGuest, "GuestId", "Name", rentalReviews.GuestId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalReviews.HouseId);
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name", rentalReviews.MediaId);
            return View(rentalReviews);
        }

        // POST: Admin/RentalReviews/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "ReviewId,Comment,ComDate,MediaId,GuestId,Active,GuestName,Rating,BookId,HouseId,Refer")] RentalReviews rentalReviews)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalReviews).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.BookId = new SelectList(db.RentalBookTemp, "Id", "Refer", rentalReviews.BookId);
            ViewBag.GuestId = new SelectList(db.RentalGuest, "GuestId", "Name", rentalReviews.GuestId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalReviews.HouseId);
            ViewBag.MediaId = new SelectList(db.RentalMedia.Where(x => x.HouseId == Global.House), "MediaId", "Name", rentalReviews.MediaId);
            return View(rentalReviews);
        }

        // GET: Admin/RentalReviews/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalReviews = await db.RentalReviews.FindAsync(id);
            return rentalReviews == null ? HttpNotFound() : (ActionResult)View(rentalReviews);
        }

        // POST: Admin/RentalReviews/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalReviews = await db.RentalReviews.FindAsync(id);
            _ = db.RentalReviews.Remove(rentalReviews);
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
