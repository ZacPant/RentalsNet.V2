using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalFileMappingController : AdminController
    {

        // GET: Admin/RentalFileMapping
        public async Task<ActionResult> Index()
        {
            return View(await db.RentalFileMapping.ToListAsync());
        }

        // GET: Admin/RentalFileMapping/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalFileMapping = await db.RentalFileMapping.FindAsync(id);
            return rentalFileMapping == null ? HttpNotFound() : (ActionResult)View(rentalFileMapping);
        }

        // GET: Admin/RentalFileMapping/Create
        public ActionResult Create()
        {
            return View();
        }

        // POST: Admin/RentalFileMapping/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,FileType,HasTitle,HasDescription,HasText")] RentalFileMapping rentalFileMapping)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalFileMapping.Add(rentalFileMapping);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            return View(rentalFileMapping);
        }

        // GET: Admin/RentalFileMapping/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalFileMapping = await db.RentalFileMapping.FindAsync(id);
            return rentalFileMapping == null ? HttpNotFound() : (ActionResult)View(rentalFileMapping);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,FileType,HasTitle,HasDescription,HasText")] RentalFileMapping rentalFileMapping)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalFileMapping).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                if (rentalFileMapping.HasTitle)
                {
                    if (!db.RentalGlobalization.Where(x => x.FileId == rentalFileMapping.Id &&
                    x.FieldType == "Title").Any())
                    {

                    }
                }
                if (rentalFileMapping.HasDescription)
                {
                    if (!db.RentalGlobalization.Where(x => x.FileId == rentalFileMapping.Id &&
                    x.FieldType == "Description").Any())
                    {

                    }
                }
                if (rentalFileMapping.HasText)
                {
                    if (!db.RentalGlobalization.Where(x => x.FileId == rentalFileMapping.Id &&
                    x.FieldType == "Text").Any())
                    {

                    }
                }
                return RedirectToAction("Index");
            }
            return View(rentalFileMapping);
        }

        // GET: Admin/RentalFileMapping/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalFileMapping = await db.RentalFileMapping.FindAsync(id);
            return rentalFileMapping == null ? HttpNotFound() : (ActionResult)View(rentalFileMapping);
        }

        // POST: Admin/RentalFileMapping/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalFileMapping = await db.RentalFileMapping.FindAsync(id);
            _ = db.RentalFileMapping.Remove(rentalFileMapping);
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
