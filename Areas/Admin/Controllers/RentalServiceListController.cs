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
    public class RentalServiceListController : AdminController
    {

        // GET: Admin/RentalServiceList
        public async Task<ActionResult> Index()
        {
            var rentalServiceList = db.RentalServiceList.Where(x => x.HouseId == Global.House).Include(r => r.RentalDivisions).Include(r => r.RentalHouses).Include(r => r.RentalFileMapping);
            return View(await rentalServiceList.ToListAsync());
        }

        // GET: Admin/RentalServiceList/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServiceList = await db.RentalServiceList.FindAsync(id);
            return rentalServiceList == null ? HttpNotFound() : (ActionResult)View(rentalServiceList);
        }

        public ActionResult Create()
        {
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.HtmlStyle == "SERVICE"), "Id", "Name");
            ViewBag.FileTypeId = 7;
            ViewBag.HouseId = Global.House;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create([Bind(Include = "Id,Name,Text,HouseId,BasicCost,PerPerson,Refer,DivId,Active,FileTypeId")] RentalServiceList rentalServiceList)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalServiceList.Add(rentalServiceList);
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalCreate(rentalServiceList.FileTypeId, rentalServiceList.Id));

                return RedirectToAction("Index");
            }

            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.HtmlStyle == "SERVICE"), "Id", "Name", rentalServiceList.DivId);
            ViewBag.FileTypeId = 7;
            ViewBag.HouseId = Global.House;
            return View(rentalServiceList);
        }

        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServiceList = await db.RentalServiceList.FindAsync(id);
            if (rentalServiceList == null)
            {
                return HttpNotFound();
            }
            var sem = new ServiceEditModel
            {
                service = rentalServiceList,
                globalization = AdminHelpers.GlobalList(rentalServiceList.FileTypeId, rentalServiceList.Id)
            };

            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.HtmlStyle == "SERVICE" && x.Active), "Id", "Name", rentalServiceList.DivId);
            return View(sem);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(ServiceEditModel serviceEditModel)
        {
            if (ModelState.IsValid)
            {
                db.Entry(serviceEditModel.service).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                await Task.Run(() => AdminHelpers.GlobalEdit(serviceEditModel.globalization, serviceEditModel.service.FileTypeId));

                return RedirectToAction("Index");
            }

            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.HtmlStyle == "SERVICE" && x.Active), "Id", "Name", serviceEditModel.service.DivId);
            return View(serviceEditModel);
        }

        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalServiceList = await db.RentalServiceList.FindAsync(id);
            return rentalServiceList == null ? HttpNotFound() : (ActionResult)View(rentalServiceList);
        }

        // POST: Admin/RentalServiceList/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalServiceList = await db.RentalServiceList.FindAsync(id);
            _ = db.RentalServiceList.Remove(rentalServiceList);
            _ = await db.SaveChangesAsync();

            var ListGlob = db.RentalGlobalization.Where(x => x.HouseId == Global.House && x.FileId == rentalServiceList.FileTypeId && x.EntityId == rentalServiceList.Id).ToList();
            if (ListGlob.Any())
            {
                _ = db.RentalGlobalization.RemoveRange(ListGlob);
                _ = db.SaveChanges();
            }

            return RedirectToAction("Index");
        }

        public ActionResult ServiceNote()
        {
            return View();
        }

        public string ServiceNote(int id, int langid)
        {
            var rentalServiceList = db.RentalServiceList.Find(id);
            var txt = db.RentalGlobalization.Where(x => x.LanguageId == langid && x.EntityId == id && x.FieldType == "Text" && x.FileId == rentalServiceList.FileTypeId && x.HouseId == Global.House).FirstOrDefault().Value;
            return txt;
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
