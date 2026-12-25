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
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromMinutes(2)
        };

        internal const string Euro = "978";

        public static RentalThirdPartyData Viva()
        {
            return Global.Vivadata();
        }

        public static async Task<string> VivaOrderId(PLweb2Entities db, RentalPaymentData pdata, RentalTemporary temp, RentalThirdPartyData settings)
        {
            var clientText = "";
            if (temp.Amount != pdata.Amount)
            {
                clientText = pdata.Counter == 1 ? "( Advance )" : "( Balance )";
            }

            var rtype = $"{temp.ReservationType} @{Global.HouseData().Name} {clientText}".Trim();

            if (!ValidEndpoint(settings)) throw new InvalidOperationException("Invalid Viva configuration.");
            var auth = await CallForOauth(settings);
            if (auth?["access_token"] == null)
            {
                return "";
            }

            var token = (string)auth["access_token"];
            var url = settings.billAddress;

            var country = await db.RentalCountry.FindAsync(temp.CountryId);
            var langRow = country?.LanguageId != null ? await db.RentalLanguage.FindAsync(country.LanguageId) : null;
            var ccode = country?.TwoLetterIsoCode ?? "GR";
            var lcult = langRow?.LanguageCulture ?? "el-GR";

            // Create Order takes cents. Retrieve Transaction returns the amount in EUR.
            var cents = pdata.Amount * 100m;
            if (cents <= 0m || decimal.Truncate(cents) != cents) throw new InvalidOperationException("Invalid order amount.");
            var amountCents = checked((int)cents);

            var payload = new
            {
                amount = amountCents,
                currencyCode = Euro,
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
                sourceCode = settings.mid?.Trim(),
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
                    resp.EnsureSuccessStatusCode();
                    var text = await resp.Content.ReadAsStringAsync();
                    var data = JObject.Parse(text);
                    return data["orderCode"]?.ToString() ?? "";
                }
            }
        }

        private static bool ValidEndpoint(RentalThirdPartyData settings)
        {
            Uri orders;
            return Uri.TryCreate(settings.billAddress, UriKind.Absolute, out orders) &&
                orders.Scheme == Uri.UriSchemeHttps && orders.IsDefaultPort &&
                (orders.Host == "api.vivapayments.com" || orders.Host == "demo-api.vivapayments.com");
        }

        internal static async Task<bool> VerifyTransactionAsync(RentalCardSentData sent, Guid transactionId)
        {
            var settings = Viva();
            if (settings == null || settings.HouseId != sent.HouseId || transactionId == Guid.Empty ||
                string.IsNullOrWhiteSpace(settings.mid) || settings.mid.Trim() != sent.mid?.Trim())
                return false;

            // Both Smart Checkout endpoints must use the same environment and merchant.
            if (!ValidEndpoint(settings)) return false;
            var orders = new Uri(settings.billAddress, UriKind.Absolute);

            var auth = await CallForOauth(settings);
            var token = (string)auth["access_token"];
            if (string.IsNullOrWhiteSpace(token)) return false;

            var url = new Uri(orders, "/checkout/v2/transactions/" + transactionId.ToString("D"));
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                using (var response = await Http.SendAsync(request))
                {
                    response.EnsureSuccessStatusCode();
                    var data = JsonConvert.DeserializeObject<JObject>(await response.Content.ReadAsStringAsync(),
                        new JsonSerializerSettings { FloatParseHandling = FloatParseHandling.Decimal });
                    var returnedId = (string)data?["transactionId"];
                    Guid parsed;
                    if (returnedId != null && (!Guid.TryParse(returnedId, out parsed) || parsed != transactionId))
                        return false;
                    return MatchesPayment(sent, data);
                }
            }
        }

        internal static bool MatchesPayment(RentalCardSentData sent, JObject transaction)
        {
            if (transaction == null || !sent.orderAmount.HasValue || sent.orderAmount <= 0 ||
                string.IsNullOrWhiteSpace(sent.mid) || string.IsNullOrWhiteSpace(sent.Orderid))
                return false;

            // Viva Smart Checkout. Accept completed charges, never authorizations or refunds.
            var type = transaction["transactionTypeId"]?.ToString();
            var source = transaction.GetValue("sourceCode", StringComparison.OrdinalIgnoreCase);
            var amount = transaction["amount"];
            return (type == "5" || type == "6" || type == "60") &&
                (string)transaction["statusId"] == "F" &&
                transaction["orderCode"]?.ToString() == sent.Orderid &&
                (string)source == sent.mid.Trim() &&
                transaction["currencyCode"]?.ToString() == Euro &&
                (string.IsNullOrWhiteSpace(sent.currency) || sent.currency == Euro) &&
                amount != null && (amount.Type == JTokenType.Float || amount.Type == JTokenType.Integer) &&
                (decimal)amount == sent.orderAmount.Value;
        }

        private static async Task<JObject> CallForOauth(RentalThirdPartyData settings)
        {
            var vPath = settings.billCity;
            var clientId = settings.confirmUrl;
            var clientSec = settings.secret;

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
                    resp.EnsureSuccessStatusCode();
                    var text = await resp.Content.ReadAsStringAsync();
                    return JObject.Parse(text);
                }
            }
        }
    }
}