using System;
using System.Linq;
using System.Collections.Generic;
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
            return profile == null ? null : RootLayoutView(profile.Template);
        }

        // Atelier is a theme of the same presentation shell, not a second site layout.
        public static string RootLayoutView(string template)
        {
            if (!ValidName(template)) return null;
            var shell = string.Equals(template, "Atelier", StringComparison.OrdinalIgnoreCase)
                ? "Signature" : template;
            return Existing("~/Views/Shared/_Layout" + shell + ".cshtml");
        }

        public static string ThemeName(SiteProfileRecord profile)
        {
            return profile != null &&
                string.Equals(profile.Template, "Atelier", StringComparison.OrdinalIgnoreCase)
                ? "aegean" : "signature";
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

        // Both themes use the same hierarchy for their navigation.
        public static List<PresentationLayoutNode> NavigationItems(PresentationLayoutNode root)
        {
            var items = new List<PresentationLayoutNode>();
            Action<PresentationLayoutNode> collect = null;
            collect = branch =>
            {
                foreach (var item in branch.Children.OrderBy(x => x.Row.DisplayOrder)
                    .ThenBy(x => x.Row.LayoutId))
                {
                    items.Add(item);
                    collect(item);
                }
            };
            if (root != null) collect(root);
            return items;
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

            // Both introduction styles use the same content and image assignments.
            if (string.Equals(style, "EditorialIntro", StringComparison.OrdinalIgnoreCase))
                style = "HeroIntro";
            if (string.Equals(style, "StoryComposition", StringComparison.OrdinalIgnoreCase))
                style = "StoryOverview";

            return (LayoutView(profile) != null ? SharedView(style, true) : null)
                ?? HomeView(profile, node.Row.HtmlStyle, true);
        }

        public static List<PresentationLayoutNode> ServiceChoices(
            PresentationLayoutNode parent)
        {
            return parent == null
                ? new List<PresentationLayoutNode>()
                : parent.Children.Where(x => !String.IsNullOrWhiteSpace(x.MainEyebrow) && String.Equals(x.Row.HtmlStyle,
                        "ServiceDetail", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.Row.DisplayOrder)
                    .ThenBy(x => x.Row.LayoutId).ToList();
        }

        // Operational views keep their original form model and share the configured
        // presentation shell through the current request.
        public static SitePresentationModel OperationShell()
        {
            var profile = Global.SiteProfile;
            if (profile.LayoutVersion < 2) return null;

            var service = new PresentationService();
            var root = service.LoadLayout(profile.HouseId, Global.Langu, profile.LayoutVersion);
            if (root == null) return null;

            profile = ForRoot(profile, root);
            if (LayoutView(profile) == null) return null;
            var home = service.LoadSiteIdentity(profile.HouseId, profile.LayoutVersion);
            if (home == null) return null;

            return new SitePresentationModel
            {
                Profile = profile,
                Home = home,
                Root = root,
                Language = System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName
            };
        }

        public static string StoryBlock(string style, bool group)
        {
            return !ValidName(style) ? null :
                Existing("~/Views/Shared/Story/_" + style +
                    (group ? "Group" : "") + ".cshtml");
        }
    }
}

