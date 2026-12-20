using System;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace RentalsNet.Helpers
{
    public class EmailServices
    {
        public static bool EmailService(string subj, string bod, string eml, string from)
        {
            var sender = new System.Diagnostics.StackTrace().GetFrame(1)?.GetMethod()?.Name ?? "Unknown";

            const string SmtpHost = "mail.hotelnmore.gr";
            const int SmtpPort = 587;
            const bool EnableSsl = true;
            const string SmtpUser = "contact@hotelnmore.gr";
            const string SmtpPass = "C0nt@ct1462";
            const string FromAddr = "contact@hotelnmore.gr";
            var FromName = from;

            if (string.IsNullOrWhiteSpace(FromAddr))
            {
                Logger.Log("EmailService", "Empty From address.");
                return false;
            }
            if (string.IsNullOrWhiteSpace(eml))
            {
                Logger.Log("EmailService", "Empty recipient(s).");
                return false;
            }

            // .NET 4.7.2 by default χρησιμοποιεί OS defaults για TLS,
            // αλλά αν το χρειάζεσαι ρητά: ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            var result = false;

            using (var client = new SmtpClient(SmtpHost, SmtpPort))
            using (var message = new MailMessage())
            {
                // SMTP transport
                client.DeliveryMethod = SmtpDeliveryMethod.Network;
                client.EnableSsl = EnableSsl;
                client.UseDefaultCredentials = false;
                client.Credentials = new NetworkCredential(SmtpUser, SmtpPass);
                client.Timeout = 1000 * 45;

                // From
                var fromName = string.IsNullOrWhiteSpace(from) ? "contact@hotelnmore.gr" : from.Trim();
                message.From = new MailAddress(FromAddr.Trim(), fromName, Encoding.UTF8);

                // To (υποστήριξη πολλαπλών με , ή ;)
                var recipients = eml.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                    .Select(x => x.Trim())
                                    .Where(x => !string.IsNullOrWhiteSpace(x))
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .ToList();
                if (recipients.Count == 0)
                {
                    Logger.Log("EmailService", "No valid recipients after parsing.");
                    return false;
                }
                foreach (var r in recipients)
                {
                    message.To.Add(r);
                }

                // Περιεχόμενο (UTF-8 για ελληνικά)
                message.Subject = subj ?? string.Empty;
                message.SubjectEncoding = Encoding.UTF8;
                message.IsBodyHtml = true;
                message.BodyEncoding = Encoding.UTF8;
                message.Body = bod ?? string.Empty;

                try
                {
                    client.Send(message);
                    result = true;
                }
                catch (SmtpFailedRecipientException frex)
                {
                    Logger.LogException(frex, $"EmailService - FailedRecipient={frex.FailedRecipient}, Status={frex.StatusCode}, Message={frex.Message}");
                    result = false;
                }
                catch (SmtpException smtpex)
                {
                    var inner = smtpex.InnerException != null ? $" | Inner: {smtpex.InnerException.Message}" : string.Empty;
                    Logger.LogException(smtpex, $"EmailService - Status={smtpex.StatusCode}, Message={smtpex.Message}{inner} (Host={SmtpHost}:{SmtpPort}, SSL={EnableSsl})");
                    result = false;
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "EmailService");
                    result = false;
                }
            }

            return result;
        }
    }
}
