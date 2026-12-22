using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Separat WPF-fönster: ingen XAML eller databasmigrering behövs.
    // Alla priser och tillgänglighetskontroller hämtas från RentalService / SQL Server.
    public sealed class NewRentalWindow : Window
    {
        private readonly RentalService rentalService = new RentalService();
        private readonly RentalLookupService rentalLookupService = new RentalLookupService(); // hämtar kunder, utrustning och bokningar
        private readonly TextBox customerSearch = new TextBox();
        private readonly ComboBox customerBox = new ComboBox();
        private readonly ComboBox bookingBox = new ComboBox();
        private readonly ComboBox categoryBox = new ComboBox();
        private readonly DatePicker fromPicker = new DatePicker();
        private readonly DatePicker toPicker = new DatePicker();
        private readonly TextBox equipmentSearch = new TextBox();
        private readonly DataGrid equipmentGrid = new DataGrid();
        private readonly TextBox commentBox = new TextBox();
        private readonly TextBlock selectionText = new TextBlock();
        private readonly TextBlock quoteText = new TextBlock();
        private readonly Button quoteButton = new Button();
        private readonly Button saveButton = new Button();
        private readonly List<CustomerOption> customers = new List<CustomerOption>();
        private readonly List<EquipmentOption> equipment = new List<EquipmentOption>();
        private readonly List<BookingOption> bookings = new List<BookingOption>();
        private bool initializing = true;
        private bool busy;
        private decimal? displayedQuote;

        private static readonly Brush Navy = new SolidColorBrush(Color.FromRgb(30, 79, 140));
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(100, 116, 139));

        public NewRentalWindow()
        {
            Title = "Ny uthyrning – Fjälldalen Ski Center";
            Width = 1070;
            Height = 790;
            MinWidth = 860;
            MinHeight = 650;
            Background = new SolidColorBrush(Color.FromRgb(246, 249, 252));
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            BuildUi();
            Loaded += async (sender, args) => await LoadAsync();
        }

        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;

            var header = new Border { Background = new SolidColorBrush(Color.FromRgb(18, 62, 103)), Padding = new Thickness(28, 19, 28, 20) };
            var heading = new StackPanel();
            heading.Children.Add(new TextBlock { Text = "NY UTHYRNING", Foreground = new SolidColorBrush(Color.FromRgb(182, 222, 251)), FontSize = 11, FontWeight = FontWeights.SemiBold });
            heading.Children.Add(new TextBlock { Text = "Boka utrustning", Foreground = Brushes.White, FontSize = 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 5, 0, 3) });
            heading.Children.Add(new TextBlock { Text = "Välj kund, hyrperiod och fysiska exemplar. Kontrollera priset innan du sparar.", Foreground = new SolidColorBrush(Color.FromRgb(226, 238, 250)), FontSize = 12 });
            header.Child = heading;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var content = new StackPanel { Margin = new Thickness(25, 18, 25, 20) };
            scroll.Content = content;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var customerCard = Card("1. Kund och bokning");
            content.Children.Add(customerCard);
            var customerBody = (StackPanel)customerCard.Child;
            var customerRow = new Grid();
            customerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            customerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var left = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            left.Children.Add(Label("SÖK KUND"));
            SetupTextBox(customerSearch);
            customerSearch.ToolTip = "Skriv namn, kundnummer eller telefonnummer";
            left.Children.Add(customerSearch);
            left.Children.Add(Label("VÄLJ KUND", 9));
            SetupCombo(customerBox);
            left.Children.Add(customerBox);
            customerRow.Children.Add(left);
            var right = new StackPanel { Margin = new Thickness(8, 0, 0, 0) };
            right.Children.Add(Label("KOPPLA TILL BOKNING (FRIVILLIGT)"));
            SetupCombo(bookingBox);
            right.Children.Add(bookingBox);
            right.Children.Add(new TextBlock { Text = "Uthyrningen kan också sparas helt fristående.", FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 8, 0, 0) });
            Grid.SetColumn(right, 1);
            customerRow.Children.Add(right);
            customerBody.Children.Add(customerRow);

            var datesCard = Card("2. Hyrperiod och kategori");
            content.Children.Add(datesCard);
            var datesBody = (StackPanel)datesCard.Child;
            var dateGrid = new Grid();
            dateGrid.ColumnDefinitions.Add(new ColumnDefinition());
            dateGrid.ColumnDefinitions.Add(new ColumnDefinition());
            dateGrid.ColumnDefinitions.Add(new ColumnDefinition());
            var dateFromPanel = new StackPanel { Margin = new Thickness(0, 0, 9, 0) };
            dateFromPanel.Children.Add(Label("FRÅN OCH MED"));
            fromPicker.SelectedDate = DateTime.Today.AddDays(1);
            fromPicker.Height = 36;
            dateFromPanel.Children.Add(fromPicker);
            dateGrid.Children.Add(dateFromPanel);
            var dateToPanel = new StackPanel { Margin = new Thickness(5, 0, 5, 0) };
            dateToPanel.Children.Add(Label("TILL (ÅTERLÄMNINGSDAG)"));
            toPicker.SelectedDate = DateTime.Today.AddDays(2);
            toPicker.Height = 36;
            dateToPanel.Children.Add(toPicker);
            Grid.SetColumn(dateToPanel, 1);
            dateGrid.Children.Add(dateToPanel);
            var categoryPanel = new StackPanel { Margin = new Thickness(9, 0, 0, 0) };
            categoryPanel.Children.Add(Label("UTRUSTNINGSKATEGORI"));
            SetupCombo(categoryBox);
            categoryPanel.Children.Add(categoryBox);
            Grid.SetColumn(categoryPanel, 2);
            dateGrid.Children.Add(categoryPanel);
            datesBody.Children.Add(dateGrid);
            datesBody.Children.Add(new TextBlock { Text = "Prislistan gäller 1–5 hyrdagar. Slutdatum är återlämningsdag och räknas inte som en hyrdag.", FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 9, 0, 0), TextWrapping = TextWrapping.Wrap });

            var itemsCard = Card("3. Välj utrustningsexemplar");
            content.Children.Add(itemsCard);
            var itemsBody = (StackPanel)itemsCard.Child;
            SetupTextBox(equipmentSearch);
            equipmentSearch.ToolTip = "Sök exemplarnummer, modell eller storlek";
            itemsBody.Children.Add(equipmentSearch);
            selectionText.Foreground = Muted;
            selectionText.FontSize = 11;
            selectionText.Margin = new Thickness(0, 8, 0, 7);
            itemsBody.Children.Add(selectionText);
            equipmentGrid.AutoGenerateColumns = false;
            equipmentGrid.IsReadOnly = true;
            equipmentGrid.CanUserAddRows = false;
            equipmentGrid.SelectionMode = DataGridSelectionMode.Extended;
            equipmentGrid.SelectionUnit = DataGridSelectionUnit.FullRow;
            equipmentGrid.Height = 205;
            equipmentGrid.RowHeight = 32;
            equipmentGrid.HeadersVisibility = DataGridHeadersVisibility.Column;
            equipmentGrid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            equipmentGrid.AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(246, 249, 252));
            equipmentGrid.Columns.Add(new DataGridTextColumn { Header = "Exemplarnummer", Binding = new Binding("ItemNumber"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            equipmentGrid.Columns.Add(new DataGridTextColumn { Header = "Kategori", Binding = new Binding("Category"), Width = new DataGridLength(1.5, DataGridLengthUnitType.Star) });
            equipmentGrid.Columns.Add(new DataGridTextColumn { Header = "Storlek", Binding = new Binding("Size"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            equipmentGrid.Columns.Add(new DataGridTextColumn { Header = "Märke / modell", Binding = new Binding("BrandModel"), Width = new DataGridLength(1.4, DataGridLengthUnitType.Star) });
            itemsBody.Children.Add(equipmentGrid);
            itemsBody.Children.Add(new TextBlock { Text = "Tips: håll Ctrl nedtryckt för att välja flera exemplar. Verklig tillgänglighet kontrolleras när du beräknar pris och sparar.", TextWrapping = TextWrapping.Wrap, Foreground = Muted, FontSize = 11, Margin = new Thickness(0, 8, 0, 0) });

            var commentCard = Card("4. Kommentar");
            content.Children.Add(commentCard);
            var commentBody = (StackPanel)commentCard.Child;
            SetupTextBox(commentBox);
            commentBox.Height = 55;
            commentBox.TextWrapping = TextWrapping.Wrap;
            commentBox.AcceptsReturn = true;
            commentBody.Children.Add(commentBox);

            var footer = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(224, 232, 241)), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(25, 13, 25, 13) };
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition());
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            quoteText.Text = "Inget pris beräknat";
            quoteText.Foreground = Ink;
            quoteText.FontSize = 15;
            quoteText.FontWeight = FontWeights.SemiBold;
            quoteText.VerticalAlignment = VerticalAlignment.Center;
            footerGrid.Children.Add(quoteText);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var cancel = MakeButton("Avbryt", false);
            cancel.Click += (s, e) => Close();
            buttons.Children.Add(cancel);
            quoteButton.Content = "Beräkna pris";
            StyleButton(quoteButton, false);
            quoteButton.Margin = new Thickness(9, 0, 0, 0);
            quoteButton.Click += async (s, e) => await ShowQuoteAsync();
            buttons.Children.Add(quoteButton);
            saveButton.Content = "Spara uthyrning";
            StyleButton(saveButton, true);
            saveButton.Margin = new Thickness(9, 0, 0, 0);
            saveButton.Click += async (s, e) => await SaveAsync();
            buttons.Children.Add(saveButton);
            Grid.SetColumn(buttons, 1);
            footerGrid.Children.Add(buttons);
            footer.Child = footerGrid;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            customerSearch.TextChanged += (s, e) => FilterCustomers();
            customerBox.SelectionChanged += async (s, e) => await LoadBookingsAsync();
            categoryBox.SelectionChanged += (s, e) => FilterEquipment();
            equipmentSearch.TextChanged += (s, e) => FilterEquipment();
            equipmentGrid.SelectionChanged += (s, e) => InvalidateQuote();
            fromPicker.SelectedDateChanged += (s, e) => InvalidateQuote();
            toPicker.SelectedDateChanged += (s, e) => InvalidateQuote();
        }

        private async Task LoadAsync()
        {
            try
            {
                SetBusy(true);
                quoteText.Text = "Läser kunder och utrustning ...";
                // Hämtar kunder och ledig utrustning via servicen (vyn känner inte till databasen).
                var customerData = (await rentalLookupService.GetCustomersAsync())
                    .Select(c => new CustomerOption { Id = c.Id, Name = c.Name, Phone = c.Phone })
                    .ToList();
                var equipmentData = (await rentalLookupService.GetAvailableEquipmentAsync())
                    .OrderBy(e => e.ItemNumber)
                    .Select(e => new EquipmentOption
                    {
                        Id = e.Id,
                        ItemNumber = e.ItemNumber,
                        Category = e.Category,
                        Size = e.Size,
                        Brand = e.Brand,
                        Model = e.Model
                    }).ToList();
                customers.AddRange(customerData);
                equipment.AddRange(equipmentData);
                categoryBox.ItemsSource = equipment.Select(e => e.Category)
                    .Distinct().Where(c => !string.IsNullOrWhiteSpace(c) && c != "Skoter")
                    .OrderBy(c => c).ToList();
                FilterCustomers();
                if (categoryBox.Items.Count > 0) categoryBox.SelectedIndex = 0;
                quoteText.Text = "Välj kund och utrustning för att fortsätta";
            }
            catch (Exception ex)
            {
                quoteText.Text = "Kunde inte ladda formuläret";
                MessageBox.Show("Uppgifter kunde inte hämtas.\n\n" + ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                initializing = false;
                SetBusy(false);
            }
        }

        private void FilterCustomers()
        {
            string query = customerSearch.Text.Trim();
            int? previousId = (customerBox.SelectedItem as CustomerOption)?.Id;
            var filtered = customers.Where(c => query.Length == 0 ||
                c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.Id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (c.Phone ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)).Take(100).ToList();
            customerBox.ItemsSource = filtered;
            if (previousId.HasValue)
                customerBox.SelectedItem = filtered.FirstOrDefault(c => c.Id == previousId.Value);
        }

        private async Task LoadBookingsAsync()
        {
            InvalidateQuote();
            bookings.Clear();
            bookingBox.ItemsSource = null;
            if (initializing || !(customerBox.SelectedItem is CustomerOption customer)) return;
            try
            {
                // Hämtar kundens bokningar via servicen (vyn känner inte till databasen).
                var result = (await rentalLookupService.GetRecentBookingsForCustomerAsync(customer.Id))
                    .Select(b => new BookingOption { Id = b.Id, Number = b.Number })
                    .ToList();
                bookings.Add(new BookingOption { Id = 0, Number = "Ingen – fristående uthyrning" });
                bookings.AddRange(result);
                // Kontrollera att kunden fortfarande är vald efter den asynkrona hämtningen.
                if ((customerBox.SelectedItem as CustomerOption)?.Id != customer.Id) return;
                bookingBox.ItemsSource = bookings;
                bookingBox.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kundens bokningar kunde inte hämtas.\n" + ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void FilterEquipment()
        {
            if (categoryBox.SelectedItem is not string category) return;
            // Urvalet nollställs vid filterbyte för att undvika dolda, oavsiktliga val.
            string query = equipmentSearch.Text.Trim();
            var filtered = equipment.Where(e => e.Category == category &&
                (query.Length == 0 || e.ItemNumber.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 (e.Size ?? "").Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 (e.Brand ?? "").Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 (e.Model ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            equipmentGrid.ItemsSource = filtered;
            selectionText.Text = $"{filtered.Count:N0} exemplar visas. Välj ett eller flera i tabellen.";
            InvalidateQuote();
        }

        private void InvalidateQuote()
        {
            displayedQuote = null;
            if (quoteText != null && !initializing)
                quoteText.Text = $"{equipmentGrid.SelectedItems.Count} valda · Pris ej beräknat";
        }

        private List<RentalService.RentalSelection> GetSelections()
        {
            var selections = new List<RentalService.RentalSelection>();
            foreach (EquipmentOption item in equipmentGrid.SelectedItems)
            {
                string? productCode = item.Category switch
                {
                    "Skidor alpint" => "ALPINE_SKIS",
                    "Pjäxor alpint" => "ALPINE_BOOTS",
                    "Stavar alpint" => "ALPINE_POLES",
                    "Skidor längd" => "NORDIC_SKIS",
                    "Pjäxor längd" => "NORDIC_BOOTS",
                    "Stavar längd" => "NORDIC_POLES",
                    "Snowboard" => "SNOWBOARD",
                    "Snowboardskor" => "SNOWBOARD_BOOTS",
                    _ => null
                };
                if (productCode == null)
                    throw new InvalidOperationException("Den valda kategorin saknar stöd för enskild uthyrning.");
                selections.Add(new RentalService.RentalSelection { EquipmentItemId = item.Id, ProductCode = productCode });
            }
            return selections;
        }

        private async Task ShowQuoteAsync()
        {
            if (busy) return;
            try
            {
                var selections = GetSelections();
                if (!fromPicker.SelectedDate.HasValue || !toPicker.SelectedDate.HasValue)
                    throw new InvalidOperationException("Välj både start- och slutdatum.");
                SetBusy(true);
                var quotes = await rentalService.QuoteAsync(fromPicker.SelectedDate.Value,
                    toPicker.SelectedDate.Value, selections);
                decimal total = quotes.Sum(q => q.UnitPrice);
                displayedQuote = total;
                quoteText.Text = $"Pris före eventuell kundrabatt: {total:N2} kr · {quotes.Count} exemplar";
            }
            catch (Exception ex)
            {
                displayedQuote = null;
                quoteText.Text = "Kunde inte beräkna pris";
                MessageBox.Show(ex.Message, "Prisberäkning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { SetBusy(false); }
        }

        private async Task SaveAsync()
        {
            if (busy) return;
            try
            {
                if (customerBox.SelectedItem is not CustomerOption customer)
                    throw new InvalidOperationException("Välj först en kund.");
                if (!fromPicker.SelectedDate.HasValue || !toPicker.SelectedDate.HasValue)
                    throw new InvalidOperationException("Välj både start- och slutdatum.");
                var selections = GetSelections();
                // En ny serverkontroll av pris och ledighet sker alltid i samma transaktion som sparandet.
                int? bookingId = (bookingBox.SelectedItem as BookingOption)?.Id;
                if (bookingId == 0) bookingId = null;
                var answer = MessageBox.Show($"Spara uthyrning åt {customer.Name} med {selections.Count} exemplar?\n\n" +
                    "Pris och tillgänglighet kontrolleras igen innan sparande.", "Bekräfta uthyrning",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
                SetBusy(true);
                var rental = await rentalService.CreateRentalAsync(customer.Id, bookingId,
                    fromPicker.SelectedDate.Value, toPicker.SelectedDate.Value, selections, commentBox.Text);
                MessageBox.Show($"Uthyrningen är sparad!\n\nNummer: {rental.RentalNumber}\nTotalpris: {rental.TotalPrice:N2} kr\nStatus: Reserverad",
                    "Uthyrning skapad", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Uthyrningen kunde inte sparas.\n\n" + ex.Message,
                    "Skidshop", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { SetBusy(false); }
        }

        private void SetBusy(bool isBusy)
        {
            busy = isBusy;
            quoteButton.IsEnabled = !isBusy;
            saveButton.IsEnabled = !isBusy;
        }

        private static Border Card(string heading)
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = heading,
                Foreground = Ink,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 13)
            });
            return new Border
            {
                Child = panel,
                Background = Brushes.White,
                CornerRadius = new CornerRadius(12),
                BorderBrush = new SolidColorBrush(Color.FromRgb(224, 232, 240)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(17),
                Margin = new Thickness(0, 0, 0, 12)
            };
        }

        private static TextBlock Label(string text, double top = 0) => new TextBlock
        {
            Text = text,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            Margin = new Thickness(0, top, 0, 6)
        };

        private static void SetupTextBox(TextBox input)
        {
            input.Height = 36;
            input.Padding = new Thickness(9, 7, 9, 7);
            input.BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
            input.FontSize = 12;
        }

        private static void SetupCombo(ComboBox combo)
        {
            combo.Height = 36;
            combo.FontSize = 12;
            combo.Padding = new Thickness(7, 5, 7, 5);
            combo.BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        }

        private static Button MakeButton(string content, bool primary)
        {
            var button = new Button { Content = content };
            StyleButton(button, primary);
            return button;
        }

        private static void StyleButton(Button button, bool primary)
        {
            button.Height = 38;
            button.Padding = new Thickness(15, 7, 15, 7);
            button.BorderThickness = new Thickness(primary ? 0 : 1);
            button.Background = primary ? Navy : Brushes.White;
            button.Foreground = primary ? Brushes.White : Navy;
            button.BorderBrush = new SolidColorBrush(Color.FromRgb(205, 218, 230));
            button.FontWeight = FontWeights.SemiBold;
            button.FontSize = 12;
            button.Cursor = System.Windows.Input.Cursors.Hand;
        }

        private sealed class CustomerOption
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string? Phone { get; set; }
            public override string ToString() => $"{Name}  (#{Id})";
        }

        private sealed class BookingOption
        {
            public int Id { get; set; }
            public string Number { get; set; } = "";
            public override string ToString() => Number;
        }

        private sealed class EquipmentOption
        {
            public int Id { get; set; }
            public string ItemNumber { get; set; } = "";
            public string Category { get; set; } = "";
            public string? Size { get; set; }
            public string? Brand { get; set; }
            public string? Model { get; set; }
            public string BrandModel => string.IsNullOrWhiteSpace((Brand ?? "") + (Model ?? "")) ? "–" : (Brand + " " + Model).Trim();
        }
    }
}
