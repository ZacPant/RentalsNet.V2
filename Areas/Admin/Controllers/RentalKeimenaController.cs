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
    public class RentalKeimenaController : AdminController
    {

        // GET: Admin/RentalKeimena
        public async Task<ActionResult> Index()
        {
            var rentalKeimena = db.RentalKeimena.Where(x => x.HouseId == Global.House).
                Include(r => r.AspNetRoles).Include(r => r.RentalDivisions).Include(r => r.RentalFileMapping).
                Include(r => r.RentalHouses).OrderBy(o => o.Refer).ThenBy(o => o.DisplayOrder);
            return View(await rentalKeimena.ToListAsync());
        }

        // GET: Admin/RentalKeimena/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalKeimena = await db.RentalKeimena.FindAsync(id);
            return rentalKeimena == null ? HttpNotFound() : (ActionResult)View(rentalKeimena);
        }

        // GET: Admin/RentalKeimena/Create
        public ActionResult Create()
        {
            ViewBag.uClass = new SelectList(db.AspNetRoles, "Id", "Name", "3");
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name");
            ViewBag.HouseId = Global.House;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,Refer,Icon,DisplayOrder,Active,DivId,Name,HouseId,FileTypeId,uClass")] RentalKeimena rentalKeimena)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalKeimena.Add(rentalKeimena);
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalCreate(rentalKeimena.FileTypeId, rentalKeimena.Id));

                return RedirectToAction("Index");
            }

            ViewBag.uClass = new SelectList(db.AspNetRoles, "Id", "Name", rentalKeimena.uClass);
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name", rentalKeimena.DivId);
            ViewBag.HouseId = Global.House;
            return View(rentalKeimena);
        }

        // GET: Admin/RentalKeimena/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalKeimena = await db.RentalKeimena.FindAsync(id);
            if (rentalKeimena == null)
            {
                return HttpNotFound();
            }

            var kem = new KeimenaEditModel
            {
                keimena = rentalKeimena,
                globalization = AdminHelpers.GlobalList(rentalKeimena.FileTypeId, rentalKeimena.Id)
            };

            ViewBag.uClass = new SelectList(db.AspNetRoles, "Id", "Name", kem.keimena.uClass);
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name", kem.keimena.DivId);
            return View(kem);
        }

        //[Bind(Include = "Id,Refer,Icon,DisplayOrder,Active,DivId,Name,HouseId,FileTypeId,uClass")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(KeimenaEditModel editModel)
        {
            if (ModelState.IsValid)
            {
                db.Entry(editModel.keimena).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalEdit(editModel.globalization, editModel.keimena.FileTypeId));

                return RedirectToAction("Index");
            }

            ViewBag.uClass = new SelectList(db.AspNetRoles, "Id", "Name", editModel.keimena.uClass);
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.Active).OrderBy(o => o.Name), "Id", "Name", editModel.keimena.DivId);
            return View(editModel);
        }

        // GET: Admin/RentalKeimena/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalKeimena = await db.RentalKeimena.FindAsync(id);
            return rentalKeimena == null ? HttpNotFound() : (ActionResult)View(rentalKeimena);
        }

        // POST: Admin/RentalKeimena/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalKeimena = await db.RentalKeimena.FindAsync(id);
            _ = db.RentalKeimena.Remove(rentalKeimena);
            _ = await db.SaveChangesAsync();

            var ListGlob = db.RentalGlobalization.Where(x => x.HouseId == Global.House &&
            x.FileId == rentalKeimena.FileTypeId && x.EntityId == rentalKeimena.Id).ToList();
            if (ListGlob.Any())
            {
                _ = db.RentalGlobalization.RemoveRange(ListGlob);
                _ = db.SaveChanges();
            }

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
