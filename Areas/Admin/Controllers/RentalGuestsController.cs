using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using RentalsNet.Helpers;
using RentalsNet.Models;


namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalGuestsController : AdminController
    {

        public async Task<ActionResult> Index()
        {
            var rentalGuest = db.RentalGuest.Include(r => r.RentalCountry).Include(r => r.RentalLanguage).OrderBy(o => o.Name);
            return View(await rentalGuest.ToListAsync());
        }

        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGuest = await db.RentalGuest.FindAsync(id);
            if (rentalGuest == null)
            {
                return HttpNotFound();
            }
            ViewData["bookings"] = db.RentalBookTemp.Where(x => x.GuestId == id && x.Confirmed).ToList();
            return View(rentalGuest);
        }

        public ActionResult Create(string returnUrl)
        {
            ViewBag.CountryId = SelectLists.GetCountries(null);
            ViewBag.Language = new SelectList(db.RentalLanguage.Where(x => x.Active), "Id", "Name");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalGuest rentalGuest, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                rentalGuest.tel1 = !string.IsNullOrEmpty(rentalGuest.tel1) ? Regex.Replace(rentalGuest.tel1, @"\s+", "") : "";
                rentalGuest.tel2 = !string.IsNullOrEmpty(rentalGuest.tel2) ? Regex.Replace(rentalGuest.tel2, @"\s+", "") : "";
                _ = db.RentalGuest.Add(rentalGuest);
                _ = await db.SaveChangesAsync();

                return returnUrl != null ? Redirect(returnUrl) : (ActionResult)RedirectToAction("Index");
            }

            ViewBag.CountryId = SelectLists.GetCountries( rentalGuest.CountryId);
            ViewBag.Language = new SelectList(db.RentalLanguage.Where(x => x.Active), "Id", "Name", rentalGuest.Language);
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalGuest);
        }

        public async Task<ActionResult> Edit(int? id, string returnUrl)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGuest = await db.RentalGuest.FindAsync(id);
            if (rentalGuest == null)
            {
                return HttpNotFound();
            }
            var picture = "";
            if (rentalGuest.Contents != null)
            {
                picture = Helpers.Global.ImageDisplayBase64(rentalGuest.Contents);
            }
            ViewBag.ImageBase64 = picture;

            ViewBag.CountryId = SelectLists.GetCountries(rentalGuest.CountryId);
            ViewBag.Language = new SelectList(db.RentalLanguage.Where(x => x.Active), "Id", "Name", rentalGuest.Language);
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalGuest);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(RentalGuest rentalGuest, HttpPostedFileBase upload, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                if (upload != null && upload.ContentLength > 0)
                {
                    var onlyPath = "/img/Faces/";
                    rentalGuest.PhotoPath = onlyPath + upload.FileName;
                    rentalGuest.Contents = Data.AdminHelpers.ImageUploadToDB(upload);
                }
                rentalGuest.tel1 = rentalGuest.tel1 == null ? null : Regex.Replace(rentalGuest.tel1, @"\s+", "");
                rentalGuest.tel2 = rentalGuest.tel2 == null ? null : Regex.Replace(rentalGuest.tel2, @"\s+", "");
                db.Entry(rentalGuest).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                return returnUrl != null ? Redirect(returnUrl) : (ActionResult)RedirectToAction("Index");
            }
            var picture = "";
            if (rentalGuest.Contents != null)
            {
                picture = Helpers.Global.ImageDisplayBase64(rentalGuest.Contents);
            }
            ViewBag.ImageBase64 = picture;
            ViewBag.CountryId = SelectLists.GetCountries(rentalGuest.CountryId);
            ViewBag.Language = new SelectList(db.RentalLanguage.Where(x => x.Active), "Id", "Name", rentalGuest.Language);
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalGuest);
        }

        // GET: Admin/RentalGuests/Delete/5
        public async Task<ActionResult> Delete(int? id, int? file)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalGuest = await db.RentalGuest.FindAsync(id);
            if (rentalGuest == null)
            {
                return HttpNotFound();
            }
            var data = "";
            switch (file)
            {
                case 1:
                    data = "Δεν μπορεί να γίνει διαγραφή. Υπάρχουν συνδεδεμένες εγγραφές στο αρχείο Κρατήσεων";
                    break;
                case 2:
                    data = "Δεν μπορεί να γίνει διαγραφή. Υπάρχουν συνδεδεμένες εγγραφές στο αρχείο Reviews";
                    break;
                default:
                    break;
            }
            ViewBag.Message = data;
            return View(rentalGuest);
        }

        // POST: Admin/RentalGuests/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalGuest = await db.RentalGuest.FindAsync(id);
            if (db.RentalBookTemp.Where(x => x.GuestId == id).Any())
            {
                return RedirectToAction("Delete", new { id = rentalGuest.GuestId, file = 1 });
            }
            if (db.RentalReviews.Where(x => x.GuestId == id).Any())
            {
                return RedirectToAction("Delete", new { id = rentalGuest.GuestId, file = 2 });
            }
            _ = db.RentalGuest.Remove(rentalGuest);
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
