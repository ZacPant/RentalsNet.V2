using System;
using System.Threading;
using System.Web;
using System.Web.Mvc;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public sealed class DesignPreviewController : Controller
    {
        [HttpGet]
        [AllowAnonymous]
        [Route("design-preview/home", Name = "DesignPreview", Order = -2)]
        public ActionResult Index(int? houseId, string template)
        {
#if !DEBUG
            return HttpNotFound();
#else
            if (!Request.IsLocal) return HttpNotFound();

            var id = houseId ?? Global.House;

            if (id != 1 && id != 2)
                return new HttpStatusCodeResult(400);

            var selected = string.IsNullOrWhiteSpace(template)
                ? (id == 1 ? "atelier" : "signature")
                : template.Trim().ToLowerInvariant();

            if (selected != "atelier" && selected != "signature")
                return new HttpStatusCodeResult(400);

            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

            var home = new PresentationService()
                .LoadHome(id, Global.Langu, 2);

            if (home == null) return HttpNotFound();

            var model = new DesignPreviewModel
            {
                Home = home,
                Template = selected,
                Language = Thread.CurrentThread.CurrentUICulture
                    .TwoLetterISOLanguageName
            };

            return View(
                selected == "atelier" ? "Atelier" : "Signature",
                model);
#endif
        }
    }
}
