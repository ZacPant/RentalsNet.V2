using System.Collections.Generic;
using System.Linq;

namespace RentalsNet.Models
{
    public sealed class PresentationPublicLink
    {
        public string Name { get; set; }
        public string Url { get; set; }
        public string IconClass { get; set; }
    }

    public sealed class PresentationHome
    {
        public int HouseId { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string Email { get; set; }
        public string Website { get; set; }
        public string LogoUrl { get; set; }
        public string MetaTitle { get; set; }
        public string MetaDescription { get; set; }
        public string RegistrationNumber { get; set; }

        public List<PresentationPublicLink> SocialLinks { get; set; }
            = new List<PresentationPublicLink>();

        public List<int> AwardIds { get; set; } = new List<int>();
        public int? Capacity { get; set; }
        public PresentationPhoto Hero { get; set; }
        public List<PresentationSection> Intro { get; set; } = new List<PresentationSection>();
        public List<PresentationSection> Sections { get; set; } = new List<PresentationSection>();
        public List<PresentationPhoto> Gallery { get; set; } = new List<PresentationPhoto>();
        public PresentationReview Review { get; set; }
        public int ReviewCount { get; set; }
        public List<PresentationReview> Reviews { get; set; } = new List<PresentationReview>();
    }

    public sealed class PresentationSection
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Text { get; set; }
        public string ImageUrl { get; set; }
        public string ImageAlt { get; set; }
        public string ImageTitle { get; set; }
        public string HtmlStyle { get; set; }
        public string RouteAction { get; set; }
        public string ExternalUrl { get; set; }
        public bool IsBooking => string.Equals(RouteAction, "Book", System.StringComparison.OrdinalIgnoreCase);
        public bool IsMap => string.Equals(HtmlStyle, "GOOGLE", System.StringComparison.OrdinalIgnoreCase);
        public string ContentHeading => Title;
        public string ContentText => Text;
        public List<PresentationDetailGroup> DetailGroups { get; set; } = new List<PresentationDetailGroup>();

        public string Anchor => "section-" + Id;

        public string Heading => Title;

        public List<PresentationPhoto> Photos { get; set; } = new List<PresentationPhoto>();
        public List<PresentationSection> Children { get; set; } = new List<PresentationSection>();
        public List<string> PublicDetails { get; set; } = new List<string>();
    }

    public sealed class PresentationPhoto
    {
        public int Id { get; set; }
        public int DivisionId { get; set; }
        public string Url { get; set; }
        public string Alt { get; set; }
        public string Caption { get; set; }
        public string ImageTitle { get; set; }
        public bool Portrait { get; set; }
        public bool Main { get; set; }
        public bool Gallery { get; set; }
        public int? DisplayOrder { get; set; }
    }

    public sealed class PresentationReview
    {
        public string Comment { get; set; }
        public string GuestName { get; set; }
    }

    public sealed class PresentationDetailGroup
    {
        public string Title { get; set; }
        public List<PresentationDetail> Items { get; set; } = new List<PresentationDetail>();
    }

    public sealed class PresentationDetail
    {
        public string Text { get; set; }
        public string IconUrl { get; set; }
    }

    public sealed class SiteProfileRecord
    {
        public int SiteId { get; set; }
        public int HouseId { get; set; }
        public short LayoutVersion { get; set; }
        public string Template { get; set; }
        public bool Active { get; set; }
    }

    public sealed class PresentationLayoutRow
    {
        public int LayoutId { get; set; }
        public int DivisionId { get; set; }
        public int? ParentLayoutId { get; set; }
        public int FileTypeId { get; set; }
        public string SourceName { get; set; }
        public string SourceIcon { get; set; }
        public string SourceAction { get; set; }
        public string Name { get; set; }
        public string HtmlStyle { get; set; }
        public string PageTemplate { get; set; }
        public short DisplayOrder { get; set; }
        public bool HasCategories { get; set; }
        public bool ShowOnIndex { get; set; }
        public bool MainMenu { get; set; }
        public bool FooterMenu { get; set; }
    }

    public sealed class PresentationLayoutPhotoRow
    {
        public int LayoutId { get; set; }
        public int PhotoId { get; set; }
        public string PhotoRole { get; set; }
        public string PhotoPath { get; set; }
        public string Alt { get; set; }
        public string Caption { get; set; }
        public string ImageTitle { get; set; }
        public int DisplayOrder { get; set; }
        public bool Active { get; set; }
        public int SourceDivisionId { get; set; }
        public int SourceFileTypeId { get; set; }
        public bool SourceMain { get; set; }
        public bool Portrait { get; set; }
    }

