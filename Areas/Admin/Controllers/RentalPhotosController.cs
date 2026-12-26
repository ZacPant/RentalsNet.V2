using System;
using System.Data;
using System.IO;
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
            var rentalPhotos = db.RentalPhotos.Where(x => x.HouseId == Global.House).Include(r => r.RentalDivisions).
                Include(r => r.RentalFileMapping).Include(r => r.RentalHouses).OrderBy(o => o.RentalDivisions.Name).
                ThenBy(o => o.DisplayOrder);
            var indexView = await rentalPhotos.Select(a => new photosIndexView()
            {
                photos = a,
                title = db.RentalGlobalization.FirstOrDefault(x => x.LanguageId == 1 && x.FieldType == "Title" && x.FileId == 4 && x.HouseId == Global.House && x.EntityId == a.Id).Value,
            }).ToListAsync();
            return View(indexView);
        }

        // GET: Admin/RentalPhotos/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPhotos = await db.RentalPhotos.SingleOrDefaultAsync(x => x.HouseId == Global.House && x.Id == id);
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
            rentalPhotos.HouseId = Global.House;
            rentalPhotos.PhotoPath = null;
            rentalPhotos.ContentType = null;
            rentalPhotos.PhotoPathV2 = null;
            if (ModelState.IsValid && await SavePhoto(rentalPhotos, upload, true))
            {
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
            var rentalPhotos = await db.RentalPhotos.SingleOrDefaultAsync(x => x.HouseId == Global.House && x.Id == id);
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
            var current = await db.RentalPhotos.AsNoTracking().SingleOrDefaultAsync(
                x => x.HouseId == Global.House && x.Id == editModel.photos.Id);
            if (current == null) return HttpNotFound();
            editModel.photos.HouseId = current.HouseId;
            editModel.photos.PhotoPath = current.PhotoPath;
            editModel.photos.ContentType = current.ContentType;
            editModel.photos.PhotoPathV2 = current.PhotoPathV2;
            editModel.photos.Contents = current.Contents;
            if (ModelState.IsValid && await SavePhoto(editModel.photos, upload, false))
            {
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

        private async Task<bool> SavePhoto(RentalPhotos photo, HttpPostedFileBase upload, bool create)
        {
            PresentationPhotoFiles.Result written = null;
            if (upload != null && upload.ContentLength > 0)
            {
                try
                {
                    // This editor uses a landscape or portrait crop anchored at the top left.
                    written = PresentationPhotoFiles.Save(Server, photo.HouseId, null, upload,
                        "16:9 auto", 0, 0, 0, true, maxPathLength: 50);
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is IOException ||
                    ex is UnauthorizedAccessException)
                {
                    ModelState.AddModelError("", ex is InvalidOperationException ? ex.Message :
                        "Η αποθήκευση της εικόνας απέτυχε.");
                    return false;
                }

                photo.Name = Path.GetFileName(upload.FileName);
                if (photo.Name.Length > 50) photo.Name = Path.GetFileName(written.Path);
                photo.ContentType = HouseImages.Presentation(photo.HouseId);
                photo.PhotoPath = written.Path;
                photo.MimeType = "image/jpeg";
                photo.Orient = written.Portrait;
            }

            try
            {
                using (var tx = db.Database.BeginTransaction())
                {
                    if (create) db.RentalPhotos.Add(photo);
                    else db.Entry(photo).State = EntityState.Modified;
                    await db.SaveChangesAsync();

                    if (written != null)
                    {
                        var image = await db.RentalImage.SingleOrDefaultAsync(x =>
                            x.HouseId == photo.HouseId && x.EntityId == photo.Id && x.FileTypeId == photo.FileTypeId);
                        if (image == null)
                            image = db.RentalImage.Add(new RentalImage
                            {
                                HouseId = photo.HouseId, EntityId = photo.Id, FileTypeId = photo.FileTypeId
                            });

                        image.Name = photo.Name;
                        image.ContentType = photo.ContentType;
                        image.MimeType = photo.MimeType;
                        image.Content = System.IO.File.ReadAllBytes(PresentationPhotoFiles.PhysicalPath(
                            Server, photo.HouseId, photo.PhotoPath));
                        await db.SaveChangesAsync();
                    }
                    tx.Commit();
                }
                return true;
            }
            catch
            {
                PresentationPhotoFiles.DeleteCreatedFiles(written);
                throw;
            }
        }

        // GET: Admin/RentalPhotos/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPhotos = await db.RentalPhotos.SingleOrDefaultAsync(x => x.HouseId == Global.House && x.Id == id);
            return rentalPhotos == null ? HttpNotFound() : (ActionResult)View(rentalPhotos);
        }

        // POST: Admin/RentalPhotos/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalPhotos = await db.RentalPhotos.SingleOrDefaultAsync(x => x.HouseId == Global.House && x.Id == id);
            if (rentalPhotos == null) return HttpNotFound();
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
