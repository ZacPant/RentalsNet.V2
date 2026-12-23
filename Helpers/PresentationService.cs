using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public sealed class PresentationService
    {
        public PresentationHome LoadHome(int houseId, int languageId, int version = 1)
        {
            if (houseId <= 0)
                throw new ArgumentOutOfRangeException(nameof(houseId));

            using (var db = new PLweb2Entities())
            {
                var h = db.RentalHouses.AsNoTracking()
                    .Where(x => x.HouseId == houseId)
                    .Select(x => new
                    {
                        x.HouseId, x.Name, x.Address, x.Email, x.Website, x.Logo,
                        x.MetaTitle, x.MetaDescription, x.MetaImage, x.Capacity, x.Mite
                    }).SingleOrDefault();

                if (h == null) return null;

                var divisions = db.RentalDivisions.AsNoTracking()
                    .Where(x => x.HouseId == houseId && x.Active && x.Parent > 0)
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();

                var introDivision = divisions.FirstOrDefault(x => x.FileTypeId == 8);
                var homeParent = introDivision?.Parent;

                var localized = db.RentalGlobalization.AsNoTracking()
                    .Where(x => x.HouseId == houseId &&
                        (x.LanguageId == languageId || x.LanguageId == 1) &&
                        x.FileId.HasValue &&
                        (x.FieldType == "Title" ||
                         x.FieldType == "Description" ||
                         x.FieldType == "Text"))
                    .Select(x => new
                    {
                        x.Id, x.FileId, x.EntityId,
                        x.FieldType, x.LanguageId, x.Value
                    }).ToList()
                    .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                    .OrderByDescending(x => x.LanguageId == languageId)
                    .ThenBy(x => x.Id)
                    .GroupBy(x => Tuple.Create(x.FileId.Value, x.EntityId, x.FieldType))
                    .ToDictionary(g => g.Key, g => g.First().Value);

                Func<int, int, string, string> read = (fileId, entityId, field) =>
                {
                    string value;
                    return localized.TryGetValue(
                        Tuple.Create(fileId, entityId, field), out value)
                        ? PlainText(value) : string.Empty;
                };

                var rawPhotos = LoadSourcePhotos(db, houseId, version);

                var photos = rawPhotos.Select(x => new PresentationPhoto
                {
                    Id = x.Id,
                    DivisionId = x.DivId,
                    Url = version >= 2 ? LayoutAssetPath(x.PhotoPath) : AssetPath(x.PhotoPath),
                    Main = x.Main,
                    Gallery = x.Gallery,
                    Portrait = x.Orient,
                    DisplayOrder = x.DisplayOrder,
                    Alt = read(x.FileTypeId, x.Id, "Title"),
                    Caption = read(x.FileTypeId, x.Id, "Text")
                }).Where(x => !string.IsNullOrEmpty(x.Url)).ToList();

                var photoGroups = photos.ToLookup(p => p.DivisionId);

                var publicDetails = db.RentalKeimena.AsNoTracking()
                    .Where(x => x.HouseId == houseId && x.Active && x.uClass == "3")
                    .OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.Id)
                    .Select(x => new { x.Id, x.FileTypeId, x.DivId, x.Icon })
                    .ToList()
                    .ToLookup(x => x.DivId);

                var children = divisions.ToLookup(x => x.Parent);

                Func<int, List<PresentationDetail>> readDetails = id => publicDetails[id]
                    .Select(x => new PresentationDetail
                    {
                        Text = read(x.FileTypeId, x.Id, "Text"),
                        IconUrl = string.IsNullOrWhiteSpace(x.Icon) || x.Icon.Trim().EndsWith("/") ? null : VersionedAssetPath(x.Icon, houseId, version)
                    }).Where(x => !string.IsNullOrWhiteSpace(x.Text)).ToList();

                Func<RentalDivisions, PresentationSection> section = d =>
                {
                    var items = photoGroups[d.Id].ToList();
                    var main = items.FirstOrDefault(p => p.Main && !p.Portrait);
                    var icon = VersionedAssetPath(d.Icon, houseId, version);

                    return new PresentationSection
                    {
                        Id = d.Id,
                        Name = d.Name,
                        Title = read(d.FileTypeId, d.Id, "Title"),
                        Description = read(d.FileTypeId, d.Id, "Description"),
                        Text = read(d.FileTypeId, d.Id, "Text"),
                        HtmlStyle = d.HtmlStyle,
                        RouteAction = d.FilePath,
                        ExternalUrl = string.Equals(d.HtmlStyle, "GOOGLE", StringComparison.OrdinalIgnoreCase)
                            ? SafeExternalUrl(read(d.FileTypeId, d.Id, "Text")) : null,
                        DetailGroups = new[] { new PresentationDetailGroup { Items = readDetails(d.Id) } }
                            .Where(g => g.Items.Count > 0).ToList(),
                        Photos = items,
                        ImageUrl = !string.IsNullOrEmpty(icon)
                            ? icon : (main ?? items.FirstOrDefault())?.Url,
                        PublicDetails = publicDetails[d.Id]
                            .Select(x => read(x.FileTypeId, x.Id, "Text"))
                            .Where(x => !string.IsNullOrWhiteSpace(x))
                            .ToList()
                    };
                };

                var homeItems = homeParent.HasValue
                    ? children[homeParent].ToList()
                    : new List<RentalDivisions>();

                var intro = homeItems
                    .Where(x => x.FileTypeId == 8)
                    .Select(section).ToList();

                var sections = homeItems
                    .Where(x => x.MainMenu && x.FileTypeId == 1)
                    .Select(d =>
                    {
                        var item = section(d);
                        item.Children = children[d.Id]
                            .Where(x => x.FileTypeId == 2)
                            .Select(child =>
                            {
                                var sub = section(child);

                                sub.PublicDetails.AddRange(children[child.Id]
                                    .SelectMany(c => publicDetails[c.Id])
                                    .Select(x => read(x.FileTypeId, x.Id, "Text"))
                                    .Where(x => !string.IsNullOrWhiteSpace(x)));

                                foreach (var category in children[child.Id])
                                {
                                    var rows = readDetails(category.Id);
                                    if (rows.Count > 0)
                                    {
                                        sub.DetailGroups.Add(new PresentationDetailGroup
                                        {
                                            Title = category.HasCategories
                                                ? read(category.FileTypeId, category.Id, "Title") : null,
                                            Items = rows
                                        });
                                    }
                                }

                                return sub;
                            }).ToList();

                        return item;
                    }).ToList();

                var gallery = photos.Where(x => x.Gallery).ToList();

                var hero = gallery.FirstOrDefault(x => x.Main && !x.Portrait)
                    ?? gallery.FirstOrDefault(x => !x.Portrait)
                    ?? photos.FirstOrDefault(x => x.Main && !x.Portrait);

                if (hero == null)
                {
                    var fallback = VersionedAssetPath(h.MetaImage, houseId, version);
                    if (!string.IsNullOrEmpty(fallback))
                        hero = new PresentationPhoto
                        {
                            Url = fallback,
                            Alt = h.Name
                        };
                }

                var reviewQuery = db.RentalReviews.AsNoTracking()
                    .Where(x => x.HouseId == houseId && x.Active &&
                        x.Comment != null && x.Comment != "");

                var allReviews = reviewQuery
                    .OrderByDescending(x => x.ComDate)
                    .Select(x => new { x.Comment, x.GuestName, x.Rating })
                    .ToList();

                var featured = allReviews.Take(25).ToList();

                var review = featured.FirstOrDefault(
                    x => (x.Rating ?? "").Trim() == "5" &&
                         x.Comment.Length > 150)
                    ?? featured.FirstOrDefault();

                return new PresentationHome
                {
                    HouseId = h.HouseId,
                    Name = h.Name,
                    Address = h.Address,
                    Email = h.Email,
                    RegistrationNumber = PlainText(h.Mite),
                    AwardIds = version >= 2 ? db.RentalAwards.AsNoTracking()
                        .Where(x => x.HouseId == houseId && x.Contents != null)
                        .OrderByDescending(x => x.Main).ThenByDescending(x => x.InsDate)
                        .Select(x => x.Id).ToList() : new List<int>(),
                    SocialLinks = version >= 2
                        ? LoadSocialLinks(db, houseId)
                        : new List<PresentationPublicLink>(),
                    Website = WebsiteUrl(h.Website),
                    LogoUrl = VersionedAssetPath(h.Logo, houseId, version),
                    MetaTitle = PlainText(h.MetaTitle),
                    MetaDescription = PlainText(h.MetaDescription),
                    Capacity = h.Capacity,
                    Intro = intro,
                    Sections = sections,
                    Gallery = gallery,
                    Hero = hero,
                    ReviewCount = allReviews.Count,
                    Reviews = allReviews.Select(x => new PresentationReview
                    {
                        Comment = PlainText(x.Comment),
                        GuestName = PlainText(x.GuestName)
                    }).ToList(),
                    Review = review == null ? null : new PresentationReview
                    {
                        Comment = PlainText(review.Comment),
                        GuestName = PlainText(review.GuestName)
                    }
                };
            }
        }

        private static List<PresentationPublicLink> LoadSocialLinks(
            PLweb2Entities db, int houseId)
        {
            return db.RentalThirdPartyData.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.Social)
                .OrderBy(x => x.Id)
                .Select(x => new { x.Partner, x.confirmUrl, x.cancelUrl })
                .ToList()
                .Select(x => new PresentationPublicLink
                {
                    Name = PlainText(x.Partner),
                    Url = SafeExternalUrl(x.confirmUrl),
                    IconClass = SocialIconClass(x.cancelUrl)
                })
                .Where(x => !String.IsNullOrWhiteSpace(x.Name) &&
                            !String.IsNullOrWhiteSpace(x.Url))
                .ToList();
        }

        // The Classic footer already stores Font Awesome brand icons in cancelUrl.
        // Reuse the configured icon, allowing only a brand icon class token.
        private static string SocialIconClass(string value)
        {
            var match = Regex.Match((value ?? "").Trim(),
                @"\A(?:(?:fab|fa-brands|fa)\s+)?(fa-[a-z0-9-]+)(?:\s+fa-fw)?\z",
                RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }

        public PresentationHome LoadSiteIdentity(
            int houseId, int version)
        {
            using (var db = new PLweb2Entities())
            {
                var h = db.RentalHouses.AsNoTracking()
                    .Where(x => x.HouseId == houseId)
                    .Select(x => new
                    {
                        x.HouseId, x.Name, x.Address, x.Email,
                        x.Website, x.Logo,
                        x.MetaTitle, x.MetaDescription, x.Mite
                    }).SingleOrDefault();

                if (h == null) return null;

                return new PresentationHome
                {
                    HouseId = h.HouseId,
                    Name = h.Name,
                    Address = h.Address,
                    Email = h.Email,
                    RegistrationNumber = PlainText(h.Mite),
                    AwardIds = version >= 2 ? db.RentalAwards.AsNoTracking()
                        .Where(x => x.HouseId == houseId && x.Contents != null)
                        .OrderByDescending(x => x.Main).ThenByDescending(x => x.InsDate)
                        .Select(x => x.Id).ToList() : new List<int>(),
                    SocialLinks = version >= 2
                        ? LoadSocialLinks(db, houseId)
                        : new List<PresentationPublicLink>(),
                    Website = WebsiteUrl(h.Website),
                    LogoUrl = VersionedAssetPath(
                        h.Logo, houseId, version),
                    MetaTitle = PlainText(h.MetaTitle),
                    MetaDescription = PlainText(h.MetaDescription)
                };
            }
        }

        public PresentationLayoutNode LoadLayout(
            int houseId, int languageId, int version, bool detail = false)
        {
            using (var db = new PLweb2Entities())
            {
                if (version >= 2 && db.RentalPresentationSections
                    .AsNoTracking().Any(x => x.HouseId == houseId &&
                        !x.ParentId.HasValue && x.Active))
                {
                    return LoadOrderedLayout(db, houseId, languageId, detail);
                }

                // Compatibility path for sites not migrated to ordered content.
                var rows =
                    db.Database.SqlQuery<PresentationLayoutRow>(@"
                        SELECT L.Id AS LayoutId,
                               L.DivisionId,
                               L.ParentLayoutId,
                               D.FileTypeId,
                               D.Name AS SourceName,
                               D.Icon AS SourceIcon,
                               D.FilePath AS SourceAction,
                               L.Name,
                               L.HtmlStyle,
                               L.PageTemplate,
                               L.DisplayOrder,
                               L.ShowOnIndex,
                               L.MainMenu,
                               L.FooterMenu
                        FROM dbo.RentalDivisionLayouts L
                        JOIN dbo.RentalDivisions D
                            ON D.Id = L.DivisionId
                        WHERE L.Version = @p1
                            AND L.Active = 1
                            AND D.HouseId = @p0
                        ORDER BY L.DisplayOrder, L.Id",
                        houseId, version).ToList();

                var content = db.RentalGlobalization
                    .AsNoTracking()
                    .Where(x => x.HouseId == houseId &&
                        (x.LanguageId == languageId ||
                         x.LanguageId == 1) &&
                        x.FileId.HasValue)
                    .Select(x => new
                    {
                        x.Id, x.FileId, x.EntityId,
                        x.FieldType, x.LanguageId, x.Value
                    }).ToList();

                var photos =
                    db.Database.SqlQuery<PresentationLayoutPhotoRow>(@"
                        SELECT M.LayoutId,
                               M.PhotoId,
                               M.PhotoRole,
                               M.Active,
                               P.DivId AS SourceDivisionId,
                               P.FileTypeId AS SourceFileTypeId,
                               P.Main AS SourceMain,
                               P.Orient AS Portrait,
                               CASE WHEN @p1 >= 2 THEN COALESCE(NULLIF(P.PhotoPathV2, N''), P.PhotoPath) ELSE P.PhotoPath END AS PhotoPath,
                               CAST(NULL AS nvarchar(max)) AS ImageTitle,
                               CAST(M.DisplayOrder AS int) AS DisplayOrder
                        FROM dbo.RentalLayoutPhotos M
                        JOIN dbo.RentalPhotos P
                            ON P.Id = M.PhotoId
                        JOIN dbo.RentalDivisionLayouts L
                            ON L.Id = M.LayoutId
                        JOIN dbo.RentalDivisions D
                            ON D.Id = L.DivisionId
                        WHERE L.Version = @p1
                            AND L.Active = 1
                            AND (@p1 >= 2 OR P.Active = 1)
                            AND D.HouseId = @p0
                            AND P.HouseId = @p0
                        ORDER BY M.DisplayOrder, M.PhotoId",
                        houseId, version).ToList();

                foreach (var photo in photos)
                    photo.PhotoPath = LayoutAssetPath(photo.PhotoPath);

                var originalContent = content
                    .Where(x => x.FileId.HasValue &&
                        !string.IsNullOrWhiteSpace(x.Value))
                    .OrderByDescending(
                        x => x.LanguageId == languageId)
                    .ThenBy(x => x.Id)
                    .GroupBy(x => Tuple.Create(
                        x.FileId.Value,
                        x.EntityId,
                        x.FieldType))
                    .ToDictionary(g => g.Key, g => g.First().Value);

                Func<int, int, string, string> read =
                    (fileId, entityId, field) =>
                    {
                        string value;

                        return originalContent.TryGetValue(
                            Tuple.Create(fileId, entityId, field),
                            out value)
                            ? PlainText(value) : string.Empty;
                    };

                var originalPhotos = LoadSourcePhotos(db, houseId, version)
                    .Select(x => new PresentationPhoto
                    {
                        Id = x.Id,
                        DivisionId = x.DivId,
                        Url = LayoutAssetPath(x.PhotoPath),
                        Main = x.Main,
                        Gallery = x.Gallery,
                        Portrait = x.Orient,
                        DisplayOrder = x.DisplayOrder,
                        Alt = read(x.FileTypeId, x.Id, "Title"),
                        Caption = read(x.FileTypeId, x.Id, "Text")
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Url))
                    .ToList();

                var photosByDivision =
                    originalPhotos.ToLookup(x => x.DivisionId);

                foreach (var photo in photos)
                {
                    photo.Alt = read(
                        photo.SourceFileTypeId,
                        photo.PhotoId, "Title");

                    photo.Caption = read(
                        photo.SourceFileTypeId,
                        photo.PhotoId, "Text");
                }

                var detailRows = db.RentalKeimena
                    .AsNoTracking()
                    .Where(x => x.HouseId == houseId &&
                        x.Active && x.uClass == "3")
                    .OrderBy(x => x.DisplayOrder)
                    .ThenBy(x => x.Id)
                    .Select(x => new
                    {
                        x.Id, x.DivId, x.FileTypeId, x.Icon
                    }).ToList()
                    .ToLookup(x => x.DivId);

                var nodes = rows.ToDictionary(
                    r => r.LayoutId,
                    r => new PresentationLayoutNode { Row = r });

                foreach (var row in rows)
                {
                    var node = nodes[row.LayoutId];

                    var fields = content.Where(x =>
                        ((x.FileId == 9 &&
                          x.EntityId == row.LayoutId) ||
                         (x.FileId != 9 &&
                          x.FileId == row.FileTypeId &&
                          x.EntityId == row.DivisionId)) &&
                         !string.IsNullOrWhiteSpace(x.Value))
                        .OrderByDescending(
                            x => x.LanguageId == languageId)
                        .ThenByDescending(x => x.FileId == 9)
                        .ThenBy(x => x.Id);

                    foreach (var field in fields)
                    {
                        if (node.Fields.ContainsKey(field.FieldType))
                            continue;

                        node.Fields[field.FieldType] =
                            PlainText(field.Value);

                        node.HtmlFields[field.FieldType] =
                            field.Value;
                    }

                    node.Photos = photos.Where(p =>
                        p.LayoutId == row.LayoutId &&
                        p.Active &&
                        !string.IsNullOrWhiteSpace(p.PhotoPath))
                        .ToList();

                    var original =
                        photosByDivision[row.DivisionId].ToList();

                    var hasGalleryAssignments = photos.Any(p =>
                        p.LayoutId == row.LayoutId &&
                        p.PhotoRole == "Gallery");

                    var explicitGallery = node.Photos
                        .Where(p => p.PhotoRole == "Gallery")
                        .OrderBy(p => p.DisplayOrder)
                        .ThenBy(p => p.PhotoId)
                        .Select(p => new PresentationPhoto
                        {
                            Id = p.PhotoId,
                            DivisionId = p.SourceDivisionId,
                            Url = p.PhotoPath,
                            Main = p.SourceMain,
                            Gallery = true,
                            Portrait = p.Portrait,
                            DisplayOrder = p.DisplayOrder,
                            Alt = p.Alt,
                            Caption = p.Caption
                        })
                        .ToList();

                    node.GalleryPhotos = hasGalleryAssignments
                        ? explicitGallery : original;

                    var cover = node.Photos.FirstOrDefault(
                        p => p.PhotoRole == "Cover");

                    var mainPhoto = original.FirstOrDefault(
                        p => p.Main && !p.Portrait)
                        ?? original.FirstOrDefault();

                    node.CoverUrl = cover == null
                        ? VersionedAssetPath(row.SourceIcon, houseId, version)
                        : cover.PhotoPath;

                    if (string.IsNullOrWhiteSpace(node.CoverUrl) &&
                        mainPhoto != null)
                    {
                        node.CoverUrl = mainPhoto.Url;
                    }

                    node.Details = detailRows[row.DivisionId]
                        .Select(x => new PresentationDetail
                        {
                            Text = read(x.FileTypeId, x.Id, "Text"),

                            IconUrl = string.IsNullOrWhiteSpace(x.Icon)
                                || x.Icon.Trim().EndsWith("/")
                                ? null : VersionedAssetPath(x.Icon, houseId, version)
                        })
                        .Where(x => !string.IsNullOrWhiteSpace(x.Text))
                        .ToList();

                    PresentationLayoutNode parent;

                    if (row.ParentLayoutId.HasValue &&
                        nodes.TryGetValue(
                            row.ParentLayoutId.Value, out parent))
                    {
                        parent.Children.Add(node);
                    }
                }

                return nodes.Values.SingleOrDefault(
                    x => !x.Row.ParentLayoutId.HasValue);
            }
        }

        private static PresentationLayoutNode LoadOrderedLayout(
            PLweb2Entities db, int houseId, int languageId, bool detail)
        {
            var rows = db.RentalPresentationSections.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.Active)
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();

            // Only legacy operational route names are retained during migration;
            // the hierarchy, images and copy come from the new tables.
            var sourceIds = rows.Where(x => x.SourceDivisionId.HasValue)
                .Select(x => x.SourceDivisionId.Value).Distinct().ToList();

            var routes = db.RentalDivisions.AsNoTracking()
                .Where(x => x.HouseId == houseId && sourceIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.FilePath, x.FileTypeId })
                .ToList().ToDictionary(x => x.Id);

            var usage = detail ? "Detail" : "Main";
            var photos = db.RentalPresentationPhotos.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.LayoutId.HasValue && x.Active && x.Usage == usage)
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();

            var texts = db.RentalPresentationTexts.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.LayoutId.HasValue &&
                    x.Active && x.LanguageId == languageId &&
                    (x.Usage == usage || (x.Usage == "Main" && x.TextKind == "Section" &&
                        (x.FieldType == "MenuTitle" || x.FieldType == "Eyebrow"))))
                .ToList()
                .Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToList();

            // Material icon names are identifiers, independent of the copy slots.
            // An explicit blank or disabled local record suppresses the shared key.
            var icons = db.RentalPresentationTexts.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.LayoutId.HasValue &&
                    x.TextKind == "Section" && x.FieldType == "Icon" && x.Usage == usage &&
                    (x.LanguageId == languageId || x.LanguageId == 1))
                .ToList().ToLookup(x => x.LayoutId.Value);

            var textByLayout = texts.ToLookup(x => x.LayoutId.Value);
            var photoByLayout = photos.ToLookup(x => x.LayoutId.Value);
            var captions = texts.Where(x => x.TextKind == "Photo" &&
                x.PhotoRecordId.HasValue).ToLookup(x => x.PhotoRecordId.Value);

            var nodes = rows.ToDictionary(x => x.Id, x =>
            {
                var old = x.SourceDivisionId.HasValue &&
                    routes.ContainsKey(x.SourceDivisionId.Value)
                    ? routes[x.SourceDivisionId.Value] : null;

                return new PresentationLayoutNode
                {
                    UsesOrderedContent = true,
                    Row = new PresentationLayoutRow
                    {
                        LayoutId = x.Id,
                        DivisionId = x.Id,
                        ParentLayoutId = x.ParentId,
                        Name = x.Name,
                        HtmlStyle = x.HtmlStyle,
                        PageTemplate = x.PageTemplate,
                        HasCategories = x.HasCategories,
                        DisplayOrder = x.DisplayOrder,
                        ShowOnIndex = x.ShowOnIndex,
                        MainMenu = x.MainMenu,
                        FooterMenu = x.FooterMenu,
                        SourceName = old == null ? x.Name : old.Name,
                        SourceAction = x.PageTemplate == "BookingPage"
                            ? "Book" : (old == null ? null : old.FilePath),
                        FileTypeId = old == null ? 0 : old.FileTypeId
                    }
                };
            });

            foreach (var row in rows)
            {
                var node = nodes[row.Id];
                node.MenuTitle = textByLayout[row.Id].Where(x => x.LanguageId == languageId &&
                    x.TextKind == "Section" && x.Usage == "Main" && x.FieldType == "MenuTitle")
                    .OrderBy(x => x.Id).Select(x => x.Value).FirstOrDefault();
                // Keep navigation separate from Detail copy, including for parent nodes.
                var eyebrow = textByLayout[row.Id].Where(x => x.Usage == "Main" &&
                    x.TextKind == "Section" && x.FieldType == "Eyebrow")
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).FirstOrDefault();
                node.MainEyebrow = eyebrow == null ? null : PlainText(eyebrow.Value);
                var fields = textByLayout[row.Id].Where(x => x.Usage == usage &&
                    x.FieldType != "MenuTitle" && !PresentationCopy.Archived(x.FieldType));
                var icon = icons[row.Id].OrderByDescending(x => x.LanguageId == languageId)
                    .ThenBy(x => x.DisplayOrder).ThenBy(x => x.Id).FirstOrDefault();
                if (icon != null && icon.Active && !string.IsNullOrWhiteSpace(icon.Value))
                    node.IconName = PlainText(icon.Value).Trim();
                var sectionFields = fields.Where(x => x.TextKind == "Section" && x.FieldType != "Icon");

                foreach (var group in sectionFields.GroupBy(x => x.DisplayOrder)
                    .OrderBy(x => x.Key))
                {
                    var block = new PresentationContentBlock { DisplayOrder = group.Key };
                    var source = group.ToList();
                    var values = PresentationCopy.Import(source, row.HtmlStyle == "MapGallery");
                    foreach (var field in source.Where(x => !PresentationCopy.Managed(x) &&
                        !PresentationCopy.Archived(x.FieldType) && x.FieldType != "MapUrl")
                        .GroupBy(x => x.FieldType, StringComparer.OrdinalIgnoreCase))
                    {
                        var selected = FirstText(field);
                        if (selected != null) values[field.Key] = selected.Value;
                    }
                    foreach (var entry in values)
                    {
                        block.Fields[entry.Key] = PlainText(entry.Value);
                        block.HtmlFields[entry.Key] = entry.Value;
                    }
                    node.OrderedTextBlocks.Add(block);
                }

                // Story slots 2+ belong to the spreads, even if the opening is empty.
                var first = detail && row.PageTemplate == "StoryPage"
                    ? node.OrderedTextBlocks.FirstOrDefault(x => x.DisplayOrder <= 1)
                    : node.OrderedTextBlocks.FirstOrDefault();
                if (first != null)
                {
                    node.Fields = first.Fields;
                    node.HtmlFields = first.HtmlFields;
                }

                foreach (var photo in photoByLayout[row.Id])
                {
                    var path = OrderedPhotoAssetPath(photo.PhotoPath);
                    if (string.IsNullOrWhiteSpace(path)) continue;

                    var assigned = captions[photo.Id].Where(x =>
                        x.LayoutId == photo.LayoutId && x.Usage == photo.Usage);
                    var title = FirstText(assigned.Where(x => x.FieldType == "Title"));
                    var caption = FirstText(assigned.Where(x => x.FieldType == "Text"));
                    var imageTitle = caption == null ? "" : PlainText(caption.Value);

                    var content = new PresentationLayoutPhotoRow
                    {
                        LayoutId = row.Id,
                        PhotoId = photo.PhotoId,
                        SourceDivisionId = row.Id,
                        PhotoPath = path,
                        Alt = title == null ? "" : PlainText(title.Value),
                        Caption = imageTitle,
                        ImageTitle = imageTitle,
                        Portrait = photo.Portrait,
                        DisplayOrder = photo.DisplayOrder,
                        Active = true
                    };

                    if (photo.Usage == "Main")
                        node.MainPhotos.Add(content);
                    else if (photo.Usage == "Detail")
                        node.DetailPhotos.Add(content);
                }

                node.Photos = detail ? node.DetailPhotos : node.MainPhotos;
                var cover = node.Photos.FirstOrDefault();
                node.CoverUrl = cover == null ? null : cover.PhotoPath;

                node.GalleryPhotos = node.Photos.Select(x => new PresentationPhoto
                {
                    Id = x.PhotoId, DivisionId = row.Id,
                    Url = x.PhotoPath, Alt = x.Alt, Caption = x.Caption, ImageTitle = x.ImageTitle,
                    Portrait = x.Portrait, DisplayOrder = x.DisplayOrder,
                    Gallery = true
                }).ToList();

                var items = fields.Where(x => x.TextKind == "Item" && x.FieldType == "Text");
                node.Details = items.GroupBy(x => x.ItemId ?? x.Id)
                    .Select(x => FirstText(x))
                    .Where(x => x != null)
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id)
                    .Select(x => new PresentationDetail
                    {
                        Text = PlainText(x.Value),
                        IconUrl = string.IsNullOrWhiteSpace(x.IconPath) ||
                            x.IconPath.Trim().EndsWith("/")
                            ? null : AssetPath(x.IconPath)
                    }).ToList();

                PresentationLayoutNode parent;
                if (row.ParentId.HasValue &&
                    nodes.TryGetValue(row.ParentId.Value, out parent))
                    parent.Children.Add(node);
            }

            return nodes.Values.SingleOrDefault(x => !x.Row.ParentLayoutId.HasValue);
        }

        private static RentalPresentationTexts FirstText(
            IEnumerable<RentalPresentationTexts> rows)
        {
            return rows.OrderBy(x => x.Id).FirstOrDefault();
        }

        public PresentationHome LoadOrderedHome(
            int houseId, int version, PresentationLayoutNode root)
        {
            var home = LoadSiteIdentity(houseId, version);
            if (home == null) return null;

            using (var db = new PLweb2Entities())
            {
                home.Capacity = db.RentalHouses.AsNoTracking()
                    .Where(x => x.HouseId == houseId)
                    .Select(x => x.Capacity).SingleOrDefault();

                var reviews = db.RentalReviews.AsNoTracking()
                    .Where(x => x.HouseId == houseId && x.Active &&
                        x.Comment != null && x.Comment != "")
                    .OrderByDescending(x => x.ComDate)
                    .Select(x => new { x.Comment, x.GuestName, x.Rating }).ToList();

                home.Reviews = reviews.Select(x => new PresentationReview
                {
                    Comment = PlainText(x.Comment),
                    GuestName = PlainText(x.GuestName)
                }).ToList();
                home.ReviewCount = home.Reviews.Count;
                home.Review = home.Reviews.FirstOrDefault();
            }

            foreach (var child in root.Children.Where(x => x.Row.ShowOnIndex))
            {
                var section = child.ToSection(child.Row.HtmlStyle);
                section.RouteAction = child.Row.SourceAction;
                section.Children = child.Children.Select(x =>
                {
                    var item = x.ToSection(x.Row.HtmlStyle);
                    item.ExternalUrl = x.Row.HtmlStyle == "MapGallery"
                        ? SafeExternalUrl(x.Field("MapUrl")) : null;
                    return item;
                }).ToList();
                home.Sections.Add(section);
            }

            return home;
        }

        public sealed class SourcePhotoRow
        {
            public int Id { get; set; }
            public int DivId { get; set; }
            public int FileTypeId { get; set; }
            public string PhotoPath { get; set; }
            public bool Main { get; set; }
            public bool Gallery { get; set; }
            public bool Orient { get; set; }
            public short? DisplayOrder { get; set; }
        }

        private static List<SourcePhotoRow> LoadSourcePhotos(
            PLweb2Entities db, int houseId, int version)
        {
            return db.Database.SqlQuery<SourcePhotoRow>(@"
                SELECT P.Id, P.DivId, P.FileTypeId,
                       A.PhotoPath,
                       P.Main, P.Gallery, P.Orient,
                       P.DisplayOrder
                FROM dbo.RentalPhotos P
                CROSS APPLY (VALUES (
                    CASE WHEN @p1 >= 2
                        THEN COALESCE(
                            NULLIF(P.PhotoPathV2, N''),
                            P.PhotoPath)
                        ELSE P.PhotoPath
                    END
                )) A(PhotoPath)
                WHERE P.HouseId = @p0
                    AND P.Active = 1
                    AND NULLIF(A.PhotoPath, N'') IS NOT NULL
                ORDER BY P.Main DESC, P.DisplayOrder, P.Id",
                houseId, version).ToList();
        }

        private static string VersionedAssetPath(
            string source, int houseId, int version)
        {
            var path = AssetPath(source);

            if (version < 2 || string.IsNullOrWhiteSpace(path))
                return path;

            return LayoutAssetPath(
                Global.LocalPhotoPath(path, houseId));
        }

        private static string OrderedPhotoAssetPath(string source)
        {
            var path = AssetPath(source);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("~/img/", StringComparison.OrdinalIgnoreCase))
                return path;

            var ext = System.IO.Path.GetExtension(path);
            if (new[] { ".jpg", ".jpeg", ".png" }.Contains(ext, StringComparer.OrdinalIgnoreCase))
            {
                var webp = System.IO.Path.ChangeExtension(path, ".webp");
                var physical = System.Web.Hosting.HostingEnvironment.MapPath(webp);
                if (!string.IsNullOrEmpty(physical) && System.IO.File.Exists(physical) &&
                    new System.IO.FileInfo(physical).Length >= 20)
                    return webp;
            }

            return path;
        }

        private static string LayoutAssetPath(string source)
        {
            var path = AssetPath(source);

            if (string.IsNullOrWhiteSpace(path) ||
                !path.StartsWith("~/",
                    StringComparison.OrdinalIgnoreCase))
                return path;

            foreach (var candidate in new[]
            {
                path,
                System.IO.Path.ChangeExtension(path, ".webp"),
                System.IO.Path.ChangeExtension(path, ".jpg")
            })
            {
                var physical =
                    System.Web.Hosting.HostingEnvironment.MapPath(
                        candidate);

                if (System.IO.File.Exists(physical))
                    return candidate;
            }

            return path;
        }

        private static string PlainText(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            var text = Regex.Replace(value,
                @"<(script|style)\b[^>]*>.*?</\1\s*>", "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            text = Regex.Replace(text,
                @"<br\s*/?>|</(?:p|div|li|h[1-6])\s*>",
                "\n", RegexOptions.IgnoreCase);

            text = WebUtility.HtmlDecode(
                Regex.Replace(text, @"<[^>]+>", ""));

            text = text.Replace('\u00a0', ' ');
            text = Regex.Replace(text, @"[ \t]+", " ");

            return Regex.Replace(text,
                @"\n[ \t]*\n(?:[ \t]*\n)*", "\n\n").Trim();
        }

        private static string SafeExternalUrl(string value)
        {
            Uri uri;
            return !string.IsNullOrWhiteSpace(value)
                && Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && string.IsNullOrEmpty(uri.UserInfo) ? uri.AbsoluteUri : null;
        }

        private static string WebsiteUrl(string value)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(value) ||
                !Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttps &&
                 uri.Scheme != Uri.UriSchemeHttp) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment)) return null;

            return uri.AbsoluteUri.TrimEnd('/') + "/";
        }

        private static string AssetPath(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var path = value.Trim().Replace('\\', '/');

            Uri absolute;
            if (Uri.TryCreate(path, UriKind.Absolute, out absolute) &&
                (absolute.Scheme == Uri.UriSchemeHttp ||
                 absolute.Scheme == Uri.UriSchemeHttps) &&
                string.IsNullOrEmpty(absolute.UserInfo))
                return absolute.AbsoluteUri;

            if (path.StartsWith("//", StringComparison.Ordinal) ||
                path.Contains(":") || path.Contains("?") ||
                path.Contains("#") ||
                path.Split('/').Any(x => x == "..")) return null;

            path = path.TrimStart('~', '/');

            return string.IsNullOrWhiteSpace(path)
                ? null : ("~/" + path);
        }
    }
}
