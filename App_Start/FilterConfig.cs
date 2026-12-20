using System.Web.Mvc;

using RentalsNet.Filters;

namespace RentalsNet
{
    public class FilterConfig
    {
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            filters.Add(new HandleErrorAttribute());
            filters.Add(new VaryByLangCacheFilter());
        }
    }
}
