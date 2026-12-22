using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
            public string PhysicalPath { get; set; }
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

        // The property folders follow the /img/11, /img/12 convention.
        // Include existing shared asset assignments but never fetch remote URLs.
        internal static System.Collections.Generic.List<string> LibraryPaths(
            HttpServerUtilityBase server, int houseId, System.Collections.Generic.IEnumerable<string> assignedPaths)
        {
            var paths = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in assignedPaths)
            {
                if (!IsLocalImage(raw)) continue;
                var path = raw.Trim().TrimStart('~');
                if (File.Exists(PhysicalPath(server, path))) paths.Add(path);
            }

            var folders = new[] { "/img/" + (10 + houseId) + "/", "/img/presentation/" + houseId + "/" };
            foreach (var folder in folders)
            {
                var physical = server.MapPath("~" + folder);
                if (!Directory.Exists(physical)) continue;
                foreach (var file in Directory.EnumerateFiles(physical, "*", SearchOption.TopDirectoryOnly))
                {
                    var path = folder + System.IO.Path.GetFileName(file);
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

        private static void Orient(Image image)
        {
            const int orientation = 0x112;
            if (!image.PropertyIdList.Contains(orientation)) return;
            var value = image.GetPropertyItem(orientation).Value;
            if (value.Length < 2) return;
            switch (BitConverter.ToUInt16(value, 0))
            {
                case 2: image.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
                case 3: image.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 4: image.RotateFlip(RotateFlipType.Rotate180FlipX); break;
                case 5: image.RotateFlip(RotateFlipType.Rotate90FlipX); break;
                case 6: image.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 7: image.RotateFlip(RotateFlipType.Rotate270FlipX); break;
                case 8: image.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
        }

        private static Rectangle CropRectangle(Image source, double ratio)
        {
            int w = source.Width, h = source.Height;
            if (ratio > 0)
            {
                if ((double)w / h > ratio) w = Math.Max(1, (int)Math.Round(h * ratio));
                else h = Math.Max(1, (int)Math.Round(w / ratio));
            }
            return new Rectangle((source.Width - w) / 2, (source.Height - h) / 2, w, h);
        }

        private static bool IsWebP(byte[] data)
        {
            return data.Length >= 20 &&
                data[0] == 82 && data[1] == 73 && data[2] == 70 && data[3] == 70 &&
                data[8] == 87 && data[9] == 69 && data[10] == 66 && data[11] == 80 &&
                data[12] == 86 && data[13] == 80 && data[14] == 56 &&
                (data[15] == 32 || data[15] == 76 || data[15] == 88);
        }

        internal static Result Save(HttpServerUtilityBase server, int houseId,
            string originalPath, HttpPostedFileBase upload, string aspect, int maxWidth, bool portrait)
        {
            var ratio = Ratio(aspect);
            var modified = ratio > 0 || maxWidth > 0;
            var uploaded = upload != null && upload.ContentLength > 0;
            if (!uploaded && !modified) return null;
            if (uploaded && upload.ContentLength > 20 * 1024 * 1024)
                throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");

            var sourceName = uploaded ? System.IO.Path.GetFileName(upload.FileName) :
                System.IO.Path.GetFileName(originalPath ?? "");
            var extension = System.IO.Path.GetExtension(sourceName).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(extension))
                throw new InvalidOperationException("Επιτρέπονται αρχεία JPEG, PNG και WebP.");

            byte[] data;
            if (uploaded)
            {
                using (var buffer = new MemoryStream())
                {
                    if (upload.InputStream.CanSeek) upload.InputStream.Position = 0;
                    upload.InputStream.CopyTo(buffer);
                    data = buffer.ToArray();
                }
            }
            else
            {
                var physical = PhysicalPath(server, originalPath);
                if (extension == ".webp" && modified)
                {
                    // GDI+ does not decode WebP on this framework. Reuse its
                    // original JPEG only if that corresponding file exists.
                    var jpeg = System.IO.Path.ChangeExtension(physical, ".jpg");
                    if (!File.Exists(jpeg)) jpeg = System.IO.Path.ChangeExtension(physical, ".jpeg");
                    if (!File.Exists(jpeg))
                        throw new InvalidOperationException("Για προσαρμογή WebP χρειάζεται και το αντίστοιχο JPG ή ανέβασμα του JPG.");
                    physical = jpeg;
                    extension = ".jpg";
                }
                if (!File.Exists(physical)) throw new InvalidOperationException("Η αρχική εικόνα δεν βρέθηκε.");
                if (new FileInfo(physical).Length > 20 * 1024 * 1024)
                    throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");
                data = File.ReadAllBytes(physical);
            }

            if (data.Length > 20 * 1024 * 1024)
                throw new InvalidOperationException("Το αρχείο υπερβαίνει τα 20 MB.");

            if (extension == ".webp")
            {
                if (!IsWebP(data)) throw new InvalidOperationException("Μη έγκυρο αρχείο WebP.");
                if (modified) throw new InvalidOperationException("Για προσαρμογή διαστάσεων ανεβάστε το αντίστοιχο JPG ή PNG.");
            }
            else
            {
                try
                {
                    using (var input = new MemoryStream(data))
                    using (var image = Image.FromStream(input, true, true))
                    {
                        if (image.RawFormat.Guid != (extension == ".png" ?
                                ImageFormat.Png.Guid : ImageFormat.Jpeg.Guid))
                            throw new InvalidOperationException("Ο τύπος εικόνας δεν συμφωνεί με την κατάληξη.");
                        if (image.Width > 16000 || image.Height > 16000 ||
                            (long)image.Width * image.Height > 50000000)
                            throw new InvalidOperationException("Η εικόνα έχει υπερβολικά μεγάλες διαστάσεις.");
                        Orient(image);
                        portrait = image.Height > image.Width;
                        if (modified)
                        {
                            var rect = CropRectangle(image, ratio);
                            var scale = maxWidth > 0 ? Math.Min(1d, (double)maxWidth / rect.Width) : 1d;
                            var w = Math.Max(1, (int)Math.Round(rect.Width * scale));
                            var h = Math.Max(1, (int)Math.Round(rect.Height * scale));
                            using (var output = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                            using (var graphics = Graphics.FromImage(output))
                            using (var buffer = new MemoryStream())
                            using (var parameters = new EncoderParameters(1))
                            {
                                graphics.Clear(Color.White);
                                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                graphics.DrawImage(image, new Rectangle(0, 0, w, h), rect, GraphicsUnit.Pixel);
                                var encoder = ImageCodecInfo.GetImageEncoders()
                                    .First(x => x.FormatID == ImageFormat.Jpeg.Guid);
                                parameters.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
                                output.Save(buffer, encoder, parameters);
                                data = buffer.ToArray();
                                extension = ".jpg";
                                portrait = h > w;
                            }
                        }
                    }
                }
                catch (ArgumentException)
                {
                    throw new InvalidOperationException("Δεν αναγνωρίστηκε έγκυρη εικόνα JPEG ή PNG.");
                }
                catch (OutOfMemoryException)
                {
                    throw new InvalidOperationException("Η εικόνα δεν αποκωδικοποιήθηκε ή είναι πολύ μεγάλη.");
                }
            }

            var stem = System.IO.Path.GetFileNameWithoutExtension(sourceName);
            stem = new string(stem.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').Take(50).ToArray());
            if (string.IsNullOrWhiteSpace(stem)) stem = "photo";
            var label = stem + (modified ? "-" + aspect.Replace(':', 'x') +
                (maxWidth > 0 ? "-" + maxWidth : "") : "") + extension;
            var name = stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 12) + extension;
            var folder = "/img/presentation/" + houseId + "/";
            var path = folder + name;
            var file = PhysicalPath(server, path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                stream.Write(data, 0, data.Length);

            return new Result { Name = label, Path = path, Portrait = portrait, PhysicalPath = file };
        }
    }
}
