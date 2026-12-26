using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Net;
using System.Web;
using System.Web.Mvc;
using RentalsNet.Areas.Admin.Data;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.Areas.Admin.Controllers
{
    [Authorize(Roles = "Administrator")]
    [SessionState(System.Web.SessionState.SessionStateBehavior.Required)]
    public sealed class PresentationController : AdminController
    {
        private int HouseId { get { return Global.House; } }

        protected override void OnActionExecuting(ActionExecutingContext context)
        {
            if (Global.LayoutVersion < 2)
            {
                context.Result = new HttpStatusCodeResult(HttpStatusCode.Forbidden);
                return;
            }
            base.OnActionExecuting(context);
        }

        private IQueryable<RentalPresentationSections> Sections()
        {
            return db.RentalPresentationSections.Where(x => x.HouseId == HouseId);
        }

        private IQueryable<RentalPresentationPhotos> Photos()
        {
            return db.RentalPresentationPhotos.Where(x => x.HouseId == HouseId);
        }

        private IQueryable<RentalPresentationTexts> Texts()
        {
            return db.RentalPresentationTexts.Where(x => x.HouseId == HouseId);
        }

        private IQueryable<RentalPresentationTexts> SectionTexts(int sectionId, string usage, int languageId)
        {
            return Texts().Where(x => x.TextKind == "Section" && x.LayoutId == sectionId &&
                x.Usage == usage && x.LanguageId == languageId);
        }

        private const string DuplicateFieldMessage =
            "Υπάρχει ήδη εγγραφή για την ίδια ενότητα, χρήση, γλώσσα, σειρά και πεδίο.";

        private static bool ValidUsage(string usage)
        {
            return usage == "Main" || usage == "Detail";
        }

        private static string DefaultUsage(bool showOnIndex, bool isRoot, string view)
        {
            return showOnIndex || isRoot || PresentationTemplates.IsInfoView(view) ? "Main" : "Detail";
        }

        private List<RentalPresentationSections> OrderedSections()
        {
            return Sections().AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();
        }

        private static List<PresentationSectionChoice> SectionChoices(List<RentalPresentationSections> rows)
        {
            var children = rows.ToLookup(x => x.ParentId);
            var results = new List<PresentationSectionChoice>();
            var seen = new HashSet<int>();
            Action<RentalPresentationSections, int> add = null;
            add = (row, depth) =>
            {
                if (!seen.Add(row.Id)) return;
                results.Add(new PresentationSectionChoice
                {
                    Id = row.Id, Name = row.Name, Depth = depth,
                    UsesInfoView = PresentationTemplates.IsInfoView(row.SectionView),
                    Active = row.Active, DisplayOrder = row.DisplayOrder
                });
                foreach (var child in children[row.Id])
                    add(child, depth + 1);
            };

            foreach (var root in rows.Where(x => !x.ParentId.HasValue)) add(root, 0);
            foreach (var orphan in rows.Where(x => !seen.Contains(x.Id))) add(orphan, 0);
            return results;
        }

        private IQueryable<RentalLanguage> ActiveLanguages()
        {
            return db.RentalLanguage.AsNoTracking().Where(x => x.Active)
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id);
        }

        private bool IsActiveLanguage(int languageId)
        {
            return ActiveLanguages().Any(x => x.Id == languageId);
        }

        private void CommonChoices(int sectionId, string usage, int? languageId = null)
        {
            ViewBag.SectionOptions = new SelectList(SectionChoices(OrderedSections()).Select(x => new
            {
                x.Id,
                Label = new string('·', Math.Min(x.Depth, 10)) + " " + x.Name
                    + (x.Active ? "" : " (ανενεργή)")
            }), "Id", "Label", sectionId);
            ViewBag.UsageOptions = new SelectList(new[] { "Main", "Detail" }, usage);
            ViewBag.LanguageOptions = new SelectList(ActiveLanguages(), "Id", "Name", languageId);
        }

        private ActionResult Back(int sectionId, string usage, int? languageId = null)
        {
            return RedirectToAction("Index", new { id = sectionId, usage, languageId });
        }

        public ActionResult Index(int? id, string usage = null, int? languageId = null)
        {
            Response.Cache.SetNoStore();
            var sections = OrderedSections();
            var choices = SectionChoices(sections);
            var languages = ActiveLanguages().ToList();
            var language = languageId ?? (languages.Any(x => x.Id == 2) ? 2 :
                languages.Select(x => x.Id).FirstOrDefault());
            if (languageId.HasValue && !languages.Any(x => x.Id == language))
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            if (usage != null && !ValidUsage(usage))
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            var section = id.HasValue ? sections.SingleOrDefault(x => x.Id == id.Value) : null;
            if (id.HasValue && section == null) return HttpNotFound();
            if (section == null && choices.Count > 0)
            {
                var choice = choices.FirstOrDefault(x => x.Depth == 1 && x.Active) ?? choices[0];
                section = sections.Single(x => x.Id == choice.Id);
            }

            if (!ValidUsage(usage))
                usage = section == null ? "Main" :
                    DefaultUsage(section.ShowOnIndex, !section.ParentId.HasValue, section.SectionView);

            var model = new PresentationAdminIndex
            {
                HouseId = HouseId, Section = section, Sections = choices, Languages = languages,
                Usage = usage, LanguageId = language,
                Photos = new List<RentalPresentationPhotos>(),
                Texts = new List<RentalPresentationTexts>()
            };
            if (section != null)
            {
                var sectionId = section.Id;
                model.Photos = Photos().AsNoTracking().Where(x => x.SectionId == sectionId && x.Usage == usage)
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();
                model.Texts = Texts().AsNoTracking().Where(x => x.TextKind != "Photo" &&
                    x.LayoutId == sectionId && x.Usage == usage &&
                    x.LanguageId == language).OrderBy(x => x.DisplayOrder).ThenBy(x => x.TextKind)
                    .ThenBy(x => x.FieldType).ThenBy(x => x.Id).ToList();
            }
            return View(model);
        }

        private void SectionOptions(PresentationSectionEdit model)
        {
            var rows = OrderedSections();
            var blocked = new HashSet<int>();
            if (model.Id > 0) blocked.Add(model.Id);
            bool more;
            do
            {
                more = false;
                foreach (var x in rows.Where(x => x.ParentId.HasValue && blocked.Contains(x.ParentId.Value)))
                    if (blocked.Add(x.Id)) more = true;
            } while (more);
            ViewBag.ParentOptions = new SelectList(SectionChoices(rows).Where(x => !blocked.Contains(x.Id)).Select(x => new
            {
                x.Id, Label = new string('·', Math.Min(x.Depth, 10)) + " " + x.Name
            }), "Id", "Label", model.ParentId);

            var styles = rows.Select(x => x.SectionView).Concat(PresentationTemplates.InfoViews).Concat(new[] {
                "HeroIntro", "EditorialIntro", "CarouselText", "StoryOverview", "StoryComposition", "IconList",
                "GuestReviews", "Amenities", PresentationTemplates.AccordionView, "ImageTextLink", "EditorialGallery", "GuestGuide", "LegalText",
                "PhotoStory", "PhotoGallery", "GroupedGallery", "GroupedList", "InfoList",
                "TabbedInfo", "ImageText", "MapGallery", "DetailList", "ServiceDetail"
            }).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();
            var actions = PresentationTemplates.SectionActions;
            ViewBag.SectionViewOptions = new SelectList(styles, model.SectionView);
            ViewBag.ActionOptions = new SelectList(actions, model.Action);
        }

        [HttpGet]
        public ActionResult EditSection(int? id, int? parentId, string usage = null, int languageId = 2)
        {
            PresentationSectionEdit model;
            // An explicit parent is the new-child context, not an existing record id.
            if (id.HasValue && !parentId.HasValue)
            {
                var row = Sections().SingleOrDefault(x => x.Id == id.Value);
                if (row == null) return HttpNotFound();
                model = new PresentationSectionEdit
                {
                    Id = row.Id, ParentId = row.ParentId, Name = row.Name,
                    SectionView = row.SectionView, Action = row.Action,
                    DisplayOrder = row.DisplayOrder, Icon = row.Icon,
                    ShowOnIndex = row.ShowOnIndex, MainMenu = row.MainMenu,
                    FooterMenu = row.FooterMenu, Active = row.Active, IsRoot = !row.ParentId.HasValue
                };
            }
            else
            {
                if (!parentId.HasValue || !Sections().Any(x => x.Id == parentId.Value))
                    return HttpNotFound();
                var max = Sections().Where(x => x.ParentId == parentId.Value)
                    .Select(x => (int?)x.DisplayOrder).Max() ?? 0;
                model = new PresentationSectionEdit
                {
                    ParentId = parentId, Active = true,
                    DisplayOrder = (short)Math.Min(short.MaxValue, max + 10)
                };
            }
            model.ReturnUsage = ValidUsage(usage) ? usage :
                DefaultUsage(model.ShowOnIndex, model.IsRoot, model.SectionView);
            model.ReturnLanguageId = languageId;
            model.MenuHouseId = HouseId;
            SectionOptions(model);
            return View(model);
        }

        private static bool SafeTemplateName(string value)
        {
            return string.IsNullOrWhiteSpace(value) || PresentationTemplates.IsInfoView(value) ||
                System.Text.RegularExpressions.Regex.IsMatch(value, @"\A[A-Za-z][A-Za-z0-9_]*\z");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditSection(PresentationSectionEdit model)
        {
            var row = model.Id == 0 ? null : Sections().SingleOrDefault(x => x.Id == model.Id);
            if (model.Id != 0 && row == null) return HttpNotFound();
            if (model.MenuHouseId != HouseId)
                return new HttpStatusCodeResult(409);
            model.IsRoot = row != null && !row.ParentId.HasValue;
            model.Name = (model.Name ?? "").Trim();
            if (!PresentationTemplates.ValidSlug(model.Name))
                ModelState.AddModelError("Name", "Χρησιμοποιήστε λατινικούς χαρακτήρες, αριθμούς και παύλες.");
            if (Sections().Any(x => x.Id != model.Id && x.Name == model.Name))
                ModelState.AddModelError("Name", "Υπάρχει ήδη ενότητα με αυτό το όνομα.");
            model.Icon = string.IsNullOrWhiteSpace(model.Icon) ? null : model.Icon.Trim();
            if (model.Icon != null && !PresentationTemplates.ValidIcon(model.Icon))
                ModelState.AddModelError("Icon", "Δώστε όνομα Material Icon ή τοπική διαδρομή εικόνας.");

            if (model.Icon != row?.Icon && PresentationTemplates.IsIconPath(model.Icon) &&
                (!PresentationPhotoFiles.IsLocalImage(model.Icon) ||
                 (!HouseImages.InFolder(model.Icon, HouseImages.Presentation(HouseId)) &&
                  !HouseImages.InFolder(model.Icon, "/img/icons/"))))
                ModelState.AddModelError("Icon", "Χρησιμοποιήστε το " + HouseImages.Presentation(HouseId) + " ή το /img/icons/.");

            if (model.IsRoot)
            {
                model.ParentId = null;
                model.Active = true;
                model.Action = "Index";
                model.ShowOnIndex = false;
                model.SectionView = null;
            }
            else
            {
                var rows = Sections().AsNoTracking().ToList().ToDictionary(x => x.Id);
                var seen = new HashSet<int>();
                if (model.Id > 0) seen.Add(model.Id);
                var parent = model.ParentId;
                if (!parent.HasValue) ModelState.AddModelError("ParentId", "Επιλέξτε γονική ενότητα.");
                while (parent.HasValue)
                {
                    RentalPresentationSections p;
                    if (!seen.Add(parent.Value) || !rows.TryGetValue(parent.Value, out p))
                    {
                        ModelState.AddModelError("ParentId", "Μη έγκυρη ιεραρχία.");
                        break;
                    }
                    parent = p.ParentId;
                }
                if (model.SectionView != PresentationTemplates.AccordionView && !SafeTemplateName(model.SectionView))
                    ModelState.AddModelError("SectionView", "Μη έγκυρο όνομα προβολής.");
                if (!string.IsNullOrWhiteSpace(model.Action) && !PresentationTemplates.SectionActions.Contains(model.Action))
                    ModelState.AddModelError("Action", "Μη έγκυρη ενέργεια.");
            }

            if (!ModelState.IsValid)
            {
                SectionOptions(model);
                return View(model);
            }

            if (row == null)
            {
                row = new RentalPresentationSections { HouseId = HouseId };
                db.RentalPresentationSections.Add(row);
            }
            row.Name = model.Name;
            row.ParentId = model.ParentId;
            row.SectionView = string.IsNullOrWhiteSpace(model.SectionView) ? null : model.SectionView.Trim();
            row.Action = string.IsNullOrWhiteSpace(model.Action) ? null : model.Action.Trim();
            row.DisplayOrder = model.DisplayOrder;
            row.Icon = model.Icon;
            row.ShowOnIndex = model.ShowOnIndex;
            row.MainMenu = model.MainMenu;
            row.FooterMenu = model.FooterMenu;
            row.Active = model.Active;
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Η ενότητα αποθηκεύτηκε.";
            var newInfo = model.Id == 0 && PresentationTemplates.IsInfoView(row.SectionView);
            return Back(row.Id, !newInfo && ValidUsage(model.ReturnUsage) ? model.ReturnUsage :
                DefaultUsage(row.ShowOnIndex, !row.ParentId.HasValue, row.SectionView), model.ReturnLanguageId);
        }

        // Server-side form context: a separate ticket for every browser tab/editor.
        // The required read/write session lock also prevents repeated POSTs from
        // creating another assignment in the same session.
        private const string PhotoTicketsKey = "Presentation.PhotoSaveTickets";
        private const string TextTicketsKey = "Presentation.TextSaveTickets";

        [Serializable]
        private sealed class ContentSaveTicket
        {
            public Guid Token { get; set; }
            public int HouseId { get; set; }
            public int RecordId { get; set; }
            public int SectionId { get; set; }
            public string Usage { get; set; }
            public int LanguageId { get; set; }
            public string CaptionStamp { get; set; }
            public DateTime IssuedUtc { get; set; }
            public bool Completed { get; set; }
        }

        private sealed class PhotoOrderConflictException : Exception { }

        private List<ContentSaveTicket> ContentTickets(string key)
        {
            var tickets = Session[key] as List<ContentSaveTicket>;
            if (tickets == null)
            {
                tickets = new List<ContentSaveTicket>();
                Session[key] = tickets;
            }
            return tickets;
        }

        private ContentSaveTicket IssueContentTicket(string key, int id, int sectionId,
            string usage, int languageId, string captionStamp = null)
        {
            var tickets = ContentTickets(key);
            var now = DateTime.UtcNow;
            tickets.RemoveAll(x => x.IssuedUtc < now.AddHours(-2));
            while (tickets.Count >= 64) tickets.RemoveAt(0);
            var ticket = new ContentSaveTicket
            {
                Token = Guid.NewGuid(), HouseId = HouseId, RecordId = id,
                SectionId = sectionId, Usage = usage, LanguageId = languageId,
                CaptionStamp = captionStamp, IssuedUtc = now
            };
            tickets.Add(ticket);
            Session[key] = tickets;
            return ticket;
        }

        private ContentSaveTicket FindContentTicket(string key, string value, int id)
        {
            Guid token;
            return Guid.TryParse(value, out token)
                ? ContentTickets(key).FirstOrDefault(x => x.Token == token && x.HouseId == HouseId &&
                    x.RecordId == id && x.IssuedUtc >= DateTime.UtcNow.AddHours(-2))
                : null;
        }

        private void CompleteContentTicket(string key, ContentSaveTicket ticket,
            int sectionId, string usage, int languageId)
        {
            ticket.SectionId = sectionId;
            ticket.Usage = usage;
            ticket.LanguageId = languageId;
            ticket.Completed = true;
            Session[key] = ContentTickets(key);
        }

        private void AssignmentOrigin(ContentSaveTicket ticket)
        {
            ViewBag.OriginSectionId = ticket.SectionId;
            ViewBag.OriginUsage = ticket.Usage;
            ViewBag.OriginLanguageId = ticket.LanguageId;
            ViewBag.OriginSectionName = Sections().Where(x => x.Id == ticket.SectionId)
                .Select(x => x.Name).FirstOrDefault();
        }

        private void ValidateAssignmentChange(ContentSaveTicket ticket, int sectionId,
            string usage, int languageId, bool confirmed)
        {
            if (!confirmed && (ticket.SectionId != sectionId || ticket.Usage != usage ||
                ticket.LanguageId != languageId))
                ModelState.AddModelError("", "Η ενότητα, χρήση ή γλώσσα διαφέρει από την αρχική επιλογή. " +
                    "Ελέγξτε τις τιμές και επιβεβαιώστε την αλλαγή συσχέτισης αν είναι σκόπιμη.");
        }

        private bool PhotoOrderOccupied(PresentationPhotoEdit model)
        {
            return model.Active && Photos().Any(x => x.Id != model.Id && x.Active &&
                x.SectionId == model.SectionId && x.Usage == model.Usage &&
                x.DisplayOrder == model.DisplayOrder);
        }

        private void PhotoOrderError()
        {
            ModelState.AddModelError("DisplayOrder",
                "Υπάρχει ήδη ενεργή φωτογραφία με αυτή τη σειρά στην ίδια ενότητα και χρήση. Επιλέξτε διαφορετικό DisplayOrder.");
        }

        private void PhotoChoices(PresentationPhotoEdit model, ContentSaveTicket ticket)
        {
            CommonChoices(model.SectionId, model.Usage);
            AssignmentOrigin(ticket);
            ViewBag.CaptionLanguage = ActiveLanguages().Where(x => x.Id == ticket.LanguageId)
                .Select(x => x.Name).Single();
            ViewBag.ImageFolder = HouseImages.Presentation(HouseId);
            ViewBag.Paths = PresentationPhotoFiles.LibraryPaths(Server, HouseId);
            ViewBag.AspectOptions = new SelectList(new[] { "Original", "16:9", "4:3", "3:2", "1:1" }, model.Aspect);
        }

        [HttpGet]
        public ActionResult EditPhoto(int? id, int? sectionId, string usage = "Detail", int languageId = 2)
        {
            if (!IsActiveLanguage(languageId)) return HttpNotFound();
            PresentationPhotoEdit model;
            // The section list supplies sectionId for a NEW assignment. Never mistake
            // an ambient route id (the section id) for an existing photo record.
            if (id.HasValue && !sectionId.HasValue)
            {
                var row = Photos().SingleOrDefault(x => x.Id == id.Value);
                if (row == null || !row.SectionId.HasValue) return HttpNotFound();
                model = new PresentationPhotoEdit
                {
                    Id = row.Id, SectionId = row.SectionId.Value, Usage = row.Usage,
                    Name = row.Name, PhotoPath = row.PhotoPath, Portrait = row.Portrait,
                    DisplayOrder = row.DisplayOrder, Active = row.Active, Aspect = "Original"
                };
            }
            else
            {
                if (!sectionId.HasValue || !Sections().Any(x => x.Id == sectionId.Value) || !ValidUsage(usage))
                    return HttpNotFound();
                model = new PresentationPhotoEdit
                {
                    SectionId = sectionId.Value, Usage = usage, Active = true, Aspect = "Original",
                    DisplayOrder = (Photos().Where(x => x.SectionId == sectionId && x.Usage == usage)
                        .Select(x => (int?)x.DisplayOrder).Max() ?? 0) + 1
                };
            }
            model.LanguageId = languageId;
            var fields = PhotoFields(model.Id, languageId).AsNoTracking().ToList();
            var title = fields.SingleOrDefault(x => x.FieldType == "Title");
            var text = fields.SingleOrDefault(x => x.FieldType == "Text");
            model.Title = title?.Value;
            model.Text = text?.Value;
            model.TitleActive = title != null && title.Active;
            model.TextActive = text != null && text.Active;
            var ticket = IssueContentTicket(PhotoTicketsKey, model.Id, model.SectionId, model.Usage,
                languageId, PresentationCopy.Stamp(fields));
            model.PhotoSaveToken = ticket.Token.ToString("N");
            Response.Cache.SetNoStore();
            PhotoChoices(model, ticket);
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditPhoto(PresentationPhotoEdit model, HttpPostedFileBase upload)
        {
            var ticket = FindContentTicket(PhotoTicketsKey, model.PhotoSaveToken, model.Id);
            if (ticket == null)
                return new HttpStatusCodeResult(HttpStatusCode.Conflict,
                    "Photo form expired. Reopen the photo editor before saving.");

            if (ticket.Completed)
            {
                TempData["PresentationMessage"] = "Η φωτογραφία είχε ήδη αποθηκευτεί. Δεν έγινε δεύτερη καταχώρηση.";
                return Back(ticket.SectionId, ticket.Usage, ticket.LanguageId);
            }

            var row = model.Id == 0 ? null : Photos().SingleOrDefault(x => x.Id == model.Id);
            if (model.Id != 0 && row == null) return HttpNotFound();
            if (row != null && (row.SectionId != ticket.SectionId || row.Usage != ticket.Usage))
                return new HttpStatusCodeResult(HttpStatusCode.Conflict, "The assignment has changed. Reopen the editor.");
            if (model.LanguageId != ticket.LanguageId || !IsActiveLanguage(ticket.LanguageId))
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            ValidateAssignmentChange(ticket, model.SectionId, model.Usage, ticket.LanguageId, model.ConfirmAssignmentChange);
            if (!Sections().Any(x => x.Id == model.SectionId) || !ValidUsage(model.Usage))
                ModelState.AddModelError("", "Μη έγκυρη ενότητα ή χρήση.");
            if (!new[] { "Original", "16:9", "4:3", "3:2", "1:1" }.Contains(model.Aspect))
                ModelState.AddModelError("Aspect", "Μη έγκυρη αναλογία.");

            // Only active photos compete for the same display position.
            if (ModelState.IsValid && PhotoOrderOccupied(model)) PhotoOrderError();

            var uploaded = upload != null && upload.ContentLength > 0;
            model.PhotoPath = (model.PhotoPath ?? "").Trim();
            var sourceChanged = row == null || !string.Equals(
                row.PhotoPath, model.PhotoPath, StringComparison.Ordinal);
            if (!uploaded)
            {
                if (PresentationPhotoFiles.IsLocalImage(model.PhotoPath))
                {
                    if ((sourceChanged || model.Aspect != "Original" || model.MaxWidth > 0) &&
                        !HouseImages.InFolder(model.PhotoPath, HouseImages.Presentation(HouseId)))
                        ModelState.AddModelError("PhotoPath", "Επιλέξτε εικόνα από το " + HouseImages.Presentation(HouseId));
                    else if (sourceChanged)
                        model.PhotoPath = model.PhotoPath.TrimStart('~');
                }
                else if (!PresentationPhotoFiles.ExternalImage(model.PhotoPath))
                    ModelState.AddModelError("PhotoPath", "Επιλέξτε έγκυρη τοπική εικόνα ή URL.");
            }

            if (!ModelState.IsValid)
            {
                PhotoChoices(model, ticket);
                return View(model);
            }

            PresentationPhotoFiles.Result written = null;
            try
            {
                written = PresentationPhotoFiles.Save(Server, HouseId, model.PhotoPath,
                    upload, model.Aspect, model.MaxWidth, model.CropX, model.CropY, sourceChanged);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is IOException ||
                ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.ExternalException)
            {
                ModelState.AddModelError("", ex is InvalidOperationException ? ex.Message :
                    "Η επεξεργασία ή αποθήκευση της εικόνας απέτυχε.");
                PhotoChoices(model, ticket);
                return View(model);
            }

            var finalPath = written == null ? model.PhotoPath : written.Path;
            var finalName = (model.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(finalName))
                finalName = written != null ? written.Name :
                    finalPath.Substring(finalPath.LastIndexOf('/') + 1);
            if (finalName.Length > 100) finalName = finalName.Substring(0, 100);

            try
            {
                using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
                {
                    // Recheck inside the transaction: a second tab or another administrator
                    // might have occupied this position while the image was being encoded.
                    if (PhotoOrderOccupied(model)) throw new PhotoOrderConflictException();

                    var fields = PhotoFields(model.Id, ticket.LanguageId).ToList();
                    if (ticket.CaptionStamp != PresentationCopy.Stamp(fields))
                    {
                        PresentationPhotoFiles.DeleteCreatedFiles(written);
                        TempData["PhotoError"] = "Η λεζάντα άλλαξε σε άλλη φόρμα. Οι αλλαγές σας δεν αποθηκεύτηκαν. Ανοίξτε ξανά τη φωτογραφία.";
                        return Back(ticket.SectionId, ticket.Usage, ticket.LanguageId);
                    }

                    if (row == null)
                    {
                        row = new RentalPresentationPhotos { HouseId = HouseId };
                        db.RentalPresentationPhotos.Add(row);
                    }

                    row.Name = finalName;
                    row.PhotoPath = finalPath;
                    row.SectionId = model.SectionId;
                    row.Usage = model.Usage;
                    row.Active = model.Active;
                    row.DisplayOrder = model.DisplayOrder;
                    row.Portrait = written == null ? model.Portrait : written.Portrait;
                    if (row.Id == 0)
                    {
                        db.SaveChanges(); // Obtain the photo identity inside this transaction.
                    }
                    else if (model.SectionId != ticket.SectionId || model.Usage != ticket.Usage)
                    {
                        var captions = Texts().Where(x => x.PhotoRecordId == row.Id).ToList();
                        foreach (var caption in captions)
                        {
                            caption.LayoutId = row.SectionId;
                            caption.Usage = row.Usage;
                        }
                    }

                    SavePhotoField(row, fields, ticket.LanguageId, "Title", model.Title, model.TitleActive);
                    SavePhotoField(row, fields, ticket.LanguageId, "Text", model.Text, model.TextActive);
                    db.SaveChanges();
                    tx.Commit();
                }
            }
            catch (PhotoOrderConflictException)
            {
                PresentationPhotoFiles.DeleteCreatedFiles(written);
                PhotoOrderError();
                PhotoChoices(model, ticket);
                return View(model);
            }
            catch
            {
                PresentationPhotoFiles.DeleteCreatedFiles(written);
                throw;
            }

            // Mark the ticket complete only after the database transaction committed.
            CompleteContentTicket(PhotoTicketsKey, ticket, model.SectionId, model.Usage, ticket.LanguageId);

            var sectionName = Sections().Where(x => x.Id == model.SectionId)
                .Select(x => x.Name).FirstOrDefault();
            TempData["PresentationMessage"] = (written == null ? "Η φωτογραφία αποθηκεύτηκε." :
                "Η φωτογραφία αποθηκεύτηκε σε JPG και WebP (ποιότητα 88).") +
                " Ενότητα: " + sectionName + " / " + model.Usage;
            return Back(model.SectionId, model.Usage, ticket.LanguageId);
        }

        private string SectionDeleteBlock(RentalPresentationSections section)
        {
            if (!section.ParentId.HasValue)
                return "Η αρχική ενότητα του σπιτιού δεν διαγράφεται.";
            // Include inactive children and every language and usage, even inconsistent references.
            if (db.RentalPresentationSections.Any(x => x.ParentId == section.Id))
                return "Η ενότητα έχει θυγατρικές ενότητες.";
            if (db.RentalPresentationPhotos.Any(x => x.SectionId == section.Id))
                return "Η ενότητα έχει φωτογραφίες.";
            if (db.RentalPresentationTexts.Any(x => x.LayoutId == section.Id))
                return "Η ενότητα έχει κείμενα. Ελέγξτε όλες τις γλώσσες και τις χρήσεις Main και Detail.";
            return null;
        }

        private List<RentalPresentationTexts> DeletableBlock(int sectionId, string usage, int languageId, int blockOrder)
        {
            return SectionTexts(sectionId, usage, languageId)
                .Where(x => x.DisplayOrder == blockOrder && !x.PhotoRecordId.HasValue)
                .AsEnumerable().Where(PresentationCopy.Managed)
                .OrderBy(x => Array.FindIndex(PresentationCopy.MapKeys, key => PresentationCopy.FieldComparer.Equals(key, x.FieldType)))
                .ThenBy(x => x.Id).ToList();
        }

        private RentalPresentationTexts DeletableText(int textId, int sectionId, string usage, int languageId)
        {
            var text = Texts().SingleOrDefault(x => x.Id == textId && x.LayoutId == sectionId &&
                x.Usage == usage && x.LanguageId == languageId && !x.PhotoRecordId.HasValue);
            if (text == null || PresentationCopy.IsHistorical(text)) return null;
            // A single managed field may only be removed to resolve a duplicate.
            if (PresentationCopy.Managed(text) &&
                !DeletableBlock(sectionId, usage, languageId, text.DisplayOrder)
                    .Any(x => x.Id != text.Id && PresentationCopy.FieldComparer.Equals(x.FieldType, text.FieldType)))
                return null;
            return text.TextKind == "Section" || text.TextKind == "Item" ? text : null;
        }

        [HttpGet]
        public ActionResult ConfirmDelete(int sectionId, string usage, int languageId, int? textId, int? blockOrder = null)
        {
            if (!ModelState.IsValid || !ValidUsage(usage)) return new HttpStatusCodeResult(400);
            var section = Sections().SingleOrDefault(x => x.Id == sectionId);
            var language = ActiveLanguages().SingleOrDefault(x => x.Id == languageId);
            if (section == null || language == null) return HttpNotFound();
            var model = new PresentationDelete { Section = section, Language = language, Usage = usage };
            if (blockOrder.HasValue)
            {
                if (textId.HasValue || blockOrder.Value < 0) return new HttpStatusCodeResult(400);
                model.Block = DeletableBlock(sectionId, usage, languageId, blockOrder.Value);
                if (model.Block.Count == 0) return HttpNotFound();
            }
            else if (textId.HasValue)
            {
                model.Text = DeletableText(textId.Value, sectionId, usage, languageId);
                if (model.Text == null) return HttpNotFound();
            }
            else
            {
                model.BlockedReason = SectionDeleteBlock(section);
            }
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeleteText(int houseId, int sectionId, int textId, string usage,
            int languageId, string stamp, bool confirmed = false)
        {
            if (!confirmed || !ModelState.IsValid || houseId != HouseId || !ValidUsage(usage) || !IsActiveLanguage(languageId))
                return new HttpStatusCodeResult(400);
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if (!Sections().Any(x => x.Id == sectionId)) return HttpNotFound();
                var row = DeletableText(textId, sectionId, usage, languageId);
                if (row == null) return HttpNotFound();
                if (stamp != PresentationCopy.Stamp(new[] { row }))
                {
                    TempData["DeleteError"] = "Το κείμενο άλλαξε. Ελέγξτε τη νέα τιμή πριν το διαγράψετε.";
                    return Back(sectionId, usage, languageId);
                }
                db.RentalPresentationTexts.Remove(row);
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Το επιλεγμένο κείμενο διαγράφηκε.";
            return Back(sectionId, usage, languageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeleteBlock(int houseId, int sectionId, string usage, int languageId,
            int? blockOrder, string stamp, bool confirmed = false)
        {
            if (!confirmed || !ModelState.IsValid || houseId != HouseId || !ValidUsage(usage) ||
                !blockOrder.HasValue || blockOrder.Value < 0 || !db.RentalLanguage.Any(x => x.Id == languageId && x.Active))
                return new HttpStatusCodeResult(400);
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if (!Sections().Any(x => x.Id == sectionId)) return HttpNotFound();
                var rows = DeletableBlock(sectionId, usage, languageId, blockOrder.Value);
                if (rows.Count == 0 || stamp != PresentationCopy.Stamp(rows))
                {
                    TempData["DeleteError"] = "Η ομάδα άλλαξε. Δεν διαγράφηκε κανένα κείμενο.";
                    return Back(sectionId, usage, languageId);
                }
                db.RentalPresentationTexts.RemoveRange(rows);
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Διαγράφηκε η ομάδα κειμένων «" + PresentationBlockEdit.OrderLabel(blockOrder.Value) + "».";
            return Back(sectionId, usage, languageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeleteSection(int houseId, int sectionId, int parentId, string sectionName,
            string usage, int languageId, bool confirmed = false)
        {
            if (!confirmed || !ModelState.IsValid || houseId != HouseId || !ValidUsage(usage))
                return new HttpStatusCodeResult(400);
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var section = Sections().SingleOrDefault(x => x.Id == sectionId);
                if (section == null) return HttpNotFound();
                var reason = SectionDeleteBlock(section);
                if (reason != null || section.ParentId != parentId || section.Name != sectionName)
                {
                    TempData["DeleteError"] = reason ?? "Η ενότητα άλλαξε. Ελέγξτε ξανά τα στοιχεία της.";
                    return Back(sectionId, usage, languageId);
                }
                db.RentalPresentationSections.Remove(section);
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Η ενότητα διαγράφηκε.";
            return Back(parentId, usage, languageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeletePhoto(int photoRecordId, int sectionId, string usage, int languageId)
        {
            if (photoRecordId <= 0 || !ValidUsage(usage) || !Sections().Any(x => x.Id == sectionId))
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                // The same file can have independent records and captions in other sections.
                var row = Photos().SingleOrDefault(x => x.Id == photoRecordId &&
                    x.SectionId == sectionId && x.Usage == usage);
                if (row == null)
                {
                    TempData["PhotoError"] = "Η φωτογραφία δεν βρίσκεται πλέον σε αυτή τη λίστα. Δεν έγινε νέα διαγραφή.";
                    return Back(sectionId, usage, languageId);
                }

                // The EDMX has a foreign key from texts to the exact photo assignment.
                // Refuse to touch an inconsistent cross-house reference.
                if (db.RentalPresentationTexts.Any(x => x.PhotoRecordId == row.Id && x.HouseId != HouseId))
                    return new HttpStatusCodeResult(HttpStatusCode.Conflict);

                var captions = Texts().Where(x => x.PhotoRecordId == row.Id).ToList();
                db.RentalPresentationTexts.RemoveRange(captions);
                db.RentalPresentationPhotos.Remove(row);
                db.SaveChanges();
                tx.Commit();
            }

            TempData["PresentationMessage"] =
                "Η εγγραφή φωτογραφίας και οι συνδεδεμένες λεζάντες διαγράφηκαν. Τα αρχεία εικόνας διατηρήθηκαν.";
            return Back(sectionId, usage, languageId);
        }

        private IQueryable<RentalPresentationTexts> PhotoFields(int photoRecordId, int languageId)
        {
            return Texts().Where(x => x.TextKind == "Photo" && x.PhotoRecordId == photoRecordId &&
                x.LanguageId == languageId && (x.FieldType == "Title" || x.FieldType == "Text"));
        }

        private void SavePhotoField(RentalPresentationPhotos photo, List<RentalPresentationTexts> fields,
            int languageId, string field, string value, bool active)
        {
            var row = fields.SingleOrDefault(x => x.FieldType == field);
            if (row == null)
            {
                if (string.IsNullOrEmpty(value) && !active) return;
                row = new RentalPresentationTexts
                {
                    HouseId = photo.HouseId, PhotoRecordId = photo.Id, LayoutId = photo.SectionId,
                    Usage = photo.Usage, TextKind = "Photo", LanguageId = languageId, FieldType = field
                };
                db.RentalPresentationTexts.Add(row);
            }
            row.Value = value ?? "";
            row.Active = active;
        }

        private void TextChoices(PresentationTextEdit model, ContentSaveTicket ticket)
        {
            CommonChoices(model.SectionId, model.Usage, model.LanguageId);
            AssignmentOrigin(ticket);
            ViewBag.TextKindOptions = new SelectList(new[] { "Section", "Item" }, model.TextKind);
            ViewBag.Fields = new[] { "Text", "Icon" };
        }

        [HttpGet]
        public ActionResult EditText(int? id, int? sectionId, string usage = "Detail", int languageId = 2)
        {
            PresentationTextEdit model;
            if (id.HasValue && !sectionId.HasValue)
            {
                var row = Texts().SingleOrDefault(x => x.Id == id.Value);
                if (row == null || !row.LayoutId.HasValue || row.TextKind == "Photo" || row.PhotoRecordId.HasValue ||
                    !PresentationCopy.IsExtra(row.TextKind, row.FieldType))
                    return HttpNotFound();
                model = new PresentationTextEdit
                {
                    Id = row.Id, SectionId = row.LayoutId.Value, Usage = row.Usage,
                    TextKind = row.TextKind, LanguageId = row.LanguageId, FieldType = row.FieldType,
                    Value = row.Value, DisplayOrder = row.DisplayOrder, Active = row.Active,
                    ItemId = row.ItemId, ItemName = row.ItemName, ItemClass = row.ItemClass,
                    IconPath = row.IconPath
                };
            }
            else
            {
                if (!sectionId.HasValue || !Sections().Any(x => x.Id == sectionId.Value) ||
                    !ValidUsage(usage)) return HttpNotFound();
                model = new PresentationTextEdit
                {
                    SectionId = sectionId.Value, Usage = usage, LanguageId = languageId,
                    Active = true, TextKind = "Item", FieldType = "Text", DisplayOrder = 1
                };
            }
            if (!IsActiveLanguage(model.LanguageId)) return HttpNotFound();
            var ticket = IssueContentTicket(TextTicketsKey, model.Id, model.SectionId, model.Usage, model.LanguageId);
            model.TextSaveToken = ticket.Token.ToString("N");
            Response.Cache.SetNoStore();
            TextChoices(model, ticket);
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditText(PresentationTextEdit model)
        {
            var ticket = FindContentTicket(TextTicketsKey, model.TextSaveToken, model.Id);
            if (ticket == null)
                return new HttpStatusCodeResult(HttpStatusCode.Conflict,
                    "Text form expired. Reopen the text editor before saving.");
            if (ticket.Completed)
            {
                TempData["PresentationMessage"] = "Το κείμενο είχε ήδη αποθηκευτεί. Δεν έγινε δεύτερη καταχώρηση.";
                return Back(ticket.SectionId, ticket.Usage, ticket.LanguageId);
            }
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var row = model.Id == 0 ? null : Texts().SingleOrDefault(x => x.Id == model.Id);
                if (model.Id != 0 && row == null) return HttpNotFound();
                if (row != null && (row.TextKind == "Photo" || row.PhotoRecordId.HasValue))
                    return HttpNotFound();
                if (row != null && (row.LayoutId != ticket.SectionId || row.Usage != ticket.Usage ||
                    row.LanguageId != ticket.LanguageId))
                    return new HttpStatusCodeResult(HttpStatusCode.Conflict, "The assignment has changed. Reopen the editor.");
                ValidateAssignmentChange(ticket, model.SectionId, model.Usage, model.LanguageId, model.ConfirmAssignmentChange);

                var destination = Sections().AsNoTracking().SingleOrDefault(x => x.Id == model.SectionId);
                if (destination == null || !ValidUsage(model.Usage) ||
                    !IsActiveLanguage(model.LanguageId) ||
                    (row != null && row.LanguageId != model.LanguageId && !IsActiveLanguage(row.LanguageId)))
                    ModelState.AddModelError("", "Μη έγκυρη ενότητα, χρήση ή γλώσσα.");
                if (model.TextKind == "Item" && PresentationTemplates.IsInfoView(destination?.SectionView))
                    ModelState.AddModelError("TextKind", "Προσθέστε θυγατρική ενότητα για κάθε στοιχείο.");
                if (!new[] { "Section", "Item" }.Contains(model.TextKind))
                    ModelState.AddModelError("TextKind", "Μη έγκυρος τύπος κειμένου.");
                model.FieldType = (model.FieldType ?? "").Trim();
                if (row != null && !PresentationCopy.IsExtra(row.TextKind, row.FieldType))
                    return HttpNotFound();
                if (!PresentationCopy.IsExtra(model.TextKind, model.FieldType))
                    ModelState.AddModelError("FieldType", "Το πεδίο δεν είναι διαθέσιμο στα πρόσθετα στοιχεία.");
                if (string.IsNullOrEmpty(model.FieldType)) ModelState.AddModelError("FieldType", "Απαιτείται πεδίο.");
                if (model.TextKind == "Item" && model.FieldType != "Text" && row == null)
                    ModelState.AddModelError("FieldType", "Τα στοιχεία λίστας χρησιμοποιούν το πεδίο Text.");

                if (model.TextKind == "Item" && model.IconPath != row?.IconPath &&
                    PresentationTemplates.IsIconPath(model.IconPath) &&
                    !HouseImages.InFolder(model.IconPath, HouseImages.Presentation(HouseId)) &&
                    !HouseImages.InFolder(model.IconPath, "/img/icons/"))
                    ModelState.AddModelError("IconPath", "Χρησιμοποιήστε το " + HouseImages.Presentation(HouseId) + " ή το /img/icons/.");

                if (model.TextKind == "Section" &&
                    SectionTexts(model.SectionId, model.Usage, model.LanguageId).Any(x =>
                        x.Id != model.Id && x.FieldType == model.FieldType && x.DisplayOrder == model.DisplayOrder))
                    ModelState.AddModelError("", DuplicateFieldMessage);

                if (!ModelState.IsValid)
                {
                    TextChoices(model, ticket);
                    return View(model);
                }

                if (row == null)
                {
                    row = new RentalPresentationTexts { HouseId = HouseId };
                    db.RentalPresentationTexts.Add(row);
                }
                row.LayoutId = model.SectionId;
                row.Usage = model.Usage;
                var changedKind = !string.Equals(row.TextKind, model.TextKind, StringComparison.Ordinal);
                row.TextKind = model.TextKind;
                row.LanguageId = model.LanguageId;
                row.FieldType = model.FieldType;
                row.Value = model.Value ?? "";
                row.DisplayOrder = model.DisplayOrder;
                row.Active = model.Active;
                if (model.TextKind == "Item")
                {
                    row.ItemId = model.ItemId ?? (db.RentalPresentationTexts.Select(x => x.ItemId).Max() ?? 0) + 1;
                    row.ItemName = model.ItemName;
                    row.ItemClass = model.ItemClass;
                    row.IconPath = model.IconPath;
                }
                else if (changedKind)
                {
                    row.ItemId = null;
                    row.ItemName = null;
                    row.ItemClass = null;
                    row.IconPath = null;
                }
                db.SaveChanges();
                tx.Commit();
            }

            CompleteContentTicket(TextTicketsKey, ticket, model.SectionId, model.Usage, model.LanguageId);
            TempData["PresentationMessage"] = "Το κείμενο αποθηκεύτηκε.";
            return Back(model.SectionId, model.Usage, model.LanguageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SaveBlock(PresentationBlockEdit model)
        {
            if (!model.DisplayOrder.HasValue) return new HttpStatusCodeResult(400);
            var displayOrder = model.DisplayOrder.Value;
            if (!ModelState.IsValid || !ValidUsage(model.Usage) || model.HouseId != HouseId ||
                !IsActiveLanguage(model.LanguageId))
                return new HttpStatusCodeResult(400);
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var section = Sections().SingleOrDefault(x => x.Id == model.SectionId);
                if (section == null) return HttpNotFound();
                var scope = SectionTexts(model.SectionId, model.Usage, model.LanguageId)
                    .Where(x => x.DisplayOrder == displayOrder || x.DisplayOrder == model.OriginalOrder)
                    .ToList().Where(PresentationCopy.Managed).ToList();
                var rows = scope.Where(x => x.DisplayOrder == model.OriginalOrder).ToList();
                if (model.Stamp != PresentationCopy.Stamp(rows) || PresentationCopy.DuplicateFields(rows))
                {
                    TempData["BlockError"] = "Η ομάδα άλλαξε ή περιέχει διπλές εγγραφές. Ελέγξτε τις τιμές της.";
                    return Back(model.SectionId, model.Usage, model.LanguageId);
                }

                var existing = rows.ToDictionary(x => x.FieldType, PresentationCopy.FieldComparer);
                var values = new Dictionary<string, string>(PresentationCopy.FieldComparer) {
                    { "Eyebrow", model.Eyebrow }, { "Title", model.Title }, { "Text", model.Body }
                };
                if (section.SectionView == "MapGallery" || existing.ContainsKey("MapUrl"))
                    values["MapUrl"] = model.MapUrl;

                // Editing a block moves its rows by ID. Never replace a different row at the target.
                var writes = values.Where(p => existing.ContainsKey(p.Key) ||
                    !string.IsNullOrWhiteSpace(p.Value)).ToList();
                if (model.OriginalOrder != displayOrder && scope.Any(x =>
                    x.DisplayOrder == displayOrder &&
                    writes.Any(p => PresentationCopy.FieldComparer.Equals(x.FieldType, p.Key))))
                {
                    TempData["BlockError"] = DuplicateFieldMessage;
                    return Back(model.SectionId, model.Usage, model.LanguageId);
                }

                foreach (var pair in writes)
                {
                    RentalPresentationTexts row;
                    if (!existing.TryGetValue(pair.Key, out row))
                    {
                        row = new RentalPresentationTexts { HouseId = HouseId, LayoutId = model.SectionId,
                            LanguageId = model.LanguageId, Usage = model.Usage, TextKind = "Section", FieldType = pair.Key };
                        db.RentalPresentationTexts.Add(row);
                    }
                    row.DisplayOrder = displayOrder;
                    row.Value = pair.Value ?? "";
                    row.Active = model.Enabled != null && model.Enabled.Contains(pair.Key);
                }
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Η ομάδα κειμένων αποθηκεύτηκε.";
            return Back(model.SectionId, model.Usage, model.LanguageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SavePhotoOrder(int sectionId, string usage, int languageId,
            List<PresentationOrderEdit> rows)
        {
            if (!ValidUsage(usage) || !Sections().Any(x => x.Id == sectionId) ||
                !ModelState.IsValid || rows == null || rows.Count == 0 ||
                rows.Select(x => x.Id).Distinct().Count() != rows.Count)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            var ids = rows.Select(x => x.Id).ToList();
            var existing = Photos().Where(x => x.SectionId == sectionId && x.Usage == usage && ids.Contains(x.Id)).ToList();
            if (existing.Count != rows.Count) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            foreach (var input in rows)
            {
                var row = existing.Single(x => x.Id == input.Id);
                row.DisplayOrder = input.DisplayOrder;
                row.Active = input.Active;
            }
            db.SaveChanges();
            TempData["PresentationMessage"] = "Η σειρά των φωτογραφιών αποθηκεύτηκε.";
            return Back(sectionId, usage, languageId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult SaveTextOrder(int sectionId, string usage, int languageId,
            List<PresentationOrderEdit> rows)
        {
            if (!ValidUsage(usage) || !IsActiveLanguage(languageId) || !Sections().Any(x => x.Id == sectionId) ||
                !ModelState.IsValid || rows == null || rows.Count == 0 ||
                rows.Select(x => x.Id).Distinct().Count() != rows.Count)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            var ids = rows.Select(x => x.Id).ToList();
            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var existing = Texts().Where(x => x.TextKind != "Photo" && x.LayoutId == sectionId &&
                    x.Usage == usage && x.LanguageId == languageId && ids.Contains(x.Id)).ToList();
                if (existing.Count != rows.Count || existing.Any(x => !PresentationCopy.IsExtra(x.TextKind, x.FieldType)))
                    return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

                var orders = rows.ToDictionary(x => x.Id, x => x.DisplayOrder);
                var sectionRows = SectionTexts(sectionId, usage, languageId).ToList();
                var targets = sectionRows.GroupBy(x => orders.ContainsKey(x.Id) ? orders[x.Id] : x.DisplayOrder);
                if (targets.Any(g => g.GroupBy(x => x.FieldType, PresentationCopy.FieldComparer)
                    .Any(field => field.Count() > 1 && field.Any(x => orders.ContainsKey(x.Id)))))
                {
                    TempData["BlockError"] = DuplicateFieldMessage;
                    return Back(sectionId, usage, languageId);
                }
                foreach (var input in rows)
                {
                    var row = existing.Single(x => x.Id == input.Id);
                    row.DisplayOrder = input.DisplayOrder;
                    row.Active = input.Active;
                }
                db.SaveChanges();
                tx.Commit();
            }
            TempData["PresentationMessage"] = "Η σειρά των κειμένων αποθηκεύτηκε.";
            return Back(sectionId, usage, languageId);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}

