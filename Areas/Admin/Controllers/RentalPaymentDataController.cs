using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    public class RentalPaymentDataController : AdminController
    {

        // GET: Admin/RentalPaymentData
        public async Task<ActionResult> Index()
        {
            var rentalPaymentData = db.RentalPaymentData.Include(r => r.RentalHouses).Include(r => r.RentalPayment).Include(r => r.RentalTemporary);
            return View(await rentalPaymentData.ToListAsync());
        }

        // GET: Admin/RentalPaymentData/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPaymentData = await db.RentalPaymentData.FindAsync(id);
            return rentalPaymentData == null ? HttpNotFound() : (ActionResult)View(rentalPaymentData);
        }

        // GET: Admin/RentalPaymentData/Create
        public ActionResult Create()
        {
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name");
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name");
            ViewBag.TempId = new SelectList(db.RentalTemporary, "Id", "GuestName");
            return View();
        }

        // POST: Admin/RentalPaymentData/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RentalPaymentData rentalPaymentData)
        {
            if (ModelState.IsValid)
            {
                _ = db.RentalPaymentData.Add(rentalPaymentData);
                _ = await db.SaveChangesAsync();
                return RedirectToAction("Index");
            }

            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalPaymentData.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalPaymentData.PaymentId);
            ViewBag.TempId = new SelectList(db.RentalTemporary, "Id", "GuestName", rentalPaymentData.TempId);
            return View(rentalPaymentData);
        }

        // GET: Admin/RentalPaymentData/Edit/5
        public async Task<ActionResult> Edit(int? id, string returnUrl)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPaymentData = await db.RentalPaymentData.FindAsync(id);
            if (rentalPaymentData == null)
            {
                return HttpNotFound();
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalPaymentData.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalPaymentData.PaymentId);
            ViewBag.TempId = new SelectList(db.RentalTemporary, "Id", "GuestName", rentalPaymentData.TempId);
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalPaymentData);
        }

        // POST: Admin/RentalPaymentData/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(RentalPaymentData rentalPaymentData, string returnUrl)
        {
            if (ModelState.IsValid)
            {
                db.Entry(rentalPaymentData).State = EntityState.Modified;
                _ = await db.SaveChangesAsync();

                var sum = db.RentalPaymentData.Where(x => x.TempId == rentalPaymentData.TempId).Sum(s => s.Amount);
                var temp = db.RentalTemporary.Find(rentalPaymentData.TempId);
                if (sum != temp.Amount)
                {
                    if (db.RentalPaymentData.Any(x => x.Id != rentalPaymentData.Id && x.TempId == temp.Id && (!x.Paid.HasValue || x.Paid == 0)))
                    {
                        var exis = db.RentalPaymentData.Where(x => x.Id != rentalPaymentData.Id && x.TempId == temp.Id && (!x.Paid.HasValue || x.Paid == 0)).First();
                        exis.Amount += temp.Amount - sum;
                        db.Entry(exis).State = EntityState.Modified;
                        _ = await db.SaveChangesAsync();
                    }
                    else
                    {
                        var pdata = new RentalPaymentData
                        {
                            Amount = temp.Amount - sum,
                            PaymentDate = temp.StartDate.AddDays(-50),
                            HouseId = temp.HouseId,
                            IsReccuring = true,
                            TempId = temp.Id,
                            PaymentId = temp.PaymentId,
                            IsActive = true,
                            Counter = 2,
                        };
                        _ = db.RentalPaymentData.Add(pdata);
                        _ = await db.SaveChangesAsync();
                    }
                }
                return returnUrl != null ? Redirect(returnUrl) : (ActionResult)RedirectToAction("Index");
            }
            ViewBag.HouseId = new SelectList(db.RentalHouses, "HouseId", "Name", rentalPaymentData.HouseId);
            ViewBag.PaymentId = new SelectList(db.RentalPayment, "PaymentId", "Name", rentalPaymentData.PaymentId);
            ViewBag.TempId = new SelectList(db.RentalTemporary, "Id", "GuestName", rentalPaymentData.TempId);
            ViewBag.ReturnUrl = returnUrl;
            return View(rentalPaymentData);
        }

        // GET: Admin/RentalPaymentData/Delete/5
        public async Task<ActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            }
            var rentalPaymentData = await db.RentalPaymentData.FindAsync(id);
            return rentalPaymentData == null ? HttpNotFound() : (ActionResult)View(rentalPaymentData);
        }

        // POST: Admin/RentalPaymentData/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            var rentalPaymentData = await db.RentalPaymentData.FindAsync(id);
            _ = db.RentalPaymentData.Remove(rentalPaymentData);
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
