using System;
using System.Text.RegularExpressions;
using System.Web.Hosting;
using System.Web.Mvc;
using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class PresentationTemplates
    {
        private static bool ValidName(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                Regex.IsMatch(name, @"\A[A-Za-z][A-Za-z0-9_]*\z");
        }

        public static bool ValidSlug(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                Regex.IsMatch(name, @"\A[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*\z");
        }

        private static string Existing(string path)
        {
            return HostingEnvironment.VirtualPathProvider.FileExists(path)
                ? path : null;
        }

        private static string HomeView(SiteProfileRecord profile, string name, bool partial)
        {
            if (profile == null || !ValidName(profile.Template) || !ValidName(name))
                return null;

            return Existing("~/Views/Home/" + profile.Template + "/" +
                (partial ? "_" : "") + name + ".cshtml");
        }

        // The root chooses the visual theme; page and section templates are shared.
        public static string LayoutView(SiteProfileRecord profile)
        {
            if (profile == null || !ValidName(profile.Template))
                return null;

            return Existing("~/Views/Shared/_Layout" + profile.Template + ".cshtml");
        }

        private static string SharedView(string name, bool partial)
        {
            return !ValidName(name) ? null :
                Existing("~/Views/Shared/Presentation/" +
                    (partial ? "_" : "") + name + ".cshtml");
        }

        public static SiteProfileRecord ForRoot(
            SiteProfileRecord profile, PresentationLayoutNode root)
        {
            if (root == null || !root.UsesOrderedContent) return profile;

            return new SiteProfileRecord
            {
                SiteId = profile.SiteId,
                HouseId = profile.HouseId,
                LayoutVersion = profile.LayoutVersion,
                Active = profile.Active,
                Template = root.Row.HtmlStyle
            };
        }

        public static string IndexView(SiteProfileRecord profile)
        {
            return LayoutView(profile) != null
                ? SharedView("Index", false)
                : HomeView(profile, "Index", false);
        }

        public static bool IsBookingPage(PresentationLayoutNode node)
        {
            if (node == null || node.Row == null) return false;

            return string.Equals(node.Row.PageTemplate, "BookingPage",
                StringComparison.OrdinalIgnoreCase) ||
                (!node.UsesOrderedContent &&
                    string.IsNullOrWhiteSpace(node.Row.PageTemplate) &&
                    string.Equals(node.Row.HtmlStyle, "BookingSearch",
                        StringComparison.OrdinalIgnoreCase));
        }

        public static string PageView(SiteProfileRecord profile, PresentationLayoutNode node)
        {
            if (node == null || node.Row == null || !ValidSlug(node.Row.Name) ||
                string.Equals(node.Row.PageTemplate, "Index", StringComparison.OrdinalIgnoreCase))
                return null;

            var template = IsBookingPage(node)
                ? "BookingPage" : node.Row.PageTemplate;

            return (LayoutView(profile) != null
                ? SharedView(template, false) : null)
                ?? HomeView(profile, template, false);
        }

        // URL selection is also shared. A page's configured template takes
        // precedence over the original division's legacy action.
        public static string NodeUrl(UrlHelper url, SitePresentationModel page,
            PresentationLayoutNode node)
        {
            if (node == null || node.Row == null) return null;

            if (IsBookingPage(node))
                return url.Action("Book", "Home");

            if (PageView(page.Profile, node) != null)
                return url.RouteUrl("StoryPage", new { slug = node.Row.Name });

            var action = (node.Row.SourceAction ?? "").Trim();
            foreach (var legacyAction in new[] { "Book", "Terms", "Privacy", "Covid" })
            {
                if (string.Equals(action, legacyAction, StringComparison.OrdinalIgnoreCase))
                    return url.Action(legacyAction, "Home");
            }

            var home = url.Action("Index", "Home");
            if (node.Row.ShowOnIndex &&
                node.Row.ParentLayoutId == page.Root.Row.LayoutId)
                return home + "#section-" + node.Row.DivisionId;

            if (string.Equals(action, "Main", StringComparison.OrdinalIgnoreCase))
                return url.Action("Main", "Home", new { pagename = node.Row.SourceName });

            if (string.Equals(action, "Index", StringComparison.OrdinalIgnoreCase))
                return home;

            return null;
        }

        public static string SectionView(SiteProfileRecord profile, PresentationLayoutNode node)
        {
            if (node == null || node.Row == null)
                return null;

            var style = node.Row.HtmlStyle;
            // Compatibility for layouts not yet migrated to the new table.
            // New HtmlStyle values directly match the shared partial names.
            if (!node.UsesOrderedContent)
            {
                switch (style)
                {
                    case "ArchitectureStory": style = "CarouselText"; break;
                    case "ServiceIcons": style = "IconList"; break;
                    case "BookingSearch":
                    case "DestinationStory": style = "ImageTextLink"; break;
                }
            }

            return (LayoutView(profile) != null ? SharedView(style, true) : null)
                ?? HomeView(profile, node.Row.HtmlStyle, true);
        }

        public static string StoryBlock(string style, bool group)
        {
            return !ValidName(style) ? null :
                Existing("~/Views/Shared/Story/_" + style +
                    (group ? "Group" : "") + ".cshtml");
        }
    }
}
