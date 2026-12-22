using System;
using System.Collections.Generic;
using ImageMagick;
using System.IO;
using System.Linq;
using System.Web;

namespace RentalsNet.Areas.Admin.Data
{
    // Never edit or overwrite the legacy image files.
    internal static class PresentationPhotoFiles
    {
        internal sealed class Result
        {
            public string Path { get; set; }
            public string Name { get; set; }
            public List<string> CreatedFiles { get; } = new List<string>();
            public bool Portrait { get; set; }
        }

        internal static bool IsLocalImage(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var path = value.Trim().TrimStart('~');
            return path.StartsWith("/img/", StringComparison.OrdinalIgnoreCase) &&
                path.IndexOfAny(new[] { '\\', ':', '?', '#', '%', '\0' }) < 0 &&
                !path.Split('/').Any(x => x == ".." || x == ".") &&
                new[] { ".jpg", ".jpeg", ".png", ".webp" }
                    .Contains(System.IO.Path.GetExtension(path).ToLowerInvariant());
        }

        internal static string PhysicalPath(HttpServerUtilityBase server, string path)
        {
            if (!IsLocalImage(path))
                throw new InvalidOperationException("Επιλέξτε τοπική εικόνα από τον φάκελο img.");
            var physical = System.IO.Path.GetFullPath(server.MapPath("~" + path.Trim().TrimStart('~')));
            var root = System.IO.Path.GetFullPath(server.MapPath("~/img/"))
                .TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
            if (!physical.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Μη έγκυρη διαδρομή εικόνας.");
            return physical;
        }

        // Browse all local image folders, independently of property or DB assignments.
        // Do not follow junctions/symlinks outside the application's image library.
        internal static List<string> LibraryPaths(HttpServerUtilityBase server)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var root = Path.GetFullPath(server.MapPath("~/img/"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!Directory.Exists(root)) return new List<string>();

            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                var physical = pending.Pop();
                foreach (var directory in Directory.EnumerateDirectories(physical))
                {
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0)
                        pending.Push(directory);
                }

                foreach (var file in Directory.EnumerateFiles(physical))
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                    var path = "/img/" + file.Substring(root.Length)
                        .Replace(Path.DirectorySeparatorChar, '/');
                    if (IsLocalImage(path)) paths.Add(path);
                }
            }

