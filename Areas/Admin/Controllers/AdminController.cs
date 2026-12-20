using System;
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

        public PartialViewResult _SubmitBottom()
        {
            return PartialView();
        }

        public PartialViewResult _SubmitRight()
        {
            return PartialView();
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

        [HttpPost]
        public void UpdateOrderNo(int? id)
        {
            var book = db.RentalBookTemp.Find(id);
            var temp = db.RentalTemporary.Where(x => x.Bookid == id).FirstOrDefault();
            if (temp != null)
            {
                db.RentalPaymentData.Where(x => x.TempId == temp.Id).ToList().ForEach(paymentData =>
                {
                    paymentData.OrderId = temp.HouseId.ToString() + DateTime.Now.ToString("yyyyMMddHHmm");
                });
                _ = db.SaveChanges();
            }
        }


        [HttpPost]
        public async Task<decimal> UpdatePayment(int? id)
        {
            if (id <= 0)
            {
                return 0;
            }

            var pdata = db.RentalPaymentData.Find(id);
            if (pdata == null)
            {
                return 0;
            }

            var payment = pdata.Amount - (pdata.Paid ?? 0);
            pdata.Paid = pdata.Amount;
            db.Entry(pdata).State = EntityState.Modified;
            _ = await db.SaveChangesAsync();

            var temp = db.RentalPaymentData.Where(x => x.TempId == pdata.TempId).Sum(x => x.Paid) ?? 0;
            return temp;
        }


        [HttpPost]
        public async Task<ActionResult> FinalizeService(string serv_array)
        {
            var servIds = serv_array.Split(',').ToList();
            var newId = 0;
            var listId = 0;
            var data = "All services selected are already finalized !! No changes done.";

            foreach (var e in servIds)
            {
                var serv = db.RentalServices.Find(int.Parse(e));
                if (!serv.Refer.HasValue)
                {
                    if (serv.BookId != listId)
                    {
                        var newrec = new RentalTemporary
                        {
                            StartDate = serv.StartDate,
                            EndDate = serv.EndDate,
                            Amount = (decimal)serv.Amount,
                            Nights = 0,
                            GuestId = serv.GuestId,
                            GuestName = serv.RentalGuest.Name,
                            HouseId = serv.House,
                            Paid = 0,
                            PaymentId = 1,
                            IsValid = true,
                            Person = serv.Person,
                            Adults = (short)(serv.Person - serv.Children),
                            Children = serv.Children,
                            CountryId = serv.RentalGuest.CountryId,
                            Email = serv.RentalGuest.Email,
                            tel = serv.RentalGuest.tel1,
                            Bookid = serv.BookId,
                            ReservationType = "service"
                        };
                        _ = db.RentalTemporary.Add(newrec);
                        _ = await db.SaveChangesAsync();
                        newId = db.RentalTemporary.OrderByDescending(o => o.Id).First().Id;

                        data = "Services finalized and sent to client for payment";
                        Emails.ServicePaymentRequest(newId);
                    }
                    else
                    {
                        var existrec = db.RentalTemporary.Find(newId);
                        var temp = existrec.Amount;
                        existrec.Amount = (decimal)(temp + serv.Amount);
                        db.Entry(existrec).State = EntityState.Modified;
                        _ = await db.SaveChangesAsync();
                    }
                    serv.Active = true;
                    serv.EmlSent = 1;
                    serv.Refer = newId;
                    db.Entry(serv).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync();
                    listId = (int)serv.BookId;
                }
            }
            return Json(data);
        }

        [HttpPost]
        public async Task<ActionResult> BalanceService(string serv_array)
        {
            var servIds = serv_array.Split(',').ToList();
            var data = "All services selected are already balanced !! No changes done.";

            foreach (var e in servIds)
            {
                var serv = db.RentalServices.Find(int.Parse(e));
                if (serv.StatusId != 3)
                {
                    serv.Paid = serv.Amount;
                    serv.StatusId = 3;
                    serv.Confirmed = true;
                    db.Entry(serv).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync();

                    var exrec = db.RentalTemporary.Find(serv.Refer);
                    var pd = (decimal)exrec.Paid;
                    exrec.Paid = pd + serv.Paid;
                    db.Entry(exrec).State = EntityState.Modified;
                    _ = await db.SaveChangesAsync();
                    if (exrec.Paid == exrec.Amount)
                    {
                        Emails.ServicePaymentBalance(exrec.Id);
                    }
                    data = "Services balanced. Email was sent to client ";
                }
            }
            return Json(data);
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
