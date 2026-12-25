using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    [Authorize(Roles = "Administrator")]
    public class AdminController : Controller
    {

        public readonly PLweb2Entities db = new PLweb2Entities();

        public static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        public ActionResult LanguagesTab()
        {
            ViewData["Languages"] = db.RentalLanguage.Where(x => x.Active).ToList();
            return PartialView();
        }

        public PartialViewResult EmailNotification(RentalBookTemp model)
        {
            return PartialView(model);
        }

        public ActionResult IcalUpdate()
        {
            BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
            ViewBag.Done = "Ical files updated !";
            return View();
        }

        public PartialViewResult _SideActions(int Id)
        {
            ViewBag.Controller = Request.RequestContext.RouteData.Values["controller"].ToString();
            ViewBag.Id = Id;
            return PartialView();
        }

        [HttpPost]
        public JsonResult ServicePreview(int id, int prs, int lang)
        {
            var data = db.RentalServiceList.Find(id);
            if (data != null)
            {
                var txt = "";
                var amount = data.BasicCost + (prs * data.PerPerson);
                var rg = db.RentalGlobalization.Where(x => x.FileId == data.FileTypeId && x.EntityId == data.Id && x.FieldType == "Text");
                if (rg.Any())
                {
                    txt = !string.IsNullOrWhiteSpace(rg.FirstOrDefault(x => x.LanguageId == lang).Value)
                        ? rg.FirstOrDefault(x => x.LanguageId == lang).Value
                        : rg.FirstOrDefault(x => x.LanguageId == 1).Value;
                }
                return Json(new { result = amount, Text = txt }, JsonRequestBehavior.AllowGet);
            }
            else
            {
                return Json(new { result = "ERROR", data = "Requested information could not be found" }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpPost]
        public ActionResult GuestEmails(int bookid, string btn)
        {
            var ema = db.RentalBookTemp.Find(bookid).RentalGuest.Email;
            switch (btn)
            {
                case "Welcome":
                    _ = Task.Run(() => Emails.EmailWelcomeTips(bookid));
                    break;
                case "Goodbye":
                    _ = Task.Run(() => Emails.EmailGoodBye(bookid));
                    break;
                default:
                    break;
            }
            var data = btn + " sent to " + ema + " ok!";
            return Json(data);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task UpdateOrderNo(int? id)
        {
            if (id.HasValue) await Payments.EnableReminders(db, Hdata().HouseId, id.Value);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<decimal> UpdatePayment(int? id)
        {
            if (!id.HasValue || id.Value <= 0) return 0m;
            return await Payments.RecordManualPayment(db, Hdata().HouseId, id.Value);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> FinalizeService(string serv_array)
        {
            var house = Hdata().HouseId;
            var ids = serv_array.Split(',').Select(int.Parse).Distinct().ToList();
            var requests = new List<int>();
            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                var items = await db.RentalServices.Where(x => ids.Contains(x.Id) &&
                    x.House == house && !x.Refer.HasValue).OrderBy(x => x.Id).ToListAsync();
                try
                {
                    foreach (var group in items.GroupBy(x => new { x.BookId, x.GuestId }))
                        requests.Add(await BookingService.CreateServiceRequest(db, house, group));
                }
                catch (InvalidOperationException ex)
                {
                    Logger.LogException(ex, "Admin service request");
                    return new HttpStatusCodeResult(409);
                }
                tx.Commit();
            }

            foreach (var id in requests) Emails.ServicePaymentRequest(id);
            return Json(requests.Count == 0
                ? "All services selected are already finalized !! No changes done."
                : "Services finalized and sent to client for payment");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> BalanceService(string serv_array)
        {
            var house = Hdata().HouseId;
            var ids = serv_array.Split(',').Select(int.Parse).Distinct().ToList();
            var receipts = new List<int>();
            var changed = false;
            using (var tx = db.Database.BeginTransaction())
            {
                var requests = await db.RentalServices.Where(x => ids.Contains(x.Id) &&
                    x.House == house && x.Refer.HasValue && x.StatusId != 3)
                    .Select(x => x.Refer.Value).Distinct().OrderBy(x => x).ToListAsync();

                foreach (var id in requests)
                {
                    var request = await Payments.LockCheckout(db, house, id);
                    if (request == null || request.ReservationType != "service")
                        return new HttpStatusCodeResult(409);

                    if (!await Payments.SettleServices(db, request, ids)) continue;
                    if (Payments.IsSettled(request)) receipts.Add(id);
                    changed = true;
                }
                tx.Commit();
            }

            foreach (var id in receipts) Emails.ServicePaymentBalance(id);
            return Json(changed ? "Selected services balanced."
                : "All services selected are already balanced !! No changes done.");
        }

        //protected override void Dispose(bool disposing)
        //{
        //    if (disposing)
        //    {
        //        db.Dispose();
        //    }
        //    base.Dispose(disposing);
        //}

    }
}
