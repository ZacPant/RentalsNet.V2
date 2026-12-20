using System.Data.Entity;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalMediaController : AdminController
    {

        // GET: Admin/RentalMedia
        public async Task<ActionResult> Index()
        {
            return View(await db.RentalMedia.ToListAsync());
        }

        // GET: Admin/RentalMedia/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalMedia = await db.RentalMedia.FindAsync(id);
            return rentalMedia == null ? HttpNotFound() : (ActionResult)View(rentalMedia);
        }

        // GET: Admin/RentalMedia/Create
        public ActionResult Create()
        {
            ViewBag.HouseId = Global.House;
            return View();
        }

        // POST: Admin/RentalMedia/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "MediaId,Name,Commision,SendEmail,UpdateCalendar,HouseId,iCal,SyncIcal")] RentalMedia rentalMedia)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalMedia.Add(rentalMedia);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.HouseId = Global.House;
            return View(rentalMedia);
        }

        // GET: Admin/RentalMedia/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalMedia = await db.RentalMedia.FindAsync(id);
            if (rentalMedia == null)
            {
                return HttpNotFound();
            }
            ViewBag.HouseId = Global.House;
            return View(rentalMedia);
        }

        // POST: Admin/RentalMedia/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "MediaId,Name,Commision,SendEmail,UpdateCalendar,HouseId,iCal,SyncIcal")] RentalMedia rentalMedia)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalMedia).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.HouseId = Global.House;
            return View(rentalMedia);
        }

        // GET: Admin/RentalMedia/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalMedia = await db.RentalMedia.FindAsync(id);
            return rentalMedia == null ? HttpNotFound() : (ActionResult)View(rentalMedia);
        }

        // POST: Admin/RentalMedia/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalMedia = await db.RentalMedia.FindAsync(id);
            _ = db.RentalMedia.Remove(rentalMedia);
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
