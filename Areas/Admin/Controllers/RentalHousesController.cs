using System.Data.Entity;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalHousesController : AdminController
    {

        // GET: Admin/RentalHouses
        public async Task<ActionResult> Index()
        {
            return View(await db.RentalHouses.ToListAsync());
        }

        // GET: Admin/RentalHouses/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalHouses = await db.RentalHouses.FindAsync(id);
            return rentalHouses == null ? HttpNotFound() : (ActionResult)View(rentalHouses);
        }

        // GET: Admin/RentalHouses/Create
        public ActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public async Task<ActionResult> Create(RentalHouses rentalHouses)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalHouses.Add(rentalHouses);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            return View(rentalHouses);
        }

        // GET: Admin/RentalHouses/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalHouses = await db.RentalHouses.FindAsync(id);
            return rentalHouses == null ? HttpNotFound() : (ActionResult)View(rentalHouses);
        }

        // POST: Admin/RentalHouses/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public async Task<ActionResult> Edit(RentalHouses rentalHouses)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalHouses).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            return View(rentalHouses);
        }

        // GET: Admin/RentalHouses/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalHouses = await db.RentalHouses.FindAsync(id);
            return rentalHouses == null ? HttpNotFound() : (ActionResult)View(rentalHouses);
        }

        // POST: Admin/RentalHouses/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalHouses = await db.RentalHouses.FindAsync(id);
            _ = db.RentalHouses.Remove(rentalHouses);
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
