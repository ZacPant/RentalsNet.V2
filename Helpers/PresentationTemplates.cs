using System;
using System.Text.RegularExpressions;
using System.Web.Hosting;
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
            return HomeView(profile, "Index", false);
        }

        public static string PageView(SiteProfileRecord profile, PresentationLayoutNode node)
        {
            if (node == null || node.Row == null || !ValidSlug(node.Row.Name) ||
                string.Equals(node.Row.PageTemplate, "Index", StringComparison.OrdinalIgnoreCase))
                return null;

            return HomeView(profile, node.Row.PageTemplate, false);
        }

        public static string SectionView(SiteProfileRecord profile, PresentationLayoutNode node)
        {
            if (node == null || node.Row == null)
                return null;

            var style = node.Row.HtmlStyle;
            // Reuse the installed presentation components during the
            // transition to shared, generically named Razor files.
            switch (style)
            {
                case "CarouselText": style = "ArchitectureStory"; break;
                case "IconList": style = "ServiceIcons"; break;
                case "ImageTextLink":
                    style = node.Row.PageTemplate == "BookingPage"
                        ? "BookingSearch" : "DestinationStory";
                    break;
            }
            return HomeView(profile, style, true);
        }

        public static string StoryBlock(string style, bool group)
        {
            return !ValidName(style) ? null :
                Existing("~/Views/Shared/Story/_" + style +
                    (group ? "Group" : "") + ".cshtml");
        }
    }
}
