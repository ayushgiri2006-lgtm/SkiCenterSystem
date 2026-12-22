using SkiCenterSystem.Services;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SkiCenterSystem.Views
{
    public partial class DashboardView
    {
        // Endast ekonomirollen använder denna rapportvy. Chef och administratör behåller
        // sina befintliga rapporter. Rapporterna är läsvyer och ändrar ingen databasdata.
        private void ShowEconomyReports()
        {
            if (currentUser.Role != UserRole.Ekonomi) return;
            SetActiveMenuButton(ReportsButton);

            var today = DateTime.Today;
            var start = new DateTime(today.Year, today.Month, 1);
            var end = start.AddMonths(1).AddDays(-1);
            var page = new Grid { Margin = new Thickness(27, 19, 27, 18) };
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var heading = new Grid { Margin = new Thickness(0, 0, 0, 15) };
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var headingTexts = new StackPanel();
            headingTexts.Children.Add(EconReportText("Ekonomiska rapporter", 26, true, "#18395E"));
            headingTexts.Children.Add(EconReportText("Betalningsuppföljning, obetalda belopp och fördelning mellan verksamheter", 12, false, "#71839C"));
            heading.Children.Add(headingTexts);
            var marker = EconReportText("SKÄRMRAPPORT", 10, true, "#2B5689");
            marker.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(marker, 1);
            heading.Children.Add(marker);
            Grid.SetRow(heading, 0); page.Children.Add(heading);

            var filter = new Grid();
            filter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            filter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filter.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var types = new ComboBox { Height = 36, FontSize = 12 };
            types.Items.Add("Betalningar per period");
            types.Items.Add("Obetalda belopp (nuläge)");
            types.Items.Add("Fördelning per verksamhet");
            types.Items.Add("Jämför betalningar med föregående period");
            types.SelectedIndex = 0;
            var fromPicker = new DatePicker { Height = 36, SelectedDate = start, FontSize = 12 };
            var toPicker = new DatePicker { Height = 36, SelectedDate = end, FontSize = 12 };
            var typeHolder = EconReportFilter("RAPPORT", types);
            var fromHolder = EconReportFilter("FRÅN", fromPicker);
            var toHolder = EconReportFilter("TILL", toPicker);
            typeHolder.Margin = new Thickness(0, 0, 12, 0);
            fromHolder.Margin = new Thickness(0, 0, 12, 0);
            toHolder.Margin = new Thickness(0, 0, 12, 0);
            filter.Children.Add(typeHolder);
            Grid.SetColumn(fromHolder, 1); filter.Children.Add(fromHolder);
            Grid.SetColumn(toHolder, 2); filter.Children.Add(toHolder);
            var go = new Button
            {
                Content = "Visa rapport",
                Height = 36,
                MinWidth = 115,
                Padding = new Thickness(12, 0, 12, 0),
                Style = (Style)Application.Current.FindResource("CtaButtonStyle"),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            Grid.SetColumn(go, 3); filter.Children.Add(go);
            var filterBox = EconReportCard(filter);
            filterBox.Padding = new Thickness(16, 13, 16, 13);
            filterBox.Margin = new Thickness(0, 0, 0, 12);
            Grid.SetRow(filterBox, 1); page.Children.Add(filterBox);

            var result = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = result
            };
            Grid.SetRow(scroll, 2); page.Children.Add(scroll);
            MainContent.Content = page;

            async Task Refresh()
            {
                if (!ReferenceEquals(MainContent.Content, page)) return;
                if (!fromPicker.SelectedDate.HasValue || !toPicker.SelectedDate.HasValue ||
                    fromPicker.SelectedDate.Value.Date > toPicker.SelectedDate.Value.Date)
                {
                    MessageBox.Show("Välj en giltig period: tilldatum får inte vara före fråndatum.",
                        "Rapporter", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                DateTime from = fromPicker.SelectedDate.Value.Date;
                DateTime toExclusive = toPicker.SelectedDate.Value.Date.AddDays(1);
                int selected = types.SelectedIndex;
                go.IsEnabled = false;
                result.Children.Clear();
                result.Children.Add(EconReportText("Hämtar rapport...", 13, false, "#71839C"));
                try
                {
                    // Hämtar betalningar och bokningar via servicen (vyn känner inte till databasen).
                    var reportData = await new EconomyReportService().LoadAsync();
                    var payments = reportData.Payments;
                    var bookings = reportData.Bookings;
                    if (!ReferenceEquals(MainContent.Content, page)) return;
                    result.Children.Clear();
                    var cultures = CultureInfo.GetCultureInfo("sv-SE");
                    string money(decimal value) => value.ToString("N2", cultures) + " kr";
                    bool isPaid(string status) => status == "Betald" || status == "Delbetald";
                    string area(int? rentalId, int? courseId, int? bookingId) =>
                        rentalId.HasValue ? "Skidshop" : courseId.HasValue ? "Skidskola" :
                        bookingId.HasValue ? "Boende" : "Övrigt";
                    decimal accommodationDebt = bookings.Sum(b => Math.Max(0m, b.TotalPrice - payments
                        .Where(p => p.BookingId == b.BookingId && !p.RentalId.HasValue &&
                            !p.SkiSchoolEnrollmentId.HasValue && isPaid(p.Status))
                        .Sum(p => p.Amount)));
                    int accommodationCount = bookings.Count(b => b.TotalPrice > payments
                        .Where(p => p.BookingId == b.BookingId && !p.RentalId.HasValue &&
                            !p.SkiSchoolEnrollmentId.HasValue && isPaid(p.Status)).Sum(p => p.Amount));
                    var periodPayments = payments.Where(p => isPaid(p.Status) && p.PaymentDate.HasValue &&
                        p.PaymentDate.Value >= from && p.PaymentDate.Value < toExclusive).ToList();
                    decimal currentUnpaid = payments.Where(p => p.Status == "Obetald" &&
                        (p.RentalId.HasValue || p.SkiSchoolEnrollmentId.HasValue || !p.BookingId.HasValue))
                        .Sum(p => p.Amount);
                    decimal totalOutstanding = accommodationDebt + currentUnpaid;
                    string period = from.ToString("yyyy-MM-dd") + " – " + toExclusive.AddDays(-1).ToString("yyyy-MM-dd");

                    if (selected == 0)
                    {
                        result.Children.Add(EconReportSection("Registrerade betalningar", "Betalningsdatum under " + period));
                        var metrics = new Grid { Margin = new Thickness(0, 2, 0, 13) };
                        for (int i = 0; i < 3; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
                        EconReportMetric(metrics, 0, "REGISTRERAT BELOPP", money(periodPayments.Sum(p => p.Amount)), "Betald/Delbetald med betalningsdatum");
                        EconReportMetric(metrics, 1, "ANTAL POSTER", periodPayments.Count.ToString(cultures), "Inte antal unika kunder");
                        EconReportMetric(metrics, 2, "SAKNAR BETALNINGSDATUM", payments.Count(p => isPaid(p.Status) && !p.PaymentDate.HasValue).ToString(cultures), "Betalda/delbetalda poster utan datum");
                        result.Children.Add(metrics);
                        result.Children.Add(EconReportSection("Per verksamhet", "Baserat på faktiskt registrerade betalningsposter"));
                        foreach (string a in new[] { "Boende", "Skidshop", "Skidskola", "Övrigt" })
                        {
                            var subset = periodPayments.Where(p => area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a).ToList();
                            result.Children.Add(EconReportLine(a, money(subset.Sum(p => p.Amount)), subset.Count + " poster"));
                        }
                        result.Children.Add(EconReportNotice("Rapporten summerar betalningsposternas belopp när status är Betald/Delbetald. Den utgör inte en verifierad bankavstämning eller bokförd intäkt."));
                    }
                    else if (selected == 1)
                    {
                        result.Children.Add(EconReportSection("Obetalda belopp – nuläge", "Ögonblicksbild från databasen; datumfälten ovan påverkar inte detta skuldvärde."));
                        var metrics = new Grid { Margin = new Thickness(0, 2, 0, 13) };
                        for (int i = 0; i < 3; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
                        EconReportMetric(metrics, 0, "ATT FÖLJA UPP", money(totalOutstanding), "Inte en faktura eller fastställd fordran");
                        EconReportMetric(metrics, 1, "BOENDEN MED SKULD", accommodationCount.ToString(cultures), "Definitiva boendebokningar");
                        EconReportMetric(metrics, 2, "ÖVRIGA OBETALDA POSTER", payments.Count(p => p.Status == "Obetald" && (p.RentalId.HasValue || p.SkiSchoolEnrollmentId.HasValue)).ToString(cultures), "Skidshop och Skidskola");
                        result.Children.Add(metrics);
                        result.Children.Add(EconReportLine("Boende", money(accommodationDebt), accommodationCount + " bokningar"));
                        foreach (string a in new[] { "Skidshop", "Skidskola", "Övrigt" })
                        {
                            var subset = payments.Where(p => p.Status == "Obetald" &&
                                area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a &&
                                (p.RentalId.HasValue || p.SkiSchoolEnrollmentId.HasValue || !p.BookingId.HasValue)).ToList();
                            result.Children.Add(EconReportLine(a, money(subset.Sum(p => p.Amount)), subset.Count + " poster"));
                        }
                        result.Children.Add(EconReportNotice("Äldre uthyrningar/kurser utan betalningspost ingår inte. Avbokade och preliminära boendebokningar ingår inte. Kontrollera historiska avvikelser separat."));
                    }
                    else if (selected == 2)
                    {
                        result.Children.Add(EconReportSection("Fördelning per verksamhet", "Jämför registrerat betalt under " + period + " med aktuella obetalda belopp."));
                        foreach (string a in new[] { "Boende", "Skidshop", "Skidskola" })
                        {
                            decimal paid = periodPayments.Where(p => area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a).Sum(p => p.Amount);
                            decimal unpaid = a == "Boende" ? accommodationDebt : payments.Where(p => p.Status == "Obetald" &&
                                area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a).Sum(p => p.Amount);
                            result.Children.Add(EconReportLine(a, "Betalt " + money(paid) + "   ·   Obetalt " + money(unpaid), "Olika tidsbaser"));
                        }
                        result.Children.Add(EconReportNotice("Betalt gäller vald period (betalningsdatum). Obetalt är nuläget, inte periodens skuld. Beloppen ska inte summeras som periodens omsättning."));
                    }
                    else if (selected == 3)
                    {
                        // Samma antal kalenderdagar direkt före den valda perioden.
                        // Endast registrerade betalningar med betalningsdatum jämförs.
                        var previousEndExclusive = from;
                        var previousFrom = from.AddDays(-(toExclusive - from).TotalDays);
                        var previousPayments = payments.Where(p => isPaid(p.Status) && p.PaymentDate.HasValue &&
                            p.PaymentDate.Value >= previousFrom && p.PaymentDate.Value < previousEndExclusive).ToList();
                        string previousPeriod = previousFrom.ToString("yyyy-MM-dd") + " – " +
                            previousEndExclusive.AddDays(-1).ToString("yyyy-MM-dd");
                        decimal currentAmount = periodPayments.Sum(p => p.Amount);
                        decimal previousAmount = previousPayments.Sum(p => p.Amount);
                        decimal change = currentAmount - previousAmount;
                        string percent = previousAmount == 0m
                            ? "Ej beräkningsbar (föregående period är 0 kr)"
                            : (change / previousAmount * 100m).ToString("+0.0;-0.0;0.0", cultures) + " %";


                        // AI 2: Trendsammanfattning (DashboardView.TrendSummary.cs)
                        var areaTotals = new[] { "Boende", "Skidshop", "Skidskola" }.Select(x => (x,
                            periodPayments.Where(p => area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == x).Sum(p => p.Amount),
                            previousPayments.Where(p => area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == x).Sum(p => p.Amount))).ToList();
                        result.Children.Add(CreateEconomyTrendCard(period, previousPeriod,
                            currentAmount, previousAmount, periodPayments.Count, previousPayments.Count, areaTotals));

                        result.Children.Add(EconReportSection("Periodjämförelse – registrerade betalningar",
                            "Vald period " + period + " jämförs med " + previousPeriod));
                        var metrics = new Grid { Margin = new Thickness(0, 2, 0, 13) };
                        for (int i = 0; i < 3; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
                        EconReportMetric(metrics, 0, "VALD PERIOD", money(currentAmount), periodPayments.Count + " betalningsposter");
                        EconReportMetric(metrics, 1, "FÖREGÅENDE PERIOD", money(previousAmount), previousPayments.Count + " betalningsposter");
                        EconReportMetric(metrics, 2, "FÖRÄNDRING", money(change), percent);
                        result.Children.Add(metrics);

                        result.Children.Add(EconReportSection("Jämförelse per verksamhet",
                            "Belopp per område, inklusive skillnad och procentuell förändring"));
                        foreach (string a in new[] { "Boende", "Skidshop", "Skidskola", "Övrigt" })
                        {
                            decimal current = periodPayments.Where(p =>
                                area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a).Sum(p => p.Amount);
                            decimal previous = previousPayments.Where(p =>
                                area(p.RentalId, p.SkiSchoolEnrollmentId, p.BookingId) == a).Sum(p => p.Amount);
                            decimal delta = current - previous;
                            string deltaPercent = previous == 0m ? "Ej beräkningsbar"
                                : (delta / previous * 100m).ToString("+0.0;-0.0;0.0", cultures) + " %";
                            result.Children.Add(EconReportLine(a,
                                money(current) + " / " + money(previous),
                                "Skillnad " + money(delta) + " (" + deltaPercent + ")"));
                        }
                        result.Children.Add(EconReportNotice("Jämförelsen avser registrerade betalningsposter med status Betald/Delbetald och betalningsdatum. Perioderna har lika många dagar. Interna överföringar som felaktigt markerats betalda kan påverka siffrorna. Detta är inte omsättning, en bankavstämning eller bokförd intäkt."));
                    }
                }
                catch (Exception ex)
                {
                    if (!ReferenceEquals(MainContent.Content, page)) return;
                    result.Children.Clear();
                    result.Children.Add(EconReportNotice("Rapporten kunde inte hämtas: " + ex.Message));
                }
                finally { go.IsEnabled = true; }
            }
            go.Click += async (_, _) => await Refresh();
            types.SelectionChanged += async (_, _) => { if (ReferenceEquals(MainContent.Content, page)) await Refresh(); };
            _ = Refresh();
        }

        private static StackPanel EconReportFilter(string label, Control control)
        {
            var holder = new StackPanel();
            holder.Children.Add(EconReportText(label, 10, true, "#6C819C"));
            control.Margin = new Thickness(0, 5, 0, 0);
            holder.Children.Add(control);
            return holder;
        }
        private static TextBlock EconReportText(string text, double size, bool bold, string color) => new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = EconReportBrush(color),
            TextWrapping = TextWrapping.Wrap
        };
        private static Brush EconReportBrush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
        private static Border EconReportCard(UIElement content) => new Border
        {
            Background = Brushes.White,
            BorderBrush = EconReportBrush("#DEE7F2"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(15),
            Child = content
        };
        private static TextBlock EconReportSection(string heading, string description)
        {
            return EconReportText(heading + "   ·   " + description, 13, true, "#22486D");
        }
        private static void EconReportMetric(Grid grid, int column, string label, string figure, string caption)
        {
            var stack = new StackPanel();
            stack.Children.Add(EconReportText(label, 10, true, "#71859E"));
            var value = EconReportText(figure, 18, true, "#183C64");
            value.Margin = new Thickness(0, 6, 0, 4);
            stack.Children.Add(value);
            stack.Children.Add(EconReportText(caption, 10, false, "#71859E"));
            var box = EconReportCard(stack);
            box.Margin = new Thickness(column == 0 ? 0 : 6, 10, column == 2 ? 0 : 6, 0);
            Grid.SetColumn(box, column); grid.Children.Add(box);
        }
        private static Border EconReportLine(string title, string amount, string count)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(EconReportText(title, 13, true, "#24496F"));
            var sum = EconReportText(amount, 13, true, "#173D66");
            Grid.SetColumn(sum, 1); grid.Children.Add(sum);
            var details = EconReportText(count, 11, false, "#7890AB");
            Grid.SetColumn(details, 2); grid.Children.Add(details);
            var row = EconReportCard(grid);
            row.Padding = new Thickness(17, 15, 17, 15);
            row.Margin = new Thickness(0, 9, 0, 0);
            return row;
        }
        private static Border EconReportNotice(string text)
        {
            var note = new Border
            {
                Background = EconReportBrush("#EBF3FC"),
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 13, 0, 0),
                Padding = new Thickness(14, 11, 14, 11),
                Child = EconReportText(text, 11, false, "#506E90")
            };
            return note;
        }
    }
}
