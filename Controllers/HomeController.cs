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

            var urls = new List<string> { baseUri.AbsoluteUri };
            var profile = Global.SiteProfile;
            if (profile.LayoutVersion > 1)
            {
                var root = new PresentationService().LoadSectionTree(profile.HouseId);
                if (root == null)
                    return new HttpStatusCodeResult(503, "Site presentation not configured");

                var page = new SitePresentationModel { Profile = profile, Root = root };
                // Traverse every branch before selecting standalone pages. A parent
                // can be an anchor on the homepage while its children have routes.
                foreach (var node in PresentationTemplates.NavigationItems(root)
                    .Where(PresentationTemplates.HasPage))
                {
                    var path = PresentationTemplates.NodeUrl(Url, page, node);
                    if (String.IsNullOrEmpty(path))
                        return new HttpStatusCodeResult(503, "Section URL is not configured");

                    var relative = VirtualPathUtility.ToAppRelative(path, Request.ApplicationPath);
                    urls.Add(new Uri(baseUri, relative.TrimStart('~', '/')).AbsoluteUri);
                }
            }
            else
            {
                urls.AddRange(ClassicSitemapUrls(baseUri));
            }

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

        private static IEnumerable<string> ClassicSitemapUrls(Uri baseUri)
        {
            yield return new Uri(baseUri, "booking").AbsoluteUri;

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

            foreach (var name in pages)
                yield return new Uri(baseUri, Uri.EscapeDataString(name)).AbsoluteUri;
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

                var viewPath = PresentationTemplates.IndexView(profile);

                if (viewPath == null)
                {
                    return new HttpStatusCodeResult(503,
                        "Site template not installed");
                }

                var model = new SitePresentationModel
                {
                    Profile = profile,

                    Home = root == null ? null : service.LoadOrderedHome(profile.HouseId, profile.LayoutVersion, root),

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

            var viewModel = Global.HomeView();
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            return View(viewModel);
        }

        [HttpGet]
        [Route("story/{slug}", Name = "StoryPage", Order = -1)]
        public ActionResult Story(string slug)
        {
            return SectionPage(slug, "Story");
        }

        [HttpGet]
        [Route("guest-guide/{slug}")]
        public ActionResult GuestGuide(string slug)
        {
            return SectionPage(slug, "GuestGuide");
        }

        private ActionResult SectionPage(string slug, string legacyAction = null)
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

            var stories = PresentationTemplates.NavigationItems(root)
                .Where(x => PresentationTemplates.SectionPageView(x.Row.Action) != null).ToList();
            var matches = stories.Where(x =>
                string.Equals(x.Row.Name, slug, StringComparison.OrdinalIgnoreCase)).ToList();

            if (matches.Count != 1)
                return HttpNotFound();

            var node = matches[0];
            if (legacyAction != null)
            {
                if (node.Row.Action != legacyAction) return HttpNotFound();
                var target = PresentationTemplates.SectionUrl(Url, node.Row.Name);
                return RedirectPermanent(target + Request.Url.Query);
            }

            var home = service.LoadSiteIdentity(
                profile.HouseId, profile.LayoutVersion);

            if (home == null) return HttpNotFound();

            return View(PresentationTemplates.SectionPageView(node.Row.Action), new SitePresentationModel
            {
                Profile = profile,
                Home = home,
                Root = root,
                CurrentPage = node,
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
                    var candidates = PresentationTemplates.NavigationItems(root)
                        .Where(PresentationTemplates.IsBookingPage)
                        .ToList();

                    if (candidates.Count == 1)
                    {
                        var node = candidates[0];
                        var home = service.LoadSiteIdentity(
                            profile.HouseId, profile.LayoutVersion);

                        if (home != null)
                        {
                            return View(PresentationTemplates.BookingPage, new SitePresentationModel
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
                return HttpNotFound();
            }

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

        // Both the original calendar and the Signature date search use the
        // same calculation. Only the V2 search requires complete, unblocked rates.
        private static NewReservation CalculateBooking(DateTime start, DateTime end,
            IList<RentalPrice> prices, bool requireComplete, out decimal originalAmount)
        {
            originalAmount = 0m;
            var quote = new NewReservation
            {
                HouseId = Global.House, ReservationType = "reservation",
                StartDate = start, EndDate = end,
                Nights = Math.Max(0, (end.Date - start.Date).Days),
                PaymentDate = DateTime.UtcNow, RecurringAdvance = 0m, RecurringBalance = 0m
            };

            for (var day = start.Date; day < end.Date; day = day.AddDays(1))
            {
                var rate = prices.FirstOrDefault(x => day >= x.WeekStartDate && day <= x.WeekEndDate);
                if (rate == null || (requireComplete && rate.Blocked))
                {
                    if (requireComplete) return null;
                    continue;
                }

                var weekday = (int)day.DayOfWeek >= 1 && (int)day.DayOfWeek <= 5;
                var basePrice = weekday ? rate.WeekDays ?? 0m : rate.WeekEnds ?? 0m;
                var discounted = (rate.Offer ?? 0m) > 0
                    ? rate.Offer ?? 0m
                    : basePrice * (1m - ((rate.Discount ?? 0m) / 100m));

                if (requireComplete && discounted <= 0m) return null;
                originalAmount += basePrice;
                quote.Amount += discounted;
            }

            if (quote.Amount > 500m && start > DateTime.UtcNow.AddDays(90))
            {
                quote.IsRecurring = true;
                quote.PaymentDate = start.AddDays(-40);
                quote.RecurringAdvance = Math.Ceiling(quote.Amount / 3m);
                quote.RecurringBalance = quote.Amount - quote.RecurringAdvance;
            }

            return quote;
        }

        [HttpGet]
        public JsonResult Bookings(DateTime start_date, DateTime end_date)
        {
            var hId = Global.House;
            var prices = new List<RentalPrice>();
            if (end_date.Date > start_date.Date)
            {
                using (var db = new PLweb2Entities())
                {
                    prices = db.RentalPrice.AsNoTracking()
                        .Where(x => x.HouseId == hId && x.WeekStartDate <= end_date && x.WeekEndDate >= start_date)
                        .ToList();
                }
            }

            decimal originalAmount;
            var quote = CalculateBooking(start_date, end_date, prices, false, out originalAmount);
            return Json(new
            {
                start = start_date, end = end_date, nights = quote.Nights,
                amnt0 = originalAmount, amnt1 = quote.Amount, isrec = quote.IsRecurring,
                bald = quote.PaymentDate, radv = quote.RecurringAdvance, rbal = quote.RecurringBalance
            }, JsonRequestBehavior.AllowGet);
        }

        // Re-read bookings and rates from the database, not the cached calendar.
        internal static string AvailableBooking(DateTime start, DateTime end,
            out NewReservation quote, out int minimum)
        {
            quote = null;
            minimum = 0;
            start = start.Date;
            end = end.Date;
            if (start <= DateTime.Now.Date || end <= start)
                return "invalid";

            var hId = Global.House;
            using (var db = new PLweb2Entities())
            {
                var house = db.RentalHouses.AsNoTracking().SingleOrDefault(x => x.HouseId == hId);
                if (house == null) return "unavailable";

                var lastDay = db.RentalPrice.AsNoTracking()
                    .Where(x => x.HouseId == hId && x.WeekDays > 0)
                    .OrderByDescending(x => x.WeekStartDate)
                    .Select(x => x.WeekEndDate).FirstOrDefault();

                if (!lastDay.HasValue || end > lastDay.Value.Date)
                    return "unavailable";

                // A normal checkout day can be the next guest's arrival.
                // Closed periods are inclusive, just as in Global.BookView.
                if (db.RentalBookTemp.AsNoTracking().Any(x =>
                    x.HouseId == hId && x.Confirmed && x.StartDate < end &&
                    ((x.Details == "House reservation" && x.EndDate > start) ||
                     (x.Details == "CLOSED - Not available" && x.EndDate >= start))))
                    return "unavailable";

                minimum = Math.Max(1, Convert.ToInt32(house.MinDays));
                var exception = db.RentalExceptions.AsNoTracking()
                    .Where(x => x.HouseId == hId && x.Active && x.StartDate <= start && x.EndDate >= start && x.DayDiff > 0)
                    .OrderBy(x => x.DayDiff).FirstOrDefault();
                if (exception != null)
                    minimum = Math.Min(minimum, Convert.ToInt32(exception.DayDiff));

                if ((end - start).Days < minimum)
                    return "minimum";

                var prices = db.RentalPrice.AsNoTracking()
                    .Where(x => x.HouseId == hId && x.WeekStartDate < end && x.WeekEndDate >= start)
                    .ToList();
                decimal originalAmount;
                quote = CalculateBooking(start, end, prices, true, out originalAmount);
                return quote == null ? "unavailable" : "available";
            }
        }

        private static bool BookingDates(string from, string to, out DateTime start, out DateTime end)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var style = System.Globalization.DateTimeStyles.None;
            var first = DateTime.TryParseExact(from, "yyyy-MM-dd", culture, style, out start);
            var second = DateTime.TryParseExact(to, "yyyy-MM-dd", culture, style, out end);
            return first && second;
        }

        [HttpGet]
        public JsonResult CheckBookingDates(string from, string to)
        {
            Response.Cache.SetNoStore();
            DateTime start, end;
            if (Global.LayoutVersion <= 1 || !BookingDates(from, to, out start, out end))
                return Json(new { status = "invalid" }, JsonRequestBehavior.AllowGet);

            NewReservation quote;
            int minimum;
            var status = AvailableBooking(start, end, out quote, out minimum);
            return Json(new
            {
                status, minimum,
                nights = quote == null ? 0 : quote.Nights.GetValueOrDefault(),
                amount = quote == null ? 0m : quote.Amount
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public ActionResult PrepareBookingDates(string from, string to)
        {
            Response.Cache.SetNoStore();
            DateTime start, end;
            if (Global.LayoutVersion <= 1 || !BookingDates(from, to, out start, out end))
                return new HttpStatusCodeResult(400);

            NewReservation quote;
            int minimum;
            if (AvailableBooking(start, end, out quote, out minimum) != "available")
                return new HttpStatusCodeResult(409);

            ViewBag.PaymentId = SelectLists.ValidPayments(null);
            ViewBag.CountryId = SelectLists.GetCountries(null);
            return PartialView("_ReservationForm", quote);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult BookingContact(string senderName, string senderEmail,
            string telephone, string message, string website, string from, string to)
        {
            Response.Cache.SetNoStore();
            senderName = (senderName ?? "").Trim();
            senderEmail = (senderEmail ?? "").Trim();
            telephone = (telephone ?? "").Trim();
            message = (message ?? "").Trim();
            if (Global.LayoutVersion <= 1 || !string.IsNullOrEmpty(website) ||
                senderName.Length < 3 || senderName.Length > 120 ||
                senderEmail.Length > 254 || telephone.Length > 60 ||
                message.Length < 10 || message.Length > 5000)
                return Json(new { status = "invalid" });

            try
            {
                var address = new System.Net.Mail.MailAddress(senderEmail);
                if (!string.Equals(address.Address, senderEmail, StringComparison.OrdinalIgnoreCase))
                    return Json(new { status = "invalid" });
            }
            catch (FormatException) { return Json(new { status = "invalid" }); }
            catch (ArgumentException) { return Json(new { status = "invalid" }); }

            var house = Global.HouseData();
            if (house == null || string.IsNullOrWhiteSpace(house.Email))
                return Json(new { status = "error" });

            var limitKey = "booking-contact:" + house.HouseId + ":" + Request.UserHostAddress;
            if (HttpRuntime.Cache.Add(limitKey, true, null, DateTime.UtcNow.AddSeconds(30),
                System.Web.Caching.Cache.NoSlidingExpiration,
                System.Web.Caching.CacheItemPriority.Normal, null) != null)
                return Json(new { status = "wait" });

            var body = "<p>Name: " + HttpUtility.HtmlEncode(senderName) +
                "<br/>Email: " + HttpUtility.HtmlEncode(senderEmail) +
                "<br/>Telephone: " + HttpUtility.HtmlEncode(telephone) + "</p>";
            DateTime arrival, departure;
            if (BookingDates(from, to, out arrival, out departure) && departure > arrival)
                body += "<p>Preferred dates: " + arrival.ToString("yyyy-MM-dd") +
                    " – " + departure.ToString("yyyy-MM-dd") + "</p>";
            body += "<p>" + HttpUtility.HtmlEncode(message).Replace("\r\n", "<br/>").Replace("\n", "<br/>") + "</p>";

            // The recipient is always the property's configured email, never a form field.
            try
            {
                if (EmailServices.EmailService("Website enquiry", body, house.Email, house.Name))
                    return Json(new { status = "sent" });
            }
            catch (Exception ex) { Logger.LogException(ex, "Booking contact"); }
            HttpRuntime.Cache.Remove(limitKey);
            return Json(new { status = "error" });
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


        [Route("{pagename}", Name = "PublicSection")]
        public ActionResult Main(string pagename)
        {
            if (Global.SiteProfile.LayoutVersion > 1)
            {
                if (Request.HttpMethod != "GET") return new HttpStatusCodeResult(405);
                return SectionPage(pagename);
            }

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
        public ActionResult Terms()
        {
            var house = Global.HouseData();
            return LegalPage(Resources.Resources.TermsOfUse,
                Resources.Resources.TermsOfUseText, house.Name, house.Website);
        }

        [Route("privacy")]
        public ActionResult Privacy()
        {
            var house = Global.HouseData();
            return LegalPage(Resources.Resources.PrivacyPolicy,
                Resources.Resources.PrivacyPolicyText, house.Website, house.Email);
        }

        private ActionResult LegalPage(string title, string template, string first, string second)
        {
            if (Global.LayoutVersion < 2)
            {
                var house = Global.HouseData();
                ViewBag.Title = title;
                ViewBag.MetaUrl = house.Website;
                ViewBag.MetaImage = house.MetaImage;
                return View();
            }

            var page = PresentationTemplates.LoadShell();
            if (page == null)
                return new HttpStatusCodeResult(503, "Site presentation not configured");

            page.LegalPage = new LegalPageModel
            {
                Title = title,
                BodyHtml = string.Format(template,
                    HttpUtility.HtmlEncode(first), HttpUtility.HtmlEncode(second))
            };
            return View(PresentationTemplates.LegalPage, page);
        }

        [Route("covid")]
        [OutputCache(CacheProfile = "Public5m")]
        public ActionResult Covid()
        {
            ViewBag.MetaUrl = Global.HouseData().Website;
            ViewBag.MetaImage = Global.HouseData().MetaImage;
            return View();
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