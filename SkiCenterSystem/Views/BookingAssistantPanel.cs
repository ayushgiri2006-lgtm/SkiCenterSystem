using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Bokningsassistent överst i Ny bokning.
    // Bokaren skriver önskemålet med egna ord → tolkning → förslag med lediga boenden och pris.
    // "Använd förslag" fyller i formuläret och kör den vanliga sökningen.
    public sealed class BookingAssistantPanel : UserControl
    {
        private readonly BookingSuggestionService suggestionService = new BookingSuggestionService();
        private readonly TextBox input;
        private readonly Button searchButton;
        private readonly Button useButton;
        private readonly TextBlock interpretation;
        private readonly TextBlock message;
        private readonly DataGrid table;
        private readonly StackPanel resultArea;
        private BookingSearchRequest? lastRequest;

        public BookingAssistantPanel()
        {
            Margin = new Thickness(0, 12, 0, 0);

            // Rubrik
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(AdminUi.Label("✨ Bokningsassistent", 14, true, AdminUi.Hex("#2D7A57")));
            var mode = AdminUi.Label(AiServices.ModeText, 10, false, AdminUi.Muted);
            mode.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(mode, 1);
            header.Children.Add(mode);

            var hint = AdminUi.Label(
                "Skriv kundens önskemål med egna ord, t.ex. ”familj med 5 personer, vecka 8 eller 9” eller ”2 vuxna helg v 10”. Skriv inga personuppgifter.",
                11, false, AdminUi.Muted);
            hint.Margin = new Thickness(0, 3, 0, 8);

            // Inmatning
            input = new TextBox
            {
                Height = 36,
                FontSize = 13,
                Padding = new Thickness(10, 4, 10, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = AdminUi.Line
            };
            input.KeyDown += async (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; await SearchAsync(); }
            };

            searchButton = AdminUi.PrimaryButton("Föreslå", async (s, e) => await SearchAsync());
            searchButton.Height = 36;
            searchButton.Margin = new Thickness(10, 0, 0, 0);

            var inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition());
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputRow.Children.Add(input);
            Grid.SetColumn(searchButton, 1);
            inputRow.Children.Add(searchButton);

            // Resultat
            interpretation = AdminUi.Label("", 12, true, AdminUi.Text);
            interpretation.Margin = new Thickness(0, 10, 0, 2);
            message = AdminUi.Label("", 11, false, AdminUi.Warning);
            message.Margin = new Thickness(0, 0, 0, 8);

            table = AdminUi.Table();
            table.MaxHeight = 230;
            table.RowHeight = 34;
            AdminUi.AddColumn(table, "", nameof(BookingSuggestion.KindText), 85);
            AdminUi.AddColumn(table, "VECKA", nameof(BookingSuggestion.WeekText), 65);
            AdminUi.AddColumn(table, "PERIOD", nameof(BookingSuggestion.BookingPeriod), 75);
            AdminUi.AddColumn(table, "DATUM", nameof(BookingSuggestion.DatesText), 1.2, true);
            AdminUi.AddColumn(table, "BOENDE", nameof(BookingSuggestion.AccommodationText), 1.2, true);
            AdminUi.AddColumn(table, "LEDIGA", nameof(BookingSuggestion.AvailableText), 80);
            AdminUi.AddColumn(table, "PRIS", nameof(BookingSuggestion.PriceText), 95);
            table.SelectionChanged += (s, e) => useButton!.IsEnabled = table.SelectedItem != null;
            table.MouseDoubleClick += (s, e) => UseSelected();

            useButton = AdminUi.PrimaryButton("Använd valt förslag", (s, e) => UseSelected());
            useButton.IsEnabled = false;
            var closeButton = AdminUi.SecondaryButton("Dölj förslag", (s, e) => resultArea!.Visibility = Visibility.Collapsed);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(useButton);
            buttons.Children.Add(closeButton);

            resultArea = new StackPanel { Visibility = Visibility.Collapsed };
            resultArea.Children.Add(interpretation);
            resultArea.Children.Add(message);
            resultArea.Children.Add(new Border
            {
                BorderBrush = AdminUi.Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                ClipToBounds = true,
                Child = table
            });
            resultArea.Children.Add(buttons);

            var stack = new StackPanel();
            stack.Children.Add(header);
            stack.Children.Add(hint);
            stack.Children.Add(inputRow);
            stack.Children.Add(resultArea);

            Content = new Border
            {
                Background = AdminUi.Hex("#EEF8F2"),
                BorderBrush = AdminUi.Hex("#52B788"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 12, 16, 14),
                Child = stack
            };
        }

        private async Task SearchAsync()
        {
            string text = input.Text.Trim();
            if (text.Length < 3)
            {
                ShowMessage("Beskriv kundens önskemål först, t.ex. ”familj med 5 personer, vecka 8 eller 9”.");
                return;
            }

            searchButton.IsEnabled = false;
            searchButton.Content = "Söker…";
            useButton.IsEnabled = false;
            try
            {
                // 1. Tolka texten (AI eller reservlösning).
                lastRequest = await AiServices.BookingInterpreter.InterpretAsync(text, DateTime.Today);
                interpretation.Text = "Tolkning: " + lastRequest.Summary;

                // 2. Systemet hämtar lediga boenden och pris som vanligt.
                var result = await suggestionService.FindAsync(lastRequest, DateTime.Today);
                table.ItemsSource = result.Suggestions;

                var notes = lastRequest.Notes.Concat(new[] { result.Message }).Where(n => !string.IsNullOrWhiteSpace(n));
                ShowMessage(string.Join("  ", notes));
                if (result.Suggestions.Count > 0) table.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                table.ItemsSource = null;
                ShowMessage("Förslagen kunde inte hämtas. Kontrollera databasanslutningen. (" + ex.Message + ")");
            }
            finally
            {
                searchButton.IsEnabled = true;
                searchButton.Content = "Föreslå";
            }
        }

        private void ShowMessage(string text)
        {
            message.Text = text;
            message.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
            resultArea.Visibility = Visibility.Visible;
        }

        private void UseSelected()
        {
            if (table.SelectedItem is not BookingSuggestion suggestion) return;

            var form = FindParent<BookingFormView>(this);
            if (form == null) return;

            form.ApplyAssistantSuggestion(suggestion, lastRequest?.Guests);
            resultArea.Visibility = Visibility.Collapsed;
        }

        private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject? parent = VisualTreeHelper.GetParent(child);
            while (parent != null && parent is not T)
                parent = VisualTreeHelper.GetParent(parent);
            return parent as T;
        }
    }
}