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
        private const string Root = "~/Views/Signature/";
        private const string Pages = Root + "Pages/";
        public const string AccordionView = "_Accordion";
        public const string AccordionPartial = Root + "Components/" + AccordionView + ".cshtml";
        public const string BookingPage = Pages + "BookingPage.cshtml";
        public const string LegalPage = Pages + "LegalText.cshtml";

        // Canonical names are the actual partial names. Legacy names are resolved below.
        public static readonly IReadOnlyList<string> InfoViews =
            Array.AsReadOnly(new[] { "_InfoContent", "_InfoList", "_TabbedInfo" });

        public static bool IsInfoView(string name) => InfoViews.Contains(name);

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
            return Existing(Root + "_Layout" + shell + ".cshtml");
        }

        public static string ThemeName(SiteProfileRecord profile)
        {
            return profile != null &&
                string.Equals(profile.Template, "Atelier", StringComparison.OrdinalIgnoreCase)
                ? "aegean" : "signature";
        }

        public static string IndexView(SiteProfileRecord profile)
        {
            return LayoutView(profile) == null ? null : Existing(Pages + "Index.cshtml");
        }

        // Only these public destinations can be selected in the section editor.
        public static readonly string[] SectionActions =
            { "Story", "GuestGuide", "Book", "Terms", "Privacy", "Covid" };

        public static bool IsBookingPage(PresentationLayoutNode node)
        {
            return node != null && node.Row.Action == "Book";
        }

        public static bool HasPage(PresentationLayoutNode node)
        {
            return node != null && SectionActions.Contains(node.Row.Action);
        }

        public static string SectionPageView(string action)
        {
            switch (action)
            {
                case "Story": return Pages + "StoryPage.cshtml";
                case "GuestGuide": return Pages + "GuestGuide.cshtml";
                default: return null;
            }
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

        // Keep the full tree for routing, including children of unlabelled parents.
        public static IEnumerable<PresentationLayoutNode> MenuItems(PresentationLayoutNode root)
        {
            return NavigationItems(root).Where(x => x.HasMainEyebrow);
        }

        public static bool IsIconPath(string icon)
        {
            return !string.IsNullOrWhiteSpace(icon) &&
                Regex.IsMatch(icon, @"\A~?/(?!/)[^\\:?#\r\n]+\z") &&
                !icon.Contains("..");
        }

        public static bool ValidIcon(string icon)
        {
            return IsIconPath(icon) || (!string.IsNullOrEmpty(icon) &&
                Regex.IsMatch(icon, @"\A[a-z0-9_]+\z"));
        }

        public static string PhotoUrl(UrlHelper url, string path)
        {
            return string.IsNullOrWhiteSpace(path) ? null : url.Content(path);
        }

        public static IEnumerable<PresentationLayoutNode> Ancestors(SitePresentationModel page)
        {
            var nodes = NavigationItems(page.Root).ToDictionary(n => n.Row.LayoutId);
            nodes.Add(page.Root.Row.LayoutId, page.Root);
            var path = new Stack<PresentationLayoutNode>();
            var current = page.CurrentPage;
            while (current.Row.ParentLayoutId.HasValue)
            {
                current = nodes[current.Row.ParentLayoutId.Value];
                path.Push(current);
            }
            return path;
        }

        public static string SectionUrl(UrlHelper url, string name)
        {
            return ValidSlug(name)
                ? url.RouteUrl("PublicSection", new { pagename = name })
                : null;
        }

        public static string NodeUrl(UrlHelper url, SitePresentationModel page,
            PresentationLayoutNode node)
        {
            if (node == null) return null;
            var row = node.Row;
            if (row.Action == "Index") return url.Action("Index", "Home");
            if (HasPage(node))
            {
                if (SectionPageView(row.Action) != null)
                    return SectionUrl(url, row.Name);
                return url.Action(row.Action, "Home");
            }
            if (string.IsNullOrEmpty(row.Action) && row.ShowOnIndex &&
                row.ParentLayoutId == page.Root.Row.LayoutId)
                return url.Action("Index", "Home") + "#section-" + row.LayoutId;
            return null;
        }

        public static string SectionView(SiteProfileRecord profile, PresentationLayoutNode node)
        {
            if (node == null || node.Row == null) return null;
            var style = node.Row.SectionView;
            if (IsInfoView(style)) return Root + "Sections/" + style + ".cshtml";
            if (style == "EditorialIntro") style = "HeroIntro";
            if (style == "StoryComposition") style = "StoryOverview";
            return !ValidName(style) ? null :
                Existing(Root + "Sections/_" + style + ".cshtml");
        }

        public static List<PresentationLayoutNode> ServiceChoices(
            PresentationLayoutNode parent)
        {
            return parent == null
                ? new List<PresentationLayoutNode>()
                : parent.Children.Where(x => x.HasMainEyebrow && String.Equals(x.Row.SectionView,
                        "ServiceDetail", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(x => x.Row.DisplayOrder)
                    .ThenBy(x => x.Row.LayoutId).ToList();
        }

        // Shared site identity and navigation for pages with their own content.
        public static SitePresentationModel LoadShell()
        {
            var profile = Global.SiteProfile;
            if (profile.LayoutVersion < 2) return null;

            var service = new PresentationService();
            var root = service.LoadLayout(profile.HouseId, Global.Langu, profile.LayoutVersion);
            if (root == null) return null;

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
                Existing(Root + "Story/_" + style +
                    (group ? "Group" : "") + ".cshtml");
        }
    }
}

