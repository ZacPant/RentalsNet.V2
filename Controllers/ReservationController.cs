using System;
using System.Data.Entity;
using System.Data.Entity.Validation;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Controllers
{
    public class ReservationController : Controller
    {
        public static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        [HttpGet]
        public ActionResult New()
        {
            // The booking page builds the dated quote for the form.
            return RedirectToAction("Book", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> New(NewReservation newres)
        {
            _ = Hdata().HouseId;

            // Manual validation (replaces FluentValidation)
            ValidateNewReservation(newres);

            if (!ModelState.IsValid)
            {
                ViewBag.Message = Resources.Resources.ConfirmInvalidData;
                ViewBag.PaymentId = SelectLists.ValidPayments(newres.PaymentId);
                ViewBag.CountryId = SelectLists.GetCountries(newres.CountryId);
                ViewBag.Title = Resources.Resources.NewReservationTitle;
                return View(newres);
            }

            // V2 also verifies the dates and the price before a reservation is created.
            // Do not trust the read-only/hidden fields posted by the browser.
            if (Global.LayoutVersion > 1)
            {
                NewReservation quote;
                int minimum;
                var status = HomeController.AvailableBooking(newres.StartDate, newres.EndDate,
                    out quote, out minimum);
                if (status != "available" ||
                    Math.Round(quote.Amount, 2) != Math.Round(newres.Amount, 2) ||
                    quote.IsRecurring != newres.IsRecurring)
                {
                    ModelState.AddModelError("", Resources.Resources.ConfirmInvalidData);
                    return PrepareErrorView(newres);
                }

                newres.HouseId = Global.House;
                newres.ReservationType = "reservation";
                newres.Amount = quote.Amount;
                newres.Nights = quote.Nights;
                newres.PaymentDate = quote.PaymentDate;
                newres.RecurringAdvance = quote.RecurringAdvance;
                newres.RecurringBalance = quote.RecurringBalance;
            }

            var sdate = newres.StartDate.Date;
            var edate = newres.EndDate.Date;

            var serverPath = Hdata().Website;
            var fin = "@" + serverPath.Replace("/", "").Split(':')[1];
            var children = newres.Children ?? 0;
            newres.tel = PhoneSanitizer.SanitizeToDbLength(newres.tel, 14);

            var temp = new RentalTemporary
            {
                StartDate = newres.StartDate.Date,
                EndDate = newres.EndDate.Date,
                Amount = newres.Amount,
                Nights = newres.Nights,
                GuestName = newres.GuestName,
                GuestId = newres.GuestId,
                HouseId = Hdata().HouseId,
                IsValid = false,
                Paid = 0,
                PaymentId = newres.PaymentId,
                Person = newres.Person,
                Adults = (short)(newres.Person - children),
                Children = children,
                CountryId = newres.CountryId,
                Email = newres.Email,
                tel = newres.tel ?? "",
                Bookid = null,
                ReservationType = newres.ReservationType,
                Uid = MakeUidSafe(Hdata().Website),
            };

            using (var db = new PLweb2Entities())
            using (var tx = db.Database.BeginTransaction())
            {
                try
                {
                    _ = db.RentalTemporary.Add(temp);

                    if (!EfValidationDiagnostics.PreValidateAndLog(db, "Add RentalTemporary"))
                    {
                        tx.Rollback();
                        return PrepareErrorView(newres);
                    }

                    _ = await db.SaveChangesAsync();
                }
                catch (DbEntityValidationException vex)
                {
                    EfValidationDiagnostics.LogValidation(vex, "Add RentalTemporary (Save)");
                    tx.Rollback();
                    return PrepareErrorView(newres);
                }
                catch (SqlException sqex)
                {
                    Logger.LogException(sqex, "New reservation - Add temporary (SQL)");
                    tx.Rollback();
                    ModelState.AddModelError("", "SQL error.");
                    return PrepareErrorView(newres);
                }

                temp.GuestId = temp.GuestId ?? Global.InsertOrUpdateGuest(temp);
                temp.Bookid = await BookingService.UpsertBookFromTemporaryAsync(temp, Global.currentMedia, null, db);
                db.Entry(temp).State = EntityState.Modified;

                if (!EfValidationDiagnostics.PreValidateAndLog(db, "Edit RentalTemporary"))
                {
                    tx.Rollback();
                    return PrepareErrorView(newres);
                }

                _ = await db.SaveChangesAsync();
                tx.Commit();

                // Keep db alive for PreparePayments call (Payments expects a context)
                await Payments.PreparePayments(db, newres, temp);
            }

            return await FinishRequest(temp);
        }

        // Called only by successful form submissions. The redirected GET is read-only.
        private async Task<ActionResult> FinishRequest(RentalTemporary temp)
        {
            if (temp.PaymentId == 1)
            {
                return await CardPayment(temp);
            }

            using (var db = new PLweb2Entities())
            {
                await ActivatePayments(db, temp.Id);
            }
            NotifyConfirmation(temp);
            return RedirectToAction("Confirmed", new { tempid = temp.Id });
        }

        private static async Task ActivatePayments(PLweb2Entities db, int tempId)
        {
            var rows = await db.RentalPaymentData.Where(x => x.TempId == tempId).ToListAsync();
            foreach (var row in rows)
            {
                row.IsActive = true;
            }
            await db.SaveChangesAsync();
        }

        private static void NotifyConfirmation(RentalTemporary temp)
        {
            if (temp.ReservationType == "reservation")
            {
                var bookId = temp.Bookid;
                BackgroundJobs.Enqueue(() => Emails.StatusChanged(bookId), "Emails.StatusChangedById");
                BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
            }
            else if (temp.ReservationType == "service")
            {
                Emails.ServicePaymentBalance(temp.Id);
            }
        }

        public static ReserveAction ParseReserveAction(string actn)
        {
            if (string.IsNullOrEmpty(actn))
            {
                return ReserveAction.Confirm;
            }

            var s = actn.Trim().ToLowerInvariant();

            switch (s)
            {
                case "balance": return ReserveAction.Balance;
                case "confirm": return ReserveAction.Confirm;
                case "confirmservice": return ReserveAction.ConfirmService;
                default: return ReserveAction.Confirm;
            }
        }

        public ActionResult Reserve(int? id, string actn, string message)
        {
            var hId = Hdata().HouseId;
            using (var db = new PLweb2Entities())
            {
                var tempRes = db.RentalTemporary.AsNoTracking()
                    .SingleOrDefault(x => x.HouseId == hId && x.Id == id);
                if (tempRes == null)
                {
                    return RedirectToAction("Book", "Home");
                }

                return ReserveView(db, tempRes, ParseReserveAction(actn), message);
            }
        }

        private ActionResult ReserveView(PLweb2Entities db, RentalTemporary tempRes, ReserveAction action, string message)
        {
            var payments = db.RentalPaymentData.AsNoTracking()
                .Where(x => x.TempId == tempRes.Id && (!x.Paid.HasValue || x.Paid == 0))
                .ToList();
            if (action == ReserveAction.ConfirmService)
            {
                ViewData["services"] = db.RentalServices.AsNoTracking()
                    .Include(x => x.RentalServiceList)
                    .Where(x => x.House == tempRes.HouseId && x.BookId == tempRes.Bookid && x.Active && x.StatusId != 3)
                    .ToList();
            }
            ViewData["payments"] = payments;
            ViewBag.Message = message;
            ViewBag.PaymentId = SelectLists.ValidPayments(tempRes.PaymentId);
            ViewBag.CountryId = SelectLists.GetCountries(tempRes.CountryId);
            ViewBag.HouseId = tempRes.HouseId;
            ViewBag.Title = action == ReserveAction.Balance ? Resources.Resources.BalanceTitle
                : action == ReserveAction.ConfirmService ? Resources.Resources.ConfirmServicesTitle
                : Resources.Resources.ConfirmConfirmTitle;
            ViewBag.ActionToRender = action;
            return View("Reserve", tempRes);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Confirm(RentalTemporary tempRes)
        {
            using (var db = new PLweb2Entities())
            {
                var houseId = Hdata().HouseId;
                var rtemp = await db.RentalTemporary.SingleOrDefaultAsync(x => x.Id == tempRes.Id && x.HouseId == houseId);
                if (rtemp == null)
                {
                    return RedirectToAction("Book", "Home");
                }
                tempRes.HouseId = houseId;
                tempRes.Bookid = rtemp.Bookid;

                // Manual validation (replaces FluentValidation)
                ValidateRentalTemporary(tempRes);

                if (!ModelState.IsValid)
                {
                    return ReserveView(db, rtemp, ReserveAction.Confirm, Resources.Resources.ConfirmInvalidData);
                }

                tempRes.Bookid = await BookingService.UpsertBookFromTemporaryAsync(tempRes, Global.currentMedia, null, db);
                db.Entry(rtemp).CurrentValues.SetValues(tempRes);
                await db.SaveChangesAsync();
                await Payments.PreparePayments(db, null, rtemp);
                return await FinishRequest(rtemp);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Balance(RentalTemporary tempRes)
        {
            using (var db = new PLweb2Entities())
            {
                var houseId = Hdata().HouseId;
                var rtemp = await db.RentalTemporary.SingleOrDefaultAsync(x => x.Id == tempRes.Id && x.HouseId == houseId);
                if (rtemp == null)
                {
                    return RedirectToAction("Book", "Home");
                }
                tempRes.HouseId = houseId;
                tempRes.Bookid = rtemp.Bookid;
                if (!ModelState.IsValid)
                {
                    return ReserveView(db, rtemp, ReserveAction.Balance, Resources.Resources.ConfirmInvalidData);
                }

                tempRes.Bookid = await BookingService.UpsertBookFromTemporaryAsync(tempRes, Global.currentMedia, null, db);
                db.Entry(rtemp).CurrentValues.SetValues(tempRes);
                await db.SaveChangesAsync();
                await Payments.PreparePayments(db, null, rtemp);

                if (tempRes.PaymentId != 1)
                {
                    var pd = db.RentalPaymentData.AsNoTracking().FirstOrDefault(x => x.TempId == tempRes.Id && x.Counter == 2 && (!x.Paid.HasValue || x.Paid == 0));
                    if (pd != null)
                    {
                        Emails.TransferReminder(pd);
                    }
                }
                return await FinishRequest(rtemp);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ConfirmService(RentalTemporary rentalTemporary)
        {
            using (var db = new PLweb2Entities())
            {
                var houseId = Hdata().HouseId;
                var rtemp = await db.RentalTemporary.SingleOrDefaultAsync(x => x.Id == rentalTemporary.Id && x.HouseId == houseId);
                if (rtemp == null)
                {
                    return RedirectToAction("Book", "Home");
                }
                rentalTemporary.HouseId = houseId;
                rentalTemporary.Bookid = rtemp.Bookid;
                if (!ModelState.IsValid)
                {
                    return ReserveView(db, rtemp, ReserveAction.ConfirmService, Resources.Resources.ConfirmInvalidData);
                }

                db.Entry(rtemp).CurrentValues.SetValues(rentalTemporary);
                _ = await db.SaveChangesAsync();

                var rs = db.RentalServices.Where(x => x.House == houseId && x.Refer == rentalTemporary.Id).ToList();
                if (rs.Any())
                {
                    rs.ForEach(r => r.PaymentId = rentalTemporary.PaymentId);
                    _ = await db.SaveChangesAsync();
                }

                await Payments.PreparePayments(db, null, rtemp);
                return await FinishRequest(rtemp);
            }
        }

        [HttpGet]
        public ActionResult Confirmed(int? tempid)
        {
            var house = Hdata();
            using (var db = new PLweb2Entities())
            {
                var temp = db.RentalTemporary.AsNoTracking()
                    .SingleOrDefault(x => x.Id == tempid && x.HouseId == house.HouseId);
                if (temp == null)
                {
                    return RedirectToAction("Book", "Home");
                }

                var message = string.Format(Resources.Resources.ConfirmedContent, temp.GuestName, house.Name);
                switch (temp.ReservationType)
                {
                    case "reservation":
                        var newbook = db.RentalBookTemp.AsNoTracking().SingleOrDefault(x => x.Id == temp.Bookid && x.HouseId == house.HouseId);
                        if (newbook == null)
                        {
                            return RedirectToAction("Book", "Home");
                        }

                        message = newbook.StatusId > 1
                            ? message + string.Format(Resources.Resources.ConfirmedContent1, temp.StartDate.ToString("dddd, dd/MM/yyyy")) + string.Format(Resources.Resources.ConfirmedContent2, temp.Email)
                            : message + string.Format(Resources.Resources.ConfirmedContent11) + string.Format(Resources.Resources.ConfirmedContent2, temp.Email);

                        break;

                    case "service":
                        message = (temp.Paid == temp.Amount)
                            ? message + string.Format(Resources.Resources.ConfirmedContent1, temp.StartDate.ToString("dddd, dd/MM/yyyy")) + string.Format(Resources.Resources.ConfirmedContent2, temp.Email)
                            : message + string.Format(Resources.Resources.ConfirmedContent11) + string.Format(Resources.Resources.ConfirmedContent2, temp.Email);
                        break;
                    default:
                        break;
                }

                ViewBag.message = message;
                ViewBag.Title = Resources.Resources.ConfirmedTitle;
                return View(temp.Id);
            }
        }

        private async Task<ActionResult> CardPayment(RentalTemporary temp)
        {
            if (temp == null)
            {
                return RedirectToAction("Book", "Home");
            }

            var cardData = await CardData(temp);
            if (string.IsNullOrWhiteSpace(cardData.OrderId) || cardData.OrderId.Length < 10)
            {
                return RedirectToAction("WrongToken", new { id = temp.Id });
            }

            using (var db = new PLweb2Entities())
            {
                var rows = db.RentalPaymentData.Where(x => x.TempId == temp.Id).ToList();
                rows.ForEach(f => f.OrderId = cardData.OrderId);
                _ = await db.SaveChangesAsync();

                var _lang = Global.GetGuestLanguage(temp);
                var sent = new RentalCardSentData
                {
                    lang = _lang,
                    payerEmail = temp.Email,
                    status = "",
                    Orderid = cardData.OrderId,
                    orderAmount = cardData.Amount,
                    HouseId = temp.HouseId,
                    mid = cardData.Mid,
                    rid = temp.Id,
                    paymentRef = cardData.PaymnentId.ToString(),
                    orderDesc = temp.Id.ToString() + "-" + temp.ReservationType,
                };
                try
                {
                    _ = db.RentalCardSentData.Add(sent);
                    _ = await db.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "CardPayment - Add RentalCardSentData");
                    return RedirectToAction("WrongToken");
                }
            }

            try { return Redirect(cardData.PathUrl); }
            catch (Exception ex)
            {
                Logger.LogException(ex, "CardPayment - Redirect to cardData path");
                return RedirectToRoute("");
            }
        }

        private async Task<CardDatas> CardData(RentalTemporary temp)
        {
            using (var db = new PLweb2Entities())
            {
                var paydata = await db.RentalPaymentData
                    .Where(x => x.PaymentDate <= DateTime.Now && x.TempId == temp.Id && (!x.Paid.HasValue || x.Paid == 0))
                    .OrderBy(x => x.Counter)
                    .FirstOrDefaultAsync();

                if (paydata == null)
                {
                    return new CardDatas { Amount = 0, PaymnentId = 1, OrderId = "", Mid = VivaPayments.Viva().mid.Trim(), PathUrl = "" };
                }

                var orderId = await VivaPayments.VivaOrderId(db, paydata, temp);

                return new CardDatas
                {
                    Amount = paydata.Amount,
                    PaymnentId = paydata.Id,
                    OrderId = orderId?.Trim() ?? "",
                    Mid = VivaPayments.Viva().mid.Trim(),
                    PathUrl = VivaPayments.Viva().cancelUrl + (long.TryParse(orderId, out var code) ? code : 0L),
                };
            }
        }

        [HttpGet]
        public async Task<ActionResult> CardSuccess(string t, long? s, string lang, int? eventId, int? eci)
        {
            if (!s.HasValue || s <= 0)
            {
                return RedirectToAction("WrongToken");
            }

            var orderId = s.Value.ToString();
            var houseId = Hdata().HouseId;
            using (var db = new PLweb2Entities())
            {
                RentalTemporary temp;
                try
                {
                    // Record the response and the payment together. A replay only displays the result.
                    using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                    {
                        var sent = await db.RentalCardSentData.AsNoTracking()
                            .SingleOrDefaultAsync(x => x.HouseId == houseId && x.Orderid == orderId);
                        if (sent == null || !int.TryParse(sent.paymentRef, out var paymentRefId))
                        {
                            return RedirectToAction("WrongToken");
                        }

                        temp = await db.RentalTemporary.SingleOrDefaultAsync(x => x.Id == sent.rid && x.HouseId == houseId);
                        var payment = await db.RentalPaymentData
                            .SingleOrDefaultAsync(x => x.Id == paymentRefId && x.TempId == sent.rid);
                        if (temp == null || payment == null)
                        {
                            return RedirectToAction("WrongToken");
                        }

                        if (await db.RentalCardResponseData.AnyAsync(x => x.HouseId == houseId &&
                            x.orderid == orderId && x.status == "CAPTURED"))
                        {
                            return RedirectToAction("Confirmed", new { tempid = temp.Id });
                        }

                        db.RentalCardResponseData.Add(CardResponse(sent, "CAPTURED", t, eventId, eci));
                        await Payments.PaymentSuccess(db, payment);
                        await ActivatePayments(db, temp.Id);
                        tx.Commit();
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "CardSuccess");
                    return RedirectToAction("WrongToken");
                }

                NotifyConfirmation(temp);
                return RedirectToAction("Confirmed", new { tempid = temp.Id });
            }
        }

        private RentalCardResponseData CardResponse(RentalCardSentData sent, string status, string digest, int? eventId, int? eci)
        {
            return new RentalCardResponseData
            {
                orderid = sent.Orderid,
                orderAmount = sent.orderAmount,
                paymentTotal = status == "CAPTURED" ? sent.orderAmount : 0m,
                mid = sent.mid,
                HouseId = sent.HouseId,
                status = status,
                digest = digest,
                paymentRef = sent.paymentRef,
                txId = eventId?.ToString() ?? "",
                rid = eci ?? 0,
                message = Request?.Url?.OriginalString ?? ""
            };
        }

        public ActionResult CardFailure(string t, long? s, string lang, int? eventId, int? eci, int? cancel)
        {
            if (!s.HasValue || s <= 0)
            {
                return RedirectToAction("WrongToken");
            }

            var orderId = s.Value.ToString();
            var houseId = Hdata().HouseId;
            var status = cancel == 1 ? "CANCELED" : "FAILED";
            var eventKey = eventId?.ToString() ?? "";
            using (var db = new PLweb2Entities())
            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                var sent = db.RentalCardSentData.AsNoTracking()
                    .SingleOrDefault(x => x.HouseId == houseId && x.Orderid == orderId);
                if (sent == null || !db.RentalTemporary.Any(x => x.Id == sent.rid && x.HouseId == houseId))
                {
                    return RedirectToAction("WrongToken");
                }

                var response = db.RentalCardResponseData.FirstOrDefault(x => x.HouseId == houseId &&
                    x.orderid == orderId && x.status == status && x.txId == eventKey);
                if (response == null)
                {
                    response = db.RentalCardResponseData.Add(CardResponse(sent, status, t, eventId, eci));
                    db.SaveChanges();
                }
                tx.Commit();
                return RedirectToAction("CardResult", new { id = response.id, orderId });
            }
        }

        [HttpGet]
        public ActionResult CardResult(int id, string orderId)
        {
            var houseId = Hdata().HouseId;
            using (var db = new PLweb2Entities())
            {
                if (string.IsNullOrWhiteSpace(orderId)) return RedirectToAction("WrongToken");
                var result = (from response in db.RentalCardResponseData.AsNoTracking()
                              join sent in db.RentalCardSentData on response.orderid equals sent.Orderid
                              join temp in db.RentalTemporary on sent.rid equals temp.Id
                              where response.id == id && response.orderid == orderId
                                 && response.HouseId == houseId && sent.HouseId == houseId
                                 && temp.HouseId == houseId && (response.status == "CANCELED" || response.status == "FAILED")
                              select new { response.status, Reservation = temp }).SingleOrDefault();
                if (result == null)
                {
                    return RedirectToAction("WrongToken");
                }

                var canceled = result.status == "CANCELED";
                ViewBag.Title = canceled ? Resources.Resources.CardLinkCancelTitle : Resources.Resources.CardLinkFailTitle;
                ViewBag.messg = canceled ? Resources.Resources.CardLinkFail2 : Resources.Resources.CardLinkFail1;
                return View("CardFailure", result.Reservation);
            }
        }

        public ActionResult WrongToken(int? id)
        {
            var txt = Resources.Resources.WrongTokenText;
            using (var db = new PLweb2Entities())
            {
                if (id != null && db.RentalTemporary.Find(id) != null)
                {
                    txt = string.Format(Resources.Resources.WrongTokenText1, "/Reservation/Reserve?id=" + id + "&actn=confirm");
                }
            }

            ViewBag.Text = txt;
            ViewBag.Title = Resources.Resources.WrongTokenTitle;
            return View();
        }

        public ActionResult Reviews(int? id, string pass)
        {
            var hId = Hdata().HouseId;
            using (var db = new PLweb2Entities())
            {
                if (id == null || !db.RentalBookTemp.AsNoTracking().Any(x => x.Id == id && x.HouseId == hId) || pass != Hdata().Website)
                {
                    return RedirectToRoute("");
                }

                var book = db.RentalBookTemp.Find(id);
                var revs = db.RentalReviews.AsNoTracking().FirstOrDefault(x => x.HouseId == hId && x.BookId == id)
                                  ?? new RentalReviews
                                  {
                                      Rating = "5",
                                      GuestId = book.GuestId,
                                      BookId = book.Id,
                                      HouseId = book.HouseId,
                                      GuestName = book.RentalGuest.Name,
                                      MediaId = book.MediaId,
                                      Refer = book.Refer
                                  };

                ViewBag.Mess = null;
                ViewBag.Title = Resources.Resources.ReviewsTitle;
                return View(revs);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Reviews(RentalReviews reviews)
        {
            using (var db = new PLweb2Entities())
            {
                if (!ModelState.IsValid)
                {
                    ViewBag.Title = Resources.Resources.ReviewsTitle;
                    return View(reviews);
                }

                if (reviews.ReviewId > 0)
                {
                    var rev = db.RentalReviews.Find(reviews.ReviewId);
                    rev.ComDate = reviews.ComDate;
                    rev.Comment = reviews.Comment;
                    rev.Rating = reviews.Rating;
                    db.Entry(rev).State = EntityState.Modified;
                }
                else
                {
                    reviews.Active = true;
                    reviews.GuestName = db.RentalGuest.Find(reviews.GuestId).Name;
                    reviews.ComDate = DateTime.Now;
                    _ = db.RentalReviews.Add(reviews);
                }
                _ = db.SaveChanges();

                return RedirectToAction("SuccessMessage", "Base", new
                {
                    messtitle = Resources.Resources.SuccessReviewTitle,
                    messtext = string.Format(Resources.Resources.SuccessReviewText, Hdata().Name)
                });
            }
        }

        [HttpGet]
        public JsonResult LangCheck(int country)
        {
            // use current UI culture 2-letter code
            var curSeo = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            using (var db = new PLweb2Entities())
            {
                var rlang = db.RentalLanguage.AsNoTracking().FirstOrDefault(x => x.UniqueSeoCode == curSeo && x.Active);
                var userLangId = db.RentalCountry.Find(country)?.LanguageId ?? 0;

                if (rlang != null && rlang.Id != userLangId && userLangId > 0)
                {
                    var userLang = db.RentalLanguage.AsNoTracking().FirstOrDefault(x => x.Id == userLangId);
                    return Json(new
                    {
                        UserLanguage = userLang?.Name ?? "",
                        ReservationLanguage = rlang.Name,
                        Message = string.Format(Resources.Resources.LanguageMessage, rlang.Name, userLang?.Name ?? ""),
                        UserSeo = userLang?.UniqueSeoCode ?? ""
                    }, JsonRequestBehavior.AllowGet);
                }
            }
            return Json(new { UserLanguage = "", ReservationLanguage = "", Message = "" }, JsonRequestBehavior.AllowGet);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult RepeaterCheck(string email)
        {
            var data = new RentalGuest();
            if (ModelState.IsValid && !string.IsNullOrWhiteSpace(email))
            {
                using (var db = new PLweb2Entities())
                {
                    data = db.RentalGuest.AsNoTracking()
                        .Where(x => x.Email == email || x.Email2 == email)
                        .OrderByDescending(o => o.GuestId)
                        .FirstOrDefault() ?? new RentalGuest();
                }
            }
            return Json(new { Gname = data.Name, Gphone = data.tel1, Gid = data.GuestId, Gcou = data.CountryId }, JsonRequestBehavior.AllowGet);
        }

        private static string MakeUidSafe(string website)
        {
            var guid = Guid.NewGuid().ToString("N");
            var host = "";
            try
            {
                if (!string.IsNullOrWhiteSpace(website))
                {
                    var s = website.Trim();
                    if (!s.Contains("://"))
                    {
                        s = "https://" + s;
                    }

                    host = "@" + new Uri(s).Host;
                }
            }
            catch { host = ""; }
            var uid = guid + host;
            return uid.Length > 64 ? uid.Substring(0, 64) : uid;
        }

        private ActionResult PrepareErrorView(NewReservation newres)
        {
            ViewBag.Message = Resources.Resources.ConfirmInvalidData;
            ViewBag.PaymentId = SelectLists.ValidPayments(newres.PaymentId);
            ViewBag.CountryId = SelectLists.GetCountries(newres.CountryId);
            ViewBag.Title = Resources.Resources.NewReservationTitle;
            return View(newres);
        }

        // ---- Manual validation helpers (replaces FluentValidation usage) ----
        private void ValidateNewReservation(NewReservation model)
        {
            if (model == null) return;

            var children = model.Children ?? 0;
            if (children > 0)
            {
                // Person must be greater than Children
                if (model.Person <= children)
                {
                    ModelState.AddModelError(nameof(model.Person), Resources.Resources.PersonExceed);
                }

                // Children must be less than Person
                if (children >= model.Person)
                {
                    ModelState.AddModelError(nameof(model.Children), Resources.Resources.Unaccompanied);
                }
            }
        }

        private void ValidateRentalTemporary(RentalTemporary model)
        {
            if (model == null) return;

            var children = model.Children ?? 0;
            if (children > 0)
            {
                if (model.Person <= children)
                {
                    ModelState.AddModelError(nameof(model.Person), Resources.Resources.PersonExceed);
                }

                if (children >= model.Person)
                {
                    ModelState.AddModelError(nameof(model.Children), Resources.Resources.Unaccompanied);
                }
            }
        }
    }
}