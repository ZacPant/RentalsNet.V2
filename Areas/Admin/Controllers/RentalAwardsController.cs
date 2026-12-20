using System.Data.Entity;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalAwardsController : AdminController
    {

        // GET: Admin/RentalAwards
        public async Task<ActionResult> Index()
        {
            var rentalAwards = db.RentalAwards.Include(r => r.RentalHouses);
            return View(await rentalAwards.ToListAsync());
        }

        // GET: Admin/RentalAwards/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalAwards = await db.RentalAwards.FindAsync(id);
            return rentalAwards == null ? HttpNotFound() : (ActionResult)View(rentalAwards);
        }

        // GET: Admin/RentalAwards/Create
        public ActionResult Create()
        {
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            return View();
        }

        // POST: Admin/RentalAwards/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalAwards rentalAwards, HttpPostedFileBase upload)
        {
            if (ModelState.IsValid)
            {
                if (upload != null && upload.ContentLength > 0)
                {
                    var onlyPath = "/img/" + Hdata().Name + "/awards/";
                    rentalAwards.MimeType = upload.ContentType;
                    rentalAwards.PhotoPath = onlyPath + upload.FileName;
                    rentalAwards.Contents = Data.AdminHelpers.ImageUploadToDB(upload);
                }
                rentalAwards.InsDate = System.DateTime.Now;
                _ = db.RentalAwards.Add(rentalAwards);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalAwards.HouseId);
            return View(rentalAwards);
        }

        // GET: Admin/RentalAwards/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalAwards = await db.RentalAwards.FindAsync(id);
            if (rentalAwards == null)
            {
                return HttpNotFound();
            }
            var picture = "";
            if (rentalAwards.Contents != null)
            {
                picture = Helpers.Global.ImageDisplayBase64(rentalAwards.Contents);
            }
            ViewBag.ImageBase64 = picture;

            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalAwards.HouseId);
            return View(rentalAwards);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(RentalAwards rentalAwards, HttpPostedFileBase upload)
        {
            if (ModelState.IsValid)
            {
                if (upload != null && upload.ContentLength > 0)
                {
                    var onlyPath = "/img/" + Hdata().Name + "/awards/";
                    rentalAwards.MimeType = upload.ContentType;
                    rentalAwards.PhotoPath = onlyPath + upload.FileName;
                    rentalAwards.Contents = Data.AdminHelpers.ImageUploadToDB(upload);
                }
                db.Entry(rentalAwards).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }
            var picture = "";
            if (rentalAwards.Contents != null)
            {
                picture = Helpers.Global.ImageDisplayBase64(rentalAwards.Contents);
            }
            ViewBag.ImageBase64 = picture;

            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalAwards.HouseId);
            return View(rentalAwards);
        }

        // GET: Admin/RentalAwards/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalAwards = await db.RentalAwards.FindAsync(id);
            return rentalAwards == null ? HttpNotFound() : (ActionResult)View(rentalAwards);
        }

        // POST: Admin/RentalAwards/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalAwards = await db.RentalAwards.FindAsync(id);
            _ = db.RentalAwards.Remove(rentalAwards);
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
