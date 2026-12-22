using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiCenterSystem.Services;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Views
{
    public partial class DashboardView
    {
        // Ändra etiketter enbart för Ekonomi – övriga roller behåller befintlig meny.
        private static void SetEconomyMenuCaption(Button button, string caption)
        {
            if (button.Content is StackPanel panel)
            {
                var label = panel.Children.OfType<TextBlock>().LastOrDefault();
                if (label != null) label.Text = caption;
            }
        }

        // Samma visuella grund som Receptionens översikt, men endast ekonomiskt innehåll.
        private async Task ShowEconomyOverviewAsync()
        {
            if (currentUser.Role != UserRole.Ekonomi) return;

            var root = new Grid { Margin = new Thickness(28, 18, 28, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(154) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var headerLeft = new StackPanel();
            headerLeft.Children.Add(EcoText("Översikt", 25, true, "#2A2F36"));
            var greeting = EcoText("Välkommen " + currentUser.Username + "!", 14, false, "#64748B");
            greeting.Margin = new Thickness(0, 2, 0, 0);
            headerLeft.Children.Add(greeting);
            header.Children.Add(headerLeft);
            var clock = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var dateLabel = EcoText(DateTime.Now.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("sv-SE")), 12, false, "#64748B");
            dateLabel.HorizontalAlignment = HorizontalAlignment.Right;
            clock.Children.Add(dateLabel);
            var timeLabel = EcoText(DateTime.Now.ToString("HH:mm"), 20, true, "#1E4F8C");
            timeLabel.HorizontalAlignment = HorizontalAlignment.Right;
            clock.Children.Add(timeLabel);
            Grid.SetColumn(clock, 1); header.Children.Add(clock);
            Grid.SetRow(header, 0); root.Children.Add(header);

            // Identisk bakgrundsresurs och mörk övertoning som Reception använder.
            var hero = new Border
            {
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 12)
            };
            var heroGrid = new Grid();
            try
            {
                var picture = new BitmapImage();
                picture.BeginInit();
                picture.UriSource = new Uri("pack://application:,,,/Image/ski-dashboard.png", UriKind.Absolute);
                picture.CacheOption = BitmapCacheOption.OnLoad;
                picture.EndInit(); picture.Freeze();
                heroGrid.Background = new ImageBrush(picture)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            catch { heroGrid.Background = EcoBrush("#1E4F8C"); }
            heroGrid.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(95, 8, 35, 70)) });
            var heroContent = new StackPanel
            {
                Margin = new Thickness(30, 0, 30, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            heroContent.Children.Add(new TextBlock
            {
                Text = "Välkommen till Ski-Center",
                FontSize = 27,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            });
            var heroCaption = new TextBlock
            {
                Text = "Ekonomins betalningar och underlag samlade på ett ställe.",
                FontSize = 13,
                Foreground = EcoBrush("#F0F6FF"),
                Margin = new Thickness(0, 7, 0, 0)
            };
            heroContent.Children.Add(heroCaption);
            var role = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0),
                Child = new TextBlock
                {
                    Text = "Roll: Ekonomi",
                    Foreground = Brushes.White,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                }
            };
            heroContent.Children.Add(role); heroGrid.Children.Add(heroContent); hero.Child = heroGrid;
            Grid.SetRow(hero, 1); root.Children.Add(hero);

            var section = EcoText("Ekonomiskt nuläge", 17, true, "#2A2F36");
            section.Margin = new Thickness(0, 2, 0, 8);
            Grid.SetRow(section, 2); root.Children.Add(section);

            var stats = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            for (int i = 0; i < 4; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
            var paidCard = EcoOverviewStat("REGISTRERAT BETALT", "…", "Betalningsposter", "#E7F1FE", "#24558E", "✓");
            var debtCard = EcoOverviewStat("ATT FÖLJA UPP", "…", "Obetalda belopp", "#FFF1E5", "#AC672B", "!");
            var bookingsCard = EcoOverviewStat("BOENDEN MED SKULD", "…", "Definitiva bokningar", "#E6F7EE", "#2D8864", "⌂");
            var otherCard = EcoOverviewStat("SKIDSHOP & SKIDSKOLA", "…", "Obetalda poster", "#DCEAF7", "#1E4F8C", "≡");
            var statItems = new[] { paidCard, debtCard, bookingsCard, otherCard };
            for (int i = 0; i < statItems.Length; i++)
            {
                statItems[i].Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 3 ? 0 : 4, 0);
                Grid.SetColumn(statItems[i], i); stats.Children.Add(statItems[i]);
            }
            Grid.SetRow(stats, 3); root.Children.Add(stats);

            var note = new Border
            {
                Background = EcoBrush("#EAF2FB"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 12),
                Child = EcoText("Betalningsposter är inte samma sak som intäkter. Obetalt är en uppföljningssumma, inte ett fakturerat belopp.", 10, false, "#48698C")
            };
            Grid.SetRow(note, 4); root.Children.Add(note);

            // En arbetskö i stället för tre separata, upprepade sektioner.
            // Varje rad visar ett belopp och öppnar direkt relevant filtrerad lista.
            var workTitle = new Grid { Margin = new Thickness(0, 2, 0, 9) };
            workTitle.ColumnDefinitions.Add(new ColumnDefinition());
            workTitle.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var workHeading = EcoText("Att hantera", 16, true, "#1E4F8C");
            workTitle.Children.Add(workHeading);
            var workCaption = EcoText("Välj ett ärende för att öppna rätt betalningslista", 10, false, "#71849B");
            workCaption.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(workCaption, 1);
            workTitle.Children.Add(workCaption);
            Grid.SetRow(workTitle, 5); root.Children.Add(workTitle);

            var workQueue = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            for (int i = 0; i < 3; i++) workQueue.ColumnDefinitions.Add(new ColumnDefinition());
            var housing = EcoWorkCard("01", "Boendebetalningar", "Definitiva bokningar med skuld", "…", "… ärenden", "#275C98",
                () => ShowEconomyPayments("Obetald", "Boende"));
            var rental = EcoWorkCard("02", "Skidshop", "Utlämnade uthyrningar att följa upp", "…", "… poster", "#A66320",
                () => ShowEconomyPayments("Obetald", "Skidshop"));
            var school = EcoWorkCard("03", "Skidskola", "Kursavgifter som väntar på betalning", "…", "… poster", "#238067",
                () => ShowEconomyPayments("Obetald", "Skidskola"));
            housing.Margin = new Thickness(0, 0, 7, 0);
            rental.Margin = new Thickness(3, 0, 4, 0);
            school.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(rental, 1); Grid.SetColumn(school, 2);
            workQueue.Children.Add(housing); workQueue.Children.Add(rental); workQueue.Children.Add(school);
            Grid.SetRow(workQueue, 6); root.Children.Add(workQueue);

            // Kort förklaring av uppföljningen, utan en tredje upprepning av menyn.
            var clarification = EcoText(
                "Beloppen gäller nuvarande registrerade uppgifter. Äldre uthyrningar utan betalningspost kräver separat kontroll.",
                10, false, "#68809C");
            clarification.Margin = new Thickness(1, 3, 0, 0);
            Grid.SetRow(clarification, 7); root.Children.Add(clarification);

            // En enda sidscroll vid mindre fönster, så ingen sektion klipps bort.
            var pageScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = root
            };
            MainContent.Content = pageScroll;

            try
            {
              
                // Siffrorna räknas ut av servicen (vyn känner inte till databasen).
                var summary = await new EconomyOverviewService().GetSummaryAsync();
                if (!ReferenceEquals(MainContent.Content, pageScroll)) return;
                SetEcoOverviewValue(paidCard, EcoMoney(summary.Paid));
                SetEcoOverviewValue(debtCard, EcoMoney(summary.HousingUnpaid + summary.OtherUnpaid));
                SetEcoOverviewValue(bookingsCard, summary.HousingCount.ToString(CultureInfo.GetCultureInfo("sv-SE")));
                SetEcoOverviewValue(otherCard, summary.OpenPaymentCount.ToString(CultureInfo.GetCultureInfo("sv-SE")));
                SetEcoWorkCard(housing, EcoMoney(summary.HousingUnpaid), summary.HousingCount + " bokningar");
                SetEcoWorkCard(rental, EcoMoney(summary.RentalUnpaid), summary.RentalUnpaidCount + " poster");
                SetEcoWorkCard(school, EcoMoney(summary.SchoolUnpaid), summary.SchoolUnpaidCount + " poster");
            }
            catch
            {
                if (!ReferenceEquals(MainContent.Content, pageScroll)) return;
                SetEcoOverviewValue(paidCard, "Kan ej hämtas");
                SetEcoOverviewValue(debtCard, "Kan ej hämtas");
                SetEcoOverviewValue(bookingsCard, "–");
                SetEcoOverviewValue(otherCard, "–");
                SetEcoWorkCard(housing, "–", "Kan inte hämtas");
                SetEcoWorkCard(rental, "–", "Kan inte hämtas");
                SetEcoWorkCard(school, "–", "Kan inte hämtas");
            }
        }

        private static Border EcoOverviewStat(string title, string value, string subtitle,
            string background, string foreground, string symbol)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(35) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var emblem = new Border
            {
                Background = EcoBrush("#FFFFFF"),
                Opacity = 0.8,
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock
                {
                    Text = symbol,
                    Foreground = EcoBrush(foreground),
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            grid.Children.Add(emblem);
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(EcoText(title, 9.5, false, "#59728C"));
            var main = EcoText(value, 15.5, true, "#1E4F8C");
            main.Margin = new Thickness(0, 4, 0, 1); stack.Children.Add(main);
            stack.Children.Add(EcoText(subtitle, 9, false, "#647990"));
            Grid.SetColumn(stack, 1); grid.Children.Add(stack);
            return new Border
            {
                Background = EcoBrush(background),
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(11, 12, 11, 12),
                MinHeight = 78,
                Child = grid
            };
        }

        private static void SetEcoOverviewValue(Border border, string value)
        {
            if (border.Child is Grid g && g.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel panel &&
                panel.Children.Count > 1 && panel.Children[1] is TextBlock label) label.Text = value;
        }

        private static Button EcoWorkCard(string index, string title, string subtitle,
            string amount, string count, string accent, Action open)
        {
            var body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            var number = EcoText(index, 10, true, accent);
            number.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(number);
            var headerText = EcoText(title, 12, true, "#1D426A");
            headerText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(headerText, 1);
            header.Children.Add(headerText);
            body.Children.Add(header);
            var amountLine = new Grid { Margin = new Thickness(30, 8, 0, 4) };
            amountLine.ColumnDefinitions.Add(new ColumnDefinition());
            amountLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var figure = EcoText(amount, 16, true, "#1E4F8C");
            figure.Tag = "work-amount";
            amountLine.Children.Add(figure);
            var counter = EcoText(count, 10, false, accent);
            counter.Tag = "work-count";
            counter.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(counter, 1); amountLine.Children.Add(counter);
            Grid.SetRow(amountLine, 1); body.Children.Add(amountLine);
            var bottom = new Grid { Margin = new Thickness(30, 3, 0, 0) };
            bottom.ColumnDefinitions.Add(new ColumnDefinition());
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottom.Children.Add(EcoText(subtitle, 10, false, "#72859D"));
            var arrow = EcoText("Visa →", 10, true, accent);
            Grid.SetColumn(arrow, 1); bottom.Children.Add(arrow);
            Grid.SetRow(bottom, 2); body.Children.Add(bottom);
            var button = new Button
            {
                Content = body,
                Background = Brushes.White,
                BorderBrush = EcoBrush("#DCE6F1"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(15, 13, 15, 13),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Cursor = Cursors.Hand,
                MinHeight = 105
            };
            button.Click += (_, _) => open();
            return button;
        }

        private static void SetEcoWorkCard(Button button, string amount, string count)
        {
            if (button.Content is not Grid body) return;
            var amountLine = body.Children.OfType<Grid>().FirstOrDefault(g => Grid.GetRow(g) == 1);
            if (amountLine == null) return;
            foreach (var text in amountLine.Children.OfType<TextBlock>())
            {
                if ((string?)text.Tag == "work-amount") text.Text = amount;
                if ((string?)text.Tag == "work-count") text.Text = count;
            }
        }

        private static string EcoMoney(decimal amount) =>
            amount.ToString("N2", CultureInfo.GetCultureInfo("sv-SE")) + " kr";

        private static Brush EcoBrush(string code) =>
            (Brush)new BrushConverter().ConvertFromString(code)!;

        private static TextBlock EcoText(string text, double size, bool bold, string color) => new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = EcoBrush(color),
            TextWrapping = TextWrapping.Wrap
        };

        private static Border EcoMetric(string title, string value, string subtitle, int index)
        {
            var stack = new StackPanel();
            stack.Children.Add(EcoText(title, 10, true, "#7287A0"));
            var main = EcoText(value, 19, true, "#173D66");
            main.Margin = new Thickness(0, 8, 0, 5);
            stack.Children.Add(main);
            stack.Children.Add(EcoText(subtitle, 11, false, "#71859E"));
            return new Border
            {
                Background = Brushes.White,
                BorderBrush = EcoBrush("#DEE8F2"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(17, 15, 15, 15),
                Child = stack
            };
        }

        private static void SetEcoMetricValue(Border border, string value)
        {
            if (border.Child is StackPanel panel && panel.Children.Count > 1 &&
                panel.Children[1] is TextBlock text) text.Text = value;
        }

        private static Button EcoAction(string title, string subtitle, Action action)
        {
            var stack = new StackPanel();
            stack.Children.Add(EcoText(title + "   ›", 14, true, "#1B4B7F"));
            var sub = EcoText(subtitle, 11, false, "#7386A0");
            sub.Margin = new Thickness(0, 5, 0, 0);
            stack.Children.Add(sub);
            var button = new Button
            {
                Content = stack,
                Background = EcoBrush("#F6F9FD"),
                BorderBrush = EcoBrush("#DFE9F4"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 16, 14),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.Hand
            };
            button.Click += (_, _) => action();
            return button;
        }
    }
}
