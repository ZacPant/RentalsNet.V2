using System;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Web;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public class Emails
    {
        private static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        private static string GoogleLink()
        {
            try
            {
                var third = Global.ThirdParty();
                var goo = third?.FirstOrDefault(x => x.Partner == "GOOGLE")?.confirmUrl;
                return goo ?? "";
            }
            catch { return ""; }
        }

        private static void ChooseLanguage(PLweb2Entities db, int guestId)
        {
            try
            {
                var langId = db.RentalGuest.AsNoTracking().Where(g => g.GuestId == guestId)
                               .Select(g => g.Language).FirstOrDefault();
                var seo = db.RentalLanguage.AsNoTracking()
                               .Where(l => l.Id == langId).Select(l => l.UniqueSeoCode)
                               .FirstOrDefault() ?? "en";

                var cul = new CultureInfo(seo);
                System.Threading.Thread.CurrentThread.CurrentCulture = cul;
                System.Threading.Thread.CurrentThread.CurrentUICulture = cul;
            }
            catch
            {
                var cul = new CultureInfo("en");
                System.Threading.Thread.CurrentThread.CurrentCulture = cul;
                System.Threading.Thread.CurrentThread.CurrentUICulture = cul;
            }
        }

        public static string BodyStart =>
                // UTF-8 για σωστή απόδοση χαρακτήρων
                "<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.0 Transitional//EN\">" +
                       "<HTML><HEAD><META http-equiv=Content-Type content=\"text/html; charset=UTF-8\">" +
                       "</HEAD><BODY><DIV><FONT face=Arial size=2>";

        public static string BodyEnd
        {
            get
            {
                var h = Hdata();
                var logoUrl = (h?.Website ?? "") + (h?.Logo ?? "");
                var web = h?.Website ?? "";
                var addr = h?.Address ?? "";
                var coord = h?.Coordinates ?? "";
                var goog = GoogleLink();

                return string.Format(
                    "<P>Best regards,<BR /><BR />Eva Castrouni<br /><A href='tel:+306932366039'>+30 6932 366039</a></P><HR />" +
                    "<DIV style='background:url({0}) no-repeat; background-size:auto 70px;height:70px;margin-left:-7px;z-index:-1'><A href='{1}' target='_blank' style='display:block;height:70px'></A></DIV>" +
                    "<P>{2}<BR /><A href='{3}' target='_blank'>{4}</A></P></FONT></DIV></BODY></HTML>",
                    logoUrl, web, addr, goog, coord
                );
            }
        }

        public static void ResendEmail(RentalBookTemp book, string actn)
        {
            if (book == null)
            {
                return;
            }

            switch (actn)
            {
                case "EmailRequest":
                    EmailRequest(book.Id, true, false);
                    break;
                case "EmailAdvance":
                    EmailAdvance(book.Id, true, false);
                    break;
                case "EmailBalance":
                    EmailBalance(book.Id, true, false);
                    break;
                case "EmailCanceled":
                    EmailCanceled(book.Id, true, false);
                    break;
                default:
                    break;
            }
        }

        public static void StatusChanged(int? id)
        {
            if (id == null)
            {
                return;
            }
            using (var db = new PLweb2Entities())
            {
                var book = db.RentalBookTemp.Find(id);
                if (book == null) return;

                var newstatus = book.StatusId;
                var statName = db.RentalStatus.AsNoTracking().Where(s => s.StatusId == newstatus).Select(s => s.Name).FirstOrDefault() ?? "";
                var accepts = db.RentalGuest.AsNoTracking().Where(g => g.GuestId == book.GuestId).Select(g => g.AcceptsEmail).FirstOrDefault();
                var logged = db.LogEmails.AsNoTracking().Any(x => x.BookId == book.Id && x.StatusId == newstatus && x.Subject == statName);

                var emailSent = book.EmlSent ?? 0;
                if (newstatus > emailSent)
                {
                    switch (newstatus)
                    {
                        case 1: EmailRequest(book.Id, accepts, logged); break;
                        case 2: EmailAdvance(book.Id, accepts, logged); break;
                        case 3: EmailBalance(book.Id, accepts, logged); break;
                        case 4: EmailCanceled(book.Id, accepts, logged); break;
                        default:
                            break;
                    }
                }
            }
        }

        private static void EmailLog(int bookId, int? statusId, int guestId, string emac, string mesg, string subj)
        {
            try
            {
                using (var db = new PLweb2Entities())
                {
                    var gname = db.RentalGuest.AsNoTracking().Where(g => g.GuestId == guestId).Select(g => g.Name).FirstOrDefault() ?? "";
                    var emlog = new LogEmails
                    {
                        BookId = bookId,
                        CreatedOnUtc = DateTime.Now,
                        GuestId = guestId,
                        StatusId = statusId ?? 0,
                        Message = mesg ?? "",
                        GuestName = gname,
                        EmailAccount = emac ?? "",
                        Subject = subj ?? ""
                    };
                    _ = db.LogEmails.Add(emlog);
                    _ = db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Emails - Add Email Log");
            }
        }


        private static void EmailRequest(int id, bool accepts, bool logged)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp
                    .Include(i => i.RentalGuest)
                    .AsNoTracking()
                    .FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                if (!logged)
                {
                    if (accepts)
                    {
                        ChooseLanguage(db, resdata.GuestId);

                        var tempId = db.RentalTemporary.AsNoTracking().Where(x => x.Bookid == id && x.HouseId == resdata.HouseId && x.ReservationType == "reservation").Select(x => x.Id).FirstOrDefault();
                        var pdata = db.RentalPaymentData.AsNoTracking().FirstOrDefault(x => x.TempId == tempId && x.Counter == 1);

                        if (pdata != null)
                        {
                            var text = pdata.IsReccuring ? string.Format(Resources.Resources.EmailRequestRecurring, resdata.RentalGuest.Name, resdata.StartDate, resdata.EndDate, resdata.Amount, pdata.Amount) +
                                       string.Format(Resources.Resources.BankTransferData)
                                : string.Format(Resources.Resources.EmailRequest, resdata.RentalGuest.Name, resdata.StartDate, resdata.EndDate, resdata.Amount) +
                                       string.Format(Resources.Resources.BankTransferData);
                            var body = $"{BodyStart}{text}{BodyEnd}";
                            var subj = string.Format(Resources.Resources.EmailBookSubject, Hdata().Name);

                            if (EmailServices.EmailService(subj, body, resdata.RentalGuest.Email, Hdata().Name))
                            {
                                var upd = db.RentalBookTemp.Find(resdata.Id);
                                if (upd != null && upd.StatusId == resdata.StatusId)
                                {
                                    upd.EmlSent = 1;
                                    _ = db.SaveChanges();
                                }
                                EmailLog(resdata.Id, 1, resdata.GuestId, resdata.RentalGuest.Email, body, "Request");
                            }
                        }
                    }
                }
            }
            EmailUs(id);
        }

        private static void EmailAdvance(int id, bool accepts, bool logged)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp.Include(i => i.RentalGuest).AsNoTracking().FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                var tmpId = db.RentalTemporary.AsNoTracking().Where(x => x.Bookid == id && x.HouseId == resdata.HouseId && x.ReservationType == "reservation").Select(x => x.Id).FirstOrDefault();
                var pdata = db.RentalPaymentData.AsNoTracking().FirstOrDefault(x => x.TempId == tmpId && x.Counter == 2);

                if (accepts && !logged && pdata != null)
                {
                    ChooseLanguage(db, resdata.GuestId);

                    var body = $"{BodyStart}{string.Format(Resources.Resources.EmailAdvance, resdata.RentalGuest.Name, resdata.StartDate, pdata.PaymentDate, pdata.Amount, Hdata().Website)}{BodyEnd}";
                    var subj = string.Format(Resources.Resources.EmailAdvanceSubject, Hdata().Name);

                    if (EmailServices.EmailService(subj, body, resdata.RentalGuest.Email, Hdata().Name))
                    {
                        var upd = db.RentalBookTemp.Find(resdata.Id);
                        if (upd != null && upd.StatusId == resdata.StatusId)
                        {
                            upd.EmlSent = 2;
                            _ = db.SaveChanges();
                        }
                    }
                    EmailLog(resdata.Id, 2, resdata.GuestId, resdata.RentalGuest.Email, body, "Advance");
                }
            }
            EmailUs(id);
        }

        private static void EmailBalance(int id, bool accepts, bool logged)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp.Include(i => i.RentalGuest).AsNoTracking().FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                if (!logged && accepts)
                {
                    ChooseLanguage(db, resdata.GuestId);
                    var btext = string.Format(Resources.Resources.EmailBalance, resdata.RentalGuest.Name, resdata.StartDate, Hdata().Website + "Account/Login");
                    var body = $"{BodyStart}{btext}{BodyEnd}";
                    var subj = string.Format(Resources.Resources.EmailBalanceSubject, Hdata().Name);

                    if (EmailServices.EmailService(subj, body, resdata.RentalGuest.Email, Hdata().Name))
                    {
                        var upd = db.RentalBookTemp.Find(resdata.Id);
                        if (upd != null && upd.StatusId == resdata.StatusId)
                        {
                            upd.EmlSent = 3;
                            _ = db.SaveChanges();
                        }
                        EmailLog(resdata.Id, 3, resdata.GuestId, resdata.RentalGuest.Email, body, "Balance");
                    }
                }
            }
            EmailUs(id);
        }

        private static void EmailCanceled(int id, bool accepts, bool logged)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp.Include(i => i.RentalGuest).AsNoTracking().FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                if (accepts && !logged)
                {
                    ChooseLanguage(db, resdata.GuestId);
                    var body = BodyStart + string.Format(Resources.Resources.EmailCancelled, resdata.RentalGuest.Name, Hdata().Name, Hdata().Website) + BodyEnd;
                    var subj = string.Format(Resources.Resources.EmailCancelSubject, Hdata().Name);
                    if (EmailServices.EmailService(subj, body, resdata.RentalGuest.Email, Hdata().Name))
                    {
                        var upd = db.RentalBookTemp.Find(resdata.Id);
                        if (upd != null && upd.StatusId == resdata.StatusId)
                        {
                            upd.EmlSent = 4;
                            _ = db.SaveChanges();
                        }

                        EmailLog(resdata.Id, 4, resdata.GuestId, resdata.RentalGuest.Email, body, "Canceled");
                    }
                }
            }
            EmailUs(id);
        }

        private static void EmailUs(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var sender = new System.Diagnostics.StackTrace().GetFrame(1).GetMethod().Name;
                string subjectPrefix;
                switch (sender)
                {
                    case "EmailRequest":
                        subjectPrefix = "reservation request ";
                        break;
                    case "EmailAdvance":
                        subjectPrefix = "advance payment ";
                        break;
                    case "EmailBalance":
                        subjectPrefix = "balance payment ";
                        break;
                    case "TransferReminder":
                        subjectPrefix = "payment reminder ";
                        break;
                    default:
                        subjectPrefix = "";
                        break;
                }
                var resdata = db.RentalBookTemp
                    .Include(i => i.RentalGuest)
                    .Include(i => i.RentalStatus)
                    .FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                var exists = db.LogEmails.AsNoTracking()
                    .Any(x => x.BookId == resdata.Id && x.StatusId == resdata.StatusId && x.Subject == sender);
                if (exists)
                {
                    return;
                }

                var med = resdata.RentalMedia?.Name;
                var mediaTag = string.IsNullOrEmpty(med) ? "" : " [" + med + "]";
                var subj = subjectPrefix + "@" + (Hdata().Name ?? "");

                var body = BodyStart +
                    string.Format("We have a " + subjectPrefix + "@{0} " + mediaTag + ".<br/>From {1: dddd, dd/MM/yyyy } to {2: dddd, dd/MM/yyyy } .<br/> Status : {3}",
                        Hdata().Name, resdata.StartDate, resdata.EndDate, resdata.RentalStatus?.Name ?? "-") +
                    BodyEnd;

                if (EmailServices.EmailService(subj, body, Hdata().Email, Hdata().Name))
                {
                    EmailLog(resdata.Id, resdata.StatusId, resdata.GuestId, resdata.RentalGuest?.Email ?? "", body, sender);
                }
            }
        }

        public static void DoubleBookingAlert(IcalImports ical)
        {
            if (ical == null)
            {
                return;
            }

            using (var db = new PLweb2Entities())
            {
                var subj = "Double Booking Alert@" + (Hdata().Name ?? "");
                var mediaName = db.RentalMedia.Find(ical.MediaId)?.Name ?? "";
                var body = BodyStart +
                    string.Format("We have a Double Booking Alert@{0} [{1}].<br/>From {2: dddd, dd/MM/yyyy } to {3: dddd, dd/MM/yyyy } .<br/> Status : {4}",
                        Hdata().Name, mediaName,
                        ical.Dstart, ical.Dend, "Request") +
                    BodyEnd;

                var succ = EmailServices.EmailService(subj, body, Hdata().Email, Hdata().Name);
            }
        }

        public static void ServicePaymentRequest(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var tempo = db.RentalTemporary.Find(id);
                if (tempo == null || tempo.ReservationType != "service")
                {
                    return;
                }

                var ulink = (Hdata().Website ?? "") + "Reservation/Reserve?id=" + id + "&actn=confirmservice";
                var ulink1 = (Hdata().Website ?? "") + "Reservation/Reserve";
                ChooseLanguage(db, (int)tempo.GuestId);

                var body = BodyStart +
                    string.Format(Resources.Resources.ServiceRequestEmailBody, tempo.GuestName, ulink, ulink1) +
                    BodyEnd;
                var subject = string.Format(Resources.Resources.ServiceRequestEmailSubject, Hdata().Name);

                if (EmailServices.EmailService(subject, body, tempo.Email, Hdata().Name))
                {
                    var servList = db.RentalServices.Where(x => x.Refer == tempo.Id && x.BookId == tempo.Bookid && x.House == tempo.HouseId).ToList();
                    if (servList.Any())
                    {
                        servList.ForEach(sl => sl.EmlSent = 1);
                        _ = db.SaveChanges();
                    }
                    EmailLog(tempo.Bookid ?? 0, 1, (int)tempo.GuestId, tempo.Email, body, "Service Request");
                }
            }
        }

        public static void ServiceBankTransfer(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var tempo = db.RentalTemporary.Find(id);
                if (tempo == null || tempo.ReservationType != "service" || tempo.PaymentId != Payments.Transfer || Payments.Remaining(tempo) <= 0m)
                {
                    return;
                }

                ChooseLanguage(db, (int)tempo.GuestId);
                var amountDue = Payments.Remaining(tempo);
                var body = BodyStart +
                    string.Format(Resources.Resources.EmailServiceBankTransfer, tempo.GuestName, tempo.StartDate, amountDue) +
                    string.Format(Resources.Resources.BankTransferData) + BodyEnd;
                var subj = string.Format(Resources.Resources.EmailBookSubject, Hdata().Name);

                if (EmailServices.EmailService(subj, body, tempo.Email, Hdata().Name))
                {
                    EmailLog(tempo.Bookid ?? 0, 1, (int)tempo.GuestId, tempo.Email, body, "Service Bank Request");
                }
            }
        }

        public static void ServicePaymentBalance(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var tempo = db.RentalTemporary.Find(id);
                if (tempo == null || tempo.ReservationType != "service" || !Payments.IsSettled(tempo))
                {
                    return;
                }

                ChooseLanguage(db, (int)tempo.GuestId);
                var servList = db.RentalServices.Where(x => x.Refer == tempo.Id && x.BookId == tempo.Bookid && x.House == tempo.HouseId).ToList();

                var body = $"{BodyStart}{string.Format(Resources.Resources.ServiceBalanceEmailBody, tempo.GuestName)}{BodyEnd}";
                var subj = string.Format(Resources.Resources.ServiceBalanceEmailSubject, Hdata().Name);

                if (EmailServices.EmailService(subj, body, tempo.Email, Hdata().Name))
                {
                    if (servList.Any())
                    {
                        servList.ForEach(sl => { sl.EmlSent = 3; sl.SendEmail = false; });
                        _ = db.SaveChanges();
                    }
                    EmailLog(tempo.Bookid ?? 0, 3, (int)tempo.GuestId, tempo.Email, body, "Service Balance");
                }
            }
        }

        public static void TransferReminder(RentalPaymentData pdata)
        {
            if (pdata == null)
            {
                return;
            }

            using (var db = new PLweb2Entities())
            {
                var tempo = db.RentalTemporary.Find(pdata.TempId);
                if (tempo == null)
                {
                    return;
                }

                var guest = db.RentalGuest.Find(tempo.GuestId);
                if (guest == null || !guest.AcceptsEmail)
                {
                    return;
                }

                var book = db.RentalBookTemp.Find(tempo.Bookid);
                var since = DateTime.Now.AddDays(-2);

                var already = db.LogEmails.AsNoTracking()
                    .Any(x => x.BookId == tempo.Bookid && x.StatusId == 5 && x.Subject == "Transfer Reminder" && x.CreatedOnUtc > since);
                if (already)
                {
                    return;
                }

                ChooseLanguage(db, guest.GuestId);

                var body = string.Format(Resources.Resources.EmailPaymentNote, guest.Name, tempo.StartDate, tempo.EndDate, pdata.Amount) +
                              string.Format(Resources.Resources.BankTransferData);
                var html = $"{BodyStart}{body}{BodyEnd}";
                var subj = string.Format(Resources.Resources.EmailPaymentSubject, Hdata().Name);

                if (EmailServices.EmailService(subj, html, guest.Email, Hdata().Name))
                {
                    EmailLog(book?.Id ?? 0, 5, guest.GuestId, guest.Email, html, "Transfer Reminder");
                }
            }
        }

        public static void BalanceReminder(RentalPaymentData pdata)
        {
            if (pdata == null)
            {
                return;
            }

            using (var db = new PLweb2Entities())
            {
                var tempo = db.RentalTemporary.Find(pdata.TempId);
                if (tempo == null)
                {
                    return;
                }

                var guest = db.RentalGuest.Find(tempo.GuestId);
                if (guest == null || !guest.AcceptsEmail)
                {
                    return;
                }

                var book = db.RentalBookTemp.Find(tempo.Bookid);
                var since = DateTime.Now.AddDays(-2);

                var already = db.LogEmails.AsNoTracking()
                    .Any(x => x.BookId == tempo.Bookid && x.StatusId == 5 && x.CreatedOnUtc > since);
                if (already)
                {
                    return;
                }

                ChooseLanguage(db, guest.GuestId);

                var ulink = (Hdata().Website ?? "") + "Reservation/Reserve?id=" + tempo.Id + "&actn=balance";
                var ulink1 = (Hdata().Website ?? "") + "Reservation/Reserve";
                var body = string.Format(Resources.Resources.EmailBalanceNote, guest.Name, tempo.StartDate, tempo.EndDate, pdata.Amount) + string.Format(Resources.Resources.EmailBalanceLink, ulink, ulink1);
                var html = $"{BodyStart}{body}{BodyEnd}";
                var subj = string.Format(Resources.Resources.EmailPaymentSubject, guest.Email);

                if (EmailServices.EmailService(subj, html, guest.Email, Hdata().Name))
                {
                    EmailLog(book?.Id ?? 0, 5, guest.GuestId, guest.Email, html, "Balance Reminder");
                }
            }
        }

        public static void EmailWelcomeTips(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp.Include(i => i.RentalGuest).FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                ChooseLanguage(db, resdata.GuestId);
                var house = db.RentalHouses.Find(resdata.HouseId);
                var infofile = (house?.Website ?? "").TrimEnd('/') + HouseImages.HouseData(resdata.HouseId)
                    + Resources.Resources.WelcomeFilePath;
                var html = BodyStart + string.Format(Resources.Resources.EmailWelcomeBody, resdata.RentalGuest.Name, house?.Name ?? "", infofile) + BodyEnd;

                var subj = string.Format(Resources.Resources.EmailWelcomeSubject, house?.Name ?? "");

                if (EmailServices.EmailService(subj, html, resdata.RentalGuest.Email, Hdata().Name))
                {
                    EmailLog(resdata.Id, 1, resdata.GuestId, resdata.RentalGuest.Email, html, "Welcome");
                }
            }
        }

        public static void EmailGoodBye(int id)
        {
            using (var db = new PLweb2Entities())
            {
                var resdata = db.RentalBookTemp.Include(i => i.RentalGuest).FirstOrDefault(x => x.Id == id);
                if (resdata == null)
                {
                    return;
                }

                ChooseLanguage(db, resdata.GuestId);
                var house = db.RentalHouses.Find(resdata.HouseId);
                var ulink = (house?.Website ?? "") + "Reservation/Reviews?id=";

                var html = BodyStart +
                    string.Format(Resources.Resources.EmailGoodbyeBody, resdata.RentalGuest.Name, house?.Name ?? "",
                        ulink + id + "&pass=" + (Hdata().Website ?? ""), ulink) + BodyEnd;
                var subj = string.Format(Resources.Resources.EmailGoodbyeSubject, house?.Name ?? "");
                if (EmailServices.EmailService(subj, html, resdata.RentalGuest.Email, Hdata().Name))
                {
                    EmailLog(resdata.Id, 1, resdata.GuestId, resdata.RentalGuest.Email, html, "Goodbye");
                }
            }
        }
    }
}
