using System;
using System.Globalization;
using System.IO;
using System.Web.Hosting;

namespace RentalsNet.Helpers
{
    public static class HouseImages
    {
        private static string Root(int houseId)
        {
            if (houseId <= 0) throw new ArgumentOutOfRangeException(nameof(houseId));
            return "/img/" + houseId.ToString(CultureInfo.InvariantCulture) + "/";
        }

        public static string Presentation(int houseId) => Root(houseId) + "Presentation/";
        public static string HouseData(int houseId) => Root(houseId) + "HouseData/";

        public static bool InFolder(string path, string folder)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            var value = path.Trim().TrimStart('~');
            return value.StartsWith(folder, StringComparison.Ordinal) &&
                value.Length > folder.Length && !value.Contains("..") &&
                value.IndexOfAny(new[] { '/', '\\', ':', '?', '#', '%', '\0' }, folder.Length) < 0;
        }

        // The stored path is authoritative. Only the format may change, never the directory.
        public static string PreferWebP(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            var local = path.TrimStart('~');
            if (!local.StartsWith("/img/", StringComparison.OrdinalIgnoreCase) ||
                local.Contains("..") || local.IndexOfAny(new[] { '\\', ':', '?', '#', '%', '\0' }) >= 0)
                return path;

            var extension = Path.GetExtension(local).ToLowerInvariant();
            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png" && extension != ".webp")
                return path;

            var physical = HostingEnvironment.MapPath("~" + Path.ChangeExtension(local, ".webp"));
            if (HasWebP(physical)) return Path.ChangeExtension(path, ".webp");
            return extension == ".webp" ? Path.ChangeExtension(path, ".jpg") : path;
        }

        internal static bool HasWebP(string file)
        {
            if (string.IsNullOrEmpty(file)) return false;
            var info = new FileInfo(file);
            return info.Exists && info.Length >= 20;
        }
    }
}
