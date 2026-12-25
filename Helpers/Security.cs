using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using System.Data.Entity.Validation;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Configuration;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public class Security
    {

        public static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        public static string HashCode(string str)
        {
            var rethash = "";
            var hash = System.Security.Cryptography.SHA1.Create();
            var encoder = new UTF8Encoding();
            var combined = encoder.GetBytes(str);
            _ = hash.ComputeHash(combined);
            rethash = Convert.ToBase64String(hash.Hash);
            return rethash;
        }

        public static Task IcalBuildWithRetry(CancellationToken ct = default)
        {
            return Task.Run(async () =>
            {
                const int maxAttempts = 3;
                for (var attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        await IcalBuild().ConfigureAwait(false);
                        return;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogException(ex, $"Security.IcalBuild attempt {attempt}/{maxAttempts}");
                        if (attempt == maxAttempts)
                        {
                            return;
                        }

                        await Task.Delay(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);
                    }
                }
            }, ct);
        }

        public static async Task IcalBuild()
        {
            try
            {
                await IcalBuilder("/iCal/events.ics", 0);
                await IcalBuilder("/iCal/eventsPrivate.ics", 1);
                await IcalBuilder("/iCal/eventsAll.ics", 2);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Security.IcalBuild");
            }
        }

        public static async Task IcalBuilder(string pathIcs, int type)
        {
            var sb = new StringBuilder();
            var ftp = "ftp://ftp.hotelnmore.gr/httpdocs" + Hdata().ServerPath + pathIcs;
            var now = DateTime.Now.ToString("yyyyMMddTHHmmssZ");
            var summary = "";
            var _web = Hdata().Website.Split(':')[1].Replace("/", "");

            using (var db = new PLweb2Entities())
            {
                var _events = db.RentalBookTemp.AsNoTracking()
                .Where(x => x.HouseId == Global.House && x.Confirmed && x.Active && x.EndDate > DateTime.Now)
                .OrderBy(o => o.StartDate)
                .ToList();

                if (type == 0)
                {
                    _events = _events.Where(x => x.MediaId == Global.currentMedia).ToList();
                }

                _ = sb.AppendLine("BEGIN:VCALENDAR");
                _ = sb.AppendLine("VERSION:2.0");
                _ = sb.AppendLine("CALSCALE:GREGORIAN");
                _ = sb.AppendLine("PRODID:-//" + _web + ",//EN");
                _ = sb.AppendLine("METHOD:PUBLISH");

                foreach (var res in _events)
                {
                    summary = type == 1 ? res.RentalGuest.Name + " - " + res.RentalMedia.Name : res.Details;
                    var _uid = db.RentalTemporary.AsNoTracking().FirstOrDefault(x => x.Bookid == res.Id && x.HouseId == res.HouseId && x.ReservationType == "reservation")?.Uid;
                    var dtStart = res.StartDate;
                    var dtEnd = res.EndDate;

                    _ = sb.AppendLine("BEGIN:VEVENT");
                    _ = sb.AppendLine("DTSTART;VALUE=DATE:" + dtStart.ToString("yyyyMMdd"));
                    _ = sb.AppendLine("DTEND;VALUE=DATE:" + dtEnd.ToString("yyyyMMdd"));

                    _ = sb.AppendLine("DTSTAMP:" + now);
                    _ = sb.AppendLine("UID:" + _uid);
                    _ = sb.AppendLine("DESCRIPTION:" + res.Details);
                    _ = sb.AppendLine("LOCATION:" + Hdata().Address + ", Greece");
                    _ = sb.AppendLine("SUMMARY:" + summary);
                    _ = sb.AppendLine("END:VEVENT");
                }
                _ = sb.AppendLine("END:VCALENDAR");

                await CreateFileAsync(sb.ToString(), ftp);
            }
        }

        private static async Task CreateFileAsync(string textContent, string ftpUrl)
        {

            var prevCb = ServicePointManager.ServerCertificateValidationCallback;
            ServicePointManager.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) =>
            {
                if (sslPolicyErrors == SslPolicyErrors.None)
                {
                    return true;
                }
                if (sender is FtpWebRequest ftpReq
                    && ftpReq.RequestUri.Host.Equals("ftp.hotelnmore.gr", StringComparison.OrdinalIgnoreCase))
                {
                    Trace.WriteLine("[FTP SSL] Ignoring invalid certificate for host: " + ftpReq.RequestUri.Host);
                    return true;
                }

                return false;
            };

            var uri = new Uri(ftpUrl);
            var request = (FtpWebRequest)WebRequest.Create(uri);
            request.Method = WebRequestMethods.Ftp.UploadFile;
            request.EnableSsl = true;
            request.UseBinary = true;
            request.UsePassive = true;
            request.KeepAlive = false;

            request.Credentials = new NetworkCredential("ZacPant", "Z@cp@nt1462");

            var fileContents = Encoding.UTF8.GetBytes(textContent);
            request.ContentLength = fileContents.Length;

            try
            {
                using (var requestStream = await request.GetRequestStreamAsync())
                {
                    await requestStream.WriteAsync(fileContents, 0, fileContents.Length);
                }

                using (var response = (FtpWebResponse)await request.GetResponseAsync())
                {
                    Trace.WriteLine("[FTP] Upload complete: " + response.StatusDescription);
                }
            }
            catch (WebException wex)
            {
                Trace.WriteLine("[FTP ERROR] WebException: " + wex.Message);
                if (wex.Response is FtpWebResponse ftpResp)
                {
                    try
                    {
                        Trace.WriteLine($"[FTP ERROR] Response status: {ftpResp.StatusCode} - {ftpResp.StatusDescription}");
                    }
                    catch { }
                }
                // Log body if available
                if (wex.Response != null)
                {
                    using (var sr = new StreamReader(wex.Response.GetResponseStream()))
                    {
                        try { Trace.WriteLine("[FTP ERROR] Response body: " + sr.ReadToEnd()); } catch { }
                    }
                }
                Logger.LogException(wex, "Security.CreateFileAsync - WebException");
                throw;
            }
        }
        public static void EncryptConnString()
        {
            var config = WebConfigurationManager.OpenWebConfiguration("~");
            var section = config.GetSection("connectionStrings");

            if (!section.SectionInformation.IsProtected)
            {
                section.SectionInformation.ProtectSection("RsaProtectedConfigurationProvider");
                config.Save();
            }
        }

        public static void EncryptMailSettings()
        {
            var config = WebConfigurationManager.OpenWebConfiguration("~");
            var section = config.GetSection("system.net/mailSettings/smtp");

            if (!section.SectionInformation.IsProtected)
            {
                section.SectionInformation.ProtectSection("RsaProtectedConfigurationProvider");
                config.Save();
            }
        }

        public static void DecryptConnString()
        {
            var config = WebConfigurationManager.OpenWebConfiguration("~");
            var section = config.GetSection("connectionStrings");
            if (section.SectionInformation.IsProtected)
            {
                section.SectionInformation.UnprotectSection();
                config.Save();
            }
        }

        public static void DecryptMailSettings()
        {
            var config = WebConfigurationManager.OpenWebConfiguration("~");
            var section = config.GetSection("system.net/mailSettings/smtp");
            if (section.SectionInformation.IsProtected)
            {
                section.SectionInformation.UnprotectSection();
                config.Save();
            }
        }

    }

    public static class EfValidationDiagnostics
    {
        /// <summary>
        /// Επιστρέφει MaxLength (αν υπάρχει) για κάθε string property του entity από το EF model (CSpace).
        /// </summary>
        public static Dictionary<string, int?> GetStringMaxLengths(DbContext ctx, Type entityClrType)
        {
            var dict = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
            var octx = ((IObjectContextAdapter)ctx).ObjectContext;
            var workspace = octx.MetadataWorkspace;

            var et = workspace.GetItems<EntityType>(DataSpace.CSpace)
                .FirstOrDefault(x => x.Name.Equals(entityClrType.Name, StringComparison.Ordinal));
            if (et == null)
            {
                return dict;
            }

            foreach (var p in et.Properties.Where(p => p.TypeUsage.EdmType.Name == "String"))
            {
                int? max = null;
                if (p.TypeUsage.Facets.TryGetValue("MaxLength", false, out var facet) && facet.Value is int ml)
                {
                    max = ml;
                }

                dict[p.Name] = max; // null => nvarchar(max)
            }
            return dict;
        }

        /// <summary>
        /// Γράφει σε Trace: Entity.Property => ErrorMessage
        /// </summary>
        public static void LogValidation(DbEntityValidationException ex, string label)
        {
            var lines = ex.EntityValidationErrors
                .SelectMany(ev => ev.ValidationErrors.Select(ve =>
                    $"{ev.Entry.Entity.GetType().Name}.{ve.PropertyName}: {ve.ErrorMessage}"));
            Trace.WriteLine($"[EF Validation] {label}{Environment.NewLine}{string.Join(Environment.NewLine, lines)}");
        }

        /// <summary>
        /// Pre-validate χωρίς save και log-άρει αναλυτικά μηνύματα.
        /// </summary>
        public static bool PreValidateAndLog(DbContext ctx, string label)
        {
            var entries = ctx.ChangeTracker.Entries()
                .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified)
                .ToList();

            var failed = new List<Tuple<DbEntityEntry, DbEntityValidationResult>>();
            foreach (var e in entries)
            {
                var r = e.GetValidationResult();
                if (!r.IsValid)
                {
                    failed.Add(Tuple.Create(e, r));
                }
            }

            if (failed.Count == 0)
            {
                Trace.WriteLine($"[EF Pre-Validation OK] {label} :: {string.Join(", ", entries.Select(e => e.Entity.GetType().Name))}");
                return true;
            }

            foreach (var f in failed)
            {
                foreach (var ve in f.Item2.ValidationErrors)
                {
                    Trace.WriteLine($"[EF Pre-Validation FAIL] {label} :: {f.Item1.Entity.GetType().Name}.{ve.PropertyName}: {ve.ErrorMessage}");
                }
                // Επιπλέον: lengths για τα string properties του συγκεκριμένου entity
                DumpStringLengths(ctx, f.Item1.Entity);
            }
            return false;
        }

        /// <summary>
        /// Εκτυπώνει MaxLength (model) και Actual Length για όλα τα string props του entity.
        /// </summary>
        public static void DumpStringLengths(DbContext ctx, object entity)
        {
            var type = entity.GetType();
            var lengths = GetStringMaxLengths(ctx, type);
            if (lengths.Count == 0)
            {
                return;
            }

            Trace.WriteLine($"[EF String Lengths] Entity {type.Name}:");
            foreach (var kv in lengths)
            {
                var prop = type.GetProperty(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || prop.PropertyType != typeof(string))
                {
                    continue;
                }

                var val = (string)prop.GetValue(entity);
                var actual = val?.Length ?? 0;
                var max = kv.Value?.ToString() ?? "MAX";
                Trace.WriteLine($"  - {kv.Key}: Length={actual}, MaxLength={max}, ValueSample='{SafeSample(val)}'");
            }
        }

        /// <summary>
        /// (Προαιρετικό) Truncate string properties στα MaxLength του model.
        /// </summary>
        public static void TrimStringsToMax(DbContext ctx, object entity)
        {
            var type = entity.GetType();
            var lengths = GetStringMaxLengths(ctx, type);
            foreach (var kv in lengths)
            {
                var prop = type.GetProperty(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || prop.PropertyType != typeof(string) || !prop.CanWrite)
                {
                    continue;
                }

                var val = (string)prop.GetValue(entity);
                if (val == null)
                {
                    continue;
                }

                var max = kv.Value;
                if (max.HasValue && val.Length > max.Value)
                {
                    prop.SetValue(entity, val.Substring(0, max.Value)); // συνειδητό truncate
                }
            }
        }

        private static string SafeSample(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Length <= 32 ? s : s.Substring(0, 32) + "…";
        }
    }

    public static class PhoneSanitizer
    {
        /// <summary>
        /// Κρατά μόνο leading '+' και ψηφία. Κόβει σιωπηρά στο maxLen.
        /// Γιατί: αποφεύγουμε validation/length errors χωρίς να αλλάξουμε άλλο κώδικα.
        /// </summary>
        public static string SanitizeToDbLength(string input, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            input = input.Trim();

            var sb = new StringBuilder(input.Length);
            var keptPlus = false;

            foreach (var ch in input)
            {
                if (!keptPlus && ch == '+')
                {
                    _ = sb.Append('+');      // κρατάμε μόνο το πρώτο '+'
                    keptPlus = true;
                    continue;
                }
                if (char.IsDigit(ch))
                {
                    _ = sb.Append(ch);
                }
                // αγνόησε οτιδήποτε άλλο
            }

            var s = sb.ToString();
            if (s == "+")
            {
                s = string.Empty;        // αν έμεινε μόνο '+', άδειασέ το
            }

            // trim-right στο maxLen της DB (π.χ. 14)
            if (maxLen > 0 && s.Length > maxLen)
            {
                s = s.Substring(0, maxLen);
            }

            return s;
        }



        /// <summary>
        /// Γρήγορος έλεγχος E.164-like: προαιρετικό '+' στην αρχή, 6–14 ψηφία συνολικά.
        /// </summary>
        public static bool IsValidE164Candidate(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }

            var start = (s[0] == '+') ? 1 : 0;
            if (start == 1 && s.Length < 2)
            {
                return false;
            }

            for (var i = start; i < s.Length; i++)
            {
                if (!char.IsDigit(s[i]))
                {
                    return false;
                }
            }

            var digits = s.Length - start;
            return digits >= 6 && digits < 15;
        }
    }
}