            // Prefer the original JPEG or PNG when a matching WebP exists.
            return paths.Where(path =>
                !path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ||
                (!paths.Contains(System.IO.Path.ChangeExtension(path, ".jpg")) &&
                 !paths.Contains(System.IO.Path.ChangeExtension(path, ".jpeg")) &&
                 !paths.Contains(System.IO.Path.ChangeExtension(path, ".png"))))
                .OrderBy(path => System.IO.Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static bool ExternalImage(string path)
        {
            Uri uri;
            return Uri.TryCreate(path, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
                string.IsNullOrEmpty(uri.UserInfo);
        }

        private static double Ratio(string aspect)
        {
            switch (aspect)
            {
                case "16:9": return 16d / 9;
                case "4:3": return 4d / 3;
                case "3:2": return 3d / 2;
                case "1:1": return 1d;
                case "Original": return 0d;
                default: throw new InvalidOperationException("Μη έγκυρη αναλογία εικόνας.");
            }
        }

        private static int RoundPixel(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static bool IsWebP(byte[] data)
        {
            return data.Length >= 20 &&
                data[0] == 82 && data[1] == 73 && data[2] == 70 && data[3] == 70 &&
                data[8] == 87 && data[9] == 69 && data[10] == 66 && data[11] == 80 &&
                data[12] == 86 && data[13] == 80 && data[14] == 56 &&
                (data[15] == 32 || data[15] == 76 || data[15] == 88);
        }

        private static MagickFormat SourceFormat(string extension, byte[] data)
        {
            if ((extension == ".jpg" || extension == ".jpeg") &&
                data.Length >= 3 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff)
                return MagickFormat.Jpeg;
            if (extension == ".png" && data.Length >= 8 &&
                data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71 &&
                data[4] == 13 && data[5] == 10 && data[6] == 26 && data[7] == 10)
                return MagickFormat.Png;
            if (extension == ".webp" && IsWebP(data))
                return MagickFormat.WebP;
            throw new InvalidOperationException("Το περιεχόμενο της εικόνας δεν συμφωνεί με τον τύπο αρχείου JPEG, PNG ή WebP.");
        }

        private static bool HasWebP(string physicalPath)
        {
            var webp = System.IO.Path.ChangeExtension(physicalPath, ".webp");
            return File.Exists(webp) && new FileInfo(webp).Length >= 20;
        }

        private static void WriteNew(HttpServerUtilityBase server, string relative,
            byte[] data, Result result)
        {
            var file = PhysicalPath(server, relative);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
            {
                result.CreatedFiles.Add(file);
                stream.Write(data, 0, data.Length);
            }
        }

        internal static void DeleteCreatedFiles(Result result)
        {
            if (result == null) return;
            foreach (var file in result.CreatedFiles)
            {
                try { File.Delete(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static Result Save(HttpServerUtilityBase server, int houseId,
            string originalPath, HttpPostedFileBase upload, string aspect, int maxWidth,
            int cropX, int cropY, bool sourceChanged)
        {
            const int webpQuality = 88;
            const int jpegQuality = 90;
            const int maxBytes = 20 * 1024 * 1024;

            var ratio = Ratio(aspect);
            var modified = ratio > 0 || maxWidth > 0;
            var uploaded = upload != null && upload.ContentLength > 0;
            if (!uploaded && !modified && !sourceChanged) return null;
            if (!uploaded && !modified && ExternalImage(originalPath)) return null;
            if (cropX < 0 || cropX > 1000 || cropY < 0 || cropY > 1000 ||
                maxWidth < 0 || maxWidth > 6000)
                throw new InvalidOperationException("Μη έγκυρες διαστάσεις ή θέση περικοπής.");

            var sourceName = uploaded ? System.IO.Path.GetFileName(upload.FileName) :
                System.IO.Path.GetFileName(originalPath ?? "");
            var extension = System.IO.Path.GetExtension(sourceName).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(extension))
                throw new InvalidOperationException("Επιτρέπονται αρχεία JPEG, PNG και WebP.");

            byte[] original;
            if (uploaded)
            {
                if (upload.ContentLength > maxBytes)
                    throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");
                using (var buffer = new MemoryStream())
                {
                    if (upload.InputStream.CanSeek) upload.InputStream.Position = 0;
                    upload.InputStream.CopyTo(buffer);
                    original = buffer.ToArray();
                }
            }
            else
            {
                var physical = PhysicalPath(server, originalPath);
                if (!File.Exists(physical))
                    throw new InvalidOperationException("Η αρχική εικόνα δεν βρέθηκε.");
                // Reuse a ready WebP or existing JPEG/PNG + WebP pair without encoding again.
                if (!modified && HasWebP(physical)) return null;
                if (new FileInfo(physical).Length > maxBytes)
                    throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");
                original = File.ReadAllBytes(physical);
            }

            if (original.Length > maxBytes)
                throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");

            var inputFormat = SourceFormat(extension, original);
            byte[] jpg;
            byte[] webp;
            bool portrait;
            try
            {
                // Force the supported decoder and inspect dimensions before decoding.
                var settings = new MagickReadSettings { Format = inputFormat };
                var info = new MagickImageInfo(original, settings);
                if (info.Width == 0 || info.Height == 0 ||
                    info.Width > 16000 || info.Height > 16000 ||
                    (long)info.Width * info.Height > 50000000)
                    throw new InvalidOperationException("Η εικόνα έχει υπερβολικά μεγάλες διαστάσεις.");

                using (var image = new MagickImage(original, settings))
                {
                    image.AutoOrient();
                    image.ResetPage();
                    int sourceWidth = (int)image.Width, sourceHeight = (int)image.Height;
                    int w = sourceWidth, h = sourceHeight;

                    if (ratio > 0)
                    {
                        if ((double)w / h > ratio) w = Math.Max(1, RoundPixel(h * ratio));
                        else h = Math.Max(1, RoundPixel(w / ratio));

                        // CropX/CropY describe position on the available travel:
                        // 0 = left/top, 500 = center, 1000 = right/bottom.
                        var left = RoundPixel((sourceWidth - w) * cropX / 1000d);
                        var top = RoundPixel((sourceHeight - h) * cropY / 1000d);
                        if (w != sourceWidth || h != sourceHeight)
                        {
                            image.Crop(new MagickGeometry(left, top, (uint)w, (uint)h));
                            image.ResetPage();
                        }
                    }

                    if (maxWidth > 0 && w > maxWidth)
                    {
                        h = Math.Max(1, RoundPixel(h * (double)maxWidth / w));
                        w = maxWidth;
                        var geometry = new MagickGeometry((uint)w, (uint)h) { IgnoreAspectRatio = true };
                        image.Resize(geometry);
                    }

                    // Both encoders use the same oriented, cropped and resized pixels;
                    // WebP is not recompressed from the new JPEG.
                    image.BackgroundColor = MagickColors.White;
                    image.Alpha(AlphaAction.Remove);
                    portrait = image.Height > image.Width;

                    image.Quality = jpegQuality;
                    image.Format = MagickFormat.Jpeg;
                    jpg = image.ToByteArray();

                    image.Quality = webpQuality;
                    image.Format = MagickFormat.WebP;
                    webp = image.ToByteArray();
                    if (!IsWebP(webp))
                        throw new InvalidOperationException("Δεν δημιουργήθηκε έγκυρη εικόνα WebP.");
                }
            }
            catch (MagickException ex)
            {
                throw new InvalidOperationException("Η αποκωδικοποίηση, περικοπή ή μετατροπή της εικόνας απέτυχε.", ex);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException ||
                ex is TypeInitializationException || ex is EntryPointNotFoundException)
            {
                throw new InvalidOperationException("Το Magick.NET δεν φορτώθηκε. Ελέγξτε ότι τα native αρχεία του πακέτου έχουν δημοσιευτεί στον server.", ex);
            }

            var stem = System.IO.Path.GetFileNameWithoutExtension(sourceName);
            stem = new string(stem.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').Take(50).ToArray());
            if (string.IsNullOrWhiteSpace(stem)) stem = "photo";
            var label = stem + (modified ? "-" + aspect.Replace(':', 'x') +
                (maxWidth > 0 ? "-" + maxWidth : "") : "") + ".jpg";
            var name = stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            var folder = "/img/presentation/" + houseId + "/";
            var result = new Result { Name = label, Path = folder + name + ".jpg", Portrait = portrait };

            try
            {
                // Uploaded originals survive even when cropped; existing library files are never overwritten.
                if (uploaded)
                    WriteNew(server, folder + "originals/" + name + extension, original, result);
                WriteNew(server, result.Path, jpg, result);
                WriteNew(server, folder + name + ".webp", webp, result);
                return result;
            }
            catch
            {
                DeleteCreatedFiles(result);
                throw;
            }
        }
    }
}
