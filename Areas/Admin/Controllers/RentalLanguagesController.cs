using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalLanguagesController : AdminController
    {

        // GET: Admin/RentalLanguages
        public async Task<ActionResult> Index()
        {
            return View(await db.RentalLanguage.ToListAsync());
        }

        // GET: Admin/RentalLanguages/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalLanguage = await db.RentalLanguage.FindAsync(id);
            return rentalLanguage == null ? HttpNotFound() : (ActionResult)View(rentalLanguage);
        }

        // GET: Admin/RentalLanguages/Create
        public ActionResult Create()
        {
            return View();
        }

        // POST: Admin/RentalLanguages/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,Name,LanguageCulture,UniqueSeoCode,Icon,Active,DisplayOrder")] RentalLanguage rentalLanguage)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalLanguage.Add(rentalLanguage);
                _ = await db.SaveChangesAsync();
                foreach (var glob in db.RentalGlobalization.Where(x => x.LanguageId == 1))
                {
                    var newline = new RentalGlobalization
                    {
                        HouseId = glob.HouseId,
                        EntityId = glob.EntityId,
                        FieldType = glob.FieldType,
                        FileId = glob.FileId,
                        FileName = glob.FileName,
                        LanguageId = rentalLanguage.Id,
                        Value = ""
                    };
                    _ = db.RentalGlobalization.Add(newline);
                    _ = await db.SaveChangesAsync();
                }
                return RedirectToAction("Index");
            }

            return View(rentalLanguage);
        }

        // GET: Admin/RentalLanguages/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalLanguage = await db.RentalLanguage.FindAsync(id);
            return rentalLanguage == null ? HttpNotFound() : (ActionResult)View(rentalLanguage);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit([Bind(Include = "Id,Name,LanguageCulture,UniqueSeoCode,Icon,Active,DisplayOrder")] RentalLanguage rentalLanguage)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalLanguage).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                if (rentalLanguage.Active)
                {
                    if (!db.RentalGlobalization.Where(x => x.LanguageId == rentalLanguage.Id).Any())
                    {
                        foreach (var glob in db.RentalGlobalization.Where(x => x.LanguageId == 1))
                        {
                            var newline = new RentalGlobalization
                            {
                                HouseId = glob.HouseId,
                                EntityId = glob.EntityId,
                                FieldType = glob.FieldType,
                                FileId = glob.FileId,
                                FileName = glob.FileName,
                                LanguageId = rentalLanguage.Id,
                                Value = ""
                            };
                            _ = db.RentalGlobalization.Add(newline);
                        }
                        _ = await db.SaveChangesAsync();

                    }
                }
                return RedirectToAction("Index");
            }
            return View(rentalLanguage);
        }

        // GET: Admin/RentalLanguages/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalLanguage = await db.RentalLanguage.FindAsync(id);
            return rentalLanguage == null ? HttpNotFound() : (ActionResult)View(rentalLanguage);
        }

        // POST: Admin/RentalLanguages/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalLanguage = await db.RentalLanguage.FindAsync(id);
            _ = db.RentalLanguage.Remove(rentalLanguage);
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
