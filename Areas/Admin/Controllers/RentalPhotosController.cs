using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

using RentalsNet.Areas.Admin.Data;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalPhotosController : AdminController
    {

        // GET: Admin/RentalPhotos
        public async Task<ActionResult> Index()
        {
            //await Task.Run(()=> FixPhotos());
            var rentalPhotos = db.RentalPhotos.Where(x => x.HouseId == Global.House).Include(r => r.RentalDivisions).
                Include(r => r.RentalFileMapping).Include(r => r.RentalHouses).OrderBy(o => o.RentalDivisions.Name).
                ThenBy(o => o.DisplayOrder);
            var indexView = await rentalPhotos.Select(a => new photosIndexView()
            {
                photos = a,
                title = db.RentalGlobalization.FirstOrDefault(x => x.LanguageId == 1 && x.FieldType == "Title" && x.FileId == 4 && x.HouseId == Global.House && x.EntityId == a.Id).Value,
            }).ToListAsync();
            //var rentphot = rentalPhotos.Join(db.RentalGlobalization.Where(x => x.LanguageId == 1 && x.FieldType == "Title" && x.FileId == 4 && x.HouseId == Global.House), p => p.Id, g => g.EntityId, (p, g) => new { p, g.Value });
            return View(indexView);
        }

        // GET: Admin/RentalPhotos/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPhotos = await db.RentalPhotos.FindAsync(id);
            return rentalPhotos == null ? HttpNotFound() : (ActionResult)View(rentalPhotos);
        }

        public ActionResult Create()
        {
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.FileTypeId == 2).
                OrderBy(o => o.Name), "Id", "Name");
            ViewBag.HouseId = Global.House;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalPhotos rentalPhotos, HttpPostedFileBase upload)
        {
            if (ModelState.IsValid)
            {
                if (upload != null)
                {
                    var img = System.Drawing.Image.FromStream(upload.InputStream, true, true);
                    rentalPhotos.Orient = img.Height > img.Width;
                    rentalPhotos.Name = System.IO.Path.GetFileName(upload.FileName);
                    rentalPhotos.MimeType = upload.ContentType;
                    if (string.IsNullOrEmpty(rentalPhotos.ContentType))
                    {
                        rentalPhotos.ContentType = "/img/" + Hdata().Name + "/";
                    }
                    rentalPhotos.PhotoPath = rentalPhotos.ContentType + upload.FileName;
                }
                _ = db.RentalPhotos.Add(rentalPhotos);
                _ = await db.SaveChangesAsync();

                AdminHelpers.FileUploadToServer(upload, rentalPhotos, Server);
                await Task.Run(() => AdminHelpers.GlobalCreate(rentalPhotos.FileTypeId, rentalPhotos.Id));
                return RedirectToAction("Index");
            }
            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.FileTypeId == 2).OrderBy(o => o.Name), "Id", "Name", rentalPhotos.DivId);
            ViewBag.HouseId = Global.House;
            return View(rentalPhotos);
        }

        // GET: Admin/RentalPhotos/Edit/5
        public async Task<ActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPhotos = await db.RentalPhotos.FindAsync(id);
            if (rentalPhotos == null)
            {
                return HttpNotFound();
            }
            var pem = new PhotosEditModel
            {
                photos = rentalPhotos,
                globalization = AdminHelpers.GlobalList(rentalPhotos.FileTypeId, rentalPhotos.Id),
            };

            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.FileTypeId == 2).
                OrderBy(o => o.Name), "Id", "Name", pem.photos.DivId);
            return View(pem);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(PhotosEditModel editModel, HttpPostedFileBase upload)
        {
            if (ModelState.IsValid)
            {
                if (upload != null)
                {
                    var img = System.Drawing.Image.FromStream(upload.InputStream, true, true);
                    editModel.photos.Orient = img.Height > img.Width;
                    editModel.photos.Name = System.IO.Path.GetFileName(upload.FileName);
                    editModel.photos.MimeType = upload.ContentType;
                    if (string.IsNullOrEmpty(editModel.photos.ContentType))
                    {
                        editModel.photos.ContentType = "/img/" + Hdata().Name + "/";
                    }
                    editModel.photos.PhotoPath = editModel.photos.ContentType + upload.FileName;
                }

                db.Entry(editModel.photos).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                AdminHelpers.FileUploadToServer(upload, editModel.photos, Server);

                if (!db.RentalGlobalization.Any(x => x.FileId == editModel.photos.FileTypeId && x.EntityId == editModel.photos.Id))
                {
                    await Task.Run(() => AdminHelpers.GlobalCreate(editModel.photos.FileTypeId, editModel.photos.Id));
                }
                await Task.Run(() => AdminHelpers.GlobalEdit(editModel.globalization, editModel.photos.FileTypeId));

                return RedirectToAction("Index");
            }

            ViewBag.DivId = new SelectList(db.RentalDivisions.Where(x => x.HouseId == Global.House && x.FileTypeId == 2).OrderBy(o => o.Name), "Id", "Name", editModel.photos.DivId);
            return View(editModel);
        }

        // GET: Admin/RentalPhotos/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPhotos = await db.RentalPhotos.FindAsync(id);
            return rentalPhotos == null ? HttpNotFound() : (ActionResult)View(rentalPhotos);
        }

        // POST: Admin/RentalPhotos/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalPhotos = await db.RentalPhotos.FindAsync(id);
            _ = db.RentalPhotos.Remove(rentalPhotos);
            _ = await db.SaveChangesAsync();

            var ListGlob = db.RentalGlobalization.Where(x => x.HouseId == Global.House &&
            x.FileId == rentalPhotos.FileTypeId && x.EntityId == rentalPhotos.Id).ToList();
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
