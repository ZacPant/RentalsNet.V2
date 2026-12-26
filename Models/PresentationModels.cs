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
        public string MetaImageUrl { get; set; }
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
        public string MainEyebrow { get; set; }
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
        public string Name { get; set; }
        public string SectionView { get; set; }
        public string Action { get; set; }
        public string Icon { get; set; }
        public short DisplayOrder { get; set; }
        public bool ShowOnIndex { get; set; }
        public bool MainMenu { get; set; }
        public bool FooterMenu { get; set; }
    }

    public sealed class PresentationLayoutPhotoRow
    {
        public int SectionId { get; set; }
        public int Id { get; set; }
        public string PhotoPath { get; set; }
        public bool TitleActive { get; set; }
        public bool TextActive { get; set; }
        public string Alt { get; set; }
        public string Caption { get; set; }
        public string ImageTitle { get; set; }
        public int DisplayOrder { get; set; }
        public bool Active { get; set; }
        public bool Portrait { get; set; }
    }

    // Within a house, section, usage and language, each order has one row per field.
    // Active controls publication only. It never identifies a different record.
    public static class PresentationCopy
    {
        public static readonly string[] Keys = { "Eyebrow", "Title", "Text" };
        public static readonly string[] MapKeys = Keys.Concat(new[] { "MapUrl" }).ToArray();
        public static readonly System.StringComparer FieldComparer = System.StringComparer.OrdinalIgnoreCase;
        private static readonly string[] Legacy = { "Headline", "Description", "Tagline" };
        public static bool IsCopy(string name)
        {
            return MapKeys.Contains(name, FieldComparer);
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
                    if (r.TextKind != "Photo") writer.Write(r.DisplayOrder);
                    writer.Write(r.FieldType);
                    writer.Write(r.Active);
                    writer.Write(r.Value ?? "");
                }
                writer.Flush();
                return System.Convert.ToBase64String(hash.ComputeHash(stream.ToArray()));
            }
        }

        public static bool IsHistorical(string kind, string field)
        {
            return Archived(field) || FieldComparer.Equals(field, "MenuTitle") ||
                (kind == "Section" && (Legacy.Contains(field, FieldComparer) || FieldComparer.Equals(field, "Icon")));
        }

        public static bool IsHistorical(RentalPresentationTexts row)
        {
            return IsHistorical(row.TextKind, row.FieldType);
        }

        public static bool IsExtra(string kind, string field)
        {
            return !IsHistorical(kind, field) && (kind == "Item" || (kind == "Section" && !IsCopy(field)));
        }

        // Call with the rows of one house, section and language. Never skip an empty value.
        public static RentalPresentationTexts FirstActiveMainEyebrow(IEnumerable<RentalPresentationTexts> rows)
        {
            return rows.Where(x => x.TextKind == "Section" && x.Usage == "Main" &&
                    x.FieldType == "Eyebrow" && x.Active)
                .OrderBy(x => x.DisplayOrder).FirstOrDefault();
        }

        public static bool DuplicateFields(IEnumerable<RentalPresentationTexts> block)
        {
            return block.GroupBy(x => x.FieldType, FieldComparer).Any(g => g.Count() > 1);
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


        public List<PresentationLayoutPhotoRow> MainPhotos { get; set; }
            = new List<PresentationLayoutPhotoRow>();

        public List<PresentationLayoutPhotoRow> DetailPhotos { get; set; }
            = new List<PresentationLayoutPhotoRow>();

        public List<PresentationContentBlock> OrderedTextBlocks { get; set; }
            = new List<PresentationContentBlock>();

        // Main introduces a section in its parent. Detail belongs to the section itself.
        public List<PresentationContentBlock> MainTextBlocks { get; set; }
            = new List<PresentationContentBlock>();
        public List<PresentationContentBlock> DetailTextBlocks { get; set; }
            = new List<PresentationContentBlock>();

        public string MainTitle
        {
            get
            {
                string title;
                var first = MainTextBlocks.FirstOrDefault();
                return first != null && first.Fields.TryGetValue("Title", out title) ? title : "";
            }
        }

        // A leaf contributes its Main. A parent opens its own body in the current
        // context (Detail on a story page, Main in the home dialog).
        public IEnumerable<PresentationContentBlock> InfoBlocks =>
            (Children.Count == 0 ? MainTextBlocks : OrderedTextBlocks).Where(block =>
                block.Fields.ContainsKey("Text") && !string.IsNullOrWhiteSpace(block.Fields["Text"]));

        public IEnumerable<PresentationLayoutNode> InfoChildren => Children
            .Where(child => Helpers.PresentationTemplates.IsInfoView(child.Row.SectionView) &&
                (child.InfoBlocks.Any() || child.InfoChildren.Any()))
            .OrderBy(child => child.Row.DisplayOrder).ThenBy(child => child.Row.LayoutId);

        // A rendering block, never a division or a database record.
        public PresentationLayoutNode ForStoryBlock(
            PresentationContentBlock copy,
            IEnumerable<PresentationLayoutPhotoRow> photos)
        {
            return new PresentationLayoutNode
            {
                Row = Row,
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

        public PresentationLayoutPhotoRow Cover => Photos.FirstOrDefault();
        public string CoverUrl => Cover?.PhotoPath;

        public List<PresentationPhoto> GalleryPhotos { get; set; }
            = new List<PresentationPhoto>();

        public List<PresentationDetail> Details { get; set; }
            = new List<PresentationDetail>();

        public string MainEyebrow { get; set; }
        public string Heading => Field("Title");

        public PresentationSection ToSection(string visualStyle)
        {
            var result = new PresentationSection
            {
                Id = Row.DivisionId,
                Name = Row.Name,
                Title = Heading,
                MainEyebrow = this.MainEyebrow,
                Description = null,
                Text = Field("Text"),
                ImageUrl = CoverUrl,
                ImageTitle = Cover?.ImageTitle,
                ImageAlt = Cover?.Alt,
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
            if (!root || node.Details.Count > 0)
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

            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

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

    public sealed class LegalPageModel
    {
        public string Title { get; set; }
        public string BodyHtml { get; set; }
    }

    public sealed class SitePresentationModel
    {
        public SiteProfileRecord Profile { get; set; }
        public PresentationLayoutNode CurrentPage { get; set; }
        public BookViewModel Booking { get; set; }
        public LegalPageModel LegalPage { get; set; }
        public List<PresentationLayoutNode> StoryPages { get; set; }
            = new List<PresentationLayoutNode>();
        public PresentationHome Home { get; set; }
        public PresentationLayoutNode Root { get; set; }
        public string Language { get; set; }
    }

    public sealed class LayoutSectionModel
    {
        public IEnumerable<PresentationLayoutPhotoRow> PrimaryPhotos { get; set; }
        public IEnumerable<PresentationLayoutPhotoRow> SecondaryPhotos { get; set; }
        public SitePresentationModel Page { get; set; }
        public PresentationLayoutNode Node { get; set; }
    }

    public sealed class AccordionModel
    {
        public PresentationLayoutNode Node { get; }
        public bool InDialog { get; }
        public List<PresentationLayoutNode> Groups { get; }

        public SitePresentationModel Page { get; }

        public AccordionModel(PresentationLayoutNode node, bool inDialog = false, SitePresentationModel page = null)
        {
            Node = node;
            InDialog = inDialog;
            Page = page;
            Groups = node.Children
                .OrderBy(x => x.Row.DisplayOrder).ThenBy(x => x.Row.LayoutId)
                .Where(x => !string.IsNullOrWhiteSpace(Summary(x)) &&
                    (Helpers.PresentationTemplates.IsInfoView(x.Row.SectionView)
                        ? x.InfoBlocks.Any() || x.InfoChildren.Any()
                        : Content(x).Any()))
                .ToList();
        }

        public string Summary(PresentationLayoutNode group) =>
            Helpers.PresentationTemplates.IsInfoView(group.Row.SectionView) ? group.MainTitle : group.Heading;

        public IEnumerable<PresentationLayoutNode> Content(PresentationLayoutNode group)
        {
            // Ordered children can store their items in a separate detail list.
            var lists = group.Children.Where(x => x.Row.SectionView == "DetailList")
                .OrderBy(x => x.Row.DisplayOrder).ThenBy(x => x.Row.LayoutId);
            return new[] { group }.Concat(lists).Where(x =>
                x.OrderedTextBlocks.Any(b => b.Fields.ContainsKey("Text") &&
                    !string.IsNullOrWhiteSpace(b.Fields["Text"])) ||
                x.Details.Any(item => !string.IsNullOrWhiteSpace(item.Text)));
        }
    }

    public sealed class StorySectionGroupModel
    {
        public SitePresentationModel Page { get; set; }

        public List<PresentationLayoutNode> Nodes { get; set; }
            = new List<PresentationLayoutNode>();
    }

}