using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SkiCenterSystem.Services
{
    // Reservlösning utan AI: tolkar vanliga svenska formuleringar med regler.
    // Exempel: "familj med 5 personer, vecka 8 eller 9", "2 vuxna och 2 barn helg v 10".
    public sealed class RuleBasedBookingInterpreter : IBookingRequestInterpreter
    {
        private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        private static readonly Dictionary<string, string> NumberWords = new()
        {
            ["en"] = "1",
            ["ett"] = "1",
            ["två"] = "2",
            ["tre"] = "3",
            ["fyra"] = "4",
            ["fem"] = "5",
            ["sex"] = "6",
            ["sju"] = "7",
            ["åtta"] = "8",
            ["nio"] = "9",
            ["tio"] = "10",
            ["elva"] = "11",
            ["tolv"] = "12"
        };

        private static readonly string[] Months =
        {
            "januari", "februari", "mars", "april", "maj", "juni",
            "juli", "augusti", "september", "oktober", "november", "december"
        };

        private const string GuestWords = @"personer|person|pers|gäster|gäst|vuxna|vuxen|barn|pax|nätter|natt|dagar|dag";

        public Task<BookingSearchRequest> InterpretAsync(string text, DateTime today, CancellationToken cancellationToken = default)
            => Task.FromResult(Interpret(text, today));

        public static BookingSearchRequest Interpret(string? text, DateTime today)
        {
            var request = new BookingSearchRequest { OriginalText = text ?? "" };
            string t = Normalize(text);

            ReadGuests(t, request);
            ReadYear(t, request);
            ReadWeeks(t, request);
            ReadSeason(t, request);
            if (request.Weeks.Count == 0) ReadDate(t, request, today);
            if (request.Weeks.Count == 0 && !request.FromDate.HasValue) ReadMonth(t, request, today);
            ReadPeriods(t, request);
            ReadAccommodationType(t, request);
            AddNotes(request);
            return request;
        }

        // Gemener, enhetliga bindestreck och siffror i stället för räkneord.
        private static string Normalize(string? text)
        {
            string t = " " + (text ?? "").ToLower(Sv) + " ";
            t = t.Replace('–', '-').Replace('—', '-');
            t = Regex.Replace(t, @"\b(en|ett|två|tre|fyra|fem|sex|sju|åtta|nio|tio|elva|tolv)\b", m => NumberWords[m.Value]);
            return Regex.Replace(t, @"\s+", " ");
        }

        private static void ReadGuests(string t, BookingSearchRequest r)
        {
            int adults = Regex.Matches(t, @"(\d{1,2})\s*vux(?:na|en)\b").Sum(x => int.Parse(x.Groups[1].Value));
            int children = Regex.Matches(t, @"(\d{1,2})\s*barn\b").Sum(x => int.Parse(x.Groups[1].Value));
            if (adults + children > 0)
            {
                r.Guests = adults + children;
                return;
            }

            Match m = Regex.Match(t, @"(\d{1,2})\s*(?:personer|person|pers\b|gäster|gäst\b|pax\b)");
            if (!m.Success) m = Regex.Match(t, @"\b(?:familj|grupp|sällskap)\s*(?:på|med|om)\s*(\d{1,2})\b");
            if (!m.Success) m = Regex.Match(t, @"\bvi är\s*(\d{1,2})\b");
            if (!m.Success) m = Regex.Match(t, @"\bför\s*(\d{1,2})\b(?!\s*(?:veckor|dagar|nätter|natt|kr|kronor|%))");
            if (m.Success)
            {
                r.Guests = int.Parse(m.Groups[1].Value);
                return;
            }

            if (Regex.IsMatch(t, @"\bpar\b(?! (?:veckor|dagar|nätter))"))
                r.Guests = 2;
        }

        private static void ReadYear(string t, BookingSearchRequest r)
        {
            Match m = Regex.Match(t, @"\b(20\d{2})\b");
            if (m.Success) r.Year = int.Parse(m.Groups[1].Value);
        }

        // "vecka 8", "v. 8 eller 9", "veckorna 8-10", "v8, v9"
        private static void ReadWeeks(string t, BookingSearchRequest r)
        {
            string next = $@"(?:\s*(?:,|och|eller|el\.?|-|till|/)\s*(?:v\.?\s*)?\d{{1,2}}\b(?!\s*(?:{GuestWords})))*";
            string pattern = $@"\b(?:veckorna|veckor|veckan|vecka|v\.?)\s*(\d{{1,2}}\b(?!\s*(?:{GuestWords})){next})";

            foreach (Match m in Regex.Matches(t, pattern))
            {
                foreach (Match part in Regex.Matches(m.Groups[1].Value, @"(\d{1,2})(?:\s*(?:-|till)\s*(?:v\.?\s*)?(\d{1,2}))?"))
                {
                    int from = int.Parse(part.Groups[1].Value);
                    int to = part.Groups[2].Success ? int.Parse(part.Groups[2].Value) : from;
                    if (to < from || to - from > 8) to = from;
                    for (int w = from; w <= to; w++)
                        if (w >= 1 && w <= 53 && !r.Weeks.Contains(w)) r.Weeks.Add(w);
                }
            }
        }

        private static void ReadSeason(string t, BookingSearchRequest r)
        {
            if (r.Weeks.Count > 0) return;

            if (Regex.IsMatch(t, @"\bsportlov"))
            {
                r.Weeks.AddRange(new[] { 7, 8, 9, 10 });
                r.Notes.Add("Sportlovet varierar mellan regioner – visar vecka 7–10.");
            }
            else if (Regex.IsMatch(t, @"\bnyår"))
            {
                r.Weeks.AddRange(new[] { 52, 1 });
            }
            else if (Regex.IsMatch(t, @"\bjul(?:en|helgen|veckan|lovet)?\b"))
            {
                r.Weeks.AddRange(new[] { 51, 52 });
            }
            else if (Regex.IsMatch(t, @"\bpåsk"))
            {
                r.Notes.Add("Påsken kan inte räknas ut automatiskt – ange vecka.");
            }
        }

        // "2027-02-14", "14 februari", "14 feb", "14/2"
        private static void ReadDate(string t, BookingSearchRequest r, DateTime today)
        {
            try
            {
                Match iso = Regex.Match(t, @"\b(20\d{2})-(\d{1,2})-(\d{1,2})\b");
                if (iso.Success)
                {
                    r.FromDate = new DateTime(int.Parse(iso.Groups[1].Value), int.Parse(iso.Groups[2].Value), int.Parse(iso.Groups[3].Value));
                    return;
                }

                int day = 0, month = 0;
                Match named = Regex.Match(t, @"\b(\d{1,2})\s*(jan|feb|mar|apr|maj|jun|jul|aug|sep|okt|nov|dec)[a-zåäö]*\b");
                if (named.Success)
                {
                    day = int.Parse(named.Groups[1].Value);
                    month = Array.FindIndex(Months, x => x.StartsWith(named.Groups[2].Value)) + 1;
                }
                else
                {
                    Match slash = Regex.Match(t, @"\b(\d{1,2})/(\d{1,2})\b");
                    if (slash.Success)
                    {
                        day = int.Parse(slash.Groups[1].Value);
                        month = int.Parse(slash.Groups[2].Value);
                    }
                }

                if (day < 1 || month < 1 || month > 12) return;

                int year = r.Year ?? today.Year;
                var date = new DateTime(year, month, day);
                if (!r.Year.HasValue && date < today.Date) date = date.AddYears(1);
                r.FromDate = date;
            }
            catch (ArgumentOutOfRangeException)
            {
                r.Notes.Add("Datumet i texten är inte ett giltigt datum.");
            }
        }

        // "i februari" → alla veckor (söndagar) i februari.
        private static void ReadMonth(string t, BookingSearchRequest r, DateTime today)
        {
            Match m = Regex.Match(t, @"\b(januari|februari|mars|april|maj|juni|juli|augusti|september|oktober|november|december)\b");
            if (!m.Success) return;

            int month = Array.IndexOf(Months, m.Groups[1].Value) + 1;
            int year = r.Year ?? (month < today.Month ? today.Year + 1 : today.Year);
            int isoYear = ISOWeek.GetYear(new DateTime(year, month, 15));

            for (var d = new DateTime(year, month, 1); d.Month == month; d = d.AddDays(1))
            {
                if (d.DayOfWeek != DayOfWeek.Sunday || ISOWeek.GetYear(d) != isoYear) continue;
                int week = ISOWeek.GetWeekOfYear(d);
                if (!r.Weeks.Contains(week)) r.Weeks.Add(week);
            }
            r.Year = isoYear;
        }

        private static void ReadPeriods(string t, BookingSearchRequest r)
        {
            bool fullWeek = Regex.IsMatch(t, @"\b(?:hel vecka|hela veckan|1 vecka|veckovis|7 nätter)\b");
            bool weekdays = Regex.IsMatch(t, @"\b(?:sön(?:dag)?\s*(?:-|till)\s*fre(?:dag)?|vardagar(?:na)?|5 nätter|mitt i veckan)\b");
            bool weekend = Regex.IsMatch(t, @"\b(?:helg(?:en)?|weekend|långhelg|fre(?:dag)?\s*(?:-|till)\s*sön(?:dag)?|2 nätter)\b");

            if (fullWeek) r.Periods.Add("Vecka");
            if (weekdays) r.Periods.Add("Sön-fre");
            if (weekend) r.Periods.Add("Fre-sön");
            if (r.Periods.Count == 0) r.Periods.Add("Vecka");
        }

        private static void ReadAccommodationType(string t, BookingSearchRequest r)
        {
            if (Regex.IsMatch(t, @"\blägenhet\s*(?:ii|2)\b|\btvårum|\b2 rum\b|\bstora? lägenhet|\b6 bäddar"))
                r.AccommodationType = "Lägenhet II";
            else if (Regex.IsMatch(t, @"\blägenhet\s+(?:i|1)\b(?!\s+[a-zåäö])|\benrum|\b1 rum\b|\b(?:liten|lilla) lägenhet|\b4 bäddar"))
                r.AccommodationType = "Lägenhet I";
            else if (Regex.IsMatch(t, @"\bcamping|\bhusvagn|\bhusbil|\btält"))
                r.AccommodationType = "Camping";
        }

        private static void AddNotes(BookingSearchRequest r)
        {
            if (!r.Guests.HasValue)
                r.Notes.Add("Antal gäster hittades inte – förslagen gäller alla storlekar.");
            if (r.Weeks.Count == 0 && !r.FromDate.HasValue)
                r.Notes.Add("Ingen vecka eller datum hittades – visar de kommande fyra veckorna.");
        }
    }
}
