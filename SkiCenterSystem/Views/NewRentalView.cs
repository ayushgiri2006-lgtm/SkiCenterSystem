using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Tre steg, i samma fönster. Pris, ledighet och sparande sköts av befintlig RentalService.
    public sealed class NewRentalView : UserControl
    {
        private readonly RentalService rentalService = new RentalService();
        private readonly RentalLookupService rentalLookupService = new RentalLookupService(); // hämtar kunder, utrustning och bokningar
        private readonly List<CustomerOption> customers = new List<CustomerOption>();
        private readonly List<EquipmentOption> equipment = new List<EquipmentOption>();
        private readonly Dictionary<int, EquipmentOption> basket = new Dictionary<int, EquipmentOption>();
        private readonly List<BookingOption> bookings = new List<BookingOption>();

        private readonly TextBox customerSearch = new TextBox();
        private readonly ComboBox customerBox = new ComboBox(); // Interna kundvalet, behåller befintligt uthyrningsflöde.
        private readonly ListBox customerResults = new ListBox();
        private readonly Button newCustomerButton = new Button();
        private readonly Border newCustomerPanel = new Border();
        private Window? newCustomerDialog;
        private readonly ComboBox newCustomerType = new ComboBox();
        private readonly TextBox newCustomerName = new TextBox();
        private readonly TextBox newCustomerPhone = new TextBox();
        private readonly TextBox newCustomerEmail = new TextBox();
        private readonly TextBox newCustomerAddress = new TextBox();
        private readonly TextBox newCustomerOrg = new TextBox();
        private readonly TextBlock newCustomerOrgLabel = new TextBlock();
        private readonly Button createCustomerButton = new Button();
        private bool suppressCustomerSearch;
        private bool selectingSearchResult;
        private readonly TextBlock customerHint = new TextBlock();
        private readonly ComboBox bookingBox = new ComboBox();
        private readonly TextBlock bookingDetails = new TextBlock();
        private readonly TextBlock rentalPeriodHint = new TextBlock();
        private readonly DatePicker fromPicker = new DatePicker();
        private readonly DatePicker toPicker = new DatePicker();
        private readonly ComboBox categoryBox = new ComboBox();
        private readonly ListBox categoryList = new ListBox();
        private readonly TextBox equipmentSearch = new TextBox();
        private readonly DataGrid equipmentGrid = new DataGrid();
        private readonly DataGrid basketGrid = new DataGrid();
        private readonly TextBox commentBox = new TextBox();
        private readonly TextBlock hint = new TextBlock();
        private readonly TextBlock basketCount = new TextBlock();
        private readonly TextBlock summaryCustomer = new TextBlock();
        private readonly TextBlock summaryPeriod = new TextBlock();
        private readonly TextBlock summaryBooking = new TextBlock();
        private readonly TextBlock summaryEquipment = new TextBlock();
        private readonly DataGrid summaryItemsGrid = new DataGrid();
        private readonly Dictionary<int, decimal> quotedItemPrices = new Dictionary<int, decimal>();
        private readonly TextBlock summaryPrice = new TextBlock();
        private readonly TextBlock statusText = new TextBlock();
        private readonly TextBlock stepText = new TextBlock();
        private readonly TextBlock heading = new TextBlock();
        private readonly Button backButton = new Button();
        private readonly Button nextButton = new Button();
        private readonly Button saveButton = new Button();
        private readonly Button addButton = new Button(); // Behålls för bakåtkompatibilitet med SetBusy.
        private ScrollViewer? mainScroll;
        private Grid? step2Host;
        private bool refreshingEquipment;
        private readonly Button removeButton = new Button();
        private readonly Border[] stepPills = new Border[3];
        private readonly FrameworkElement[] stepPanels = new FrameworkElement[3];

        private bool updatingCustomerChoices;
        private int? selectedCustomerId;
        private bool loading;
        private bool busy;
        private int step;
        private int bookingRequest;
        private decimal? quotedPrice;
        private int revision;
        private int quotedRevision = -1;

        public event EventHandler? CancelRequested;
        public event EventHandler? RentalSaved;

        private static readonly Brush Navy = Brush("#173F68");
        private static readonly Brush Blue = Brush("#1E4F8C");
        private static readonly Brush Ink = Brush("#2A2F36");
        private static readonly Brush Muted = Brush("#64748B");
        private static readonly Brush BorderColor = Brush("#DFE7EF");
        private static readonly Brush BackgroundColor = Brush("#F8FAFC");

        public NewRentalView()
        {
            Background = BackgroundColor;
            BuildUi();
            Loaded += async (s, e) =>
            {
                if (loading) return;
                loading = true;
                await LoadAsync();
            };
        }

        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;

            // Kompakt sidhuvud, samma färger som resten av Skidshop.
            var header = new Border { Background = Navy, Padding = new Thickness(28, 21, 28, 22) };
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titlePanel = new StackPanel();
            titlePanel.Children.Add(new TextBlock { Text = "FJÄLLDALEN  /  SKIDSHOP", Foreground = Brush("#BBDFF8"), FontSize = 10, FontWeight = FontWeights.SemiBold });
            heading.Text = "Ny uthyrning";
            heading.Foreground = Brushes.White;
            heading.FontSize = 25;
            heading.FontWeight = FontWeights.Bold;
            heading.Margin = new Thickness(0, 5, 0, 3);
            titlePanel.Children.Add(heading);
            titlePanel.Children.Add(new TextBlock { Text = "Enkel, säker och tydlig uthyrning i tre steg", Foreground = Brush("#E2EDF8"), FontSize = 12 });
            headerGrid.Children.Add(titlePanel);
            var close = MakeButton("✕  Avbryt", false);
            close.Background = Brush("#28577D");
            close.Foreground = Brushes.White;
            close.BorderThickness = new Thickness(0);
            close.VerticalAlignment = VerticalAlignment.Center;
            close.Click += (s, e) => CancelRequested?.Invoke(this, EventArgs.Empty);
            Grid.SetColumn(close, 1);
            headerGrid.Children.Add(close);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var steps = new Border { Background = Brushes.White, BorderBrush = BorderColor, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(28, 14, 28, 14) };
            var stepRow = new StackPanel { Orientation = Orientation.Horizontal };
            string[] labels = { "1  Kund och period", "2  Välj utrustning", "3  Granska och spara" };
            for (int i = 0; i < 3; i++)
            {
                var pill = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(15, 9, 15, 9), Margin = new Thickness(0, 0, 10, 0) };
                pill.Child = new TextBlock { Text = labels[i], FontSize = 12, FontWeight = FontWeights.SemiBold };
                stepPills[i] = pill;
                stepRow.Children.Add(pill);
            }
            steps.Child = stepRow;
            Grid.SetRow(steps, 1);
            root.Children.Add(steps);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var stack = new StackPanel { Margin = new Thickness(28, 20, 28, 20), MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Stretch };
            scroll.Content = stack;
            mainScroll = scroll;
            Grid.SetRow(scroll, 2);
            root.Children.Add(scroll);

            // STEG 1
            var first = new StackPanel();
            stepPanels[0] = first;
            var customerCard = Card("Kunduppgifter", "Sök efter kund eller registrera en ny.");
            var customerBody = (StackPanel)customerCard.Child;
            var two = Columns(2);
            var customerCol = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            customerCol.Children.Add(Label("SÖK KUND"));
            SetupTextBox(customerSearch, "Namn, telefon eller kundnummer");
            customerCol.Children.Add(customerSearch);
            // Separata sökresultat: ändrar INTE tangentbordsfokus när användaren skriver.
            customerResults.MaxHeight = 170;
            customerResults.MinHeight = 45;
            customerResults.Visibility = Visibility.Collapsed;
            customerResults.BorderBrush = BorderColor;
            customerResults.Margin = new Thickness(0, 5, 0, 0);
            customerResults.FontSize = 12;
            customerCol.Children.Add(customerResults);
            customerBox.Visibility = Visibility.Collapsed;
            customerCol.Children.Add(customerBox);
            newCustomerButton.Content = "+  Ny kund";
            StyleButton(newCustomerButton, false);
            newCustomerButton.HorizontalAlignment = HorizontalAlignment.Left;
            newCustomerButton.Margin = new Thickness(0, 12, 0, 0);
            customerCol.Children.Add(newCustomerButton);
            BuildNewCustomerForm();
            customerHint.FontSize = 11;
            customerHint.Foreground = Muted;
            customerHint.TextWrapping = TextWrapping.Wrap;
            customerHint.Margin = new Thickness(0, 8, 0, 0);
            // Visa inte extra hjälprader under kundvalet; sökresultat och vald kund framgår ovan.
            // customerHint används internt för status utan att ta plats i layouten.
            two.Children.Add(customerCol);
            var bookingCol = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            bookingCol.Children.Add(Label("BOENDEBOKNING (FRIVILLIGT)"));
            SetupCombo(bookingBox);
            bookingBox.MinWidth = 0;
            bookingBox.MaxDropDownHeight = 320;
            bookingBox.ToolTip = "Välj en av kundens boendebokningar eller en fristående uthyrning.";
            bookingCol.Children.Add(bookingBox);
            bookingDetails.FontSize = 11;
            bookingDetails.Foreground = Muted;
            bookingDetails.TextWrapping = TextWrapping.Wrap;
            bookingDetails.Margin = new Thickness(0, 10, 0, 0);
            bookingDetails.Text = "";
            bookingDetails.Visibility = Visibility.Collapsed;
            bookingCol.Children.Add(bookingDetails);
            bookingBox.SelectionChanged += (s, e) =>
            {
                UpdateBookingDetails();
                ApplyBookingPeriodSuggestion();
                InvalidateQuote();
            };
            Grid.SetColumn(bookingCol, 1);
            two.Children.Add(bookingCol);
            customerBody.Children.Add(two);
            var periodCard = Card("Hyresperiod", "Slutdatum är återlämningsdagen och räknas inte som en hyrdag.");
            var periodBody = (StackPanel)periodCard.Child;
            var dates = Columns(2);
            var fromCol = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            fromCol.Children.Add(Label("HÄMTAS"));
            fromPicker.SelectedDate = DateTime.Today.AddDays(1);
            fromPicker.Height = 40;
            fromCol.Children.Add(fromPicker);
            dates.Children.Add(fromCol);
            var toCol = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            toCol.Children.Add(Label("ÅTERLÄMNAS"));
            toPicker.SelectedDate = DateTime.Today.AddDays(2);
            toPicker.Height = 40;
            toCol.Children.Add(toPicker);
            Grid.SetColumn(toCol, 1);
            dates.Children.Add(toCol);
            periodBody.Children.Add(dates);
            rentalPeriodHint.Foreground = Muted;
            rentalPeriodHint.FontSize = 11;
            rentalPeriodHint.TextWrapping = TextWrapping.Wrap;
            rentalPeriodHint.Margin = new Thickness(0, 12, 0, 0);
            rentalPeriodHint.Text = "Välj hyresperiod. Vid fler än fem dagar kombineras femdagarspriset med pris för återstående dagar.";
            periodBody.Children.Add(rentalPeriodHint);
            var customerWorkspace = Columns(2);
            customerCard.Margin = new Thickness(0, 0, 9, 0);
            periodCard.Margin = new Thickness(9, 0, 0, 0);
            customerWorkspace.Children.Add(customerCard);
            Grid.SetColumn(periodCard, 1);
            customerWorkspace.Children.Add(periodCard);
            first.Children.Add(customerWorkspace);
            stack.Children.Add(first);

            // STEG 2 – TRE KOLUMNER SOM I DEN GODKÄNDA DESIGNEN
            // Steg 2 ligger UTANFÖR den yttre ScrollViewer och får hela lediga höjden.
            // WPF Grid med Star-rader sköter storlekarna utan beräknade pixlar.
            var second = new Grid();
            second.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            second.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            step2Host = new Grid
            {
                Margin = new Thickness(28, 16, 28, 16),
                MaxWidth = 1200,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Visibility = Visibility.Collapsed
            };
            step2Host.Children.Add(second);
            Grid.SetRow(step2Host, 2);
            root.Children.Add(step2Host);
            stepPanels[1] = second;
            var rentalWorkspace = new Grid();
            rentalWorkspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            rentalWorkspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rentalWorkspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(245) });

            // Vänster: kategorier, utan onödiga extra fält.
            var categoryCard = Card("Kategorier", "");
            categoryCard.Margin = new Thickness(0, 0, 10, 0);
            var categoryBody = (StackPanel)categoryCard.Child;
            // Ingen undertitel här: använd platsen för själva kategorierna.
            categoryBody.Children.RemoveAt(1);
            // Kategorilista som i den valda designskissen.
            categoryList.Height = double.NaN;
            categoryList.MinHeight = 0;
            categoryList.BorderThickness = new Thickness(0);
            categoryList.FontSize = 13;
            categoryList.Background = Brushes.White;
            categoryList.ItemContainerStyle = new Style(typeof(ListBoxItem));
            categoryList.ItemContainerStyle.Setters.Add(new Setter(ListBoxItem.PaddingProperty, new Thickness(10, 12, 8, 12)));
            categoryList.ItemContainerStyle.Setters.Add(new Setter(ListBoxItem.MarginProperty, new Thickness(0, 2, 0, 2)));
            categoryList.ItemContainerStyle.Setters.Add(new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            categoryBody.Children.Add(categoryList);
            // Ingen extra hjälptext under listan: kategorierna får ytan.
            rentalWorkspace.Children.Add(categoryCard);

            // Mitten: sökning och utrustningsregister.
            var chooseCard = Card("Välj utrustning", "Klicka på ett exemplar för att lägga till det direkt.");
            chooseCard.Margin = new Thickness(0, 0, 10, 0);
            var chooseBody = (StackPanel)chooseCard.Child;
            chooseBody.Children.Add(Label("SÖK I ALLA KATEGORIER: NUMMER, TYP, STORLEK ELLER MODELL"));
            SetupTextBox(equipmentSearch, "Sök bland all utrustning...");
            chooseBody.Children.Add(equipmentSearch);
            hint.Foreground = Muted;
            hint.FontSize = 11;
            hint.Margin = new Thickness(0, 10, 0, 8);
            chooseBody.Children.Add(hint);
            ConfigureGrid(equipmentGrid, 260);
            equipmentGrid.Height = double.NaN;
            equipmentGrid.MinHeight = 0;
            equipmentGrid.SelectionMode = DataGridSelectionMode.Single;
            equipmentGrid.Columns.Add(Column("Ex.nr", "ItemNumber", 1.0));
            equipmentGrid.Columns.Add(Column("Storlek / modell", "DisplaySpecification", 1.1));
            equipmentGrid.Columns.Add(Column("Märke / modell", "BrandModel", 1.6));
            chooseBody.Children.Add(equipmentGrid);
            // En klickning väljer och lägger till utan separat knapp.
            // Uppskjutet till efter WPF:s SelectionChanged för säker ItemsSource-uppdatering.
            equipmentGrid.SelectionChanged += (sender, args) =>
            {
                if (busy || refreshingEquipment || args.AddedItems.Count == 0) return;
                var chosen = args.AddedItems.OfType<EquipmentOption>().FirstOrDefault();
                if (chosen == null) return;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (busy || basket.ContainsKey(chosen.Id)) return;
                    basket[chosen.Id] = chosen;
                    InvalidateQuote();
                    UpdateBasket();
                    FilterEquipment();
                }), System.Windows.Threading.DispatcherPriority.Background);
            };
            Grid.SetColumn(chooseCard, 1);
            rentalWorkspace.Children.Add(chooseCard);

            // Höger: vald utrustning – står kvar när kategorin ändras.
            var cartCard = Card("Valda artiklar", "Din uthyrningslista");
            cartCard.Margin = new Thickness(0);
            var cartBody = (StackPanel)cartCard.Child;
            basketCount.FontSize = 12;
            basketCount.Foreground = Blue;
            basketCount.FontWeight = FontWeights.SemiBold;
            cartBody.Children.Add(basketCount);
            ConfigureGrid(basketGrid, 260);
            basketGrid.Height = double.NaN;
            basketGrid.MinHeight = 0;
            basketGrid.Margin = new Thickness(0, 12, 0, 0);
            basketGrid.SelectionMode = DataGridSelectionMode.Extended;
            basketGrid.Columns.Add(Column("Ex.nr", "ItemNumber", 0.9));
            basketGrid.Columns.Add(Column("Kategori", "Category", 1.45));
            basketGrid.Columns.Add(Column("Storlek / modell", "DisplaySpecification", 1.3));
            cartBody.Children.Add(basketGrid);
            removeButton.Content = "Ta bort markerade";
            StyleButton(removeButton, false);
            removeButton.Margin = new Thickness(0, 12, 0, 0);
            removeButton.Click += (s, e) => RemoveSelected();
            cartBody.Children.Add(removeButton);
            Grid.SetColumn(cartCard, 2);
            rentalWorkspace.Children.Add(cartCard);
            // Låt varje lista fylla resterande höjd inom sitt kort.
            StretchCardContent(categoryCard, categoryList);
            StretchCardContent(chooseCard, equipmentGrid);
            StretchCardContent(cartCard, basketGrid);
            rentalWorkspace.VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetRow(rentalWorkspace, 0);
            second.Children.Add(rentalWorkspace);
            var availabilityInfo = Small("Tillgänglighet för hyresperioden kontrolleras vid prisberäkning och sparande.", 0);
            availabilityInfo.Margin = new Thickness(0, 9, 0, 0);
            Grid.SetRow(availabilityInfo, 1);
            second.Children.Add(availabilityInfo);

            // STEG 3
            var third = new StackPanel { Visibility = Visibility.Collapsed };
            stepPanels[2] = third;
            var reviewCard = Card("Kontrollera uppgifterna", "Vi beräknar aktuellt pris och kontrollerar ledighet innan uthyrningen sparas.");
            var review = (StackPanel)reviewCard.Child;
            review.Children.Add(SummaryRow("Kund", summaryCustomer));
            review.Children.Add(SummaryRow("Hyresperiod", summaryPeriod));
            review.Children.Add(SummaryRow("Kopplad bokning", summaryBooking));
            review.Children.Add(SummaryRow("Utrustning", summaryEquipment));
            // Mindre vertikalt avstånd i granskningskortet.
            foreach (var element in review.Children.OfType<Grid>())
                element.Margin = new Thickness(0, 0, 0, 7);
            review.Children.Add(new TextBlock
            {
                Text = "VALDA UTRUSTNINGSEXEMPLAR",
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                Foreground = Muted,
                Margin = new Thickness(0, 3, 0, 6)
            });
            ConfigureGrid(summaryItemsGrid, 80);
            // Tabellen växer med valda rader, men scrollar internt vid många exemplar.
            summaryItemsGrid.MaxHeight = 266;
            summaryItemsGrid.Margin = new Thickness(0, 0, 0, 0);
            summaryItemsGrid.SelectionMode = DataGridSelectionMode.Single;
            summaryItemsGrid.IsHitTestVisible = false;
            summaryItemsGrid.Columns.Add(Column("Ex.nr", "ItemNumber", 0.8));
            summaryItemsGrid.Columns.Add(Column("Utrustning", "Category", 1.7));
            summaryItemsGrid.Columns.Add(Column("Storlek / modell", "DisplaySpecification", 1.3));
            summaryItemsGrid.Columns.Add(Column("Pris före rabatt", "PriceText", 1.25));
            review.Children.Add(summaryItemsGrid);
            review.Children.Add(new Border { Height = 1, Background = BorderColor, Margin = new Thickness(0, 10, 0, 9) });
            summaryPrice.FontSize = 23;
            summaryPrice.FontWeight = FontWeights.Bold;
            summaryPrice.Foreground = Navy;
            var priceRow = SummaryRow("Pris före eventuell kundrabatt", summaryPrice);
            if (priceRow is FrameworkElement priceElement)
                priceElement.Margin = new Thickness(0, 0, 0, 4);
            review.Children.Add(priceRow);
            // Kommentar ligger i samma kort direkt under priset – ingen separat lång sektion.
            review.Children.Add(new TextBlock
            {
                Text = "KOMMENTAR (FRIVILLIGT)",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = Muted,
                Margin = new Thickness(0, 11, 0, 6)
            });
            SetupTextBox(commentBox, "Intern kommentar till uthyrningen");
            commentBox.Height = 48;
            commentBox.TextWrapping = TextWrapping.Wrap;
            commentBox.AcceptsReturn = true;
            commentBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            review.Children.Add(commentBox);
            // Kort men viktig upplysning om boendebokning och betalning.
            review.Children.Add(Small("Boendets pris ändras inte. Ingen betalning registreras automatiskt.", 8));
            third.Children.Add(reviewCard);
            stack.Children.Add(third);

            // Fast sidfot, så knapparna alltid syns.
            var footer = new Border { Background = Brushes.White, BorderBrush = BorderColor, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(28, 13, 28, 13) };
            var footGrid = new Grid();
            footGrid.ColumnDefinitions.Add(new ColumnDefinition());
            footGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var footLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stepText.FontWeight = FontWeights.SemiBold;
            stepText.FontSize = 12;
            stepText.Foreground = Ink;
            footLeft.Children.Add(stepText);
            statusText.FontSize = 11;
            statusText.Foreground = Muted;
            statusText.TextWrapping = TextWrapping.Wrap;
            footLeft.Children.Add(statusText);
            footGrid.Children.Add(footLeft);
            var nav = new StackPanel { Orientation = Orientation.Horizontal };
            backButton.Content = "←  Tillbaka";
            StyleButton(backButton, false);
            backButton.Click += (s, e) => ShowStep(step - 1);
            nav.Children.Add(backButton);
            nextButton.Content = "Nästa steg  →";
            StyleButton(nextButton, true);
            nextButton.Margin = new Thickness(10, 0, 0, 0);
            nextButton.Click += async (s, e) => await NextAsync();
            nav.Children.Add(nextButton);
            saveButton.Content = "✓  Spara uthyrning";
            StyleButton(saveButton, true);
            saveButton.Margin = new Thickness(10, 0, 0, 0);
            saveButton.Click += async (s, e) => await SaveAsync();
            nav.Children.Add(saveButton);
            Grid.SetColumn(nav, 1);
            footGrid.Children.Add(nav);
            footer.Child = footGrid;
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            customerSearch.TextChanged += (s, e) =>
            {
                if (suppressCustomerSearch) return;
                // Om personalen skriver ett nytt sökord gäller inte längre det gamla kundvalet.
                if (customerBox.SelectedItem is CustomerOption selected &&
                    !string.Equals(customerSearch.Text.Trim(), selected.Name, StringComparison.OrdinalIgnoreCase))
                {
                    customerBox.SelectedItem = null;
                }
                FilterCustomers();
            };
            customerSearch.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    customerResults.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && customerResults.Items.Count > 0)
                {
                    SelectCustomer((CustomerOption)customerResults.Items[0]);
                    e.Handled = true;
                }
            };
            customerResults.SelectionChanged += (s, e) =>
            {
                if (selectingSearchResult || customerResults.SelectedItem is not CustomerOption chosen) return;
                SelectCustomer(chosen);
            };
            customerBox.SelectionChanged += async (s, e) =>
            {
                if (updatingCustomerChoices) return;
                int? id = (customerBox.SelectedItem as CustomerOption)?.Id;
                if (id == selectedCustomerId) return;
                selectedCustomerId = id;
                InvalidateQuote();
                await LoadBookingsAsync();
            };
            newCustomerButton.Click += (s, e) => OpenNewCustomerDialog();
            createCustomerButton.Click += async (s, e) => await CreateCustomerAsync();
            newCustomerType.SelectionChanged += (s, e) =>
            {
                bool company = newCustomerType.SelectedIndex == 1;
                newCustomerOrg.Visibility = company ? Visibility.Visible : Visibility.Collapsed;
                newCustomerOrgLabel.Visibility = company ? Visibility.Visible : Visibility.Collapsed;
            };
            fromPicker.SelectedDateChanged += (s, e) => InvalidateQuote();
            toPicker.SelectedDateChanged += (s, e) => InvalidateQuote();
            categoryBox.SelectionChanged += (s, e) => FilterEquipment();
            categoryList.SelectionChanged += (s, e) =>
            {
                if (categoryList.SelectedItem is string name)
                    categoryBox.SelectedItem = name;
            };
            equipmentSearch.TextChanged += (s, e) => FilterEquipment();
            // Ett enkelklick på raden lägger redan till exemplaret.
            UpdateBasket();
            ShowStep(0);
        }

        private void ShowStep(int nextStep)
        {
            if (nextStep < 0 || nextStep > 2) return;
            step = nextStep;
            for (int i = 0; i < 3; i++)
            {
                stepPanels[i].Visibility = i == step ? Visibility.Visible : Visibility.Collapsed;
                stepPills[i].Background = i == step ? Blue : (i < step ? Brush("#E9F4ED") : Brush("#F1F5F9"));
                ((TextBlock)stepPills[i].Child).Foreground = i == step ? Brushes.White : (i < step ? Brush("#166534") : Muted);
            }
            backButton.Visibility = step == 0 ? Visibility.Collapsed : Visibility.Visible;
            nextButton.Visibility = step == 2 ? Visibility.Collapsed : Visibility.Visible;
            saveButton.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
            stepText.Text = $"Steg {step + 1} av 3";
            statusText.Text = step == 0 ? "Välj kund och datum" : step == 1 ? "Lägg till utrustning i listan" : "Bekräfta priset och spara";
            if (step == 2) UpdateSummary();
            SetBusy(busy);
            if (mainScroll != null) mainScroll.Visibility = step == 1 ? Visibility.Collapsed : Visibility.Visible;
            if (step2Host != null) step2Host.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            // Undvik att nästa steg öppnas vid samma scrollposition som föregående steg.
            mainScroll?.ScrollToTop();
        }

        // Byt StackPanel inuti kortet till en Grid. Rubriker och knappar behåller
        // sin höjd medan listan får återstående utrymme (Star).
        private static void StretchCardContent(Border card, FrameworkElement list)
        {
            if (card.Child is not StackPanel original) return;
            var children = original.Children.Cast<UIElement>().ToList();
            original.Children.Clear();
            var layout = new Grid();
            for (int i = 0; i < children.Count; i++)
            {
                bool isList = ReferenceEquals(children[i], list);
                layout.RowDefinitions.Add(new RowDefinition
                {
                    Height = isList ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
                });
                Grid.SetRow(children[i], i);
                layout.Children.Add(children[i]);
            }
            card.Child = layout;
        }

        private async Task NextAsync()
        {
            if (busy) return;
            if (step == 0)
            {
                if (customerBox.SelectedItem is not CustomerOption)
                {
                    MessageBox.Show("Välj först en kund.", "Ny uthyrning", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (!ValidateDates()) return;
                ShowStep(1);
                return;
            }
            if (step == 1)
            {
                if (basket.Count == 0)
                {
                    MessageBox.Show("Lägg till minst ett utrustningsexemplar.", "Ny uthyrning", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                ShowStep(2);
                await QuoteAsync();
            }
        }

        private bool ValidateDates()
        {
            if (!fromPicker.SelectedDate.HasValue || !toPicker.SelectedDate.HasValue)
            {
                MessageBox.Show("Välj både hämtningsdatum och återlämningsdatum.", "Ny uthyrning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            int days = (toPicker.SelectedDate.Value.Date - fromPicker.SelectedDate.Value.Date).Days;
            if (days < 1)
            {
                MessageBox.Show("Återlämningsdatum måste vara senare än hämtningsdatum. Återlämningsdagen räknas inte som hyrdag.", "Ny uthyrning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private async Task LoadAsync()
        {
            try
            {
                SetBusy(true);
                statusText.Text = "Läser in kunder och utrustning ...";
                // Hämtar kunder, ledig utrustning och kategorier via servicen (vyn känner inte till databasen).
                var customerData = (await rentalLookupService.GetCustomersAsync())
                    .Select(c => new CustomerOption { Id = c.Id, Name = c.Name, Phone = c.Phone })
                    .ToList();
                var rows = await rentalLookupService.GetAvailableEquipmentAsync();
                var typeNames = await rentalLookupService.GetEquipmentTypeNamesAsync();

                customers.Clear();
                customers.AddRange(customerData);
                equipment.Clear();
                foreach (var row in rows)
                {
                    // Bara exemplar med känd kategori och en prisregel visas
                    if (!string.IsNullOrEmpty(row.Category) && ProductCodeFor(row.Category, row.Brand, row.Model) != null)
                    {
                        equipment.Add(new EquipmentOption
                        {
                            Id = row.Id,
                            ItemNumber = row.ItemNumber,
                            Category = row.Category,
                            Size = row.Size,
                            Brand = row.Brand,
                            Model = row.Model
                        });
                    }
                }
                var availableCategories = equipment.Select(e => e.Category).Distinct().OrderBy(c => c).ToList();
                // Visa skoterkategorin även om ingen skoter ännu har verifierad modell.
                // Ett tomt val visar att modelluppgifter behöver registreras först.
                if (typeNames.Contains("Skoter") && !availableCategories.Contains("Skoter"))
                    availableCategories.Add("Skoter");
                availableCategories = availableCategories.OrderBy(c => c).ToList();
                categoryBox.ItemsSource = availableCategories;
                categoryList.ItemsSource = availableCategories;
                updatingCustomerChoices = true;
                try { customerBox.ItemsSource = customers.OrderBy(c => c.Name).ToList(); }
                finally { updatingCustomerChoices = false; }
                FilterCustomers();
                if (categoryBox.Items.Count > 0)
                {
                    categoryBox.SelectedIndex = 0;
                    categoryList.SelectedIndex = 0;
                }
                statusText.Text = "Välj kund och datum";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Formuläret kunde inte laddas.\n\n" + ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Error);
                statusText.Text = "Kunde inte läsa in uppgifter";
            }
            finally { SetBusy(false); }
        }

        private void FilterCustomers()
        {
            string search = customerSearch.Text.Trim();
            var matches = search.Length == 0 ? new List<CustomerOption>() : customers
                .Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    c.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (c.Phone ?? "").Contains(search, StringComparison.OrdinalIgnoreCase))
                .Take(30).ToList();

            selectingSearchResult = true;
            try
            {
                customerResults.ItemsSource = matches;
                customerResults.SelectedItem = null;
            }
            finally { selectingSearchResult = false; }
            customerResults.Visibility = matches.Count > 0 && search.Length > 0
                ? Visibility.Visible : Visibility.Collapsed;

            if (customerBox.SelectedItem is CustomerOption chosen)
            {
                customerHint.Text = $"Vald kund: {chosen.Name} (#{chosen.Id})";
                customerHint.Foreground = Brush("#166534");
            }
            else if (search.Length == 0)
            {
                customerHint.Text = "Skriv namn, telefon eller kundnummer. Välj sedan en träff.";
                customerHint.Foreground = Muted;
            }
            else if (matches.Count == 0)
            {
                customerHint.Text = "Ingen matchning. Kontrollera stavningen eller välj + Ny kund.";
                customerHint.Foreground = Brush("#B45309");
            }
            else
            {
                customerHint.Text = $"{matches.Count} träffar visas. Klicka på rätt kund.";
                customerHint.Foreground = Muted;
            }
        }

        private void SelectCustomer(CustomerOption chosen)
        {
            suppressCustomerSearch = true;
            try { customerSearch.Text = chosen.Name; }
            finally { suppressCustomerSearch = false; }
            customerResults.Visibility = Visibility.Collapsed;
            selectingSearchResult = true;
            try { customerResults.SelectedItem = null; }
            finally { selectingSearchResult = false; }
            customerBox.SelectedItem = customers.FirstOrDefault(c => c.Id == chosen.Id);
            customerHint.Text = $"Vald kund: {chosen.Name} (#{chosen.Id})";
            customerHint.Foreground = Brush("#166534");
            // Kundformuläret ligger i en separat dialog, aldrig inuti kundkortet.
            // Behåll fokus där användaren arbetar; inga automatiska ComboBox-popupfönster.
        }

        private void BuildNewCustomerForm()
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = "Registrera kund",
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink,
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 12)
            });
            content.Children.Add(Label("KUNDTYP"));
            SetupCombo(newCustomerType);
            newCustomerType.Items.Add("Privatkund");
            newCustomerType.Items.Add("Företagskund");
            newCustomerType.SelectedIndex = 0;
            content.Children.Add(newCustomerType);
            content.Children.Add(Label("NAMN / FÖRETAGSNAMN", 10));
            SetupTextBox(newCustomerName, "Fullständigt namn / företagsnamn");
            content.Children.Add(newCustomerName);
            content.Children.Add(Label("TELEFON", 10));
            SetupTextBox(newCustomerPhone, "Telefonnummer");
            content.Children.Add(newCustomerPhone);
            content.Children.Add(Label("E-POST (FRIVILLIG)", 10));
            SetupTextBox(newCustomerEmail, "E-postadress");
            content.Children.Add(newCustomerEmail);
            content.Children.Add(Label("ADRESS (FRIVILLIG)", 10));
            SetupTextBox(newCustomerAddress, "Adress");
            content.Children.Add(newCustomerAddress);
            newCustomerOrgLabel.Text = "ORGANISATIONSNUMMER";
            newCustomerOrgLabel.FontSize = 10;
            newCustomerOrgLabel.FontWeight = FontWeights.SemiBold;
            newCustomerOrgLabel.Foreground = Muted;
            newCustomerOrgLabel.Margin = new Thickness(0, 10, 0, 7);
            newCustomerOrgLabel.Visibility = Visibility.Collapsed;
            content.Children.Add(newCustomerOrgLabel);
            SetupTextBox(newCustomerOrg, "Organisationsnummer");
            newCustomerOrg.Visibility = Visibility.Collapsed;
            content.Children.Add(newCustomerOrg);
            content.Children.Add(Small("Företagskunder registreras utan godkänd kredit eller rabatt. Godkännande sker i kundregistret.", 10));
            createCustomerButton.Content = "Registrera och välj kund";
            StyleButton(createCustomerButton, true);
            createCustomerButton.Margin = new Thickness(0, 14, 0, 0);
            content.Children.Add(createCustomerButton);
            newCustomerPanel.Child = content;
            newCustomerPanel.BorderBrush = BorderColor;
            newCustomerPanel.BorderThickness = new Thickness(1);
            newCustomerPanel.Background = Brush("#F8FBFE");
            newCustomerPanel.CornerRadius = new CornerRadius(10);
            newCustomerPanel.Padding = new Thickness(12);
            newCustomerPanel.Margin = new Thickness(0, 12, 0, 0);
            newCustomerPanel.Visibility = Visibility.Visible;
        }

        private void OpenNewCustomerDialog()
        {
            if (busy || newCustomerDialog != null) return;
            customerResults.Visibility = Visibility.Collapsed;
            newCustomerType.SelectedIndex = 0;
            newCustomerName.Clear();
            newCustomerPhone.Clear();
            newCustomerEmail.Clear();
            newCustomerAddress.Clear();
            newCustomerOrg.Clear();

            var dialog = new Window
            {
                Title = "Registrera ny kund – Ski-Center",
                Width = 560,
                Height = 670,
                MinWidth = 450,
                MinHeight = 500,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResize,
                Background = BackgroundColor,
                ShowInTaskbar = false
            };
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            var layout = new DockPanel();
            var header = new Border { Background = Navy, Padding = new Thickness(24, 16, 24, 16) };
            header.Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = "Ny kund", FontWeight = FontWeights.Bold, FontSize = 21, Foreground = Brushes.White },
                    new TextBlock { Text = "Registrera kunden utan att lämna uthyrningen.", FontSize = 12, Foreground = Brush("#E2EDF8"), Margin = new Thickness(0, 4, 0, 0) }
                }
            };
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);
            var footer = new Border { Background = Brushes.White, BorderBrush = BorderColor, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 12, 20, 12) };
            var cancel = MakeButton("Avbryt", false);
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Click += (s, e) => dialog.Close();
            footer.Child = cancel;
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            newCustomerPanel.Margin = new Thickness(20);
            scroll.Content = newCustomerPanel;
            layout.Children.Add(scroll);
            dialog.Content = layout;
            newCustomerDialog = dialog;
            dialog.Closed += (s, e) =>
            {
                scroll.Content = null; // tillåter samma formulär att användas nästa gång
                newCustomerDialog = null;
            };
            dialog.Loaded += (s, e) => newCustomerName.Focus();
            dialog.ShowDialog();
        }

        private async Task CreateCustomerAsync()
        {
            if (busy) return;
            string name = newCustomerName.Text.Trim();
            string phone = newCustomerPhone.Text.Trim();
            string email = newCustomerEmail.Text.Trim();
            string org = newCustomerOrg.Text.Trim();
            bool company = newCustomerType.SelectedIndex == 1;
            if (name.Length < 2 || string.IsNullOrWhiteSpace(phone) ||
                (company && string.IsNullOrWhiteSpace(org)) ||
                (email.Length > 0 && (!email.Contains('@') || !email.Split('@').Last().Contains('.'))))
            {
                MessageBox.Show("Ange namn och telefon. Företag behöver organisationsnummer. Kontrollera även e-postadressen.",
                    "Kontrollera kunduppgifter", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            createCustomerButton.IsEnabled = false;
            try
            {
                // Varning vid möjliga dubbletter innan något sparas (kontrollen görs av servicen).
                var duplicates = await rentalLookupService.FindPossibleDuplicateCustomersAsync(phone, email, company, org);
                if (duplicates.Count > 0)
                {
                    string names = string.Join(", ", duplicates);
                    if (MessageBox.Show("Möjlig kunddubblett hittades: " + names +
                        "\n\nVill du ändå skapa en ny kund?", "Möjlig dubblett", MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                }
                var customer = new Customer
                {
                    CustomerType = company ? "Företagskund" : "Privatkund",
                    Name = name,
                    Phone = phone,
                    Email = email,
                    Address = newCustomerAddress.Text.Trim(),
                    OrganizationNumber = company ? org : null,
                    Discount = 0,
                    CreditLimit = 0,
                    IsApproved = !company,
                    Comment = company ? "Ny företagskund – inväntar godkännande." : ""
                };
                await new CustomerService().AddCustomerAsync(customer); // sparas via servicen, inte repositoryt
                var option = new CustomerOption { Id = customer.CustomerId, Name = customer.Name, Phone = customer.Phone };
                customers.Add(option);
                updatingCustomerChoices = true;
                try { customerBox.ItemsSource = customers.OrderBy(c => c.Name).ToList(); }
                finally { updatingCustomerChoices = false; }
                SelectCustomer(option);
                newCustomerDialog?.Close();
                customerHint.Text = company
                    ? $"Företagskunden {name} är registrerad men ännu inte godkänd."
                    : $"Kunden {name} är registrerad och vald.";
                customerHint.Foreground = company ? Brush("#B45309") : Brush("#166534");
                MessageBox.Show(company ? "Företagskunden har registrerats. Kredit och rabatt kräver godkännande i kundregistret." :
                    "Kunden har registrerats och valts för uthyrningen.", "Kund registrerad",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kunden kunde inte sparas.\n\n" + ex.Message, "Skidshop",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { createCustomerButton.IsEnabled = true; }
        }

        private async Task LoadBookingsAsync()
        {
            int request = ++bookingRequest;
            bookingBox.ItemsSource = null;
            bookingDetails.Text = "";
            bookingDetails.Visibility = Visibility.Collapsed;
            InvalidateQuote();
            if (customerBox.SelectedItem is not CustomerOption customer) return;
            bookingDetails.Text = "";
            try
            {
                // Hämtar kundens bokningar via servicen (vyn känner inte till databasen).
                var results = (await rentalLookupService.GetUpcomingBookingsForCustomerAsync(customer.Id))
                    .Select(b => new BookingOption
                    {
                        Id = b.Id,
                        Number = b.Number,
                        AccommodationType = b.AccommodationType,
                        AccommodationNumber = b.AccommodationNumber,
                        CheckIn = b.CheckIn,
                        CheckOut = b.CheckOut,
                        Status = b.Status,
                        Guests = b.Guests
                    })
                    .ToList();
                if (request != bookingRequest || (customerBox.SelectedItem as CustomerOption)?.Id != customer.Id) return;
                bookings.Clear();
                bookings.Add(new BookingOption { Id = 0, Number = "Ingen – fristående uthyrning" });
                bookings.AddRange(results);
                bookingBox.ItemsSource = bookings.ToList();
                bookingBox.SelectedIndex = 0;
                UpdateBookingDetails();
            }
            catch (Exception ex)
            {
                if (request == bookingRequest)
                    MessageBox.Show("Bokningar kunde inte hämtas.\n" + ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void UpdateBookingDetails()
        {
            if (bookingBox.SelectedItem is not BookingOption option || option.Id == 0)
            {
                bookingDetails.Visibility = Visibility.Collapsed;
                bookingDetails.Text = "";
                return;
            }

            string accommodation = string.Join(" ", new[] { option.AccommodationType, option.AccommodationNumber }
                .Where(text => !string.IsNullOrWhiteSpace(text)));
            if (string.IsNullOrWhiteSpace(accommodation)) accommodation = "Boende ej specificerat";
            bookingDetails.Text = $"{accommodation}  •  {option.CheckIn:dd MMM yyyy} – {option.CheckOut:dd MMM yyyy}\n" +
                $"{option.Status}  •  {option.Guests} gäster";
            bookingDetails.Visibility = Visibility.Visible;
        }

        // Boendets period är ett förslag, inte ett tvingande hyresintervall.
        // Längre uthyrningar prissätts av RentalService som 5-dagarsblock + resterande dagar.
        private void ApplyBookingPeriodSuggestion()
        {
            if (bookingBox.SelectedItem is not BookingOption option || option.Id == 0)
            {
                rentalPeriodHint.Text = "Fristående uthyrning: välj hämtnings- och återlämningsdatum.";
                return;
            }
            DateTime checkIn = option.CheckIn.Date;
            DateTime checkOut = option.CheckOut.Date;
            if (checkOut <= checkIn)
            {
                rentalPeriodHint.Text = "Bokningen saknar giltiga vistelsedatum. Ange hyresperiod manuellt.";
                return;
            }

            DateTime suggestionStart = checkIn < DateTime.Today ? DateTime.Today : checkIn;
            if (suggestionStart >= checkOut)
            {
                rentalPeriodHint.Text = "Bokningen är avslutad. Ange en giltig hyresperiod manuellt.";
                return;
            }
            DateTime suggestionEnd = checkOut;
            fromPicker.SelectedDate = suggestionStart;
            toPicker.SelectedDate = suggestionEnd;
            rentalPeriodHint.Text = "Datumen är föreslagna utifrån boendet. Du kan ändra dem om kunden hyr kortare tid eller hämtar utrustningen tidigare. Vid längre uthyrning kombineras priser för femdagarsblock och återstående dagar.";
        }

        private void FilterEquipment()
        {
            string search = equipmentSearch.Text.Trim();
            bool globalSearch = !string.IsNullOrWhiteSpace(search);
            string? category = categoryBox.SelectedItem as string;

            // Utan söktext används vald kategori som tidigare.
            // Med söktext letar vi i SAMTLIGA kategorier.
            var filtered = equipment
                .Where(e => !basket.ContainsKey(e.Id) &&
                    (globalSearch
                        ? e.ItemNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                          e.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                          (e.Size ?? "").Contains(search, StringComparison.OrdinalIgnoreCase) ||
                          (e.Brand ?? "").Contains(search, StringComparison.OrdinalIgnoreCase) ||
                          (e.Model ?? "").Contains(search, StringComparison.OrdinalIgnoreCase)
                        : category != null && e.Category == category))
                // Vid fri sökning kommer den mest relevanta träffen först.
                // Exempel: S10 före AS10, AS100 och LS107.
                .OrderBy(e => globalSearch ? EquipmentSearchRank(e, search) : 0)
                .ThenBy(e => e.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.ItemNumber, StringComparer.OrdinalIgnoreCase)
                .ToList();

            refreshingEquipment = true;
            try { equipmentGrid.ItemsSource = filtered; }
            finally { refreshingEquipment = false; }

            if (globalSearch)
                hint.Text = $"{filtered.Count:N0} träffar i alla kategorier · Klicka för att lägga till.";
            else if (category == "Skoter" && filtered.Count == 0)
                hint.Text = "Inga prissättningsbara skotrar. Registrera först rätt märke och modell för exemplaren (Lynx 50 eller Yamaha Viking).";
            else
                hint.Text = $"{filtered.Count:N0} exemplar visas · Klicka för att lägga till.";
        }

        // Prioritera exakt exemplarnummer, sedan prefix och sist delsträng.
        // Används endast när personalen skriver en söktext.
        private static int EquipmentSearchRank(EquipmentOption item, string search)
        {
            if (item.ItemNumber.Equals(search, StringComparison.OrdinalIgnoreCase)) return 0;
            if (item.ItemNumber.StartsWith(search, StringComparison.OrdinalIgnoreCase)) return 1;
            if (item.ItemNumber.Contains(search, StringComparison.OrdinalIgnoreCase)) return 2;
            if (item.Category.Equals(search, StringComparison.OrdinalIgnoreCase)) return 3;
            if ((item.Brand ?? "").Equals(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Model ?? "").Equals(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Size ?? "").Equals(search, StringComparison.OrdinalIgnoreCase)) return 4;
            if (item.Category.StartsWith(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Brand ?? "").StartsWith(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Model ?? "").StartsWith(search, StringComparison.OrdinalIgnoreCase) ||
                (item.Size ?? "").StartsWith(search, StringComparison.OrdinalIgnoreCase)) return 5;
            return 6;
        }

        private void AddSelected()
        {
            if (busy) return;
            var selected = equipmentGrid.SelectedItems.OfType<EquipmentOption>().ToList();
            foreach (var item in selected) basket[item.Id] = item;
            if (selected.Count == 0) return;
            InvalidateQuote();
            UpdateBasket();
            FilterEquipment();
        }

        private void RemoveSelected()
        {
            if (busy) return;
            var selected = basketGrid.SelectedItems.OfType<EquipmentOption>().ToList();
            foreach (var item in selected) basket.Remove(item.Id);
            if (selected.Count == 0) return;
            InvalidateQuote();
            UpdateBasket();
            FilterEquipment();
        }

        private void UpdateBasket()
        {
            basketGrid.ItemsSource = basket.Values.OrderBy(e => e.Category).ThenBy(e => e.ItemNumber).ToList();
            basketCount.Text = $"{basket.Count} valda exemplar";
        }

        // Skotrar får bara bli uthyrningsbara när den fysiska modellen är verifierad.
        // Modelluppgiften får inte gissas från exemplarnumret.
        private static string? ProductCodeFor(string category, string? brand, string? model)
        {
            if (category == "Skoter")
            {
                string manufacturer = (brand ?? "").Trim();
                string variant = (model ?? "").Trim();
                if (manufacturer.Equals("Lynx", StringComparison.OrdinalIgnoreCase) &&
                    variant.Equals("50", StringComparison.OrdinalIgnoreCase))
                    return "SNOWMOBILE_LYNX_50";
                if (manufacturer.Equals("Yamaha", StringComparison.OrdinalIgnoreCase) &&
                    variant.Equals("Viking", StringComparison.OrdinalIgnoreCase))
                    return "SNOWMOBILE_YAMAHA_VIKING";
                return null;
            }
            return category switch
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
        }

        private List<RentalService.RentalSelection> GetSelections()
        {
            return basket.Values.Select(item => new RentalService.RentalSelection
            {
                EquipmentItemId = item.Id,
                ProductCode = ProductCodeFor(item.Category, item.Brand, item.Model) ?? throw new InvalidOperationException("Utrustningstypen saknar prisregel: " + item.Category)
            }).ToList();
        }

        private void InvalidateQuote()
        {
            revision++;
            quotedPrice = null;
            quotedRevision = -1;
            quotedItemPrices.Clear();
            summaryPrice.Text = "Ej beräknat";
        }

        private void UpdateSummary()
        {
            summaryCustomer.Text = customerBox.SelectedItem is CustomerOption c ? $"{c.Name} (#{c.Id})" : "Ingen kund";
            summaryBooking.Text = bookingBox.SelectedItem is BookingOption b && b.Id != 0 ? b.Number : "Fristående uthyrning";
            summaryPeriod.Text = fromPicker.SelectedDate.HasValue && toPicker.SelectedDate.HasValue
                ? $"{fromPicker.SelectedDate.Value:yyyy-MM-dd} – {toPicker.SelectedDate.Value:yyyy-MM-dd}"
                : "Välj datum";
            summaryEquipment.Text = $"{basket.Count} valda exemplar";
            // Header 40 px + 37 px per rad; inga tomma tabellrader vid få exemplar.
            // Max 6 rader visas samtidigt; vid fler används tabellens interna scroll.
            int shownRows = Math.Min(Math.Max(basket.Count, 1), 6);
            summaryItemsGrid.Height = 42 + shownRows * 37;
            summaryItemsGrid.ItemsSource = basket.Values
                .OrderBy(e => e.Category).ThenBy(e => e.ItemNumber)
                .Select(e => new ReviewEquipmentRow
                {
                    ItemNumber = e.ItemNumber,
                    Category = e.Category,
                    DisplaySpecification = e.DisplaySpecification,
                    PriceText = quotedRevision == revision && quotedItemPrices.TryGetValue(e.Id, out decimal price)
                        ? $"{price:N2} kr" : "Beräknas ..."
                }).ToList();
            summaryPrice.Text = quotedPrice.HasValue && quotedRevision == revision ? $"{quotedPrice.Value:N2} kr" : "Beräknas ...";
        }

        private async Task QuoteAsync()
        {
            if (busy || !ValidateDates() || basket.Count == 0) return;
            int current = revision;
            try
            {
                SetBusy(true);
                statusText.Text = "Kontrollerar ledighet och beräknar pris ...";
                var prices = await rentalService.QuoteAsync(fromPicker.SelectedDate!.Value, toPicker.SelectedDate!.Value, GetSelections());
                if (current != revision) return;
                quotedItemPrices.Clear();
                foreach (var price in prices)
                    quotedItemPrices[price.EquipmentItemId] = price.UnitPrice;
                quotedPrice = prices.Sum(p => p.UnitPrice);
                quotedRevision = current;
                statusText.Text = "Pris och tillgänglighet kontrollerade. Spara när du är klar.";
            }
            catch (Exception ex)
            {
                quotedPrice = null;
                quotedRevision = -1;
                quotedItemPrices.Clear();
                statusText.Text = "Pris eller ledighet kunde inte bekräftas";
                MessageBox.Show(ex.Message, "Pris och tillgänglighet", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                UpdateSummary();
                SetBusy(false);
            }
        }

        private async Task SaveAsync()
        {
            if (busy) return;
            if (customerBox.SelectedItem is not CustomerOption customer)
            {
                MessageBox.Show("Välj en kund.", "Ny uthyrning", MessageBoxButton.OK, MessageBoxImage.Warning);
                ShowStep(0);
                return;
            }
            if (!ValidateDates()) { ShowStep(0); return; }
            if (basket.Count == 0) { ShowStep(1); return; }
            if (!quotedPrice.HasValue || quotedRevision != revision)
            {
                await QuoteAsync();
                if (!quotedPrice.HasValue || quotedRevision != revision) return;
            }
            int? bookingId = (bookingBox.SelectedItem as BookingOption)?.Id;
            if (bookingId == 0) bookingId = null;
            var confirmation = MessageBox.Show(
                $"Skapa uthyrning för {customer.Name}?\n\nAntal exemplar: {basket.Count}\nBeräknat pris före kundrabatt: {quotedPrice:N2} kr\n\nSlutligt pris och tillgänglighet kontrolleras vid sparandet.",
                "Bekräfta uthyrning", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirmation != MessageBoxResult.Yes) return;
            try
            {
                SetBusy(true);
                statusText.Text = "Sparar uthyrning ...";
                var rental = await rentalService.CreateRentalAsync(customer.Id, bookingId,
                    fromPicker.SelectedDate!.Value, toPicker.SelectedDate!.Value, GetSelections(), commentBox.Text);
                ShowRentalConfirmation(
                    customer.Name,
                    bookingBox.SelectedItem is BookingOption selectedBooking && selectedBooking.Id != 0
                        ? selectedBooking.Number : "Fristående uthyrning",
                    rental.RentalNumber,
                    fromPicker.SelectedDate!.Value,
                    toPicker.SelectedDate!.Value,
                    basket.Values.OrderBy(e => e.Category).ThenBy(e => e.ItemNumber).ToList(),
                    rental.TotalPrice,
                    rental.Status);
                RentalSaved?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                statusText.Text = "Uthyrningen kunde inte sparas";
                MessageBox.Show("Det gick inte att spara uthyrningen.\n\n" + ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { SetBusy(false); }
        }

        // Visas först när RentalService har sparat uthyrningen utan fel.
        // Endast presentation: ändrar inte uthyrning, betalning eller utrustningsstatus.
        private void ShowRentalConfirmation(
            string customerName, string bookingNumber, string rentalNumber,
            DateTime fromDate, DateTime toDate,
            List<EquipmentOption> items, decimal totalPrice, string rentalStatus)
        {
            var dialog = new Window
            {
                Title = "Uthyrningsbekräftelse – Ski-Center",
                Width = 620,
                Height = 650,
                MinWidth = 440,
                MinHeight = 440,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResize,
                Background = BackgroundColor,
                ShowInTaskbar = false
            };

            Window? owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            var root = new DockPanel { Margin = new Thickness(22) };
            dialog.Content = root;

            var closeButton = new Button
            {
                Content = "Klart – stäng bekräftelsen",
                HorizontalAlignment = HorizontalAlignment.Right,
                MinWidth = 210,
                Margin = new Thickness(0, 16, 0, 0)
            };
            StyleButton(closeButton, true);
            closeButton.Click += (_, _) => dialog.Close();
            DockPanel.SetDock(closeButton, Dock.Bottom);
            root.Children.Add(closeButton);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(scroll);
            var panel = new StackPanel();
            scroll.Content = panel;

            panel.Children.Add(new TextBlock
            {
                Text = "✓  Uthyrningen är registrerad",
                FontSize = 21,
                FontWeight = FontWeights.Bold,
                Foreground = Navy,
                Margin = new Thickness(0, 0, 0, 7)
            });
            panel.Children.Add(new TextBlock
            {
                Text = "Uppgifterna nedan har sparats i systemet.",
                FontSize = 13,
                Foreground = Muted,
                Margin = new Thickness(0, 0, 0, 16)
            });

            var card = new Border
            {
                Background = Brushes.White,
                BorderBrush = BorderColor,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(19)
            };
            panel.Children.Add(card);
            var details = new StackPanel();
            card.Child = details;

            AddConfirmationRow(details, "Kund", customerName);
            AddConfirmationRow(details, "Uthyrningsnummer", rentalNumber);
            AddConfirmationRow(details, "Boendebokning", bookingNumber);
            AddConfirmationRow(details, "Hyresperiod", $"{fromDate:yyyy-MM-dd} – {toDate:yyyy-MM-dd}");
            AddConfirmationRow(details, "Status", rentalStatus);

            details.Children.Add(new Separator { Margin = new Thickness(0, 13, 0, 13) });
            details.Children.Add(new TextBlock
            {
                Text = $"Utrustning ({items.Count} exemplar)",
                FontWeight = FontWeights.SemiBold,
                FontSize = 14,
                Foreground = Navy,
                Margin = new Thickness(0, 0, 0, 9)
            });

            foreach (EquipmentOption item in items)
            {
                details.Children.Add(new TextBlock
                {
                    Text = $"•  {item.ItemNumber}  –  {item.Category}  ({item.DisplaySpecification})",
                    FontSize = 13,
                    Foreground = Ink,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 7)
                });
            }

            details.Children.Add(new Separator { Margin = new Thickness(0, 12, 0, 12) });
            AddConfirmationRow(details, "Totalt pris", $"{totalPrice:N2} kr");

            dialog.ShowDialog();
        }

        private static void AddConfirmationRow(Panel panel, string title, string value)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var label = new TextBlock { Text = title, Foreground = Muted, FontSize = 12 };
            var content = new TextBlock
            {
                Text = value,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(content, 1);
            row.Children.Add(label);
            row.Children.Add(content);
            panel.Children.Add(row);
        }

        private void SetBusy(bool value)
        {
            busy = value;
            backButton.IsEnabled = !value;
            nextButton.IsEnabled = !value;
            saveButton.IsEnabled = !value;
            addButton.IsEnabled = !value;
            removeButton.IsEnabled = !value;
        }

        // Gemensamma UI-hjälpmetoder.
        private static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        private static Border Card(string title, string subtitle)
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = title, FontSize = 18, Foreground = Ink, FontWeight = FontWeights.SemiBold });
            body.Children.Add(new TextBlock { Text = subtitle, FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 5, 0, 17), TextWrapping = TextWrapping.Wrap });
            return new Border { Child = body, Background = Brushes.White, BorderBrush = BorderColor, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(22), Margin = new Thickness(0, 0, 0, 16) };
        }

        private static Grid Columns(int number)
        {
            var grid = new Grid();
            for (int i = 0; i < number; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            return grid;
        }

        private static TextBlock Label(string text, double top = 0) => new TextBlock
        {
            Text = text,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            Margin = new Thickness(0, top, 0, 7)
        };

        private static TextBlock Small(string text, double top = 0) => new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, top, 0, 0)
        };

        private static void SetupTextBox(TextBox text, string placeholder)
        {
            text.Height = 40;
            text.Padding = new Thickness(11, 8, 11, 8);
            text.FontSize = 12;
            text.BorderBrush = BorderColor;
            text.ToolTip = placeholder;
        }

        private static void SetupCombo(ComboBox combo)
        {
            combo.Height = 40;
            combo.Padding = new Thickness(8, 7, 8, 7);
            combo.FontSize = 12;
            combo.BorderBrush = BorderColor;
        }

        private static void ConfigureGrid(DataGrid grid, double height)
        {
            grid.AutoGenerateColumns = false;
            grid.IsReadOnly = true;
            grid.CanUserAddRows = false;
            grid.CanUserDeleteRows = false;
            grid.SelectionUnit = DataGridSelectionUnit.FullRow;
            grid.HeadersVisibility = DataGridHeadersVisibility.Column;
            grid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            grid.EnableRowVirtualization = true;
            grid.EnableColumnVirtualization = true;
            grid.Height = height;
            grid.RowHeight = 37;
            grid.ColumnHeaderHeight = 40;
            grid.BorderBrush = BorderColor;
            grid.Background = Brushes.White;
            grid.AlternatingRowBackground = Brush("#F8FAFC");
        }

        private static DataGridTextColumn Column(string header, string property, double width) => new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(property),
            Width = new DataGridLength(width, DataGridLengthUnitType.Star)
        };

        private static UIElement SummaryRow(string label, TextBlock value)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 13) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = label, Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            if (value.FontSize <= 0) value.FontSize = 12;
            value.Foreground = value.Foreground ?? Ink;
            value.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            return row;
        }

        private static Button MakeButton(string text, bool primary)
        {
            var button = new Button { Content = text };
            StyleButton(button, primary);
            return button;
        }

        private static void StyleButton(Button button, bool primary)
        {
            button.Height = 40;
            button.Padding = new Thickness(17, 8, 17, 8);
            button.FontSize = 12;
            button.FontWeight = FontWeights.SemiBold;
            button.Cursor = Cursors.Hand;
            button.BorderThickness = primary ? new Thickness(0) : new Thickness(1);
            button.BorderBrush = BorderColor;
            button.Background = primary ? Blue : Brushes.White;
            button.Foreground = primary ? Brushes.White : Blue;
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
            public string AccommodationType { get; set; } = "";
            public string AccommodationNumber { get; set; } = "";
            public DateTime CheckIn { get; set; }
            public DateTime CheckOut { get; set; }
            public string Status { get; set; } = "";
            public int Guests { get; set; }
            public override string ToString()
            {
                if (Id == 0) return "Ingen – fristående uthyrning";
                string accommodation = string.Join(" ", new[] { AccommodationType, AccommodationNumber }
                    .Where(text => !string.IsNullOrWhiteSpace(text)));
                if (accommodation.Length == 0) accommodation = "Boende ej angivet";
                return $"{Number}  ·  {accommodation}";
            }
        }

        private sealed class ReviewEquipmentRow
        {
            public string ItemNumber { get; set; } = "";
            public string Category { get; set; } = "";
            public string DisplaySpecification { get; set; } = "";
            public string PriceText { get; set; } = "";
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
            public string DisplaySpecification => Category == "Skoter"
                ? (BrandModel == "–" ? "Modell saknas" : BrandModel)
                : (string.IsNullOrWhiteSpace(Size) ? "Ej angiven" : Size!);
        }
    }
}