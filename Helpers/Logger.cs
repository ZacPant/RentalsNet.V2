using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public class Logger
    {

        public static void LogException(Exception ex, string contextMessage)
        {
            if (GetHttpCode(ex).ToString() != "404")
            {
                try
                {
                    var context = HttpContext.Current;
                    var urRef = context?.Request.UrlReferrer?.AbsoluteUri ?? "N/A";
                    var ip = context?.Request.ServerVariables["HTTP_X_FORWARDED_FOR"]
                                ?? context?.Request.ServerVariables["REMOTE_ADDR"]
                                ?? "Unknown IP";

                    var logEntries = new List<Log>(); // Batch insert optimization

                    var errorLog = new Log
                    {
                        PageUrl = $"{ex.Message} - {ex.TargetSite}",
                        IpAddress = ip,
                        ReferrerUrl = urRef,
                        Message = contextMessage,
                        FullMessage = ex.StackTrace ?? "No stack trace",
                        CreatedOnUtc = DateTime.Now,
                        Status = GetHttpCode(ex).ToString()
                    };

                    logEntries.Add(errorLog);

                    if (ex is SqlException sqlException)
                    {
                        foreach (SqlError error in sqlException.Errors)
                        {
                            logEntries.Add(new Log
                            {
                                PageUrl = $"{ex.TargetSite} - {ex.GetType()}",
                                IpAddress = ip,
                                ReferrerUrl = urRef,
                                Message = error.Message,
                                FullMessage = $"SQL Error: {error.Number} - {error.Procedure} - {error.Message}",
                                CreatedOnUtc = DateTime.Now,
                                Status = GetHttpCode(ex).ToString(),
                            });
                        }
                    }

                    if (logEntries.Any())
                    {
                        using (var db = new PLweb2Entities())
                        {
                            db.Log.AddRange(logEntries);
                            db.SaveChanges();
                        }
                    }
                }
                catch (Exception loggingException)
                {
                    // Handle logging failure (e.g., write to a file or external monitoring system)
                    System.Diagnostics.Debug.WriteLine($"Logging failed: {loggingException.Message}");
                }
            }
        }
        public static void Log(string method, string contextMessage)
        {
            var context = HttpContext.Current;
            var urRef = context?.Request.UrlReferrer?.AbsoluteUri ?? "N/A";
            var ip = context?.Request.ServerVariables["HTTP_X_FORWARDED_FOR"]
                        ?? context?.Request.ServerVariables["REMOTE_ADDR"]
                        ?? "Unknown IP";
            var errorLog = new Log
            {
                PageUrl = method,
                IpAddress = "",
                ReferrerUrl = urRef,
                Message = contextMessage,
                FullMessage = "No stack trace",
                CreatedOnUtc = DateTime.Now,
                Status = ""
            };
            using (var db = new PLweb2Entities())
            {
                db.Log.Add(errorLog);
                db.SaveChanges();
            }

        }
        private static int GetHttpCode(Exception ex)
        {
            return ex is HttpException httpException ? httpException.GetHttpCode() : 500;
        }

    }
}