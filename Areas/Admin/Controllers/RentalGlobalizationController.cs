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
    public class RentalGlobalizationController : AdminController
    {

        // GET: Admin/RentalGlobalization
        public async Task<ActionResult> Index()
        {
            var rentalGlobalization = db.RentalGlobalization.Where(x => x.HouseId == Global.House).
                Include(r => r.RentalFileMapping).Include(r => r.RentalLanguage).Include(r => r.RentalHouses).
                OrderBy(o => o.FileId).ThenBy(o => o.EntityId).ThenBy(o => o.FieldType).ThenBy(o => o.LanguageId);
            return View(await rentalGlobalization.ToListAsync());
        }

        // GET: Admin/RentalGlobalization/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGlobalization = await db.RentalGlobalization.FindAsync(id);
            return rentalGlobalization == null ? HttpNotFound() : (ActionResult)View(rentalGlobalization);
        }

        // GET: Admin/RentalGlobalization/Create
        public ActionResult Create()
        {
            ViewBag.FileId = new SelectList(db.RentalFileMapping, "Id", "FileType");
            ViewBag.LanguageId = new SelectList(db.RentalLanguage, "Id", "Name");
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,FieldType,FileName,Value,LanguageId,EntityId,HouseId,FileId")] RentalGlobalization rentalGlobalization)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalGlobalization.Add(rentalGlobalization);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.FileId = new SelectList(db.RentalFileMapping, "Id", "FileType", rentalGlobalization.FileId);
            ViewBag.LanguageId = new SelectList(db.RentalLanguage, "Id", "Name", rentalGlobalization.LanguageId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalGlobalization.HouseId);
            return View(rentalGlobalization);
        }

        // GET: Admin/RentalGlobalization/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGlobalization = await db.RentalGlobalization.FindAsync(id);
            if (rentalGlobalization == null)
            {
                return HttpNotFound();
            }
            ViewBag.FileId = new SelectList(db.RentalFileMapping, "Id", "FileType", rentalGlobalization.FileId);
            ViewBag.LanguageId = new SelectList(db.RentalLanguage, "Id", "Name", rentalGlobalization.LanguageId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalGlobalization.HouseId);
            return View(rentalGlobalization);
        }

        // POST: Admin/RentalGlobalization/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,FieldType,FileName,Value,LanguageId,EntityId,HouseId,FileId")] RentalGlobalization rentalGlobalization)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalGlobalization).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            ViewBag.FileId = new SelectList(db.RentalFileMapping, "Id", "FileType", rentalGlobalization.FileId);
            ViewBag.LanguageId = new SelectList(db.RentalLanguage, "Id", "Name", rentalGlobalization.LanguageId);
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalGlobalization.HouseId);
            return View(rentalGlobalization);
        }

        // GET: Admin/RentalGlobalization/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGlobalization = await db.RentalGlobalization.FindAsync(id);
            return rentalGlobalization == null ? HttpNotFound() : (ActionResult)View(rentalGlobalization);
        }

        // POST: Admin/RentalGlobalization/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalGlobalization = await db.RentalGlobalization.FindAsync(id);
            _ = db.RentalGlobalization.Remove(rentalGlobalization);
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
