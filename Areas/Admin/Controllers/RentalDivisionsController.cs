using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Areas.Admin.Data;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalDivisionsController : AdminController
    {

        // GET: Admin/RentalDivisions
        public async Task<ActionResult> Index()
        {
            var rentalDivisions = db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Parent != null).Include(r => r.RentalFileMapping).
                Include(r => r.RentalHouses).OrderBy(o => o.Parent).ThenBy(o => o.FileTypeId).ThenBy(o => o.DisplayOrder);
            return View(await rentalDivisions.ToListAsync());
        }

        // GET: Admin/RentalDivisions/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalDivisions = await db.RentalDivisions.FindAsync(id);
            return rentalDivisions == null ? HttpNotFound() : (ActionResult)View(rentalDivisions);
        }

        // GET: Admin/RentalDivisions/Create
        public ActionResult Create()
        {
            ViewBag.Parent = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).OrderBy(o => o.Name), "Id", "Name");
            ViewBag.FileTypeId = new SelectList(db.RentalFileMapping, "Id", "FileType");
            ViewBag.Style = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).Select(s => s.HtmlStyle).Distinct());
            ViewBag.FilePath = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).Select(s => s.FilePath).Distinct());
            ViewBag.HouseId = Global.House;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,Name,FileTypeId,Active,Parent,Refer,Icon,HtmlStyle,DisplayOrder,FilePath,HouseId,HasCategories,MainMenu,FooterMenu")]
        RentalDivisions rentalDivisions)
        {
            var activeLang = db.RentalLanguage.Where(x => x.Active).ToList();
            if (ModelState.IsValid)
            {
                _ = db.RentalDivisions.Add(rentalDivisions);
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalCreate(rentalDivisions.FileTypeId, rentalDivisions.Id));

                return RedirectToAction("Index");
            }

            ViewBag.Parent = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).OrderBy(o => o.Name), "Id", "Name", rentalDivisions.Parent);
            ViewBag.FileTypeId = new SelectList(db.RentalFileMapping, "Id", "FileType", rentalDivisions.FileTypeId);
            ViewBag.Style = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).Select(s => s.HtmlStyle).Distinct(), rentalDivisions.HtmlStyle);
            ViewBag.FilePath = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House).Select(s => s.FilePath).Distinct(), rentalDivisions.FilePath);
            ViewBag.HouseId = Global.House;
            return View(rentalDivisions);
        }

        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalDivisions = await db.RentalDivisions.FindAsync(id);
            if (rentalDivisions == null)
            {
                return HttpNotFound();
            }
            await Task.Run(() => AdminHelpers.GlobalCreate(rentalDivisions.FileTypeId, rentalDivisions.Id));

            var dem = new DivisionEditModel
            {
                divisions = rentalDivisions,
                globalization = AdminHelpers.GlobalList(rentalDivisions.FileTypeId, rentalDivisions.Id)
            };

            ViewBag.Parent = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name", dem.divisions.Parent);
            ViewBag.FileTypeId = new SelectList(db.RentalFileMapping, "Id", "FileType", dem.divisions.FileTypeId);
            ViewBag.Style = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).Select(s => s.HtmlStyle).Distinct(), dem.divisions.HtmlStyle);
            ViewBag.FilePath = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active && x.FileTypeId == rentalDivisions.FileTypeId).Select(s => s.FilePath).Distinct(), dem.divisions.FilePath);

            return View(dem);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(DivisionEditModel editModel)
        {
            if (ModelState.IsValid)
            {
                db.Entry(editModel.divisions).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalEdit(editModel.globalization, editModel.divisions.FileTypeId));

                return RedirectToAction("Index");
            }

            ViewBag.Parent = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name", editModel.divisions.Parent);
            ViewBag.FileTypeId = new SelectList(db.RentalFileMapping, "Id", "FileType", editModel.divisions.FileTypeId);
            ViewBag.Style = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).Select(s => s.HtmlStyle).Distinct(), editModel.divisions.HtmlStyle);
            ViewBag.FilePath = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).Select(s => s.FilePath).Distinct(), editModel.divisions.FilePath);
            return View(editModel);
        }


        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalDivisions = await db.RentalDivisions.FindAsync(id);
            return rentalDivisions == null ? HttpNotFound() : (ActionResult)View(rentalDivisions);
        }

        // POST: Admin/RentalDivisions/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalDivisions = await db.RentalDivisions.FindAsync(id);
            _ = db.RentalDivisions.Remove(rentalDivisions);
            _ = await db.SaveChangesAsync();

            var ListGlob = db.RentalGlobalization.Where(x => x.HouseId == Global.House &&
            x.FileId == rentalDivisions.FileTypeId && x.EntityId == rentalDivisions.Id).ToList();
            if (ListGlob.Any())
            {
                _ = db.RentalGlobalization.RemoveRange(ListGlob);
                _ = db.SaveChanges();
            }
            return RedirectToAction("Index");
        }

        public async Task<ActionResult> Tree()
        {
            var rentalDivisions = db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).
                OrderBy(o => o.Parent).ThenBy(o => o.DisplayOrder);

            return View(await rentalDivisions.ToListAsync());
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
