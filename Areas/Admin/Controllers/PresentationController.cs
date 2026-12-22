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

        private static bool ValidUsage(string usage)
        {
            return usage == "Main" || usage == "Detail";
        }

        private List<PresentationSectionChoice> SectionChoices()
        {
            var rows = Sections().AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();
            var results = new List<PresentationSectionChoice>();
            var seen = new HashSet<int>();
            Action<RentalPresentationSections, int> add = null;
            add = (row, depth) =>
            {
                if (!seen.Add(row.Id)) return;
                results.Add(new PresentationSectionChoice
                {
                    Id = row.Id, Name = row.Name, Depth = depth,
                    Active = row.Active, DisplayOrder = row.DisplayOrder
                });
                foreach (var child in rows.Where(x => x.ParentId == row.Id))
                    add(child, depth + 1);
            };

            foreach (var root in rows.Where(x => !x.ParentId.HasValue)) add(root, 0);
            foreach (var orphan in rows.Where(x => !seen.Contains(x.Id))) add(orphan, 0);
            return results;
        }

        private List<RentalLanguage> Languages()
        {
            return db.RentalLanguage.AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();
        }

        private void CommonChoices(int sectionId, string usage, int? languageId = null)
        {
            ViewBag.SectionId = new SelectList(SectionChoices().Select(x => new
            {
                x.Id,
                Label = new string('·', Math.Min(x.Depth, 10)) + " " + x.Name
                    + (x.Active ? "" : " (ανενεργή)")
            }), "Id", "Label", sectionId);
            ViewBag.Usage = new SelectList(new[] { "Main", "Detail" }, usage);
            ViewBag.LanguageId = new SelectList(Languages(), "Id", "Name", languageId);
        }

        private ActionResult Back(int sectionId, string usage, int? languageId = null)
        {
            return RedirectToAction("Index", new { id = sectionId, usage, languageId });
        }

        public ActionResult Index(int? id, string usage = null, int? languageId = null)
        {
            var choices = SectionChoices();
            var languages = Languages();
            var language = languageId ?? (languages.Any(x => x.Id == 2) ? 2 :
                languages.Select(x => x.Id).FirstOrDefault());
            if (!languages.Any(x => x.Id == language) && languages.Count > 0) language = languages[0].Id;
            var section = id.HasValue ? Sections().AsNoTracking().SingleOrDefault(x => x.Id == id.Value) : null;
            if (id.HasValue && section == null) return HttpNotFound();
            if (section == null && choices.Count > 0)
            {
                var choice = choices.FirstOrDefault(x => x.Depth == 1 && x.Active) ?? choices[0];
                section = Sections().AsNoTracking().Single(x => x.Id == choice.Id);
            }

            if (!ValidUsage(usage))
                usage = section == null || section.ShowOnIndex || !section.ParentId.HasValue ? "Main" : "Detail";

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
                model.Photos = Photos().AsNoTracking().Where(x => x.LayoutId == sectionId && x.Usage == usage)
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();
                model.Texts = Texts().AsNoTracking().Where(x => x.LayoutId == sectionId && x.Usage == usage &&
                    x.LanguageId == language).OrderBy(x => x.DisplayOrder).ThenBy(x => x.TextKind)
                    .ThenBy(x => x.FieldType).ThenBy(x => x.Id).ToList();
            }
            return View(model);
        }

        private void SectionOptions(PresentationSectionEdit model)
        {
            var rows = Sections().AsNoTracking().ToList();
            var blocked = new HashSet<int>();
            if (model.Id > 0) blocked.Add(model.Id);
            bool more;
            do
            {
                more = false;
                foreach (var x in rows.Where(x => x.ParentId.HasValue && blocked.Contains(x.ParentId.Value)))
                    if (blocked.Add(x.Id)) more = true;
            } while (more);
            ViewBag.ParentId = new SelectList(SectionChoices().Where(x => !blocked.Contains(x.Id)).Select(x => new
            {
                x.Id, Label = new string('·', Math.Min(x.Depth, 10)) + " " + x.Name
            }), "Id", "Label", model.ParentId);

            var styles = rows.Select(x => x.HtmlStyle).Concat(new[] {
                "Signature", "Atelier", "HeroIntro", "CarouselText", "StoryOverview", "IconList",
                "GuestReviews", "ImageTextLink", "EditorialGallery", "GuestGuide", "LegalText",
                "PhotoStory", "PhotoGallery", "GroupedGallery", "GroupedList", "InfoList",
                "TabbedInfo", "ImageText", "MapGallery", "DetailList", "ServiceDetail"
            }).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();
            var templates = rows.Select(x => x.PageTemplate).Concat(new[] {
                "Index", "StoryPage", "BookingPage", "GuestGuide", "LegalText"
            }).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();
            ViewBag.HtmlStyle = new SelectList(styles, model.HtmlStyle);
            ViewBag.PageTemplate = new SelectList(templates, model.PageTemplate);
        }

        [HttpGet]
        public ActionResult EditSection(int? id, int? parentId)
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
                    HtmlStyle = row.HtmlStyle, PageTemplate = row.PageTemplate,
                    DisplayOrder = row.DisplayOrder, HasCategories = row.HasCategories,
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
            SectionOptions(model);
            return View(model);
        }

        private static bool SafeTemplateName(string value)
        {
            return string.IsNullOrWhiteSpace(value) ||
                System.Text.RegularExpressions.Regex.IsMatch(value, @"\A[A-Za-z][A-Za-z0-9_]*\z");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditSection(PresentationSectionEdit model)
        {
            var row = model.Id == 0 ? null : Sections().SingleOrDefault(x => x.Id == model.Id);
            if (model.Id != 0 && row == null) return HttpNotFound();
            model.IsRoot = row != null && !row.ParentId.HasValue;
            model.Name = (model.Name ?? "").Trim();
            if (!PresentationTemplates.ValidSlug(model.Name))
                ModelState.AddModelError("Name", "Χρησιμοποιήστε λατινικούς χαρακτήρες, αριθμούς και παύλες.");
            if (Sections().Any(x => x.Id != model.Id && x.Name == model.Name))
                ModelState.AddModelError("Name", "Υπάρχει ήδη ενότητα με αυτό το όνομα.");
            if (!SafeTemplateName(model.HtmlStyle) || !SafeTemplateName(model.PageTemplate))
                ModelState.AddModelError("", "Μη έγκυρο όνομα template.");

            if (model.IsRoot)
            {
                model.ParentId = null;
                model.Active = true;
                model.PageTemplate = "Index";
                model.ShowOnIndex = false;
                if (string.IsNullOrWhiteSpace(model.HtmlStyle) ||
                    !SafeTemplateName(model.HtmlStyle) ||
                    !System.Web.Hosting.HostingEnvironment.VirtualPathProvider.FileExists(
                        "~/Views/Shared/_Layout" + model.HtmlStyle + ".cshtml"))
                    ModelState.AddModelError("HtmlStyle", "Επιλέξτε διαθέσιμο template για την αρχική.");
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
                if (string.Equals(model.PageTemplate, "Index", StringComparison.OrdinalIgnoreCase))
                    ModelState.AddModelError("PageTemplate", "Το Index χρησιμοποιείται μόνο στην αρχική.");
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
            row.HtmlStyle = string.IsNullOrWhiteSpace(model.HtmlStyle) ? null : model.HtmlStyle.Trim();
            row.PageTemplate = string.IsNullOrWhiteSpace(model.PageTemplate) ? null : model.PageTemplate.Trim();
            row.DisplayOrder = model.DisplayOrder;
            row.HasCategories = model.HasCategories;
            row.ShowOnIndex = model.ShowOnIndex;
            row.MainMenu = model.MainMenu;
            row.FooterMenu = model.FooterMenu;
            row.Active = model.Active;
            db.SaveChanges();
            TempData["PresentationMessage"] = "Η ενότητα αποθηκεύτηκε.";
            return Back(row.Id, "Main");
        }

        // One ticket per displayed edit form. MVC's read/write session lock serializes
        // repeated POSTs from the same browser, including slow uploads.
        private const string PhotoTicketsKey = "Presentation.PhotoSaveTickets";

        [Serializable]
        private sealed class PhotoSaveTicket
        {
            public Guid Token { get; set; }
            public int HouseId { get; set; }
            public int RecordId { get; set; }
            public int SectionId { get; set; }
            public string Usage { get; set; }
            public DateTime IssuedUtc { get; set; }
            public bool Completed { get; set; }
        }

        private sealed class PhotoOrderConflictException : Exception { }

        private List<PhotoSaveTicket> PhotoTickets()
        {
            var tickets = Session[PhotoTicketsKey] as List<PhotoSaveTicket>;
            if (tickets == null)
            {
                tickets = new List<PhotoSaveTicket>();
                Session[PhotoTicketsKey] = tickets;
            }
            return tickets;
        }

        private void IssuePhotoTicket(PresentationPhotoEdit model)
        {
            var tickets = PhotoTickets();
            var now = DateTime.UtcNow;
            tickets.RemoveAll(x => x.IssuedUtc < now.AddHours(-2));
            while (tickets.Count >= 64) tickets.RemoveAt(0);
            var ticket = new PhotoSaveTicket
            {
                Token = Guid.NewGuid(), HouseId = HouseId, RecordId = model.Id,
                SectionId = model.SectionId, Usage = model.Usage, IssuedUtc = now
            };
            tickets.Add(ticket);
            Session[PhotoTicketsKey] = tickets;
            model.PhotoSaveToken = ticket.Token.ToString("N");
        }

        private bool PhotoOrderOccupied(PresentationPhotoEdit model)
        {
            return model.Active && Photos().Any(x => x.Id != model.Id && x.Active &&
                x.LayoutId == model.SectionId && x.Usage == model.Usage &&
                x.DisplayOrder == model.DisplayOrder);
        }

        private void PhotoOrderError()
        {
            ModelState.AddModelError("DisplayOrder",
                "Υπάρχει ήδη ενεργή φωτογραφία με αυτή τη σειρά στην ίδια ενότητα και χρήση. Επιλέξτε διαφορετικό DisplayOrder.");
        }

        private void PhotoChoices(PresentationPhotoEdit model)
        {
            CommonChoices(model.SectionId, model.Usage);
            ViewBag.Paths = PresentationPhotoFiles.LibraryPaths(Server);
            ViewBag.Aspect = new SelectList(new[] { "Original", "16:9", "4:3", "3:2", "1:1" }, model.Aspect);
        }

        [HttpGet]
        public ActionResult EditPhoto(int? id, int? sectionId, string usage = "Detail")
        {
            PresentationPhotoEdit model;
            // The section list supplies sectionId for a NEW assignment. Never mistake
            // an ambient route id (the section id) for an existing photo record.
            if (id.HasValue && !sectionId.HasValue)
            {
                var row = Photos().SingleOrDefault(x => x.Id == id.Value);
                if (row == null || !row.LayoutId.HasValue) return HttpNotFound();
                model = new PresentationPhotoEdit
                {
                    Id = row.Id, SectionId = row.LayoutId.Value, Usage = row.Usage,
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
                    DisplayOrder = (Photos().Where(x => x.LayoutId == sectionId && x.Usage == usage)
                        .Select(x => (int?)x.DisplayOrder).Max() ?? 0) + 1
                };
            }
            IssuePhotoTicket(model);
            Response.Cache.SetNoStore();
            PhotoChoices(model);
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditPhoto(PresentationPhotoEdit model, HttpPostedFileBase upload)
        {
            Guid token;
            var tickets = PhotoTickets();
            var ticket = Guid.TryParse(model.PhotoSaveToken, out token)
                ? tickets.FirstOrDefault(x => x.Token == token && x.HouseId == HouseId &&
                    x.RecordId == model.Id && x.IssuedUtc >= DateTime.UtcNow.AddHours(-2))
                : null;
            if (ticket == null)
                return new HttpStatusCodeResult(HttpStatusCode.Conflict,
                    "Photo form expired. Reopen the photo editor before saving.");

            if (ticket.Completed)
            {
                TempData["PresentationMessage"] = "Η φωτογραφία είχε ήδη αποθηκευτεί. Δεν έγινε δεύτερη καταχώρηση.";
                return Back(ticket.SectionId, ticket.Usage);
            }

            var row = model.Id == 0 ? null : Photos().SingleOrDefault(x => x.Id == model.Id);
            if (model.Id != 0 && row == null) return HttpNotFound();
            if (!Sections().Any(x => x.Id == model.SectionId) || !ValidUsage(model.Usage))
                ModelState.AddModelError("", "Μη έγκυρη ενότητα ή χρήση.");
            if (!new[] { "Original", "16:9", "4:3", "3:2", "1:1" }.Contains(model.Aspect))
                ModelState.AddModelError("Aspect", "Μη έγκυρη αναλογία.");

            // Only active photos compete for the same display position.
            if (ModelState.IsValid && PhotoOrderOccupied(model)) PhotoOrderError();

            var uploaded = upload != null && upload.ContentLength > 0;
            model.PhotoPath = (model.PhotoPath ?? "").Trim();
            if (!uploaded)
            {
                if (PresentationPhotoFiles.IsLocalImage(model.PhotoPath))
                {
                    model.PhotoPath = model.PhotoPath.TrimStart('~');
                    if ((row == null || !string.Equals(row.PhotoPath, model.PhotoPath, StringComparison.OrdinalIgnoreCase)
                        || model.Aspect != "Original" || model.MaxWidth > 0) &&
                        !System.IO.File.Exists(PresentationPhotoFiles.PhysicalPath(Server, model.PhotoPath)))
                        ModelState.AddModelError("PhotoPath", "Η εικόνα δεν υπάρχει στον τοπικό φάκελο.");
                }
                else if (!PresentationPhotoFiles.ExternalImage(model.PhotoPath))
                    ModelState.AddModelError("PhotoPath", "Επιλέξτε έγκυρη τοπική εικόνα ή URL.");
            }

            if (!ModelState.IsValid)
            {
                PhotoChoices(model);
                return View(model);
            }

            PresentationPhotoFiles.Result written = null;
            try
            {
                var sourceChanged = row == null ||
                    !string.Equals(row.PhotoPath, model.PhotoPath, StringComparison.OrdinalIgnoreCase);
                written = PresentationPhotoFiles.Save(Server, HouseId, model.PhotoPath,
                    upload, model.Aspect, model.MaxWidth, model.CropX, model.CropY, sourceChanged);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is IOException ||
                ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.ExternalException)
            {
                ModelState.AddModelError("", ex is InvalidOperationException ? ex.Message :
                    "Η επεξεργασία ή αποθήκευση της εικόνας απέτυχε.");
                PhotoChoices(model);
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

                    if (row == null || !string.Equals(row.PhotoPath, finalPath, StringComparison.OrdinalIgnoreCase))
                    {
                        var existing = Photos().Where(x => x.PhotoPath == finalPath)
                            .Select(x => (int?)x.PhotoId).FirstOrDefault();
                        var next = existing ?? Math.Max(
                            db.RentalPresentationPhotos.Select(x => (int?)x.PhotoId).Max() ?? 0,
                            db.RentalPhotos.Select(x => (int?)x.Id).Max() ?? 0) + 1;
                        if (row == null)
                        {
                            row = new RentalPresentationPhotos { HouseId = HouseId };
                            db.RentalPresentationPhotos.Add(row);
                        }
                        row.PhotoId = next;
                    }

                    row.Name = finalName;
                    row.PhotoPath = finalPath;
                    row.LayoutId = model.SectionId;
                    row.Usage = model.Usage;
                    row.Active = model.Active;
                    row.DisplayOrder = model.DisplayOrder;
                    row.Portrait = written == null ? model.Portrait : written.Portrait;
                    if (row.Id > 0)
                    {
                        var captions = Texts().Where(x => x.PhotoRecordId == row.Id).ToList();
                        foreach (var caption in captions)
                        {
                            caption.LayoutId = row.LayoutId;
                            caption.Usage = row.Usage;
                        }
                    }

                    db.SaveChanges();
                    tx.Commit();
                }
            }
            catch (PhotoOrderConflictException)
            {
                PresentationPhotoFiles.DeleteCreatedFiles(written);
                PhotoOrderError();
                PhotoChoices(model);
                return View(model);
            }
            catch
            {
                PresentationPhotoFiles.DeleteCreatedFiles(written);
                throw;
            }

            // Mark the ticket complete only after the database transaction committed.
            ticket.SectionId = model.SectionId;
            ticket.Usage = model.Usage;
            ticket.Completed = true;
            Session[PhotoTicketsKey] = tickets;

            var sectionName = Sections().Where(x => x.Id == model.SectionId)
                .Select(x => x.Name).FirstOrDefault();
            TempData["PresentationMessage"] = (written == null ? "Η φωτογραφία αποθηκεύτηκε." :
                "Η φωτογραφία αποθηκεύτηκε σε JPG και WebP (ποιότητα 88).") +
                " Ενότητα: " + sectionName + " / " + model.Usage;
            return Back(model.SectionId, model.Usage);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeletePhoto(int photoRecordId, int sectionId, string usage, int languageId)
        {
            if (photoRecordId <= 0 || !ValidUsage(usage) || !Sections().Any(x => x.Id == sectionId))
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                // Id identifies an assignment; PhotoId can legitimately appear in many sections.
                var row = Photos().SingleOrDefault(x => x.Id == photoRecordId &&
                    x.LayoutId == sectionId && x.Usage == usage);
                if (row == null) return HttpNotFound();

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

        // A caption belongs to one photo assignment, not to the section as a whole.
        private IQueryable<RentalPresentationTexts> PhotoCaptions(int sectionId, string usage, int languageId, int photoRecordId)
        {
            return Texts().Where(x => x.TextKind == "Photo" && x.LayoutId == sectionId &&
                x.Usage == usage && x.LanguageId == languageId && x.PhotoRecordId == photoRecordId);
        }

        private void TextChoices(PresentationTextEdit model)
        {
            CommonChoices(model.SectionId, model.Usage, model.LanguageId);
            ViewBag.TextKind = new SelectList(new[] { "Section", "Item", "Photo" }, model.TextKind);
            var fields = Texts().AsNoTracking().Select(x => x.FieldType).Distinct().ToList();
            ViewBag.Fields = fields.Concat(new[] { "Title", "Eyebrow", "Headline", "Description",
                "Text", "Tagline", "Icon" }).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).ToList();
            ViewBag.PhotoRecordId = new SelectList(Photos().AsNoTracking()
                .Where(x => x.LayoutId.HasValue)
                .OrderBy(x => x.LayoutId).ThenBy(x => x.Usage).ThenBy(x => x.DisplayOrder).ToList()
                .Select(x => new { x.Id, Label = x.LayoutId + " / " + x.Usage + " / " + x.Name }),
                "Id", "Label", model.PhotoRecordId);

            if (model.CaptionMode && model.PhotoRecordId.HasValue)
            {
                ViewBag.CaptionSectionName = Sections().Where(x => x.Id == model.SectionId)
                    .Select(x => x.Name).FirstOrDefault();
                ViewBag.CaptionPhotoName = Photos().Where(x => x.Id == model.PhotoRecordId.Value)
                    .Select(x => x.Name).FirstOrDefault();
                ViewBag.CaptionRecords = PhotoCaptions(model.SectionId, model.Usage, model.LanguageId,
                    model.PhotoRecordId.Value).AsNoTracking().OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.FieldType).ThenBy(x => x.Id).ToList();
            }
        }

        [HttpGet]
        public ActionResult EditText(int? id, int? sectionId, string usage = "Detail", int languageId = 2,
            int? photoRecordId = null, bool newCaption = false)
        {
            PresentationTextEdit model;
            // New section text or caption context takes precedence over an ambient route id.
            if (id.HasValue && !sectionId.HasValue && !photoRecordId.HasValue)
            {
                var row = Texts().SingleOrDefault(x => x.Id == id.Value);
                if (row == null || !row.LayoutId.HasValue) return HttpNotFound();
                model = new PresentationTextEdit
                {
                    Id = row.Id, SectionId = row.LayoutId.Value, Usage = row.Usage,
                    TextKind = row.TextKind, LanguageId = row.LanguageId, FieldType = row.FieldType,
                    Value = row.Value, DisplayOrder = row.DisplayOrder, Active = row.Active,
                    ItemId = row.ItemId, ItemName = row.ItemName, ItemClass = row.ItemClass,
                    IconPath = row.IconPath, PhotoRecordId = row.PhotoRecordId,
                    CaptionMode = row.TextKind == "Photo" && row.PhotoRecordId.HasValue
                };
            }
            else
            {
                if (!sectionId.HasValue || !Sections().Any(x => x.Id == sectionId.Value) ||
                    !ValidUsage(usage) || !db.RentalLanguage.Any(x => x.Id == languageId)) return HttpNotFound();
                if (photoRecordId.HasValue && !Photos().Any(x => x.Id == photoRecordId.Value &&
                    x.LayoutId == sectionId && x.Usage == usage)) return HttpNotFound();
                if (photoRecordId.HasValue && !newCaption)
                {
                    var existing = PhotoCaptions(sectionId.Value, usage, languageId, photoRecordId.Value)
                        .OrderByDescending(x => x.Active)
                        .ThenByDescending(x => x.FieldType == "Text" && x.DisplayOrder == 1)
                        .ThenBy(x => x.DisplayOrder).ThenBy(x => x.Id).FirstOrDefault();
                    if (existing != null)
                        return RedirectToAction("EditText", new { id = existing.Id });
                }
                model = new PresentationTextEdit
                {
                    SectionId = sectionId.Value, Usage = usage, LanguageId = languageId,
                    CaptionMode = photoRecordId.HasValue,
                    Active = true, TextKind = photoRecordId.HasValue ? "Photo" : "Section",
                    FieldType = "Text", DisplayOrder = 1, PhotoRecordId = photoRecordId
                };
            }
            TextChoices(model);
            return View(model);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditText(PresentationTextEdit model)
        {
            var row = model.Id == 0 ? null : Texts().SingleOrDefault(x => x.Id == model.Id);
            if (model.Id != 0 && row == null) return HttpNotFound();

            if (model.CaptionMode)
            {
                if (!model.PhotoRecordId.HasValue || (row != null &&
                    (row.TextKind != "Photo" || row.PhotoRecordId != model.PhotoRecordId ||
                     row.LayoutId != model.SectionId || row.Usage != model.Usage)))
                    return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

                // Do not allow the section-text duplicate check to be applied to a photo caption.
                model.TextKind = "Photo";
                ModelState.Remove("TextKind");
            }

            if (!Sections().Any(x => x.Id == model.SectionId) ||
                !ValidUsage(model.Usage) || !db.RentalLanguage.Any(x => x.Id == model.LanguageId))
                ModelState.AddModelError("", "Μη έγκυρη ενότητα, χρήση ή γλώσσα.");
            if (!new[] { "Section", "Item", "Photo" }.Contains(model.TextKind))
                ModelState.AddModelError("TextKind", "Μη έγκυρος τύπος κειμένου.");
            model.FieldType = (model.FieldType ?? "").Trim();
            if (string.IsNullOrEmpty(model.FieldType)) ModelState.AddModelError("FieldType", "Απαιτείται πεδίο.");
            if (model.TextKind == "Photo" && (!model.PhotoRecordId.HasValue ||
                !Photos().Any(x => x.Id == model.PhotoRecordId.Value &&
                    x.LayoutId == model.SectionId && x.Usage == model.Usage)))
                ModelState.AddModelError("PhotoRecordId", "Επιλέξτε φωτογραφία αυτής της ενότητας και χρήσης.");

            if (model.Active && model.TextKind == "Section" &&
                Texts().Any(x => x.Id != model.Id && x.Active && x.TextKind == "Section" &&
                    x.LayoutId == model.SectionId && x.Usage == model.Usage && x.LanguageId == model.LanguageId &&
                    x.FieldType == model.FieldType && x.DisplayOrder == model.DisplayOrder))
                ModelState.AddModelError("", "Υπάρχει ήδη ενεργό κείμενο με το ίδιο πεδίο, γλώσσα και σειρά.");

            if (model.Active && model.TextKind == "Photo" && model.PhotoRecordId.HasValue &&
                PhotoCaptions(model.SectionId, model.Usage, model.LanguageId, model.PhotoRecordId.Value)
                    .Any(x => x.Id != model.Id && x.Active && x.FieldType == model.FieldType &&
                        x.DisplayOrder == model.DisplayOrder))
                ModelState.AddModelError("", "Υπάρχει ήδη ενεργή λεζάντα για αυτή τη φωτογραφία, με το ίδιο πεδίο, γλώσσα και σειρά. Επιλέξτε την από τις υπάρχουσες λεζάντες.");

            if (!ModelState.IsValid)
            {
                TextChoices(model);
                return View(model);
            }

            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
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
                if (model.TextKind == "Photo") row.PhotoRecordId = model.PhotoRecordId;
                else if (changedKind) row.PhotoRecordId = null;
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

            TempData["PresentationMessage"] = "Το κείμενο αποθηκεύτηκε.";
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
            var existing = Photos().Where(x => x.LayoutId == sectionId && x.Usage == usage && ids.Contains(x.Id)).ToList();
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
            if (!ValidUsage(usage) || !Sections().Any(x => x.Id == sectionId) ||
                !ModelState.IsValid || rows == null || rows.Count == 0 ||
                rows.Select(x => x.Id).Distinct().Count() != rows.Count)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            var ids = rows.Select(x => x.Id).ToList();
            var existing = Texts().Where(x => x.LayoutId == sectionId && x.Usage == usage &&
                x.LanguageId == languageId && ids.Contains(x.Id)).ToList();
            if (existing.Count != rows.Count) return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
            foreach (var input in rows)
            {
                var row = existing.Single(x => x.Id == input.Id);
                row.DisplayOrder = input.DisplayOrder;
                row.Active = input.Active;
            }
            db.SaveChanges();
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