    // One section, usage, language and DisplayOrder per block. No writes on read.
    public static class PresentationCopy
    {
        public static readonly string[] Keys = { "Eyebrow", "Title", "Text" };
        private static readonly string[] Legacy = { "Headline", "Description", "Tagline" };
        public static bool IsCopy(string name)
        {
            return Keys.Concat(Legacy).Contains(name, System.StringComparer.OrdinalIgnoreCase);
        }
        public static bool Managed(RentalPresentationTexts row)
        {
            return row.TextKind == "Section" && IsCopy(row.FieldType);
        }
        public static bool Archived(string name)
        {
            return name != null && name.StartsWith("Archive.", System.StringComparison.OrdinalIgnoreCase);
        }
        public static string Stamp(IEnumerable<RentalPresentationTexts> rows)
        {
            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream))
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                foreach (var r in rows.OrderBy(x => x.Id))
                {
                    writer.Write(r.Id);
                    writer.Write(r.DisplayOrder);
                    writer.Write(r.FieldType);
                    writer.Write(r.Active);
                    writer.Write(r.Value ?? "");
                }
                writer.Flush();
                return System.Convert.ToBase64String(hash.ComputeHash(stream.ToArray()));
            }
        }

        // Import old fields only until the editor saves this block.
        public static Dictionary<string, string> Import(IEnumerable<RentalPresentationTexts> rows, bool map)
        {
            var result = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            var body = new List<string>();
            foreach (var key in new[] { "MapUrl", "Eyebrow", "Title", "Headline", "Tagline", "Description", "Text" })
            {
                foreach (var row in rows.Where(x => string.Equals(x.FieldType, key,
                    System.StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.Id))
                {
                    var value = row.Value;
                    if (string.IsNullOrWhiteSpace(value)) continue;
                    System.Uri uri;
                    if (key == "MapUrl" || (map && key == "Text" && !result.ContainsKey("MapUrl") &&
                        System.Uri.TryCreate(value.Trim(), System.UriKind.Absolute, out uri) &&
                        (uri.Scheme == "https" || uri.Scheme == "http")))
                    {
                        result["MapUrl"] = value;
                        continue;
                    }
                    var target = key == "Headline" || key == "Tagline" ? "Title" :
                        key == "Description" ? "Text" : key;
                    if (target != "Text" && !result.ContainsKey(target))
                        result[target] = value;
                    else if (!(target != "Text" && result[target].Trim() == value.Trim()) &&
                        !body.Contains(value))
                        body.Add(value);
                }
            }
            if (body.Count > 0) result["Text"] = string.Join("\n<br />\n", body);
            return result;
        }
    }

    public sealed class PresentationContentBlock
    {
        public int DisplayOrder { get; set; }

        public Dictionary<string, string> Fields { get; set; }
            = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> HtmlFields { get; set; }
            = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
    }

    public sealed class PresentationLayoutNode
    {
        public PresentationLayoutRow Row { get; set; }

        public bool UsesOrderedContent { get; set; }

        public List<PresentationLayoutPhotoRow> MainPhotos { get; set; }
            = new List<PresentationLayoutPhotoRow>();

        public List<PresentationLayoutPhotoRow> DetailPhotos { get; set; }
            = new List<PresentationLayoutPhotoRow>();

        public List<PresentationContentBlock> OrderedTextBlocks { get; set; }
            = new List<PresentationContentBlock>();

        // A rendering block, never a division or a database record.
        public PresentationLayoutNode ForStoryBlock(
            PresentationContentBlock copy,
            IEnumerable<PresentationLayoutPhotoRow> photos)
        {
            return new PresentationLayoutNode
            {
                Row = Row,
                UsesOrderedContent = true,
                Fields = copy == null
                    ? new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
                    : copy.Fields,
                HtmlFields = copy == null
                    ? new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
                    : copy.HtmlFields,
                Photos = new List<PresentationLayoutPhotoRow>(photos)
            };
        }

        public Dictionary<string, string> Fields { get; set; }
            = new Dictionary<string, string>(
                System.StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, string> HtmlFields { get; set; }
            = new Dictionary<string, string>(
                System.StringComparer.OrdinalIgnoreCase);

        public List<PresentationLayoutPhotoRow> Photos { get; set; }
            = new List<PresentationLayoutPhotoRow>();

        public List<PresentationLayoutNode> Children { get; set; }
            = new List<PresentationLayoutNode>();

        public string CoverUrl { get; set; }

        public List<PresentationPhoto> GalleryPhotos { get; set; }
            = new List<PresentationPhoto>();

        public string PhotoAltFor(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "";
            var photo = Photos.Concat(MainPhotos).Concat(DetailPhotos)
                .FirstOrDefault(x => string.Equals(x.PhotoPath, url, System.StringComparison.OrdinalIgnoreCase));
            if (photo != null) return photo.Alt;
            var gallery = GalleryPhotos.FirstOrDefault(x =>
                string.Equals(x.Url, url, System.StringComparison.OrdinalIgnoreCase));
            return gallery == null ? "" : gallery.Alt ?? "";
        }

        public string PhotoTitleFor(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            var photo = Photos.Concat(MainPhotos).Concat(DetailPhotos)
                .FirstOrDefault(x => string.Equals(x.PhotoPath, url, System.StringComparison.OrdinalIgnoreCase));
            if (photo != null) return photo.ImageTitle;
            var gallery = GalleryPhotos.FirstOrDefault(x =>
                string.Equals(x.Url, url, System.StringComparison.OrdinalIgnoreCase));
            return gallery == null ? null : gallery.ImageTitle;
        }

        public List<PresentationDetail> Details { get; set; }
            = new List<PresentationDetail>();

        public string MenuTitle { get; set; }
        public string IconName { get; set; }
        public string MainTitle { get; set; }
        public string MainEyebrow { get; set; }
        public string BreadcrumbLabel => UsesOrderedContent ? MainEyebrow : Field("Eyebrow");
        public string Heading => Field("Title");

        public PresentationSection ToSection(string visualStyle)
        {
            var result = new PresentationSection
            {
                Id = Row.DivisionId,
                Name = Row.Name,
                Title = Heading,
                Description = null,
                Text = Field("Text"),
                ImageUrl = CoverUrl,
                ImageTitle = PhotoTitleFor(CoverUrl),
                ImageAlt = PhotoAltFor(CoverUrl),
                HtmlStyle = visualStyle,
                Photos = GalleryPhotos
            };

            AppendDetailGroups(this, result, true);

            return result;
        }

        private static void AppendDetailGroups(
            PresentationLayoutNode node,
            PresentationSection section,
            bool root)
        {
            if (node.Details.Count > 0)
            {
                section.DetailGroups.Add(
                    new PresentationDetailGroup
                    {
                        Title = root ? null : node.Heading,
                        Items = node.Details
                    });
            }

            foreach (var child in node.Children)
                AppendDetailGroups(child, section, false);
        }

        public string Field(string name)
        {
            string value;
            return Fields.TryGetValue(name, out value)
                ? value : string.Empty;
        }

        public bool HasStoryBody => !string.IsNullOrWhiteSpace(Field("Text"));
        public string SafeStoryBodyHtml() => SafeHtmlField("Text");

        public string SafeHtmlField(string name)
        {
            var value = HtmlField(name);

            if (string.IsNullOrWhiteSpace(value))
                return System.Net.WebUtility.HtmlEncode(Field(name))
                    .Replace("\r\n", "\n").Replace("\n", "<br />");

            value = System.Text.RegularExpressions.Regex.Replace(
                value,
                @"<(script|style)\b[^>]*>[\s\S]*?</\1\s*>",
                "",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            var result = new System.Text.StringBuilder();
            var stack = new Stack<string>();

            var tokens = System.Text.RegularExpressions.Regex.Matches(
                value, @"<!--[\s\S]*?-->|<[^>]*>|[^<]+|<");

            foreach (System.Text.RegularExpressions.Match token in tokens)
            {
                var part = token.Value;

                if (!part.StartsWith("<") || part == "<")
                {
                    result.Append(
                        System.Net.WebUtility.HtmlEncode(
                            System.Net.WebUtility.HtmlDecode(part)));
                    continue;
                }

                var tag = System.Text.RegularExpressions.Regex.Match(
                    part,
                    @"^<\s*(/?)\s*(p|br|strong|b|em|i|ul|ol|li)(?=[\s/>])",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (!tag.Success) continue;

                var element = tag.Groups[2].Value.ToLowerInvariant();
                var closing = tag.Groups[1].Value == "/";

                if (element == "br")
                {
                    if (!closing) result.Append("<br />");
                }
                else if (closing)
                {
                    if (!stack.Contains(element)) continue;

                    while (stack.Count > 0)
                    {
                        var last = stack.Pop();
                        result.Append("</" + last + ">");

                        if (last == element) break;
                    }
                }
                else
                {
                    result.Append("<" + element + ">");
                    stack.Push(element);
                }
            }

            while (stack.Count > 0)
                result.Append("</" + stack.Pop() + ">");

            return result.ToString();
        }

        public string HtmlField(string name)
        {
            string value;
            return HtmlFields.TryGetValue(name, out value)
                ? value : string.Empty;
        }
    }

    public sealed class SitePresentationModel
    {
        public SiteProfileRecord Profile { get; set; }
        public PresentationLayoutNode CurrentPage { get; set; }
        public BookViewModel Booking { get; set; }
        public List<PresentationLayoutNode> StoryPages { get; set; }
            = new List<PresentationLayoutNode>();
        public PresentationHome Home { get; set; }
        public PresentationLayoutNode Root { get; set; }
        public string Language { get; set; }
    }

    public sealed class LayoutSectionModel
    {
        public SitePresentationModel Page { get; set; }
        public PresentationLayoutNode Node { get; set; }
    }

    public sealed class StorySectionGroupModel
    {
        public SitePresentationModel Page { get; set; }

        public List<PresentationLayoutNode> Nodes { get; set; }
            = new List<PresentationLayoutNode>();
    }

}