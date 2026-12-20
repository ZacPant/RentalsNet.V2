using System;
using System.Linq;
using System.Web;
using System.Web.Mvc;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public class BaseController : Controller
    {

        public static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        [HttpGet]
        public ActionResult SetCulture(string culture)
        {
            culture = CultureHelper.GetImplementedCulture(culture);

            CultureConfig.SetCulture(culture);
            CultureConfig.SaveCultureCookie(Response, culture);

            var keepKey = CultureConfig.CurrentCookieKeyForDebug();
            var keys = Request.Cookies.AllKeys
                .Where(k => !string.IsNullOrEmpty(k))
                .ToList();

            // Σβήσε ΟΛΑ τα άλλα culture cookies για καθαρότητα
            foreach (var name in keys)
            {
                if (name.StartsWith("_culture", StringComparison.OrdinalIgnoreCase)
                    && !name.Equals(keepKey, StringComparison.OrdinalIgnoreCase))
                {
                    var del = new HttpCookie(name, "")
                    {
                        Expires = DateTime.Now.AddDays(-1),
                        Path = "/"
                    };
                    Response.Cookies.Add(del);
                    Response.AppendHeader("Set-Cookie", $"{name}=; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Path=/");
                }
            }

            //// Diagnostic: δήλωσε τι έθεσες
            //Response.Headers["X-Culture-Set"] = $"{keepKey}={culture}";
            //Response.Cache.SetCacheability(HttpCacheability.NoCache);
            return Json(new { success = true, culture }, JsonRequestBehavior.AllowGet);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ContactForm(ContactFormModel model)
        {
            var Mess = new string[2];
            if (ModelState.IsValid)
            {
                var body = string.Format("<p>Email From: {0} ({1})</p><p>Message:</p><p>{2}</p>", model.SenderName, model.SenderEmail, model.Message);

                if (EmailServices.EmailService("Contact Form : " + model.SenderName, body, "contact@hotelnmore.gr", Hdata().Name))
                {
                    Mess = new string[2] { Resources.Resources.SuccessMessageTitle, Resources.Resources.SuccessMessageText };
                    return RedirectToAction("SuccessMessage", new { messtitle = Mess[0], messtext = Mess[1] });
                }
            }
            return PartialView(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ServiceFormQuery(string RequestEmail)
        {
            var hId = HttpRuntime.Cache["h_data"] != null ? ((RentalHouses)HttpRuntime.Cache.Get("h_data")).HouseId : Hdata().HouseId;
            //int hId = Hdata().HouseId;
            var data = "";
            if (ModelState.IsValid)
            {
                using (var db = new PLweb2Entities())
                {
                    var _checkEmail = db.RentalBookTemp.AsNoTracking().Where(x => x.HouseId == hId && x.Active && x.EndDate > DateTime.Now && x.RentalGuest.Email == RequestEmail).FirstOrDefault();

                    if (_checkEmail != null)
                    {
                        data = "emailok";
                    }
                    else
                    {
                        data = "Invalid Email"; // Set data to an error message instead of throwing an exception
                    }
                }
            }
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ServiceFormRequest(ServiceFormModel serviceForm)
        {
            var hId = HttpRuntime.Cache["h_data"] != null ? ((RentalHouses)HttpRuntime.Cache.Get("h_data")).HouseId : Hdata().HouseId;
            //int hId = Hdata().HouseId;
            using (var db = new PLweb2Entities())
            {
                var _checkEmail = db.RentalBookTemp.AsNoTracking().Where(x => x.HouseId == hId && x.Active && x.EndDate > DateTime.Now && x.RentalGuest.Email == serviceForm.RequestEmail).FirstOrDefault();

                if (ModelState.IsValid)
                {
                    if (_checkEmail != null)
                    {
                        var _reqClient = db.RentalGuest.AsNoTracking().Where(x => x.GuestId == _checkEmail.GuestId).FirstOrDefault();
                        var _body = string.Format("{0} requests information about : <br/> {1} <br/> Reply " +
                            "to : {2}", _reqClient.Name, serviceForm.RequestServices, serviceForm.RequestEmail);
                        if (EmailServices.EmailService("Services request", _body, Hdata().Email, Hdata().Name))
                        {
                            var log = new LogEmails
                            {
                                GuestId = _reqClient.GuestId,
                                GuestName = _reqClient.Name,
                                Message = _body,
                                StatusId = 0,
                                BookId = _checkEmail.Id,
                                CreatedOnUtc = DateTime.UtcNow,
                                Subject = "Services request",
                                EmailAccount = Hdata().Email
                            };
                        }
                    }
                    else
                    {
                        throw new Exception("Invalid Email");
                    }
                }
            }
            var Mess = new string[2] { Resources.Resources.ServiceOkTitle, Resources.Resources.ServiceOkText };
            return RedirectToAction("SuccessMessage", new { messtitle = Mess[0], messtext = Mess[1] });
        }

        public ActionResult SuccessMessage(string messtitle, string messtext)
        {
            ViewBag.Mess = new string[2] { messtitle, messtext };
            ViewBag.Title = "Success ";
            return View();
        }
    }
}