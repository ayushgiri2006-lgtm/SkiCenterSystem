using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkiCenterSystem.Services
{
    // AI-förberedelse: modeller, gränssnitt och val av tjänst.
    // AI:n tolkar text eller skriver text. Systemet hämtar alltid
    // lediga boenden, priser och siffror som vanligt.

    // ===== 1. BOKNINGSASSISTENT =====

    // Det som förstods av bokarens text.
    public sealed class BookingSearchRequest
    {
        private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        public string OriginalText { get; set; } = "";
        public int? Guests { get; set; }
        public List<string> Periods { get; } = new();   // "Vecka", "Sön-fre", "Fre-sön"
        public List<int> Weeks { get; } = new();        // Veckonummer (ISO)
        public int? Year { get; set; }
        public DateTime? FromDate { get; set; }
        public string? AccommodationType { get; set; }  // "Lägenhet I", "Lägenhet II", "Camping"
        public List<string> Notes { get; } = new();     // Det som inte kunde tolkas

        // Kort text som visas för bokaren, t.ex. "5 gäster · Vecka · v. 8, 9".
        public string Summary
        {
            get
            {
                var parts = new List<string>
                {
                    Guests.HasValue ? $"{Guests} {(Guests == 1 ? "gäst" : "gäster")}" : "antal gäster okänt",
                    Periods.Count > 0 ? string.Join(" / ", Periods) : "Vecka"
                };
                if (Weeks.Count > 0) parts.Add("v. " + string.Join(", ", Weeks));
                if (FromDate.HasValue) parts.Add("från " + FromDate.Value.ToString("d MMM yyyy", Sv));
                if (Year.HasValue && !FromDate.HasValue) parts.Add(Year.Value.ToString());
                if (!string.IsNullOrEmpty(AccommodationType)) parts.Add(AccommodationType!);
                return string.Join(" · ", parts);
            }
        }
    }

    // Ett förslag: en boendetyp som är ledig en viss period, med pris.
    public sealed class BookingSuggestion
    {
        private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        public string BookingPeriod { get; init; } = "";
        public DateTime CheckIn { get; init; }
        public DateTime CheckOut { get; init; }
        public int Week { get; init; }
        public string AccommodationType { get; init; } = "";
        public int AvailableCount { get; init; }
        public int MaxCapacity { get; init; }
        public decimal Price { get; init; }
        public bool IsAlternative { get; init; }
        public int Order { get; init; }

        public string KindText => IsAlternative ? "Alternativ" : "Önskemål";
        public string WeekText => $"v. {Week}";
        public string DatesText => $"{CheckIn.ToString("ddd d MMM", Sv)} – {CheckOut.ToString("ddd d MMM", Sv)}";
        public string AccommodationText => $"{AccommodationType} (max {MaxCapacity})";
        public string AvailableText => $"{AvailableCount} lediga";
        public string PriceText => Price.ToString("N0", Sv) + " kr";
    }

    public sealed class BookingSuggestionResult
    {
        public List<BookingSuggestion> Suggestions { get; } = new();
        public string Message { get; set; } = "";
    }

    // Gör om fritext till en sökning. Byt implementation för att koppla in riktig AI.
    public interface IBookingRequestInterpreter
    {
        Task<BookingSearchRequest> InterpretAsync(string text, DateTime today, CancellationToken cancellationToken = default);
    }

    // ===== 2. TRENDSAMMANFATTNING =====

    public enum TrendUnit { Number, Percent, Money }

    // En siffra som rapporten redan har räknat ut, nu och föregående period.
    public sealed class TrendFigure
    {
        public string Name { get; init; } = "";      // T.ex. "Beläggningen"
        public decimal Current { get; init; }
        public decimal Previous { get; init; }
        public TrendUnit Unit { get; init; }
        public bool IsDetail { get; init; }           // T.ex. en verksamhet i Ekonomis rapport
    }

    public sealed class TrendInput
    {
        public string ReportName { get; init; } = "";
        public string PeriodText { get; init; } = "";
        public string PreviousPeriodText { get; init; } = "";
        public List<TrendFigure> Figures { get; init; } = new();
    }

    // Skriver en kort text om färdiga siffror. Räknar aldrig själv.
    public interface ITrendSummaryWriter
    {
        Task<string> WriteSummaryAsync(TrendInput input, CancellationToken cancellationToken = default);
    }

    // ===== VAL AV TJÄNST =====

    // Här byts reservlösningen mot riktig AI, t.ex. i App.xaml.cs:
    // AiServices.BookingInterpreter = new ClaudeBookingInterpreter(apiKey);
    public static class AiServices
    {
        public static IBookingRequestInterpreter BookingInterpreter { get; set; } = new RuleBasedBookingInterpreter();
        public static ITrendSummaryWriter TrendSummaryWriter { get; set; } = new RuleBasedTrendSummaryWriter();

        public static bool UsesRealAi =>
            BookingInterpreter is not RuleBasedBookingInterpreter ||
            TrendSummaryWriter is not RuleBasedTrendSummaryWriter;

        public static string ModeText => UsesRealAi ? "AI" : "Regelbaserad · AI kan kopplas in";
    }

    // ===== PROMPTER (används när riktig AI kopplas in) =====

    public static class AiPrompts
    {
        public const string BookingInterpreter =
@"Du tolkar en bokares anteckning om en kunds önskemål på en svensk skidanläggning.
Svara ENDAST med JSON enligt formatet:
{""guests"": int|null, ""periods"": [""Vecka""|""Sön-fre""|""Fre-sön""], ""weeks"": [int], ""year"": int|null,
 ""fromDate"": ""yyyy-MM-dd""|null, ""accommodationType"": ""Lägenhet I""|""Lägenhet II""|""Camping""|null, ""notes"": [string]}
Regler: Hitta inte på värden. Veckor är ISO-veckonummer. Helg = Fre-sön. Söndag–fredag = Sön-fre.
Hel vecka eller inget angivet = Vecka. Lägenhet I rymmer 1–4, Lägenhet II rymmer 5–6.
Ta aldrig med namn, telefonnummer eller andra personuppgifter i svaret.";

        public const string TrendSummary =
@"Du skriver en kort sammanfattning (högst 3 meningar, svenska) av färdiga rapportsiffror för en chef.
Använd bara siffrorna du får. Räkna inte om dem och hitta inte på orsaker.
Jämför vald period med föregående period och nämn den viktigaste förändringen först.";
    }

    internal static class AiText
    {
        public static string Capitalize(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0]) + text.Substring(1);

        public static string Lower(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToLower(text[0]) + text.Substring(1);

        public static string JoinSv(IList<string> parts)
            => parts.Count <= 1
                ? string.Join("", parts)
                : string.Join(", ", parts.Take(parts.Count - 1)) + " och " + parts[parts.Count - 1];
    }
}