using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Web;
using System.Collections.Generic;
using System.Diagnostics;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public class CultureConfig
    {
        private const string DefaultCulture = "en";

        private static string CultureCookieKey()
        {
            // ΣΤΑΘΕΡΟ κλειδί ανά site: _culture_<HouseId>
            var house = (RentalHouses)HttpRuntime.Cache["h_data"] ?? Global.HouseData();
            var id = house?.HouseId ?? 1;
            return "_culture_" + id;
        }

        public static void SetCultureFromCookie(HttpRequest request)
        {
            var cultureName = DefaultCulture;
            if (request == null) { SetCulture(cultureName); return; }

            try
            {
                var cookieKey = CultureCookieKey();
                if (!request.Path.StartsWith("/Admin/", StringComparison.OrdinalIgnoreCase))
                {
                    var cval = request.Cookies[cookieKey]?.Value;
                    cultureName = !string.IsNullOrWhiteSpace(cval)
                        ? CultureHelper.GetImplementedCulture(cval)
                        : CultureHelper.FromAcceptLanguage(request.Headers["Accept-Language"]) ?? DefaultCulture;
                }
                else
                {
                    cultureName = "el";
                }
            }
            catch { cultureName = DefaultCulture; }

            try { SetCulture(cultureName); } catch { SetCulture(DefaultCulture); }
        }

        public static void SetCulture(string cultureName)
        {
            // validate before creating CultureInfo to avoid throwing from invalid values
            if (!CultureHelper.IsKnownCulture(cultureName))
            {
                cultureName = DefaultCulture;
            }

            try
            {
                var ci = new CultureInfo(cultureName);
                Thread.CurrentThread.CurrentCulture = ci;
                Thread.CurrentThread.CurrentUICulture = ci;
                CultureInfo.DefaultThreadCurrentCulture = ci;
                CultureInfo.DefaultThreadCurrentUICulture = ci;
            }
            catch (Exception ex)
            {
                // fallback to default if creation fails for any reason
                Debug.WriteLine($"SetCulture: failed to set '{cultureName}': {ex.Message}");
                var ci = new CultureInfo(DefaultCulture);
                Thread.CurrentThread.CurrentCulture = ci;
                Thread.CurrentThread.CurrentUICulture = ci;
                CultureInfo.DefaultThreadCurrentCulture = ci;
                CultureInfo.DefaultThreadCurrentUICulture = ci;
            }

            _ = Global.Langu;
        }

        public static void SaveCultureCookie(HttpResponseBase response, string cultureCode)
        {
            try
            {
                var key = CultureCookieKey();
                var cookie = new HttpCookie(key, cultureCode)
                {
                    Expires = DateTime.Now.AddYears(1),
                    HttpOnly = true,
                    Secure = HttpContext.Current?.Request?.IsSecureConnection ?? false,
                    SameSite = SameSiteMode.Lax,
                    Path = "/"
                };
                response.Cookies.Add(cookie);
            }
            catch { /* ignore */ }
        }

        // helper για debug
        public static string CurrentCookieKeyForDebug()
        {
            return CultureCookieKey();
        }
    }

    public static class CultureHelper
    {
        // cache DB-provided cultures so we don't hit EF repeatedly, and handle DB errors gracefully
        private static readonly object _validCulturesLock = new object();
        private static string[] _validCulturesCache = null;
        private static DateTime _validCulturesCacheTime = DateTime.MinValue;
        private static readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(10);

        private static string[] ValidCultures()
        {
            // simple short cache to avoid DB access on every call and to reduce chance of hitting EF early
            if (_validCulturesCache != null && DateTime.UtcNow - _validCulturesCacheTime < _cacheDuration)
                return _validCulturesCache;

            lock (_validCulturesLock)
            {
                if (_validCulturesCache != null && DateTime.UtcNow - _validCulturesCacheTime < _cacheDuration)
                    return _validCulturesCache;

                try
                {
                    using (var db = new PLweb2Entities())
                    {
                        var arr = db.RentalLanguage
                                 .Where(l => l.Active)
                                 .Select(l => l.UniqueSeoCode)
                                 .Distinct()
                                 .ToArray() ?? new string[0];

                        // normalize to lowercase invariant
                        _validCulturesCache = arr.Select(x => (x ?? string.Empty).ToLowerInvariant()).Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
                    }
                }
                catch (Exception ex)
                {
                    // DB not available or EF not ready — log and fallback to a minimal safe set
                    Debug.WriteLine($"ValidCultures: DB access failed: {ex.Message}");
                    _validCulturesCache = new[] { "en", "el" }; // minimal safe fallback
                }
                _validCulturesCacheTime = DateTime.UtcNow;
                return _validCulturesCache;
            }
        }

        public static string GetImplementedCulture(string culture)
        {
            if (string.IsNullOrWhiteSpace(culture))
            {
                return "en";
            }

            culture = culture.ToLowerInvariant();
            var dash = culture.IndexOf('-');
            if (dash > 0)
            {
                culture = culture.Substring(0, dash);
            }

            try
            {
                var validCultures = ValidCultures();
                return Array.IndexOf(validCultures, culture) >= 0 ? culture : "en";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"GetImplementedCulture: fallback due to error: {ex.Message}");
                return "en";
            }
        }

        public static string FromAcceptLanguage(string acceptLanguageHeader)
        {
            if (string.IsNullOrWhiteSpace(acceptLanguageHeader))
            {
                return null;
            }

            var first = acceptLanguageHeader.Split(',')[0]?.Trim();
            return string.IsNullOrWhiteSpace(first) ? null : GetImplementedCulture(first);
        }

        // helper to check against system cultures and DB-provided implemented cultures
        public static bool IsKnownCulture(string culture)
        {
            if (string.IsNullOrWhiteSpace(culture))
                return false;

            culture = culture.ToLowerInvariant();
            // check the cached implemented cultures first
            var implemented = ValidCultures();
            if (Array.IndexOf(implemented, culture) >= 0)
                return true;

            // check system cultures (safe, does not throw)
            try
            {
                var sys = CultureInfo.GetCultures(CultureTypes.AllCultures).Select(c => c.Name.ToLowerInvariant());
                return sys.Contains(culture);
            }
            catch
            {
                return false;
            }
        }
    }
}