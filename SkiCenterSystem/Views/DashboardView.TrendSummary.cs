using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Trendsammanfattning överst i Rapporter (Chef och Ekonomi).
    // Rapporten räknar ut siffrorna. AI:n (eller reservlösningen) skriver bara texten.
    public partial class DashboardView
    {
        // Chefens rapporter: Översikt, Beläggning, Bokningar & försäljning.
        private Border CreateBookingTrendCard(
            string reportType, string period, string previousPeriod,
            double occupancy, double previousOccupancy,
            int bookings, int previousBookings,
            decimal bookingValue, decimal previousBookingValue)
        {
            var occupancyFigure = new TrendFigure
            {
                Name = "Beläggningen",
                Current = Math.Round((decimal)occupancy, 1),
                Previous = Math.Round((decimal)previousOccupancy, 1),
                Unit = TrendUnit.Percent
            };
            var countFigure = new TrendFigure
            {
                Name = "Antalet bokningar",
                Current = bookings,
                Previous = previousBookings,
                Unit = TrendUnit.Number
            };
            var valueFigure = new TrendFigure
            {
                Name = "Bokningsvärdet",
                Current = bookingValue,
                Previous = previousBookingValue,
                Unit = TrendUnit.Money
            };

            var figures = reportType == "Bokningar & försäljning"
                ? new List<TrendFigure> { valueFigure, countFigure, occupancyFigure }
                : new List<TrendFigure> { occupancyFigure, countFigure, valueFigure };

            return CreateTrendSummaryCard(new TrendInput
            {
                ReportName = reportType,
                PeriodText = period,
                PreviousPeriodText = previousPeriod,
                Figures = figures
            });
        }

        // Ekonomis periodjämförelse av registrerade betalningar.
        private Border CreateEconomyTrendCard(
            string period, string previousPeriod,
            decimal amount, decimal previousAmount,
            int count, int previousCount,
            IEnumerable<(string Area, decimal Current, decimal Previous)> areas)
        {
            var figures = new List<TrendFigure>
            {
                new TrendFigure { Name = "Registrerade betalningar", Current = amount, Previous = previousAmount, Unit = TrendUnit.Money },
                new TrendFigure { Name = "Antalet betalningsposter", Current = count, Previous = previousCount, Unit = TrendUnit.Number }
            };
            figures.AddRange(areas.Select(a => new TrendFigure
            {
                Name = a.Area,
                Current = a.Current,
                Previous = a.Previous,
                Unit = TrendUnit.Money,
                IsDetail = true
            }));

            return CreateTrendSummaryCard(new TrendInput
            {
                ReportName = "Periodjämförelse",
                PeriodText = period,
                PreviousPeriodText = previousPeriod,
                Figures = figures
            });
        }

        private Border CreateTrendSummaryCard(TrendInput input)
        {
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(AdminUi.Label("✨ Sammanfattning", 12.5, true, AdminUi.Hex("#2D7A57")));
            var mode = AdminUi.Label(AiServices.ModeText, 10, false, AdminUi.Muted);
            mode.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(mode, 1);
            header.Children.Add(mode);

            var text = AdminUi.Label("Skriver sammanfattning…", 13.5, false, AdminUi.Text);
            text.Margin = new Thickness(0, 6, 0, 6);

            var footer = AdminUi.Label(
                $"Jämför {input.PeriodText} med {input.PreviousPeriodText}. Siffrorna nedan är underlaget.",
                10, false, AdminUi.Muted);

            var stack = new StackPanel();
            stack.Children.Add(header);
            stack.Children.Add(text);
            stack.Children.Add(footer);

            _ = FillAsync();

            return new Border
            {
                Background = AdminUi.Hex("#EEF8F2"),
                BorderBrush = AdminUi.Hex("#52B788"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 12),
                Child = stack
            };

            async Task FillAsync()
            {
                try
                {
                    text.Text = await AiServices.TrendSummaryWriter.WriteSummaryAsync(input);
                }
                catch
                {
                    text.Text = "Sammanfattningen kunde inte skapas. Siffrorna nedan gäller.";
                }
            }
        }
    }
}