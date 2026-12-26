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
                        x.MetaTitle, x.MetaDescription, x.MetaImage, x.Mite
                    }).SingleOrDefault();

                if (h == null) return null;

                var website = WebsiteUrl(h.Website);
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
                    Website = website,
                    MetaImageUrl = ShareImageUrl(website, h.MetaImage),
                    LogoUrl = AssetPath(h.Logo),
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
                if (version < 2) return null;
                return LoadOrderedLayout(db, houseId, languageId, detail);
            }
        }

        // A sitemap needs the same hierarchy as the site, without the page content.
        public PresentationLayoutNode LoadSectionTree(int houseId)
        {
            using (var db = new PLweb2Entities())
            {
                return BuildSectionTree(LoadSections(db, houseId));
            }
        }

        private static List<PresentationLayoutNode> LoadSections(PLweb2Entities db, int houseId)
        {
            var rows = db.RentalPresentationSections.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.Active)
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();

            return rows.Select(x => new PresentationLayoutNode
            {
                Row = new PresentationLayoutRow
                {
                    LayoutId = x.Id,
                    DivisionId = x.Id,
                    ParentLayoutId = x.ParentId,
                    Name = x.Name,
                    SectionView = x.SectionView,
                    Action = x.Action,
                    Icon = HouseImages.PreferWebP(x.Icon?.Trim()),
                    DisplayOrder = x.DisplayOrder,
                    ShowOnIndex = x.ShowOnIndex,
                    MainMenu = x.MainMenu,
                    FooterMenu = x.FooterMenu
                }
            }).ToList();
        }

        private static PresentationLayoutNode BuildSectionTree(List<PresentationLayoutNode> nodes)
        {
            var byId = nodes.ToDictionary(x => x.Row.LayoutId);
            foreach (var node in nodes)
            {
                var parentId = node.Row.ParentLayoutId;
                PresentationLayoutNode parent;
                if (parentId.HasValue && byId.TryGetValue(parentId.Value, out parent))
                    parent.Children.Add(node);
            }

            return nodes.SingleOrDefault(x => !x.Row.ParentLayoutId.HasValue);
        }

        private static List<PresentationContentBlock> TextBlocks(IEnumerable<RentalPresentationTexts> fields)
        {
            var blocks = new List<PresentationContentBlock>();
            var sectionFields = fields.Where(x => x.TextKind == "Section" && !PresentationCopy.IsHistorical(x));
            foreach (var group in sectionFields.GroupBy(x => x.DisplayOrder).OrderBy(x => x.Key))
            {
                var block = new PresentationContentBlock { DisplayOrder = group.Key };
                foreach (var field in group)
                {
                    block.Fields.Add(field.FieldType, PlainText(field.Value));
                    block.HtmlFields.Add(field.FieldType, field.Value);
                }
                blocks.Add(block);
            }
            return blocks;
        }

        private static PresentationLayoutNode LoadOrderedLayout(
            PLweb2Entities db, int houseId, int languageId, bool detail)
        {
            var nodes = LoadSections(db, houseId);
            var usage = detail ? "Detail" : "Main";
            var photos = db.RentalPresentationPhotos.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.SectionId.HasValue && x.Active && x.Usage == usage)
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToList();

            // A story can show a parent's Detail alongside its children's Main.
            // Fetch both in the same localized query, independently of the selected partial.
            var texts = db.RentalPresentationTexts.AsNoTracking()
                .Where(x => x.HouseId == houseId && x.LayoutId.HasValue &&
                    x.Active && x.LanguageId == languageId &&
                    (x.Usage == usage ||
                        (x.Usage == "Main" && x.TextKind == "Section" &&
                            (x.FieldType == "Eyebrow" || x.FieldType == "Title" || x.FieldType == "Text")))).ToList();

            var textByLayout = texts.Where(x => x.TextKind != "Photo")
                .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id).ToLookup(x => x.LayoutId.Value);
            var photosBySection = photos.ToLookup(x => x.SectionId.Value);
            var captions = texts.Where(x => x.TextKind == "Photo" &&
                x.PhotoRecordId.HasValue).ToLookup(x => x.PhotoRecordId.Value);

            foreach (var node in nodes)
            {
                var row = node.Row;
                var sectionTexts = textByLayout[row.LayoutId];
                var mainEyebrow = PresentationCopy.FirstActiveMainEyebrow(sectionTexts);
                node.MainEyebrow = mainEyebrow == null ? null : PlainText(mainEyebrow.Value);

                var fields = sectionTexts.Where(x => x.Usage == usage);
                node.MainTextBlocks = TextBlocks(sectionTexts.Where(x => x.Usage == "Main"));
                if (detail) node.DetailTextBlocks = TextBlocks(fields);
                node.OrderedTextBlocks = detail ? node.DetailTextBlocks : node.MainTextBlocks;

                // Story slots 2+ belong to the spreads, even if the opening is empty.
                var first = detail && row.Action == "Story"
                    ? node.OrderedTextBlocks.SingleOrDefault(x => x.DisplayOrder == 1)
                    : node.OrderedTextBlocks.FirstOrDefault();
                if (first != null)
                {
                    node.Fields = first.Fields;
                    node.HtmlFields = first.HtmlFields;
                }

                // The database has already selected the requested usage.
                node.Photos = detail ? node.DetailPhotos : node.MainPhotos;
                foreach (var photo in photosBySection[row.LayoutId])
                {
                    var path = AssetPath(photo.PhotoPath);

                    var assigned = captions[photo.Id].Where(x =>
                        x.LayoutId == photo.SectionId && x.Usage == photo.Usage);
                    var title = assigned.SingleOrDefault(x => x.FieldType == "Title");
                    var caption = assigned.SingleOrDefault(x => x.FieldType == "Text");
                    var imageTitle = caption == null ? "" : PlainText(caption.Value);

                    node.Photos.Add(new PresentationLayoutPhotoRow
                    {
                        SectionId = row.LayoutId,
                        Id = photo.Id,
                        PhotoPath = path,
                        TitleActive = title != null,
                        TextActive = caption != null,
                        Alt = title == null ? "" : PlainText(title.Value),
                        Caption = imageTitle,
                        ImageTitle = imageTitle,
                        Portrait = photo.Portrait,
                        DisplayOrder = photo.DisplayOrder,
                        Active = true
                    });
                }

                node.GalleryPhotos = node.Photos.Select(x => new PresentationPhoto
                {
                    Id = x.Id, DivisionId = row.LayoutId,
                    Url = x.PhotoPath, Alt = x.Alt, Caption = x.Caption, ImageTitle = x.ImageTitle,
                    Portrait = x.Portrait, DisplayOrder = x.DisplayOrder,
                    Gallery = true
                }).ToList();

                var items = fields.Where(x => x.TextKind == "Item" && x.FieldType == "Text");
                node.Details = items
                    .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Id)
                    .Select(x => new PresentationDetail
                    {
                        Text = PlainText(x.Value),
                        IconUrl = string.IsNullOrWhiteSpace(x.IconPath) ||
                            x.IconPath.Trim().EndsWith("/")
                            ? null : AssetPath(x.IconPath)
                    }).ToList();
            }

            return BuildSectionTree(nodes);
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
                    .Where(x => x.HouseId == houseId && x.Active)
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
                var section = child.ToSection(child.Row.SectionView);
                section.RouteAction = child.Row.Action;
                section.Children = child.Children.Select(x =>
                {
                    var item = x.ToSection(x.Row.SectionView);
                    item.ExternalUrl = x.Row.SectionView == "MapGallery"
                        ? SafeExternalUrl(x.Field("MapUrl")) : null;
                    return item;
                }).ToList();
                home.Sections.Add(section);
            }

            return home;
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

        // Open Graph requires an absolute URL. Keep the explicit image format for link previews.
        private static string ShareImageUrl(string website, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var path = value.Trim().TrimStart('~');
            if (!path.StartsWith("/img/", StringComparison.OrdinalIgnoreCase))
                return SafeExternalUrl(value);
            if (website == null || path.Contains("..") || path.Contains("\\")) return null;
            return new Uri(new Uri(website), path).AbsoluteUri;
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
                ? null : HouseImages.PreferWebP("~/" + path);
        }
    }
}
