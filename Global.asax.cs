using System;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;

using RentalsNet.Helpers;

using static RentalsNet.Helpers.Binders;

namespace RentalsNet
{
    public class MvcApplication : HttpApplication
    {
        private static volatile bool _warmed;
        private static readonly object _warmLock = new object();

        protected void Application_Start()
        {
            System.Data.Entity.Database.SetInitializer<RentalsNet.Models.ApplicationDbContext>(null);

            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
            ModelBinders.Binders.Add(typeof(decimal), new DecimalModelBinder());
            ModelBinders.Binders.Add(typeof(decimal?), new DecimalModelBinder());
        }

        protected void Application_BeginRequest()
        {
            // Robustly set culture from cookie; invalid culture names must not bubble up
            try
            {
                CultureConfig.SetCultureFromCookie(Context.Request);
            }
            catch (System.Globalization.CultureNotFoundException)
            {
                // fallback to English (safe default) — do not rethrow
                var fallback = new System.Globalization.CultureInfo("en");
                System.Threading.Thread.CurrentThread.CurrentCulture = fallback;
                System.Threading.Thread.CurrentThread.CurrentUICulture = fallback;
            }
            catch (Exception ex)
            {
                try { Logger.LogException(ex, "Global.asax - BeginRequest SetCultureFromCookie"); } catch { }
            }

            if (!_warmed && string.Equals(Context.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                lock (_warmLock)
                {
                    if (!_warmed)
                    {
                        App_Start.Prewarm.WarmAll();
                        _warmed = true;
                    }
                }
            }
        }

        public override string GetVaryByCustomString(HttpContext context, string custom)
        {
            return string.Equals(custom, "lang", StringComparison.OrdinalIgnoreCase)
                ? System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName?.ToLowerInvariant() ?? "en"
                : base.GetVaryByCustomString(context, custom);
        }

        protected void Application_Error(object sender, EventArgs e)
        {
            Uri reqUrl = null;
            try { reqUrl = Request?.Url; } catch { }

            Exception ex = null;
            try { ex = Server.GetLastError(); } catch { }

            TryFileLogSafe(reqUrl, ex);
            try { Logger.LogException(ex, "Global.asax - Error"); } catch { }

#if DEBUG
            if (Request.IsLocal && reqUrl != null && reqUrl.IsLoopback)
            {
                Response.TrySkipIisCustomErrors = true;
                return;
            }
#endif

            bool isAjax = false;
            try { isAjax = Request != null && AjaxRequestExtensions.IsAjaxRequest(new HttpRequestWrapper(Request)); } catch { }
            if (isAjax)
            {
                Response.StatusCode = 500;
                try { HttpContext.Current.ApplicationInstance.CompleteRequest(); } catch { }
                return;
            }

            try { Server.ClearError(); } catch { }

            string path = "";
            try { path = (Request?.Url?.AbsolutePath ?? "").ToLowerInvariant(); } catch { }

            if (path.StartsWith("/content/") || path.StartsWith("/scripts/") || path.StartsWith("/bundles/") || path.StartsWith("/base/setculture"))
            {
                Response.StatusCode = 500;
                try { HttpContext.Current.ApplicationInstance.CompleteRequest(); } catch { }
                return;
            }

            var lowerReq = "";
            try { lowerReq = (reqUrl?.ToString() ?? "").ToLowerInvariant(); } catch { }

            if (lowerReq.Contains("book"))
            {
                Response.Redirect("~/booking", false);
            }
            else
            {
                bool redirected = false;

                try
                {
                    if (reqUrl != null && reqUrl.Segments.Length > 1)
                    {
                        var seg1 = (reqUrl.Segments[1] ?? "").ToLowerInvariant();
                        if (seg1.Contains("page") || seg1.Contains("home/"))
                        {
                            Response.Redirect("~/", false);
                            redirected = true;
                        }
                    }
                }
                catch (Exception exSeg)
                {
                    try { Logger.LogException(exSeg, "Global.asax - Error segment redirect check"); } catch { }
                }
                if (!redirected)
                {
                    try
                    {
                        HttpContext.Current.Response.RedirectToRoute("");
                    }
                    catch (Exception exRoute)
                    {
                        try { Logger.LogException(exRoute, "Global.asax - Error RedirectToRoute fallback"); } catch { }
                        Response.Redirect("~/", false);
                    }
                }
            }

            try { HttpContext.Current.ApplicationInstance.CompleteRequest(); } catch { }
        }

        private static void TryFileLogSafe(Uri req, Exception ex)
        {
            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var appData = System.IO.Path.Combine(baseDir, "App_Data");
                System.IO.Directory.CreateDirectory(appData);

                var path = System.IO.Path.Combine(appData, "fatal-errors.log");

                var payload =
                    "==== " + DateTime.UtcNow.ToString("O") + Environment.NewLine +
                    "URL: " + (req?.ToString() ?? "(no-request)") + Environment.NewLine +
                    "Exception:" + Environment.NewLine +
                    (ex?.ToString() ?? "(null)") + Environment.NewLine + Environment.NewLine;

                System.IO.File.AppendAllText(path, payload);
            }
            catch
            {
                // must never break production
            }
        }

    }
}