using System;
using System.Configuration;
using System.Globalization;
using System.Threading;
using RentalsNet.Helpers;
using RentalsNet.Models;

namespace RentalsNet.App_Start
{
    public static class Prewarm
    {
        private static readonly string[] Cultures = { "en", "el", "fr", "it" };

        public static void WarmAll()
        {
            var warmFlag = ConfigurationManager.AppSettings["WarmOnStart"];
            if (!string.Equals(warmFlag, "true", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try { using (var db = new PLweb2Entities()) { db.Database.Initialize(false); }} catch { }

            var prevUIC = Thread.CurrentThread.CurrentUICulture;
            var prevC = Thread.CurrentThread.CurrentCulture;

            try
            {
                foreach (var c in Cultures)
                {
                    try
                    {
                        var ci = new CultureInfo(c);
                        Thread.CurrentThread.CurrentCulture = ci;
                        Thread.CurrentThread.CurrentUICulture = ci;

                        _ = Global.HouseData();
                        _ = Global.AllDivisions();
                        _ = Global.HomeDivs();
                        _ = Global.ReviewsModelCached();
                        _ = Global.OthersCached();
                    }
                    catch { }
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentUICulture = prevUIC;
                Thread.CurrentThread.CurrentCulture = prevC;
            }
        }
    }
}
