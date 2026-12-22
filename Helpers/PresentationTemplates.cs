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
            return node == null || node.Row == null ? null :
                HomeView(profile, node.Row.HtmlStyle, true);
        }

        public static string StoryBlock(string style, bool group)
        {
            return !ValidName(style) ? null :
                Existing("~/Views/Shared/Story/_" + style +
                    (group ? "Group" : "") + ".cshtml");
        }
    }
}
