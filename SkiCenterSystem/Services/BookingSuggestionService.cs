using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkiCenterSystem.Services
{
    // Bokningsassistent: tar den tolkade sökningen och hämtar lediga boenden
    // och pris med systemets vanliga tjänster. Hittas inget föreslås närliggande
    // veckor och andra perioder, i stället för ett "nej".
    public class BookingSuggestionService
    {
        private const int MaxSearches = 12;
        private const int MaxAlternativeSearches = 10;
        private const int MaxSuggestions = 30;

        private static readonly string[] AllPeriods = { "Vecka", "Sön-fre", "Fre-sön" };

        private readonly AccommodationService accommodationService = new AccommodationService();
        private readonly AccommodationPriceService priceService = new AccommodationPriceService();

        private readonly record struct Candidate(string Period, DateTime CheckIn, int Order);

        public async Task<BookingSuggestionResult> FindAsync(
            BookingSearchRequest request,
            DateTime today,
            CancellationToken cancellationToken = default)
        {
            var result = new BookingSuggestionResult();
            var periods = request.Periods.Count > 0 ? request.Periods.Distinct().ToList() : new List<string> { "Vecka" };

            // 1. Exakt det kunden önskar.
            var wanted = BuildCandidates(request, periods, today.Date);
            foreach (var c in wanted.Take(MaxSearches))
                await AddSuggestionsAsync(result, request, c, false, cancellationToken);

            // 2. Inget ledigt? Föreslå närliggande veckor och andra perioder.
            bool anyWanted = result.Suggestions.Any(s => !s.IsAlternative);
            if (!anyWanted && wanted.Count > 0)
            {
                foreach (var c in BuildAlternatives(wanted, today.Date).Take(MaxAlternativeSearches))
                    await AddSuggestionsAsync(result, request, c, true, cancellationToken);
            }

            var sorted = result.Suggestions
                .OrderBy(s => s.IsAlternative)
                .ThenBy(s => s.Order)
                .ThenBy(s => s.Price)
                .Take(MaxSuggestions)
                .ToList();
            result.Suggestions.Clear();
            result.Suggestions.AddRange(sorted);

            if (wanted.Count == 0)
                result.Message = "Inga framtida datum att söka på. Kontrollera vecka och år.";
            else if (result.Suggestions.Count == 0)
                result.Message = "Inga lediga boenden hittades, inte heller närliggande veckor.";
            else if (!anyWanted)
                result.Message = "Inget ledigt exakt enligt önskemålet – här är närliggande alternativ att erbjuda kunden.";
            else
                result.Message = $"{result.Suggestions.Count(s => !s.IsAlternative)} förslag enligt önskemålet.";

            return result;
        }

        // Startdatum enligt systemets regler: Vecka och Sön-fre börjar söndag, Fre-sön fredag.
        // Veckonumret är veckan för ankomstdagen, precis som i prislistan och formuläret.
        private static List<Candidate> BuildCandidates(BookingSearchRequest r, List<string> periods, DateTime today)
        {
            var list = new List<Candidate>();
            int order = 0;

            if (r.Weeks.Count > 0)
            {
                foreach (int week in r.Weeks)
                    foreach (string period in periods)
                    {
                        DateTime? start = StartOfWeek(week, period, r.Year, today);
                        if (start.HasValue) list.Add(new Candidate(period, start.Value, order++));
                    }
            }
            else
            {
                DateTime from = r.FromDate.HasValue && r.FromDate.Value.Date > today ? r.FromDate.Value.Date : today;
                int count = r.FromDate.HasValue ? 2 : 4;
                foreach (string period in periods)
                {
                    DateTime first = NextValidStart(from, period);
                    for (int i = 0; i < count; i++)
                        list.Add(new Candidate(period, first.AddDays(7 * i), order++));
                }
            }

            return list
                .GroupBy(c => (c.Period, c.CheckIn))
                .Select(g => g.First())
                .OrderBy(c => c.Order)
                .ToList();
        }

        private static List<Candidate> BuildAlternatives(List<Candidate> wanted, DateTime today)
        {
            var taken = wanted.Select(c => (c.Period, c.CheckIn)).ToHashSet();
            var list = new List<Candidate>();
            int order = 1000;

            void Add(string period, DateTime start)
            {
                if (start < today || !taken.Add((period, start))) return;
                list.Add(new Candidate(period, start, order++));
            }

            // Samma period, en och två veckor före/efter.
            foreach (int offset in new[] { 7, -7, 14, -14 })
                foreach (var c in wanted)
                    Add(c.Period, c.CheckIn.AddDays(offset));

            // Samma vecka, andra perioder.
            foreach (var c in wanted)
            {
                int week = ISOWeek.GetWeekOfYear(c.CheckIn);
                int year = ISOWeek.GetYear(c.CheckIn);
                foreach (string period in AllPeriods.Where(p => p != c.Period))
                    Add(period, ISOWeek.ToDateTime(year, week, StartDay(period)));
            }

            return list;
        }

        private async Task AddSuggestionsAsync(
            BookingSuggestionResult result,
            BookingSearchRequest request,
            Candidate c,
            bool isAlternative,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            DateTime checkOut = priceService.GetEndDate(c.Period, c.CheckIn);
            var available = await accommodationService.GetAvailableAccommodationsAsync(c.CheckIn, checkOut);

            var groups = available
                .Where(a => a.AccommodationType != null &&
                            (!request.Guests.HasValue || a.Capacity >= request.Guests.Value))
                .GroupBy(a => a.AccommodationType!.Name);

            foreach (var group in groups)
            {
                string typeName = group.Key;
                decimal? price = await Task.Run(() => TryGetPrice(typeName, c.Period, c.CheckIn), cancellationToken);
                if (!price.HasValue) continue;

                bool otherType = !string.IsNullOrEmpty(request.AccommodationType) &&
                                 !string.Equals(typeName, request.AccommodationType, StringComparison.OrdinalIgnoreCase);

                result.Suggestions.Add(new BookingSuggestion
                {
                    BookingPeriod = c.Period,
                    CheckIn = c.CheckIn,
                    CheckOut = checkOut,
                    Week = ISOWeek.GetWeekOfYear(c.CheckIn),
                    AccommodationType = typeName,
                    AvailableCount = group.Count(),
                    MaxCapacity = group.Max(a => a.Capacity),
                    Price = price.Value,
                    IsAlternative = isAlternative || otherType,
                    Order = c.Order
                });
            }
        }

        // Samma prisregler som formuläret. Saknas pris för perioden visas inget förslag.
        private decimal? TryGetPrice(string accommodationType, string period, DateTime checkIn)
        {
            try
            {
                if (!priceService.IsPeriodAvailable(accommodationType, period, checkIn)) return null;
                return priceService.GetPrice(accommodationType, period, checkIn);
            }
            catch
            {
                return null;
            }
        }

        private static DateTime? StartOfWeek(int week, string period, int? year, DateTime today)
        {
            DayOfWeek day = StartDay(period);
            int firstYear = year ?? ISOWeek.GetYear(today);
            int lastYear = year ?? firstYear + 1;

            for (int y = firstYear; y <= lastYear; y++)
            {
                if (week > ISOWeek.GetWeeksInYear(y)) continue;
                DateTime date = ISOWeek.ToDateTime(y, week, day);
                if (date >= today) return date;
            }
            return null;
        }

        private static DateTime NextValidStart(DateTime from, string period)
        {
            DayOfWeek day = StartDay(period);
            DateTime d = from.Date;
            while (d.DayOfWeek != day) d = d.AddDays(1);
            return d;
        }

        private static DayOfWeek StartDay(string period)
            => period == "Fre-sön" ? DayOfWeek.Friday : DayOfWeek.Sunday;
    }
}