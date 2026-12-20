using System;
using System.Web.Mvc;

namespace RentalsNet.Filters
{
    public sealed class VaryByLangCacheFilter : ActionFilterAttribute
    {
        public override void OnActionExecuted(ActionExecutedContext filterContext)
        {
            var ctx = filterContext?.HttpContext;
            if (ctx == null)
            {
                return;
            }

            if (filterContext.IsChildAction)
            {
                return;                  // όχι σε child actions
            }

            if (!string.Equals(ctx.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (ctx.Response.StatusCode != 200)
            {
                return;
            }

            var ct = ctx.Response.ContentType ?? "";
            if (!ct.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var path = ctx.Request.Path?.ToLowerInvariant() ?? "";
            if (path.Contains("/base/setculture"))
            {
                return;
            }

            try { ctx.Response.Cache.SetVaryByCustom("lang"); } catch { }
        }
    }
}
