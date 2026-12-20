using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class VivaPayments
    {
        // Avoid per-call HttpClient creation
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(2)
        };

        public static string VivaOrder { get; set; } // kept for compatibility, avoid relying on it

        public static RentalThirdPartyData Viva()
        {
            return Global.Vivadata();
        }

        public static async Task<string> VivaOrderId(PLweb2Entities db, RentalPaymentData pdata, RentalTemporary temp)
        {
            var clientText = "";
            if (temp.Amount != pdata.Amount)
            {
                clientText = pdata.Counter == 1 ? "( Advance )" : "( Balance )";
            }

            var rtype = $"{temp.ReservationType} @{Global.HouseData().Name} {clientText}".Trim();

            dynamic auth = await CallForOauth();
            if (auth?["access_token"] == null)
            {
                return "";
            }

            var token = (string)auth["access_token"];
            var url = Viva().billAddress;

            var country = await db.RentalCountry.FindAsync(temp.CountryId);
            var langRow = country?.LanguageId != null ? await db.RentalLanguage.FindAsync(country.LanguageId) : null;
            var ccode = country?.TwoLetterIsoCode ?? "GR";
            var lcult = langRow?.LanguageCulture ?? "el-GR";

            var amountCents = (int)decimal.Multiply(pdata.Amount, 100);

            var payload = new
            {
                amount = amountCents,
                customerTrns = rtype,
                customer = new
                {
                    email = temp.Email,
                    fullName = temp.GuestName,
                    phone = temp.tel,
                    countryCode = ccode,
                    requestLang = lcult
                },
                allowRecurring = false,
                preauth = false,
                maxInstallments = 0,
                forceMaxInstallments = false,
                paymentNotification = false,
                sourceCode = Viva().mid?.Trim(),
                merchantTrns = rtype,
                tipAmount = 0,
                disableExactAmount = false,
                disableCash = true,
                disableWallet = true
            };

            var json = JsonConvert.SerializeObject(payload);
            using (var req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");

                using (var resp = await Http.SendAsync(req))
                {
                    var text = await resp.Content.ReadAsStringAsync();
                    var data = JObject.Parse(text);
                    return data["orderCode"]?.ToString() ?? "";
                }
            }
        }

        public static async Task<JObject> CallForOauth()
        {
            var vPath = Viva().billCity;
            var clientId = Viva().confirmUrl;
            var clientSec = Viva().secret;

            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSec}"));
            using (var req = new HttpRequestMessage(HttpMethod.Post, vPath))
            {
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", basic);
                req.Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string,string>("grant_type","client_credentials")
                });

                using (var resp = await Http.SendAsync(req))
                {
                    var text = await resp.Content.ReadAsStringAsync();
                    return JObject.Parse(text);
                }
            }
        }
    }
}