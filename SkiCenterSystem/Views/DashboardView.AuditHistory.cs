using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class DashboardView
    {
        private const int AuditPageLimit = 300;
        private static readonly Brush AuditNavy = BrushFromHex("#153B65");
        private static readonly Brush AuditText = BrushFromHex("#182C44");
        private static readonly Brush AuditMuted = BrushFromHex("#64748B");
        private static readonly Brush AuditBorder = BrushFromHex("#DEE7F0");
        private static readonly Brush AuditSurface = BrushFromHex("#FFFFFF");
        private static readonly Brush AuditBackground = BrushFromHex("#F8FAFC");

        private static Brush BrushFromHex(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            brush.Freeze();
            return brush;
        }

        private void AuditHistoryButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role != UserRole.Chef &&
                currentUser.Role != UserRole.Administrator)
            {
                MessageBox.Show("Du saknar behörighet att läsa ändringshistoriken.",
                    "Behörighet", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            ShowAuditHistory();
        }

        private void ShowAuditHistory()
        {
            if (currentUser.Role != UserRole.Chef &&
                currentUser.Role != UserRole.Administrator)
                return;

            SetActiveMenuButton(AuditHistoryButton);

            var root = new Grid { Background = AuditBackground, Margin = new Thickness(0) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new Grid { Margin = new Thickness(30, 25, 30, 19) };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var heading = new StackPanel();
            heading.Children.Add(new TextBlock
            {
                Text = "Ändringshistorik",
                FontSize = 27,
                FontWeight = FontWeights.Bold,
                Foreground = AuditText
            });
            heading.Children.Add(new TextBlock
            {
                Text = "Översikt över registrerade ändringar och ansvariga användarkonton",
                FontSize = 12,
                Margin = new Thickness(0, 5, 0, 0),
                Foreground = AuditMuted
            });
            header.Children.Add(heading);
            var access = new Border
            {
                Background = BrushFromHex("#E8F1FC"),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(13, 7, 13, 7),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "ENDAST CHEF & ADMINISTRATÖR",
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = AuditNavy
                }
            };
            Grid.SetColumn(access, 1);
            header.Children.Add(access);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var stats = new Grid { Margin = new Thickness(30, 0, 30, 18) };
            for (int i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition());
            var totalValue = new TextBlock();
            var customerValue = new TextBlock();
            var latestValue = new TextBlock();
            var values = new[] { totalValue, customerValue, latestValue };
            var captions = new[] { "VISAS I LISTAN", "KUNDHÄNDELSER", "SENASTE HÄNDELSEN" };
            for (int i = 0; i < 3; i++)
            {
                var card = new Border
                {
                    Background = AuditSurface,
                    BorderBrush = AuditBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(13),
                    Padding = new Thickness(18, 14, 18, 13),
                    Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 2 ? 0 : 6, 0)
                };
                var stack = new StackPanel();
                stack.Children.Add(new TextBlock
                {
                    Text = captions[i],
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = AuditMuted
                });
                values[i].FontSize = i == 2 ? 17 : 24;
                values[i].FontWeight = FontWeights.Bold;
                values[i].Foreground = AuditNavy;
                values[i].Margin = new Thickness(0, 7, 0, 0);
                values[i].Text = "–";
                stack.Children.Add(values[i]);
                card.Child = stack;
                Grid.SetColumn(card, i);
                stats.Children.Add(card);
            }
            Grid.SetRow(stats, 1);
            root.Children.Add(stats);

            var filterCard = new Border
            {
                Margin = new Thickness(30, 0, 30, 16),
                Padding = new Thickness(18, 14, 18, 17),
                Background = AuditSurface,
                BorderBrush = AuditBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13)
            };
            var filterPanel = new StackPanel();
            filterPanel.Children.Add(new TextBlock
            {
                Text = "Sök och filtrera",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = AuditText,
                Margin = new Thickness(0, 0, 0, 11)
            });
            var filterGrid = new Grid();
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            var search = new TextBox
            {
                Height = 40,
                FontSize = 13,
                Padding = new Thickness(12, 6, 12, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Sök på konto, åtgärd, beskrivning eller objekt-ID",
                BorderBrush = AuditBorder,
                Background = BrushFromHex("#FCFDFE")
            };
            Grid.SetColumn(search, 0);
            filterGrid.Children.Add(search);

            var type = new ComboBox
            {
                Height = 40,
                FontSize = 12,
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = AuditBorder
            };
            foreach (string name in new[] { "Alla typer", "Customer", "Booking", "Payment", "Rental", "Accommodation", "SkiSchool" })
                type.Items.Add(name);
            type.SelectedIndex = 0;
            Grid.SetColumn(type, 2);
            filterGrid.Children.Add(type);

            var account = new ComboBox
            {
                Height = 40,
                FontSize = 12,
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = AuditBorder
            };
            foreach (string name in new[] { "Alla konton", "reception1", "skishop1", "ekonomi1", "chef1", "admin1", "System/okänt" })
                account.Items.Add(name);
            account.SelectedIndex = 0;
            Grid.SetColumn(account, 4);
            filterGrid.Children.Add(account);

            filterPanel.Children.Add(filterGrid);
            filterCard.Child = filterPanel;
            Grid.SetRow(filterCard, 2);
            root.Children.Add(filterCard);

            var listCard = new Border
            {
                Margin = new Thickness(30, 0, 30, 25),
                Background = AuditSurface,
                BorderBrush = AuditBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                ClipToBounds = true
            };
            var listGrid = new Grid();
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var listHeading = new Grid { Margin = new Thickness(18, 15, 18, 14) };
            listHeading.ColumnDefinitions.Add(new ColumnDefinition());
            listHeading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            listHeading.Children.Add(new TextBlock
            {
                Text = "Registrerade händelser",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = AuditText
            });
            var countLabel = new TextBlock
            {
                Text = "Laddar…",
                FontSize = 12,
                Foreground = AuditMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(countLabel, 1);
            listHeading.Children.Add(countLabel);
            listGrid.Children.Add(listHeading);

            var table = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserReorderColumns = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                SelectionMode = DataGridSelectionMode.Single,
                RowHeight = 47,
                ColumnHeaderHeight = 42,
                Background = AuditSurface,
                Foreground = AuditText,
                RowBackground = AuditSurface,
                AlternatingRowBackground = BrushFromHex("#F7FAFD"),
                HorizontalGridLinesBrush = BrushFromHex("#EDF1F6"),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                SelectionUnit = DataGridSelectionUnit.FullRow
            };
            var headerStyle = new Style(typeof(DataGridColumnHeader));
            headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, BrushFromHex("#EFF4FA")));
            headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, AuditNavy));
            headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            headerStyle.Setters.Add(new Setter(Control.FontSizeProperty, 11.0));
            headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 0, 7, 0)));
            headerStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            table.ColumnHeaderStyle = headerStyle;

            void Column(string label, string prop, double width, bool star = false)
            {
                var cellStyle = new Style(typeof(TextBlock));
                cellStyle.Setters.Add(new Setter(TextBlock.MarginProperty, new Thickness(12, 0, 6, 0)));
                cellStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
                cellStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
                cellStyle.Setters.Add(new Setter(TextBlock.ToolTipProperty, new Binding(prop)));
                table.Columns.Add(new DataGridTextColumn
                {
                    Header = label,
                    Binding = new Binding(prop),
                    ElementStyle = cellStyle,
                    Width = star ? new DataGridLength(width, DataGridLengthUnitType.Star) : new DataGridLength(width)
                });
            }
            Column("DATUM OCH TID", nameof(AuditHistoryRow.Time), 164);
            Column("KONTO", nameof(AuditHistoryRow.Account), 120);
            Column("ÅTGÄRD", nameof(AuditHistoryRow.Action), 90);
            Column("TYP", nameof(AuditHistoryRow.Type), 105);
            Column("OBJEKT-ID", nameof(AuditHistoryRow.EntityId), 90);
            Column("BESKRIVNING", nameof(AuditHistoryRow.Description), 2, true);
            Grid.SetRow(table, 1);
            listGrid.Children.Add(table);

            var footer = new Border
            {
                Background = BrushFromHex("#F8FAFD"),
                BorderBrush = AuditBorder,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(18, 11, 18, 11)
            };
            var footerText = new TextBlock
            {
                Text = "Sökning och filter uppdateras automatiskt. Öppna sidan på nytt för att läsa in nya händelser.",
                FontSize = 11,
                Foreground = AuditMuted
            };
            footer.Child = footerText;
            Grid.SetRow(footer, 2);
            listGrid.Children.Add(footer);
            listCard.Child = listGrid;
            Grid.SetRow(listCard, 3);
            root.Children.Add(listCard);
            MainContent.Content = root;

            List<AuditHistoryRow> allRows = new();
            void ApplyFilter()
            {
                if (!ReferenceEquals(MainContent.Content, root)) return;
                string term = search.Text.Trim();
                string selectedType = type.SelectedItem?.ToString() ?? "Alla typer";
                string selectedAccount = account.SelectedItem?.ToString() ?? "Alla konton";
                var matches = allRows.Where(r =>
                    (selectedType == "Alla typer" || string.Equals(r.Type, selectedType, StringComparison.OrdinalIgnoreCase)) &&
                    (selectedAccount == "Alla konton" || string.Equals(r.Account, selectedAccount, StringComparison.OrdinalIgnoreCase)) &&
                    (term.Length == 0 || (r.Account + " " + r.Type + " " + r.Action + " " + r.EntityId + " " + r.Description)
                        .Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
                table.ItemsSource = matches;
                countLabel.Text = $"{matches.Count} av {allRows.Count} händelser";
                totalValue.Text = matches.Count.ToString();
                customerValue.Text = matches.Count(x => x.Type == "Customer").ToString();
                latestValue.Text = matches.Count > 0 ? matches[0].Time : "Inga händelser";
            }

            async Task LoadAsync()
            {
                if (currentUser.Role != UserRole.Chef && currentUser.Role != UserRole.Administrator)
                    return;
                countLabel.Text = "Hämtar ändringar…";
                try
                {
                    // Hämtar ändringshistoriken via servicen (vyn känner inte till databasen).
                    var entries = await new AuditHistoryService().GetLatestAsync(AuditPageLimit);
                    allRows = entries.Select(x => new AuditHistoryRow
                    {
                        Time = x.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                        Account = x.Account,
                        Action = x.Action,
                        Type = x.EntityType,
                        EntityId = x.EntityId?.ToString() ?? "–",
                        Description = x.Description
                    }).ToList();
                    if (ReferenceEquals(MainContent.Content, root)) ApplyFilter();
                }
                catch (Exception ex)
                {
                    if (ReferenceEquals(MainContent.Content, root))
                    {
                        countLabel.Text = "Kunde inte läsa loggar";
                        footerText.Text = "Fel vid hämtning: " + ex.Message;
                    }
                }
            }

            search.TextChanged += (s, e) => ApplyFilter();
            type.SelectionChanged += (s, e) => ApplyFilter();
            account.SelectionChanged += (s, e) => ApplyFilter();
            _ = LoadAsync();
        }

        private sealed class AuditHistoryRow
        {
            public string Time { get; set; } = "";
            public string Account { get; set; } = "";
            public string Action { get; set; } = "";
            public string Type { get; set; } = "";
            public string EntityId { get; set; } = "";
            public string Description { get; set; } = "";
        }
    }
}
