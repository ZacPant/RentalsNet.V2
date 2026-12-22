using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web;
using System.Web.Mvc;
using System.Xml.Linq;

using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public class HomeController : Controller
    {
        [AllowAnonymous]
        [HttpGet]
        [Route("sitemap.xml", Order = -1)]
        public ActionResult Sitemap()
        {
            var baseUri = GetSitemapBaseUri();

            if (baseUri == null)
            {
                return new HttpStatusCodeResult(503, "Website URL is not configured");
            }

            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "booking", "terms", "privacy", "covid",
        "sitemap.xml", "robots.txt", "admin", "account",
        "manage", "home", "reservation", "utilities"
    };

            var pages = Global.AllDivisions()
                .Where(x => x.FileTypeId == 1 && x.Active)
                .Select(x => x.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name)
                    && name != "." && name != ".."
                    && name.IndexOfAny(new[] { '/', '\\', '?', '#', '\r', '\n' }) < 0
                    && !reserved.Contains(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);

            var urls = new List<string>
    {
        baseUri.AbsoluteUri,
        new Uri(baseUri, "booking").AbsoluteUri
    };

            urls.AddRange(pages.Select(name =>
                new Uri(baseUri, Uri.EscapeDataString(name)).AbsoluteUri));

            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

            var xml = new XElement(ns + "urlset",
                urls.Distinct(StringComparer.Ordinal).Select(url =>
                    new XElement(ns + "url",
                        new XElement(ns + "loc", url))));

            return Content(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml.ToString(),
                "application/xml",
                Encoding.UTF8);
        }

        [AllowAnonymous]
        [HttpGet]
        [Route("robots.txt", Order = -1)]
        public ActionResult Robots()
        {
            var baseUri = GetSitemapBaseUri();

            if (baseUri == null)
            {
                return new HttpStatusCodeResult(503, "Website URL is not configured");
            }

            var text = "User-agent: *\nDisallow:\nSitemap: "
                + new Uri(baseUri, "sitemap.xml").AbsoluteUri + "\n";

            return Content(text, "text/plain", Encoding.UTF8);
        }

        private static Uri GetSitemapBaseUri()
        {
            var website = Global.HouseData()?.Website;

            if (string.IsNullOrWhiteSpace(website)
                || !Uri.TryCreate(website.Trim(), UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || string.IsNullOrWhiteSpace(uri.Host)
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment))
            {
                return null;
            }

            return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/", UriKind.Absolute);
        }

        [Route("")]
        public ActionResult Index()
        {
            var profile = Global.SiteProfile;

            if (profile.LayoutVersion > 1)
            {
                var service = new PresentationService();

                var root = service.LoadLayout(
                    profile.HouseId, Global.Langu, profile.LayoutVersion);

                profile = PresentationTemplates.ForRoot(profile, root);
                var viewPath = PresentationTemplates.IndexView(profile);

                if (viewPath == null)
                {
                    return new HttpStatusCodeResult(503,
                        "Site template not installed");
                }

                var model = new SitePresentationModel
                {
                    Profile = profile,

                    Home = root != null && root.UsesOrderedContent
                        ? service.LoadOrderedHome(profile.HouseId, profile.LayoutVersion, root)
                        : service.LoadHome(profile.HouseId, Global.Langu, profile.LayoutVersion),

                    Root = root,

                    Language = System.Threading.Thread
                        .CurrentThread.CurrentUICulture
                        .TwoLetterISOLanguageName
                };

                if (model.Home == null || model.Root == null)
                {
                    return new HttpStatusCodeResult(503,
                        "Site presentation not configured");
                }

                return View(viewPath, model);
            }

            var viewModel = HttpRuntime.Cache["_homeView"] != null ? (HomeViewModel)HttpRuntime.Cache.Get("_homeView") : Global.HomeView();
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            return View(viewModel);
        }

        [HttpGet]
        [Route("story/{slug}", Name = "StoryPage", Order = -1)]
        public ActionResult Story(string slug)
        {
            var profile = Global.SiteProfile;

            if (profile.LayoutVersion < 2 ||
                !PresentationTemplates.ValidSlug(slug))
                return HttpNotFound();

            var service = new PresentationService();

            var root = service.LoadLayout(
                profile.HouseId,
                Global.Langu,
                profile.LayoutVersion, true);

            if (root == null) return HttpNotFound();

            profile = PresentationTemplates.ForRoot(profile, root);
            var stories = new List<PresentationLayoutNode>();
            var queue = new Queue<PresentationLayoutNode>();
            queue.Enqueue(root);

            while (queue.Count > 0)
            {
                var item = queue.Dequeue();

                if (PresentationTemplates.PageView(profile, item) != null)
                    stories.Add(item);

                foreach (var child in item.Children)
                    queue.Enqueue(child);
            }

            var matches = stories.Where(x =>
                string.Equals(x.Row.Name, slug,
                    StringComparison.OrdinalIgnoreCase)).ToList();

            if (matches.Count != 1)
                return HttpNotFound();

            if (PresentationTemplates.IsBookingPage(matches[0]))
                return RedirectToAction("Book");

            var home = service.LoadSiteIdentity(
                profile.HouseId, profile.LayoutVersion);

            if (home == null) return HttpNotFound();

            var viewPath = PresentationTemplates.PageView(profile, matches[0]);

            if (viewPath == null)
                return HttpNotFound();

            return View(viewPath, new SitePresentationModel
            {
                Profile = profile,
                Home = home,
                Root = root,
                CurrentPage = matches[0],
                StoryPages = stories,
                Language = System.Threading.Thread
                    .CurrentThread.CurrentUICulture
                    .TwoLetterISOLanguageName
            });
        }

        [Route("booking")]
        public ActionResult Book(NewReservation newReservation)
        {
            Global.FixExceptions();
            var viewModel = Global.BookView(newReservation);

            ViewData["Reviews"] = Global.reviews();
            ViewBag.Title = Resources.Resources.BookNow;
            ViewBag.MetaUrl = Global.HouseData().Website + "booking";
            ViewBag.MetaImage = Global.HouseData().MetaImage;

            var profile = Global.SiteProfile;
            if (profile.LayoutVersion > 1)
            {
                var service = new PresentationService();
                var root = service.LoadLayout(profile.HouseId, Global.Langu,
                    profile.LayoutVersion, true);

                if (root != null)
                {
                    profile = PresentationTemplates.ForRoot(profile, root);
                    var candidates = root.Children
                        .Where(PresentationTemplates.IsBookingPage)
                        .ToList();

                    if (candidates.Count == 1)
                    {
                        var node = candidates[0];
                        var path = PresentationTemplates.PageView(profile, node);
                        var home = service.LoadSiteIdentity(
                            profile.HouseId, profile.LayoutVersion);

                        if (path != null && home != null)
                        {
                            return View(path, new SitePresentationModel
                            {
                                Profile = profile,
                                Home = home,
                                Root = root,
                                CurrentPage = node,
                                Booking = viewModel,
                                Language = System.Threading.Thread.CurrentThread
                                    .CurrentUICulture.TwoLetterISOLanguageName
                            });
                        }
                    }
                }
            }

            // Preserve the original operational booking route for Classic
            // and profiles whose new booking page is not configured.
            return View(viewModel);
        }

        [HttpGet]
        public JsonResult CheckException(DateTime stdate)
        {
            var hId = Global.House;

            var check = false;
            if (stdate != null)
            {
                using (var db = new PLweb2Entities())
                {
                    check = db.RentalExceptions.AsNoTracking().Where(x => x.StartDate <= stdate && x.EndDate >= stdate && x.HouseId == hId && x.Active).Any();
                }
            }
            return Json(check, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public JsonResult Bookings(DateTime start_date, DateTime end_date)
        {
            var hId = Global.House;

            decimal amount0 = 0m, amount1 = 0m, recadv = 0m, recbal = 0m;
            var isRec = false;
            var baldate = DateTime.UtcNow;
            var daydiff = Math.Max(0, (int)(end_date.Date - start_date.Date).TotalDays);

            if (daydiff > 0)
            {
                using (var db = new PLweb2Entities())
                {
                    // φόρτωσε όλες τις τιμές ΜΙΑ φορά
                    var prices = db.RentalPrice.AsNoTracking()
                    .Where(x => x.HouseId == hId && x.WeekStartDate <= end_date && x.WeekEndDate >= start_date)
                    .ToList();

                    var d = start_date.Date;
                    for (var i = 0; i < daydiff; i++, d = d.AddDays(1))
                    {
                        var chd = prices.FirstOrDefault(x => d >= x.WeekStartDate && d <= x.WeekEndDate);
                        if (chd == null)
                        {
                            continue; // καμία τιμή για τη μέρα => skip
                        }

                        var isWeekday = (int)d.DayOfWeek >= 1 && (int)d.DayOfWeek <= 5;

                        var basePrice = isWeekday ? chd.WeekDays ?? 0m : chd.WeekEnds ?? 0m;
                        var discounted = (chd.Offer ?? 0m) > 0
                            ? chd.Offer ?? 0m
                            : basePrice * (1m - ((chd.Discount ?? 0m) / 100m));

                        amount0 += basePrice;
                        amount1 += discounted;
                    }

                    if (amount1 > 500m && start_date > DateTime.UtcNow.AddDays(90))
                    {
                        isRec = true;
                        baldate = start_date.AddDays(-40);
                        recadv = Math.Ceiling(amount1 / 3m);
                        recbal = amount1 - recadv;
                    }
                }
            }

            var data = new
            {
                start = start_date,
                end = end_date,
                nights = daydiff,
                amnt0 = amount0,
                amnt1 = amount1,
                isrec = isRec,
                bald = baldate,
                radv = recadv,
                rbal = recbal
            };
            return Json(data, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public PartialViewResult GetReservationData(DateTime? st, DateTime? en, bool? isr, int? ng, decimal? am, DateTime? bd, decimal? ra, decimal? rb)
        {
            var hId = Global.House;

            var newres = new NewReservation();
            if (st.HasValue && en.HasValue)
            {
                newres = new NewReservation
                {
                    IsRecurring = isr ?? false,
                    HouseId = hId,
                    ReservationType = "reservation",
                    StartDate = st.Value,
                    EndDate = en.Value,
                    Amount = am ?? 0m,
                    Nights = ng ?? 0,
                    PaymentDate = bd ?? DateTime.UtcNow,
                    RecurringAdvance = ra ?? 0m,
                    RecurringBalance = rb ?? 0m,
                };
            }

            ViewBag.PaymentId = SelectLists.ValidPayments(null);
            ViewBag.CountryId = SelectLists.GetCountries(null);
            return PartialView("_ReservationForm", newres);
        }


        [Route("{pagename}")]
        public ActionResult Main(string pagename)
        {
            if (string.IsNullOrEmpty(pagename) || !Global.DivisionExists(pagename, 1))
            {
                return RedirectToRoute("");
            }

            var vm = Global.MainView(pagename);
            ViewBag.Title = vm.divData.Viewtitle;
            ViewBag.MetaUrl = Global.HouseData().Website + pagename;
            ViewBag.MetaImage = vm.divisionContents.First().IconPath;
            return View(vm);
        }

        public ActionResult PagePartial(string pagename)
        {
            if (string.IsNullOrEmpty(pagename) || !Global.DivisionExists(pagename, 2))
            {
                return RedirectToRoute("");
            }

            var vm = Global.PageView(pagename);
            ViewBag.Title = vm.divData.Viewtitle;
            return PartialView(vm);
        }

        [Route("terms")]
        [OutputCache(CacheProfile = "Public5m")]
        public ActionResult Terms()
        {
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            ViewBag.Title = Resources.Resources.TermsOfUse;
            return View();
        }

        [Route("privacy")]
        [OutputCache(CacheProfile = "Public5m")]
        public ActionResult Privacy()
        {
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            ViewBag.Title = Resources.Resources.PrivacyPolicy;
            return View();
        }

        [Route("covid")]
        [OutputCache(CacheProfile = "Public5m")]
        public ActionResult Covid()
        {
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            return View();
        }

        public PartialViewResult GoogleView(DivisionItems item)
        {
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            return PartialView(item);
        }

        public ActionResult Error(Exception ex)
        {
            if (ex == null)
            {
                ViewBag.ErrorMessage = "An unknown error occurred.";
                return View();
            }
            else
            {
                Logger.LogException(ex, "Home - unknown error");
            }

            ViewBag.ErrorMessage = ex.Message;
            return View();
        }

    }
}