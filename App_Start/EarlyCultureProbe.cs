using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Web;

[assembly: PreApplicationStartMethod(typeof(RentalsNet.App_Start.EarlyCultureProbe), "Initialize")]

namespace RentalsNet.App_Start
{
    public static class EarlyCultureProbe
    {
        private static readonly object _logLock = new object();

        public static void Initialize()
        {
            try
            {
                AppDomain.CurrentDomain.FirstChanceException += CurrentDomain_FirstChanceException;
            }
            catch
            {
                // swallow
            }

            try
            {
                ValidateResourceCulturesEarly();
            }
            catch (Exception ex)
            {
                WriteLog($"ValidateResourceCulturesEarly failed: {ex.Message}");
            }
        }

        private static void CurrentDomain_FirstChanceException(object sender, FirstChanceExceptionEventArgs e)
        {
            try
            {
                if (e.Exception == null) return;
                var logMessage = $"{DateTime.UtcNow:O} FirstChance: {e.Exception.GetType().FullName} Message: {e.Exception.Message}{Environment.NewLine}{e.Exception.StackTrace}{Environment.NewLine}";
                // If it's a CultureNotFoundException try to extract InvalidCultureName/Id via reflection
                if (e.Exception.GetType().Name == "CultureNotFoundException")
                {
                    var t = e.Exception.GetType();
                    var nameProp = t.GetProperty("InvalidCultureName", BindingFlags.Instance | BindingFlags.Public);
                    var idProp = t.GetProperty("InvalidCultureId", BindingFlags.Instance | BindingFlags.Public);
                    var invalidName = nameProp?.GetValue(e.Exception) as string;
                    var invalidId = idProp?.GetValue(e.Exception)?.ToString();
                    if (!string.IsNullOrEmpty(invalidName))
                    {
                        logMessage = $"{DateTime.UtcNow:O} CultureNotFound: InvalidCultureName='{invalidName}' InvalidCultureId='{invalidId ?? "(n/a)"}' Message='{e.Exception.Message}'{Environment.NewLine}{e.Exception.StackTrace}{Environment.NewLine}";
                    }
                }
                WriteLog(logMessage);
            }
            catch
            {
                // swallow
            }
        }

        private static void ValidateResourceCulturesEarly()
        {
            try
            {
                // Use AppDomain base directory (safe during PreApplicationStart)
                var root = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(root)) return;

                // Ensure App_Data exists for logs
                var appData = Path.Combine(root, "App_Data");
                Directory.CreateDirectory(appData);

                // App_GlobalResources path (do not use HostingEnvironment.MapPath here)
                var agr = Path.Combine(root, "App_GlobalResources");
                if (Directory.Exists(agr))
                {
                    foreach (var file in Directory.GetFiles(agr, "*.resx", SearchOption.TopDirectoryOnly))
                    {
                        InspectResxFile(file);
                    }
                }

                // App_LocalResources
                var local = Path.Combine(root, "App_LocalResources");
                if (Directory.Exists(local))
                {
                    foreach (var file in Directory.GetFiles(local, "*.resx", SearchOption.TopDirectoryOnly))
                    {
                        InspectResxFile(file);
                    }
                }

                // Optionally scan top-level root for resx (non-recursive)
                var rootResx = Directory.GetFiles(root, "*.resx", SearchOption.TopDirectoryOnly);
                foreach (var file in rootResx) InspectResxFile(file);
            }
            catch (Exception ex)
            {
                WriteLog($"ValidateResourceCulturesEarly top-level error: {ex.Message}");
            }
        }

        private static void InspectResxFile(string file)
        {
            try
            {
                var filename = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(filename)) return;
                var parts = filename.Split('.');
                if (parts.Length <= 1) return;
                var candidate = parts[parts.Length - 1].Trim();
                if (string.IsNullOrWhiteSpace(candidate)) return;

                try
                {
                    // Use GetCultureInfo to validate token
                    CultureInfo.GetCultureInfo(candidate);
                }
                catch (CultureNotFoundException)
                {
                    WriteLog($"[ResX-InvalidCulture] File '{file}' contains invalid culture token '{candidate}'. Rename or remove the file.");
                }
                catch (Exception ex)
                {
                    WriteLog($"[ResX-Validate] Unexpected error validating '{file}': {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                WriteLog($"InspectResxFile failed for '{file}': {ex.Message}");
            }
        }

        private static void WriteLog(string message)
        {
            try
            {
                var root = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(root)) return;
                var appData = Path.Combine(root, "App_Data");
                Directory.CreateDirectory(appData);
                var log = Path.Combine(appData, "culture-exception.log");
                lock (_logLock)
                {
                    File.AppendAllText(log, message + Environment.NewLine);
                }
            }
            catch
            {
                // swallow
            }
        }
    }
}