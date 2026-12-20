using System.Data.Entity;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalThirdPartyDataController : AdminController
    {

        // GET: Admin/RentalThirdPartyData
        public async Task<ActionResult> Index()
        {
            var rentalThirdPartyData = db.RentalThirdPartyData.Include(r => r.RentalHouses);
            return View(await rentalThirdPartyData.ToListAsync());
        }

        // GET: Admin/RentalThirdPartyData/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalThirdPartyData = await db.RentalThirdPartyData.FindAsync(id);
            return rentalThirdPartyData == null ? HttpNotFound() : (ActionResult)View(rentalThirdPartyData);
        }

        // GET: Admin/RentalThirdPartyData/Create
        public ActionResult Create()
        {
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            return View();
        }

        // POST: Admin/RentalThirdPartyData/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,HouseId,confirmUrl,cancelUrl,mid,secret,billCountry,billState,billZip,billCity,billAddress,Partner")] RentalThirdPartyData rentalThirdPartyData)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalThirdPartyData.Add(rentalThirdPartyData);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalThirdPartyData.HouseId);
            return View(rentalThirdPartyData);
        }

        // GET: Admin/RentalThirdPartyData/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalThirdPartyData = await db.RentalThirdPartyData.FindAsync(id);
            if (rentalThirdPartyData == null)
            {
                return HttpNotFound();
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalThirdPartyData.HouseId);
            return View(rentalThirdPartyData);
        }

        // POST: Admin/RentalThirdPartyData/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,HouseId,confirmUrl,cancelUrl,mid,secret,billCountry,billState,billZip,billCity,billAddress,Partner")] RentalThirdPartyData rentalThirdPartyData)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalThirdPartyData).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalThirdPartyData.HouseId);
            return View(rentalThirdPartyData);
        }

        // GET: Admin/RentalThirdPartyData/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalThirdPartyData = await db.RentalThirdPartyData.FindAsync(id);
            return rentalThirdPartyData == null ? HttpNotFound() : (ActionResult)View(rentalThirdPartyData);
        }

        // POST: Admin/RentalThirdPartyData/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalThirdPartyData = await db.RentalThirdPartyData.FindAsync(id);
            _ = db.RentalThirdPartyData.Remove(rentalThirdPartyData);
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
