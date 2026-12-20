using System.Linq;
using System.Web.Mvc;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public class SelectLists
    {
        private static PLweb2Entities CreateDb() => new PLweb2Entities();

        public static SelectList GetCountries(int? id)
        {
            using (var db = CreateDb())
            {
                var countries = db.RentalCountry
                    .AsNoTracking()
                    .OrderBy(x => x.Name)
                    .ToList();

                return new SelectList(
                    countries,
                    "CountryId",
                    "Name",
                    id);
            }
        }

        public static SelectList ValidPayments(int? id)
        {
            using (var db = CreateDb())
            {
                var payments = db.RentalPayment
                    .AsNoTracking()
                    .Where(x => x.uClass == "3")
                    .ToList()
                    .Select(x => new
                    {
                        x.PaymentId,
                        Name = Global.GlobalData(6, x.PaymentId)[0]
                    })
                    .ToList();

                return new SelectList(
                    payments,
                    "PaymentId",
                    "Name",
                    id);
            }
        }

    }
}