using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SkiCenterSystem.Services
{
    // Reservlösning utan AI: skriver 1–3 meningar om rapportens färdiga siffror.
    // Exempel: "Beläggningen är 42,0 %, lägre än föregående period (55,0 %, −13,0 procentenheter)."
    public sealed class RuleBasedTrendSummaryWriter : ITrendSummaryWriter
    {
        private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        public Task<string> WriteSummaryAsync(TrendInput input, CancellationToken cancellationToken = default)
            => Task.FromResult(Write(input));

        public static string Write(TrendInput input)
        {
            var main = input.Figures.Where(f => !f.IsDetail).ToList();
            var details = input.Figures.Where(f => f.IsDetail).ToList();

            if (main.Count == 0)
                return "Det finns inga siffror att sammanfatta för perioden.";
            if (main.All(f => f.Current == 0m && f.Previous == 0m))
                return "Det finns inga registrerade värden för vald period eller föregående period.";

            var sentences = new List<string> { MainSentence(main[0]) };

            // Övriga nyckeltal i en mening.
            var changes = main.Skip(1).Where(f => f.Previous != 0m).Select(ChangePhrase).ToList();
            if (changes.Count > 0)
                sentences.Add(AiText.Capitalize(AiText.JoinSv(changes)) + ".");

            // Största ökning och minskning bland detaljerna, t.ex. per verksamhet.
            var comparable = details.Where(f => f.Previous != 0m).ToList();
            if (comparable.Count >= 2)
            {
                var parts = new List<string>();
                var up = comparable.OrderByDescending(RelativeChange).First();
                var down = comparable.OrderBy(RelativeChange).First();
                if (RelativeChange(up) > 0.02m) parts.Add($"störst ökning har {up.Name} ({Change(up)})");
                if (RelativeChange(down) < -0.02m) parts.Add($"störst minskning har {down.Name} ({Change(down)})");
                if (parts.Count > 0) sentences.Add(AiText.Capitalize(AiText.JoinSv(parts)) + ".");
            }

            return string.Join(" ", sentences);
        }

        private static string MainSentence(TrendFigure f)
        {
            string current = Format(f.Current, f.Unit);
            string previous = Format(f.Previous, f.Unit);

            if (f.Previous == 0m)
                return $"{f.Name} är {current}. Föregående period har inget värde att jämföra med.";
            if (IsUnchanged(f))
                return $"{f.Name} är {current}, i nivå med föregående period ({previous}).";

            string direction = f.Current > f.Previous ? "högre än" : "lägre än";
            return $"{f.Name} är {current}, {direction} föregående period ({previous}, {Change(f)}).";
        }

        private static string ChangePhrase(TrendFigure f)
        {
            string name = AiText.Lower(f.Name);
            if (IsUnchanged(f)) return $"{name} är i nivå med föregående period";
            string verb = f.Current > f.Previous ? "ökade" : "minskade";
            return $"{name} {verb} med {Change(f, signed: false)}";
        }

        private static bool IsUnchanged(TrendFigure f)
            => f.Unit == TrendUnit.Percent
                ? Math.Abs(f.Current - f.Previous) < 0.5m
                : Math.Abs(RelativeChange(f)) < 0.02m;

        private static decimal RelativeChange(TrendFigure f)
            => f.Previous == 0m ? 0m : (f.Current - f.Previous) / f.Previous;

        // Procent → procentenheter. Övrigt → procentuell förändring.
        private static string Change(TrendFigure f, bool signed = true)
        {
            decimal value = f.Unit == TrendUnit.Percent
                ? f.Current - f.Previous
                : RelativeChange(f) * 100m;
            if (!signed) value = Math.Abs(value);

            string sign = !signed ? "" : value > 0 ? "+" : value < 0 ? "−" : "";
            string number = Math.Abs(value).ToString(f.Unit == TrendUnit.Percent ? "0.0" : "0", Sv);
            return f.Unit == TrendUnit.Percent ? $"{sign}{number} procentenheter" : $"{sign}{number} %";
        }

        private static string Format(decimal value, TrendUnit unit) => unit switch
        {
            TrendUnit.Percent => value.ToString("0.0", Sv) + " %",
            TrendUnit.Money => value.ToString("N0", Sv) + " kr",
            _ => value.ToString("N0", Sv)
        };
    }
}