using System;
using System.Data.Entity;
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
        public async Task<ActionResult> New(NewReservation newres, string submission)
        {
            if (!CheckoutSubmission.Consume(Session, submission)) return PaymentReview();
            if (newres == null || !Payments.ValidMethod(newres.PaymentId)) return new HttpStatusCodeResult(400);
            newres.HouseId = Hdata().HouseId;
            newres.ReservationType = "reservation";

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
                if (status != "available" || quote == null ||
                    Math.Round(quote.Amount, 2) != Math.Round(newres.Amount, 2) ||
                    quote.IsRecurring != newres.IsRecurring)
                {
                    ModelState.AddModelError("", Resources.Resources.ConfirmInvalidData);
                    return PrepareErrorView(newres);
                }

                newres.Amount = quote.Amount;
                newres.Nights = quote.Nights;
                newres.PaymentDate = quote.PaymentDate;
                newres.RecurringAdvance = quote.RecurringAdvance;
                newres.RecurringBalance = quote.RecurringBalance;
            }

            if (Global.LayoutVersion <= 1) Payments.SetQuote(newres);
            if (newres.Amount <= 0m || (newres.AcceptRecurring && !newres.IsRecurring))
                return PrepareErrorView(newres);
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

            try
            {
                await BookingService.CreateGuestStay(temp, newres, Global.currentMedia);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Create reservation");
                ModelState.AddModelError("", Resources.Resources.ConfirmInvalidData);
                return PrepareErrorView(newres);
            }

            return await FinishRequest(temp);
        }

        // All local changes have committed before we contact Viva or schedule notifications.
        private async Task<ActionResult> FinishRequest(RentalTemporary temp)
        {
            if (temp.PaymentId == Payments.Card)
            {
                try { return await CardPayment(temp); }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Create card order");
                    return RedirectToAction("WrongToken", new { id = temp.Id });
                }
            }

            NotifyConfirmation(temp);
            return RedirectToAction("Confirmed", new { tempid = temp.Id });
        }

        private static void NotifyConfirmation(RentalTemporary temp)
        {
            try
            {
                QueueConfirmation(temp);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Notification after commit for request " + temp.Id);
            }
        }

        private static void QueueConfirmation(RentalTemporary temp)
        {
            var id = temp.Id;
            if (temp.ReservationType == "service")
            {
                if (Payments.IsSettled(temp))
                    BackgroundJobs.Enqueue(() => Emails.ServicePaymentBalance(id), "Emails.ServicePaymentBalance");
                else if (temp.PaymentId == Payments.Transfer)
                    BackgroundJobs.Enqueue(() => Emails.ServiceBankTransfer(id), "Emails.ServiceBankTransfer");
                return;
            }

            var bookId = temp.Bookid;
            BackgroundJobs.Enqueue(() => Emails.StatusChanged(bookId), "Emails.StatusChangedById");
            BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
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
                if (tempRes == null || tempRes.GuestId == BookingService.CalendarGuest || !MatchesPurpose(tempRes, ParseReserveAction(actn)))
                {
                    return RedirectToAction("Book", "Home");
                }

                return ReserveView(db, tempRes, ParseReserveAction(actn), message);
            }
        }

        private ActionResult ReserveView(PLweb2Entities db, RentalTemporary tempRes, ReserveAction action, string message)
        {
            var payments = Payments.Pending(db, tempRes.HouseId).AsNoTracking()
                .Where(x => x.TempId == tempRes.Id).ToList();
            if (action == ReserveAction.ConfirmService)
            {
                ViewData["services"] = db.RentalServices.AsNoTracking()
                    .Include(x => x.RentalServiceList)
                    .Where(x => x.House == tempRes.HouseId && x.BookId == tempRes.Bookid && x.Refer == tempRes.Id && x.Active && x.StatusId != 3)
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

        private static bool MatchesPurpose(RentalTemporary temp, ReserveAction action)
        {
            return temp.ReservationType == (action == ReserveAction.ConfirmService ? "service" : "reservation");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public Task<ActionResult> Confirm(RentalTemporary tempRes, string submission)
        {
            return SubmitExisting(tempRes, ReserveAction.Confirm, submission);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public Task<ActionResult> Balance(RentalTemporary tempRes, string submission)
        {
            return SubmitExisting(tempRes, ReserveAction.Balance, submission);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public Task<ActionResult> ConfirmService(RentalTemporary rentalTemporary, string submission)
        {
            return SubmitExisting(rentalTemporary, ReserveAction.ConfirmService, submission);
        }

        private async Task<ActionResult> SubmitExisting(RentalTemporary input, ReserveAction action, string submission)
        {
            try
            {
                return await ProcessExisting(input, action, submission);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Submit reservation or service");
                return PaymentReview();
            }
        }

        private async Task<ActionResult> ProcessExisting(RentalTemporary input, ReserveAction action, string submission)
        {
            if (!CheckoutSubmission.Consume(Session, submission)) return PaymentReview();
            if (input == null || !Payments.ValidMethod(input.PaymentId)) return new HttpStatusCodeResult(400);

            var houseId = Hdata().HouseId;
            RentalTemporary temp;
            RentalPaymentData reminder = null;
            using (var db = new PLweb2Entities())
            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                temp = await Payments.LockCheckout(db, houseId, input.Id);
                if (temp == null || temp.GuestId == BookingService.CalendarGuest || !MatchesPurpose(temp, action)) return HttpNotFound();
                if (action == ReserveAction.Confirm) ValidateRentalTemporary(input);
                if (!ModelState.IsValid)
                    return ReserveView(db, temp, action, Resources.Resources.ConfirmInvalidData);
                if (!Payments.ValidAmounts(temp.Amount, temp.Paid)) return PaymentReview();
                if (Payments.IsSettled(temp))
                    return RedirectToAction("Confirmed", new { tempid = temp.Id });

                // Only fields actually editable in this form may override stored values.
                var alreadyRequested = await Payments.TransferRequested(db, temp, input.PaymentId);
                temp.PaymentId = input.PaymentId;
                if (action == ReserveAction.ConfirmService)
                {
                    var items = await Payments.ServiceItems(db, temp);
                    foreach (var item in items.Where(x => x.StatusId != 3))
                        item.PaymentId = temp.PaymentId;
                    await Payments.PrepareCheckout(db, temp, null);
                }
                else
                {
                    if (action == ReserveAction.Confirm)
                    {
                        temp.GuestName = input.GuestName;
                        temp.Email = input.Email;
                        temp.tel = PhoneSanitizer.SanitizeToDbLength(input.tel, 14);
                        temp.Person = input.Person;
                        temp.Children = input.Children;
                        temp.Adults = (short)(input.Person - (input.Children ?? 0));
                        temp.CountryId = input.CountryId;
                    }
                    await BookingService.PrepareStay(db, temp, action == ReserveAction.Confirm);
                }

                if (alreadyRequested)
                {
                    tx.Commit();
                    return RedirectToAction("Confirmed", new { tempid = temp.Id });
                }

                if (action == ReserveAction.Balance && temp.PaymentId == Payments.Transfer)
                    reminder = await Payments.Pending(db, houseId).AsNoTracking()
                        .FirstOrDefaultAsync(x => x.TempId == temp.Id && x.Counter == 2);
                tx.Commit();
            }
            if (reminder != null)
            {
                try { BackgroundJobs.Enqueue(() => Emails.TransferReminder(reminder), "Emails.TransferReminder"); }
                catch (Exception ex) { Logger.LogException(ex, "Schedule transfer reminder for " + temp.Id); }
            }
            return await FinishRequest(temp);
        }

        [HttpGet]
        public ActionResult Confirmed(int? tempid)
        {
            var house = Hdata();
            using (var db = new PLweb2Entities())
            {
                var temp = db.RentalTemporary.AsNoTracking()
                    .SingleOrDefault(x => x.Id == tempid && x.HouseId == house.HouseId);
                if (temp == null || temp.GuestId == BookingService.CalendarGuest)
                    return RedirectToAction("Book", "Home");

                var message = string.Format(Resources.Resources.ConfirmedContent, HttpUtility.HtmlEncode(temp.GuestName), HttpUtility.HtmlEncode(house.Name));
                bool confirmed;
                bool notified;
                if (temp.ReservationType == "reservation")
                {
                    var book = db.RentalBookTemp.AsNoTracking().SingleOrDefault(x =>
                        x.Id == temp.Bookid && x.HouseId == house.HouseId);
                    if (book == null || book.Canceled) return RedirectToAction("Book", "Home");
                    confirmed = book.Confirmed;
                    notified = book.EmlSent == book.StatusId;
                }
                else if (temp.ReservationType == "service")
                {
                    confirmed = Payments.IsSettled(temp);
                    notified = confirmed && db.RentalServices.AsNoTracking().Any(x =>
                        x.House == house.HouseId && x.Refer == temp.Id && x.BookId == temp.Bookid && x.EmlSent == 3);
                }
                else return RedirectToAction("Book", "Home");

                message += confirmed
                    ? string.Format(Resources.Resources.ConfirmedContent1, temp.StartDate.ToString("dddd, dd/MM/yyyy"))
                    : Resources.Resources.ConfirmedContent11;
                if (notified)
                    message += string.Format(Resources.Resources.ConfirmedContent2, HttpUtility.HtmlEncode(temp.Email));

                ViewBag.message = message;
                ViewBag.Title = Resources.Resources.ConfirmedTitle;
                return View(temp.Id);
            }
        }

        private async Task<ActionResult> CardPayment(RentalTemporary temp)
        {
            var settings = VivaPayments.Viva();
            if (settings == null || settings.HouseId != temp.HouseId || string.IsNullOrWhiteSpace(settings.mid))
                return PaymentReview();

            RentalPaymentData due;
            string order;
            using (var db = new PLweb2Entities())
            {
                due = await Payments.NextCardPayment(db, temp);
                if (due == null) return PaymentReview();
                order = (await VivaPayments.VivaOrderId(db, due, temp, settings))?.Trim();
            }
            long code;
            if (!long.TryParse(order, out code) || code <= 0 || order.Length < 10)
                return RedirectToAction("WrongToken", new { id = temp.Id });

            // Do not hold SQL locks during HTTP calls. Recheck the instalment before redirecting.
            var language = Global.GetGuestLanguage(temp);
            using (var db = new PLweb2Entities())
            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                if (!await Payments.AssignOrder(db, temp, due, order)) return PaymentReview();
                db.RentalCardSentData.Add(new RentalCardSentData
                {
                    lang = language, payerEmail = temp.Email, status = "", Orderid = order,
                    orderAmount = due.Amount, currency = VivaPayments.Euro, HouseId = temp.HouseId,
                    mid = settings.mid.Trim(), rid = temp.Id, paymentRef = due.Id.ToString(),
                    orderDesc = temp.Id + "-" + temp.ReservationType
                });
                await db.SaveChangesAsync();
                tx.Commit();
            }
            return Redirect(settings.cancelUrl + order);
        }

        private ActionResult PaymentReview()
        {
            ViewBag.Title = Resources.Resources.PaymentReviewTitle;
            ViewBag.Text = Resources.Resources.PaymentReviewText;
            return View("WrongToken");
        }

        [HttpGet]
        public async Task<ActionResult> CardSuccess(string t, long? s, string lang, int? eventId, int? eci)
        {
            Guid transactionId;
            if (!s.HasValue || s <= 0 || !Guid.TryParse(t, out transactionId) || transactionId == Guid.Empty)
                return PaymentReview();

            t = transactionId.ToString("D");
            var orderId = s.Value.ToString();
            var houseId = Hdata().HouseId;
            RentalTemporary temp;
            try
            {
                RentalCardSentData sent;
                int paymentId;
                using (var db = new PLweb2Entities())
                {
                    sent = await db.RentalCardSentData.AsNoTracking()
                        .SingleOrDefaultAsync(x => x.HouseId == houseId && x.Orderid == orderId);
                    if (sent == null || !int.TryParse(sent.paymentRef, out paymentId)) return PaymentReview();
                    if (await db.RentalCardResponseData.AnyAsync(x => x.HouseId == houseId &&
                        x.orderid == orderId && x.status == "CAPTURED" && x.digest == t))
                        return RedirectToAction("Confirmed", new { tempid = sent.rid });
                }

                if (!await VivaPayments.VerifyTransactionAsync(sent, transactionId))
                {
                    Logger.Log("CardSuccess", "Viva could not confirm order " + orderId);
                    return PaymentReview();
                }

                using (var db = new PLweb2Entities())
                using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    temp = await Payments.LockCheckout(db, houseId, sent.rid);
                    if (temp == null) return PaymentReview();
                    var captured = await db.RentalCardResponseData.AsNoTracking().SingleOrDefaultAsync(x =>
                        x.HouseId == houseId && x.orderid == orderId && x.status == "CAPTURED");
                    if (captured != null)
                    {
                        if (!String.Equals(captured.digest, t, StringComparison.OrdinalIgnoreCase)) return PaymentReview();
                        return RedirectToAction("Confirmed", new { tempid = temp.Id });
                    }

                    await Payments.RecordCardPayment(db, temp, paymentId, sent);
                    db.RentalCardResponseData.Add(CardResponse(sent, "CAPTURED", t, eventId, eci));
                    await db.SaveChangesAsync();
                    tx.Commit();
                }
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "CardSuccess for order " + orderId);
                return PaymentReview();
            }

            NotifyConfirmation(temp);
            return RedirectToAction("Confirmed", new { tempid = temp.Id });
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
                currency = VivaPayments.Euro
            };
        }

        [HttpGet]
        public async Task<ActionResult> CardFailure(string t, long? s, string lang, int? eventId, int? eci, int? cancel)
        {
            if (!s.HasValue || s <= 0 || (t != null && t.Length > 128))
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
                var sent = await db.RentalCardSentData.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.HouseId == houseId && x.Orderid == orderId);
                if (sent == null || await Payments.LockCheckout(db, houseId, sent.rid) == null)
                    return RedirectToAction("WrongToken");
                if (db.RentalCardResponseData.Any(x => x.HouseId == houseId &&
                    x.orderid == orderId && x.status == "CAPTURED"))
                    return RedirectToAction("Confirmed", new { tempid = sent.rid });

                var response = db.RentalCardResponseData.FirstOrDefault(x => x.HouseId == houseId &&
                    x.orderid == orderId && x.status == status && x.txId == eventKey);
                if (response == null)
                {
                    response = db.RentalCardResponseData.Add(CardResponse(sent, status, t, eventId, eci));
                    await db.SaveChangesAsync();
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

                if (db.RentalCardResponseData.Any(x => x.HouseId == houseId &&
                    x.orderid == orderId && x.status == "CAPTURED"))
                    return RedirectToAction("Confirmed", new { tempid = result.Reservation.Id });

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
                var houseId = Hdata().HouseId;
                var temp = db.RentalTemporary.AsNoTracking().SingleOrDefault(x => x.Id == id && x.HouseId == houseId);
                if (temp != null)
                {
                    var action = temp.ReservationType == "service" ? "confirmservice" : "confirm";
                    txt = string.Format(Resources.Resources.WrongTokenText1, Url.Action("Reserve", new { id, actn = action }));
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