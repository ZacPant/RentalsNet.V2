using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    internal static class CalendarImport
    {
        private static readonly SemaphoreSlim Reading = new SemaphoreSlim(1, 1);

        // Validate the received fields before Ical.Net can supply a generated UID.
        internal static List<IcalImports> Parse(string text, int house, int channel)
        {
            var raw = Regex.Replace(text.Trim().Replace("\r\n", "\n"), "\n[ \\t]", "");
            if (!raw.StartsWith("BEGIN:VCALENDAR\n", StringComparison.OrdinalIgnoreCase) ||
                !raw.EndsWith("\nEND:VCALENDAR", StringComparison.OrdinalIgnoreCase) ||
                Regex.Matches(raw, "(?im)^BEGIN:VCALENDAR$").Count != 1)
                throw new InvalidDataException("Incomplete iCal file.");

            var blocks = Regex.Matches(raw, @"(?ims)^BEGIN:VEVENT$.*?^END:VEVENT$");
            if (blocks.Count == 0 || blocks.Count != Regex.Matches(raw, "(?im)^BEGIN:VEVENT$").Count ||
                blocks.Count != Regex.Matches(raw, "(?im)^END:VEVENT$").Count)
                throw new InvalidDataException("Empty or incomplete calendar.");
            foreach (Match block in blocks)
            {
                if (!Regex.IsMatch(block.Value, @"(?im)^STATUS:CANCELLED$") &&
                    (!Regex.IsMatch(block.Value, @"(?im)^DTSTART(?:;[^:\n]+)?:\d{8}") ||
                     !Regex.IsMatch(block.Value, @"(?im)^DTEND(?:;[^:\n]+)?:\d{8}")))
                    throw new InvalidDataException("Missing calendar stay dates.");
                if (Regex.Matches(block.Value, @"(?im)^UID(?:;[^:\n]+)?:[^\s][^\n]*$").Count != 1 ||
                    Regex.IsMatch(block.Value, @"(?im)^(RRULE|RECURRENCE-ID|RDATE)[:;]"))
                    throw new InvalidDataException("Missing UID or unsupported recurring event.");
            }

            if (Regex.IsMatch(raw, @"(?im)^METHOD:(?!PUBLISH$)[^\n]+$") &&
                !Regex.IsMatch(raw, @"(?im)^METHOD:CANCEL$"))
                throw new InvalidDataException("A complete calendar snapshot is required.");
            var calendar = Ical.Net.Calendar.Load(text);
            if (calendar.Events.Count != blocks.Count)
                throw new InvalidDataException("iCal event count mismatch.");
            var entries = new List<IcalImports>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ev in calendar.Events)
            {
                if (string.IsNullOrWhiteSpace(ev.Uid) || ev.Uid.Length > 250 || !seen.Add(ev.Uid))
                    throw new InvalidDataException("Invalid or repeated UID.");
                var cancelled = string.Equals(ev.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);
                if (!cancelled && (ev.DtStart == null || ev.DtEnd == null ||
                    ev.DtStart.Value.Date >= ev.DtEnd.Value.Date))
                    throw new InvalidDataException("Invalid stay dates.");
                entries.Add(new IcalImports
                {
                    HouseId = house, MediaId = channel, Uids = ev.Uid, Cancelled = cancelled,
                    Dstart = ev.DtStart?.Value.Date ?? DateTime.MinValue,
                    Dend = ev.DtEnd?.Value.Date ?? DateTime.MinValue,
                    Summary = ev.Summary
                });
            }
            if (Regex.IsMatch(raw, @"(?im)^METHOD:CANCEL$") && entries.Any(x => !x.Cancelled))
                throw new InvalidDataException("Cancellation message contains a non-cancelled event.");
            return entries;
        }

        // Preserve the existing rules for provider blocks. Their UIDs are still present.
        private static bool IsStay(IcalImports entry)
        {
            if (entry.Cancelled || entry.Dstart < DateTime.Today || (entry.Dend - entry.Dstart).Days > 35)
                return false;
            var provider = entry.Uids.Split('@').ElementAtOrDefault(1);
            return (provider != "airbnb.com" && provider != "Rhodes Holidays") ||
                (entry.Summary != null && entry.Summary.StartsWith("Reserved", StringComparison.Ordinal));
        }

        internal static async Task<List<IcalImports>> Synchronize(PLweb2Entities db, int house,
            int channel, List<IcalImports> entries)
        {
            var conflicts = new List<IcalImports>();
            var present = new HashSet<string>(entries.Select(x => x.Uids), StringComparer.Ordinal);
            if (entries.Count == 0 || entries.Count != present.Count ||
                entries.Any(x => x.HouseId != house || x.MediaId != channel))
                throw new InvalidDataException("Inconsistent feed.");

            using (var tx = db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if (!await db.RentalMedia.AnyAsync(x => x.HouseId == house && x.MediaId == channel && x.SyncIcal))
                    throw new InvalidOperationException("Calendar channel is not enabled.");

                // Only imported stays, never locally created reservations or service requests.
                var previous = await (from t in db.RentalTemporary
                    join b in db.RentalBookTemp on t.Bookid equals (int?)b.Id
                    where t.HouseId == house && b.HouseId == house && b.MediaId == channel &&
                        t.ReservationType == "reservation" && b.Details == BookingService.Stay &&
                        b.GuestId == BookingService.CalendarGuest && !b.Canceled &&
                        b.StartDate >= DateTime.Today && t.Uid != null && t.Uid != ""
                    select t.Uid).ToListAsync();

                // Release missing stays before inserting any replacements. An empty set
                // of current stays or a cancellation-only message is not a full snapshot.
                if (entries.Any(IsStay) && entries.All(x => x.Cancelled || !string.IsNullOrWhiteSpace(x.Summary)))
                {
                    foreach (var uid in previous.Where(x => !present.Contains(x)))
                        await BookingService.ImportEvent(db, new IcalImports
                            { HouseId = house, MediaId = channel, Uids = uid, Cancelled = true });
                }
                foreach (var entry in entries.Where(x => x.Cancelled))
                    await BookingService.ImportEvent(db, entry);
                foreach (var entry in entries.Where(IsStay))
                    if (await BookingService.ImportEvent(db, entry)) conflicts.Add(entry);

                tx.Commit();
            }
            return conflicts;
        }

        public static async Task Refresh(int house)
        {
            await Reading.WaitAsync();
            try
            {
                using (var db = new PLweb2Entities())
                {
                    var sources = await db.RentalMedia.AsNoTracking().Where(x => x.HouseId == house &&
                        x.SyncIcal && x.iCal != null).ToListAsync();
                    var updated = false;
                    foreach (var source in sources)
                    {
                        try
                        {
                            var request = System.Net.WebRequest.CreateHttp(source.iCal);
                            string text;
                            using (var response = (System.Net.HttpWebResponse)await request.GetResponseAsync())
                            using (var reader = new StreamReader(response.GetResponseStream()))
                            {
                                if (response.StatusCode != System.Net.HttpStatusCode.OK)
                                    throw new InvalidDataException("Incomplete calendar download.");
                                text = await reader.ReadToEndAsync();
                            }
                            var entries = Parse(text, house, source.MediaId);
                            using (var changes = new PLweb2Entities())
                            {
                                var conflicts = await Synchronize(changes, house, source.MediaId, entries);
                                updated = true;
                                foreach (var conflict in conflicts)
                                    BackgroundJobs.Enqueue(() => Emails.DoubleBookingAlert(conflict), "Double booking");
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.LogException(ex, "Calendar import house " + house + ", channel " + source.MediaId);
                        }
                    }
                    if (updated) BackgroundJobs.Enqueue(ct => Security.IcalBuildWithRetry(ct), "Security.IcalBuild");
                }
            }
            finally { Reading.Release(); }
        }
    }
}
