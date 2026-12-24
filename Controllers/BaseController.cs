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

        // The themed form uses the active Detail assignments, never client-supplied names.
        // The original Classic service endpoints remain unchanged.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult RequestServices(int sectionId, int[] serviceIds, string email)
        {
            if (Global.LayoutVersion < 2) return HttpNotFound();
            email = (email ?? "").Trim();
            var ids = (serviceIds ?? new int[0]).Distinct().ToList();
            if (email.Length > 254 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) ||
                string.IsNullOrWhiteSpace(email) || ids.Count == 0 || ids.Count > 100)
                return Json(new { status = "invalid" });

            var root = new PresentationService().LoadLayout(Global.House, Global.Langu,
                Global.LayoutVersion, true);
            if (root == null) return HttpNotFound();
            var queue = new System.Collections.Generic.Queue<PresentationLayoutNode>();
            queue.Enqueue(root);
            PresentationLayoutNode parent = null;
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                if (item.Row.LayoutId == sectionId) { parent = item; break; }
                foreach (var child in item.Children) queue.Enqueue(child);
            }
            var selected = PresentationTemplates.ServiceChoices(parent)
                .Where(x => ids.Contains(x.Row.LayoutId)).ToList();
            if (selected.Count != ids.Count) return Json(new { status = "invalid" });

            using (var db = new PLweb2Entities())
            {
                var now = DateTime.Now;
                var reservation = db.RentalBookTemp.AsNoTracking()
                    .Where(x => x.HouseId == Global.House && x.Active && x.EndDate > now &&
                        x.RentalGuest.Email == email)
                    .Select(x => new { Name = x.RentalGuest.Name, Email = x.RentalGuest.Email })
                    .FirstOrDefault();

                if (reservation == null) return Json(new { status = "not-eligible" });

                var house = Global.HouseData();
                if (house == null || string.IsNullOrWhiteSpace(house.Email))
                    return Json(new { status = "failed" });

                var throttleKey = "presentation-service-request";
                if (Session != null && Session[throttleKey] is DateTime last &&
                    DateTime.UtcNow - last < TimeSpan.FromSeconds(30))
                    return Json(new { status = "wait" });

                if (Session != null) Session[throttleKey] = DateTime.UtcNow;
                var body = string.Format("{0} requests information about:<br/>{1}<br/>Reply to: {2}",
                    HttpUtility.HtmlEncode(reservation.Name),
                    string.Join("<br/>", selected.Select(x => HttpUtility.HtmlEncode(x.MainEyebrow))),
                    HttpUtility.HtmlEncode(reservation.Email));

                var sent = EmailServices.EmailService("Services request", body, house.Email, house.Name);
                return Json(new { status = sent ? "sent" : "failed" });
            }
        }

        [HttpGet]
        public ActionResult AwardImage(int id)
        {
            if (Global.LayoutVersion < 2) return HttpNotFound();
            using (var db = new PLweb2Entities())
            {
                var bytes = db.RentalAwards.AsNoTracking()
                    .Where(x => x.HouseId == Global.House && x.Id == id)
                    .Select(x => x.Contents).FirstOrDefault();
                if (bytes == null || bytes.Length < 12) return HttpNotFound();

                string type = null;
                if (bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) type = "image/jpeg";
                else if (bytes.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) type = "image/png";
                else if (System.Text.Encoding.ASCII.GetString(bytes, 0, 6) == "GIF87a" ||
                         System.Text.Encoding.ASCII.GetString(bytes, 0, 6) == "GIF89a") type = "image/gif";
                else if (System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                         System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP") type = "image/webp";
                if (type == null) return HttpNotFound();

                Response.Headers["X-Content-Type-Options"] = "nosniff";
                return File(bytes, type);
            }
        }

        public ActionResult SuccessMessage(string messtitle, string messtext)
        {
            ViewBag.Mess = new string[2] { messtitle, messtext };
            ViewBag.Title = "Success ";
            return View();
        }
    }
}