using SkiCenterSystem.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SkiCenterSystem.Views
{
    public partial class SkiShopView : UserControl
    {
        private const int PageSize = 50;
        private string selectedTab = "Equipment"; // Equipment, Rentals, Reservations, Active, DueToday, Late
        private string selectedCategory = "";
        private int currentPage;
        private int equipmentRequestId;
        private int rentalRequestId;
        private bool equipmentLoaded;
        private bool rentalsLoaded;
        private bool initialLoadStarted;
        private bool statsLoading;
        private readonly DispatcherTimer searchTimer;
        private readonly Button previousButton;
        private readonly Button nextButton;
        private readonly TextBlock pageText;
        private int totalMatchingEquipment;
        private bool suppressSearchEvent;
        private readonly Button manageRentalButton;
        private bool filtersInitializing = true;
        private bool cameFromAllCategories;
        private readonly SkiShopService skiShopService = new(); // vyn hämtar data via servicen

        public SkiShopView()
        {
            InitializeComponent();
            searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            searchTimer.Tick += async (s, e) =>
            {
                searchTimer.Stop();
                currentPage = 0;
                await LoadCurrentTabAsync();
            };

            previousButton = new Button { Content = "← Föregående", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0), Cursor = System.Windows.Input.Cursors.Hand };
            nextButton = new Button { Content = "Nästa →", Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand };
            pageText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray };
            previousButton.Click += async (s, e) => { if (currentPage > 0) { currentPage--; await LoadEquipmentPageAsync(); } };
            nextButton.Click += async (s, e) => { if ((currentPage + 1) * PageSize < totalMatchingEquipment) { currentPage++; await LoadEquipmentPageAsync(); } };

            var pagingPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            pagingPanel.Children.Add(previousButton);
            pagingPanel.Children.Add(pageText);
            pagingPanel.Children.Add(nextButton);
            // XAML har redan samma tabell och samma layout. Lägg bara till sidbyte nedanför den.
            if (EquipmentGrid.Parent is Panel parent)
            {
                int index = parent.Children.IndexOf(EquipmentGrid);
                parent.Children.Insert(index + 1, pagingPanel);
            }

            manageRentalButton = new Button
            {
                Content = "Hantera vald uthyrning →",
                Padding = new Thickness(15, 9, 15, 9),
                Background = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Margin = new Thickness(0, 10, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                Visibility = Visibility.Collapsed,
                IsEnabled = false
            };
            manageRentalButton.Click += ManageRental_Click;
            RentalsGrid.LoadingRow += (s, e) =>
            {
                if (e.Row.Item is RentalRow rentalRow)
                    e.Row.ToolTip = rentalRow.BookingType + " – " +
                        (rentalRow.BookingId.HasValue ? "På rummet möjligt vid utlämning." : "Endast direktbetalning; ingen boendebokning.");
            };
            RentalsGrid.SelectionChanged += (s, e) => UpdateManageButton();
            RentalsGrid.MouseDoubleClick += (s, e) =>
            {
                if (selectedTab != "Equipment" && RentalsGrid.SelectedItem is RentalRow)
                    OpenSelectedRental();
            };
            if (RentalsGrid.Parent is Panel rentalsParent)
            {
                int index = rentalsParent.Children.IndexOf(RentalsGrid);
                rentalsParent.Children.Insert(index + 1, manageRentalButton);
            }
            CategoryFilter.ItemsSource = new List<string> { "Alla kategorier" };
            SizeFilter.ItemsSource = new List<string> { "Alla storlekar", "Ej angiven" };
            EquipmentStatusFilter.ItemsSource = new List<string> { "Alla statusar", "Tillgänglig", "Service", "Trasig", "Ur drift", "Uthyrd" };
            CategoryFilter.SelectedIndex = 0;
            SizeFilter.SelectedIndex = 0;
            EquipmentStatusFilter.SelectedIndex = 0;
            filtersInitializing = false;
            SetTab("Equipment");
            UpdatePaging();
        }

        private async void SkiShopView_Loaded(object sender, RoutedEventArgs e)
        {
            if (initialLoadStarted) return;
            initialLoadStarted = true;
            // UI skapas omedelbart; databasen hämtar bara en sida.
            await Dispatcher.Yield(DispatcherPriority.Background);
            _ = LoadStatisticsAsync();
            await LoadEquipmentPageAsync();
        }

        public void OnNavigatedTo()
        {
            // Behåll befintligt läge; startsidan kan öppna en specifik flik direkt.
        }

        // Navigering från Skidshops översikt, utan att ändra uthyrningslogiken.
        public event EventHandler? DashboardReturnRequested;
        private bool openedFromDashboard;

        private void ReturnToDashboardOrShop()
        {
            if (openedFromDashboard)
            {
                openedFromDashboard = false;
                DashboardReturnRequested?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                ShowOverviewPanel();
            }
        }

        public void OpenFromDashboard(string target, int? rentalId = null)
        {
            openedFromDashboard = true;
            if (rentalId.HasValue && rentalId.Value > 0)
            {
                OpenRentalById(rentalId.Value);
                return;
            }
            if (target == "NewRental")
            {
                NewRental_Click(this, new RoutedEventArgs());
                return;
            }
            string tab = target switch
            {
                "Reservations" => "Reservations",
                "Active" => "Active",
                "DueToday" => "DueToday",
                "Late" => "Late",
                "Rentals" => "Rentals",
                _ => "Equipment"
            };
            SetTab(tab);
            if (tab == "Equipment" && target == "Broken")
                EquipmentStatusFilter.SelectedItem = "Trasig";
            else if (tab == "Equipment")
                EquipmentStatusFilter.SelectedIndex = 0;
            if (tab == "Equipment")
            {
                ShowOverviewPanel();
                _ = LoadEquipmentPageAsync();
            }
            else
            {
                ShowRentalListPage();
                _ = LoadRentalsAsync();
            }
        }

        public void OpenSearchFromDashboard(string searchText)
        {
            openedFromDashboard = true;
            SetTab("Rentals");
            ShowRentalListPage();
            RentalSearchBox.Text = (searchText ?? string.Empty).Trim();
            _ = LoadRentalsAsync();
        }

        private void NewRental_Click(object sender, RoutedEventArgs e)
        {
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            var form = new NewRentalView();
            form.CancelRequested += (s, args) => ReturnToDashboardOrShop();
            form.RentalSaved += async (s, args) =>
            {
                ShowOverviewPanel();
                rentalsLoaded = false;
                equipmentLoaded = false;
                SetTab("Reservations");
                ShowRentalListPage();
                await LoadRentalsAsync();
                await LoadStatisticsAsync();
            };
            RentalFormHost.Content = form;
            EquipmentEditHost.Visibility = Visibility.Collapsed;
            OverviewPanel.Visibility = Visibility.Collapsed;
            RentalListPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Visible;
        }

        private void ManageRental_Click(object sender, RoutedEventArgs e) => OpenSelectedRental();

        private void UpdateManageButton()
        {
            if (manageRentalButton == null) return;
            bool visible = selectedTab != "Equipment";
            manageRentalButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            bool enabled = RentalsGrid.SelectedItem is RentalRow row && row.RentalId > 0;
            manageRentalButton.IsEnabled = enabled;
            manageRentalButton.Content = enabled
                ? "Hantera vald uthyrning →"
                : "Välj en uthyrning för att fortsätta";
            manageRentalButton.ToolTip = enabled
                ? "Öppna vald uthyrning"
                : "Markera en rad eller dubbelklicka på en uthyrning för att öppna den.";
            manageRentalButton.Background = enabled
                ? new SolidColorBrush(Color.FromRgb(30, 79, 140))
                : new SolidColorBrush(Color.FromRgb(232, 238, 246));
            manageRentalButton.Foreground = enabled
                ? Brushes.White
                : new SolidColorBrush(Color.FromRgb(100, 116, 139));
            manageRentalButton.BorderBrush = enabled
                ? Brushes.Transparent
                : new SolidColorBrush(Color.FromRgb(214, 223, 233));
            manageRentalButton.BorderThickness = enabled ? new Thickness(0) : new Thickness(1);
            manageRentalButton.Cursor = enabled
                ? System.Windows.Input.Cursors.Hand
                : System.Windows.Input.Cursors.Arrow;
            manageRentalButton.Opacity = 1;
        }

        private void OpenSelectedRental()
        {
            if (RentalsGrid.SelectedItem is not RentalRow row || row.RentalId <= 0)
                return;
            OpenRentalById(row.RentalId);
        }

        private void OpenRentalById(int rentalId)
        {
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            var manager = new RentalManagementView(rentalId);
            manager.CloseRequested += (s, e) => ReturnToDashboardOrShop();
            manager.RentalChanged += (s, e) =>
            {
                rentalsLoaded = false;
                equipmentLoaded = false;
                _ = LoadStatisticsAsync();
            };
            manager.HandOutCompleted += async (s, e) =>
            {
                // Gå endast hit efter en bekräftad och sparad utlämning.
                rentalsLoaded = false;
                equipmentLoaded = false;
                SetTab("Active");
                ShowRentalListPage();
                await LoadRentalsAsync();
                await LoadStatisticsAsync();
            };

            RentalFormHost.Content = manager;
            EquipmentEditHost.Visibility = Visibility.Collapsed;
            OverviewPanel.Visibility = Visibility.Collapsed;
            RentalListPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Visible;
        }

        private void ShowOverviewPanel()
        {
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Collapsed;
            RentalFormHost.Content = null;
            EquipmentEditHost.Visibility = Visibility.Collapsed;
            EquipmentEditHost.Content = null;
            if (selectedTab == "Equipment")
            {
                OverviewPanel.Visibility = Visibility.Visible;
                RentalListPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                OverviewPanel.Visibility = Visibility.Collapsed;
                RentalListPanel.Visibility = Visibility.Visible;
                _ = LoadRentalsAsync();
            }
        }


        private void ShowRentalListPage()
        {
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Collapsed;
            RentalFormHost.Content = null;
            OverviewPanel.Visibility = Visibility.Collapsed;
            RentalListPanel.Visibility = Visibility.Visible;
            RentalListPanel.ScrollToTop();
        }

        private void BackToOverview_Click(object sender, RoutedEventArgs e)
        {
            if (openedFromDashboard)
            {
                ReturnToDashboardOrShop();
                return;
            }
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            rentalRequestId++;
            searchTimer.Stop();
            SetTab("Equipment");
            RentalListPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Collapsed;
            OverviewPanel.Visibility = Visibility.Visible;
            OverviewPanel.ScrollToTop();
            _ = LoadStatisticsAsync();
        }

        private void RentalSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (searchTimer == null || suppressSearchEvent) return;
            searchTimer.Stop();
            searchTimer.Start();
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            equipmentLoaded = false;
            rentalsLoaded = false;
            _ = LoadStatisticsAsync();
            await LoadCurrentTabAsync();
        }

        private async Task LoadCurrentTabAsync()
        {
            if (selectedTab == "Equipment") await LoadEquipmentPageAsync();
            else await LoadRentalsAsync();
        }

        private async Task LoadEquipmentPageAsync()
        {
            int request = ++equipmentRequestId;
            var stopwatch = Stopwatch.StartNew();
            string search = (SearchBox.Text ?? "").Trim();
            StatusText.Text = "Söker utrustning i databasen ...";
            previousButton.IsEnabled = false;
            nextButton.IsEnabled = false;
            try
            {
                // Hämtar en sida utrustning via servicen (vyn känner inte till databasen).
                var result = await skiShopService.GetEquipmentPageAsync(
                    search,
                    selectedCategory,
                    SizeFilter.SelectedItem as string ?? "Alla storlekar",
                    EquipmentStatusFilter.SelectedItem as string ?? "Alla statusar",
                    currentPage,
                    PageSize);

                // Fyll kategorifiltret första gången
                if (CategoryFilter.Items.Count <= 1)
                {
                    filtersInitializing = true;
                    CategoryFilter.ItemsSource = new[] { "Alla kategorier" }.Concat(result.CategoryNames.OrderBy(z => z)).ToList();
                    CategoryFilter.SelectedIndex = 0;
                    filtersInitializing = false;
                }

                int count = result.TotalCount;
                if (request != equipmentRequestId || selectedTab != "Equipment") return;
                currentPage = result.Page;

                List<EquipmentRow> page = result.Items.Select(item => new EquipmentRow
                {
                    EquipmentItemId = item.EquipmentItemId,
                    ItemNumber = item.ItemNumber,
                    Category = item.Category,
                    Brand = item.Brand,
                    Model = item.Model,
                    Size = item.Size,
                    Status = item.Status
                }).ToList();
                if (request != equipmentRequestId || selectedTab != "Equipment") return;
                totalMatchingEquipment = count;
                EquipmentGrid.ItemsSource = page;
                EditEquipmentButton.IsEnabled = false;
                // Bara aktuella rader visas. Filter för storlek hämtas separat när kategori väljs.

                equipmentLoaded = true;
                MatchingCountText.Text = $"{count:N0} exemplar matchar";
                StatusText.Text = $"Visar {page.Count:N0} exemplar på den här sidan. Ledighet för vald hyrperiod kontrolleras vid bokning.";
                UpdatePaging();
                Debug.WriteLine($"[Skidshop] Utrustningssida sorterad på ID: {stopwatch.ElapsedMilliseconds} ms, {page.Count} rader");
            }
            catch (Exception ex)
            {
                if (request != equipmentRequestId || selectedTab != "Equipment") return;
                MatchingCountText.Text = "Kunde inte läsa registret";
                StatusText.Text = "Kunde inte hämta utrustning: " + ex.Message;
                Debug.WriteLine("[Skidshop] Fel vid utrustningshämtning: " + ex);
                UpdatePaging();
            }
        }

        private void UpdatePaging()
        {
            previousButton.IsEnabled = currentPage > 0;
            nextButton.IsEnabled = (currentPage + 1) * PageSize < totalMatchingEquipment;
            pageText.Text = totalMatchingEquipment == 0 ? "Inga träffar" : $"Sida {currentPage + 1} av {(totalMatchingEquipment + PageSize - 1) / PageSize}";
            previousButton.Visibility = selectedTab == "Equipment" ? Visibility.Visible : Visibility.Collapsed;
            nextButton.Visibility = previousButton.Visibility;
            pageText.Visibility = previousButton.Visibility;
        }

        private async Task LoadRentalsAsync()
        {
            int request = ++rentalRequestId;
            string requestedTab = selectedTab;
            string search = (RentalSearchBox.Text ?? "").Trim();
            RentalStatusText.Text = "Hämtar uthyrningar ...";
            try
            {
                // Hämtar uthyrningarna via servicen (vyn känner inte till databasen).
                var rentals = await skiShopService.GetRentalsAsync(requestedTab, search);
                var rows = rentals.Select(r => new RentalRow
                {
                    RentalId = r.RentalId,
                    Number = r.Number,
                    CustomerName = r.CustomerName,
                    StartDate = r.StartDate,
                    EndDate = r.EndDate,
                    Status = r.Status,
                    TotalPrice = r.TotalPrice,
                    BookingId = r.BookingId
                }).ToList();
                if (request != rentalRequestId || selectedTab != requestedTab) return;
                RentalsGrid.ItemsSource = rows;
                rentalsLoaded = true;
                RentalStatusText.Text = $"Visar {rows.Count:N0} uthyrningar (max 100) i aktuell vy. Sök på uthyrningsnummer, status, kund eller utrustningsnummer.";
                UpdateManageButton();
            }
            catch (Exception ex)
            {
                if (request != rentalRequestId || selectedTab != requestedTab) return;
                RentalStatusText.Text = "Kunde inte hämta uthyrningar: " + ex.Message;
                Debug.WriteLine("[Skidshop] Fel vid uthyrningshämtning: " + ex);
            }
        }

        private async Task LoadStatisticsAsync()
        {
            if (statsLoading) return;
            statsLoading = true;
            try
            {
                // Statistiken räknas av servicen (SQL räknar på servern).
                var stats = await skiShopService.GetRentalStatisticsAsync();
                int reserved = stats.Reserved;
                int active = stats.Active;
                int returns = stats.DueToday;
                int late = stats.Late;
                ReservationCountText.Text = reserved.ToString("N0");
                ActiveCountText.Text = active.ToString("N0");
                ReturnCountText.Text = returns.ToString("N0");
                LateCountText.Text = late.ToString("N0");
            }
            catch (Exception ex) { Debug.WriteLine("[Skidshop] Statistikfel: " + ex); }
            finally { statsLoading = false; }
        }

        private async void EquipmentTab_Click(object sender, RoutedEventArgs e)
        {
            SetTab("Equipment");
            if (!equipmentLoaded) await LoadEquipmentPageAsync();
        }
        private async void RentalsTab_Click(object sender, RoutedEventArgs e)
        {
            SetTab("Rentals");
            ShowRentalListPage();
            await LoadRentalsAsync();
        }
        private async void RentalFilterTab_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;
            string tab = button.Tag?.ToString() ?? "Rentals";
            SetTab(tab);
            ShowRentalListPage();
            await LoadRentalsAsync();
        }

        private async void OverviewCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;
            string mode = button.Tag?.ToString() ?? "Rentals";
            if (mode != "Reservations" && mode != "Active" &&
                mode != "DueToday" && mode != "Late") return;
            SetTab(mode);
            ShowRentalListPage();
            await LoadRentalsAsync();
        }
        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (searchTimer == null || suppressSearchEvent) return;
            searchTimer.Stop();
            searchTimer.Start();
        }
        // Tydlig markering av den aktiva fliken i uthyrningshanteringen.
        // Påverkar endast utseendet, inte sökning eller uthyrningsstatus.
        private void UpdateRentalFilterButtons()
        {
            var buttons = new (Button Button, string Tab)[]
            {
                (ReservationsFilterButton, "Reservations"),
                (ActiveFilterButton, "Active"),
                (ReturnsFilterButton, "Returned"),
                (HistoryFilterButton, "History")
            };
            foreach (var (button, tab) in buttons)
            {
                bool isSelected = selectedTab == tab;
                button.Background = isSelected
                    ? new SolidColorBrush(Color.FromRgb(30, 79, 140))
                    : new SolidColorBrush(Color.FromRgb(233, 240, 247));
                button.Foreground = isSelected
                    ? Brushes.White
                    : new SolidColorBrush(Color.FromRgb(48, 67, 90));
                button.FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold;
                button.BorderThickness = isSelected ? new Thickness(0) : new Thickness(1);
                button.BorderBrush = new SolidColorBrush(Color.FromRgb(215, 227, 239));
                button.Cursor = System.Windows.Input.Cursors.Hand;
            }
        }

        private void SetTab(string tab)
        {
            bool changed = selectedTab != tab;
            if (changed)
            {
                // Avbryt tidigare asynkrona listresultat när fliken ändras.
                equipmentRequestId++;
                rentalRequestId++;
                rentalsLoaded = false;
                searchTimer.Stop();
                // Samma sökruta används för olika datatyper: börja utan dolt filter.
                suppressSearchEvent = true;
                try
                {
                    if (tab == "Equipment") SearchBox.Clear();
                    else RentalSearchBox.Clear();
                }
                finally { suppressSearchEvent = false; }
                if (tab != "Equipment")
                    RentalsGrid.ItemsSource = null;
            }
            selectedTab = tab;
            UpdateRentalFilterButtons();
            if (EquipmentTab == null) return;
            EquipmentTab.Background = tab == "Equipment" ? new SolidColorBrush(Color.FromRgb(30, 79, 140)) : Brushes.Transparent;
            RentalsTab.Background = tab == "Rentals" ? new SolidColorBrush(Color.FromRgb(30, 79, 140)) : Brushes.Transparent;
            EquipmentTab.Foreground = tab == "Equipment" ? Brushes.White : new SolidColorBrush(Color.FromRgb(71, 85, 105));
            RentalsTab.Foreground = tab == "Rentals" ? Brushes.White : new SolidColorBrush(Color.FromRgb(71, 85, 105));
            EquipmentGrid.Visibility = tab == "Equipment" ? Visibility.Visible : Visibility.Collapsed;
            RentalsGrid.Visibility = tab == "Equipment" ? Visibility.Collapsed : Visibility.Visible;
            SectionTitle.Text = tab switch
            {
                "Equipment" => "Utrustningsregister",
                "Rentals" => "Alla uthyrningar",
                "Reservations" => "Reservationer",
                "Active" => "Aktiva uthyrningar",
                "Returned" => "Bekräftade återlämningar",
                "DueToday" => "Återlämnas idag",
                "Late" => "Försenade uthyrningar",
                "History" => "Uthyrningshistorik",
                _ => "Alla uthyrningar"
            };
            RentalListTitle.Text = tab switch
            {
                "Reservations" => "Reservationer",
                "Active" => "Aktiva uthyrningar",
                "Returned" => "Bekräftade återlämningar",
                "DueToday" => "Återlämnas idag",
                "Late" => "Försenade uthyrningar",
                "History" => "Uthyrningshistorik",
                _ => "Alla uthyrningar"
            };
            RentalListDescription.Text = tab switch
            {
                "Reservations" => "Reserverad utrustning som väntar på utlämning.",
                "Active" => "Utrustning som är utlämnad till kunder.",
                "Returned" => "Utrustning som personalen har tagit emot och bekräftat som återlämnad.",
                "DueToday" => "Pågående uthyrningar med återlämningsdatum idag.",
                "Late" => "Pågående uthyrningar som har passerat återlämningsdatum.",
                "History" => "Avslutade och avbokade uthyrningar.",
                _ => "Sök bland alla uthyrningar, även avslutade och avbokade."
            };
            SectionDescription.Text = tab == "Equipment"
                ? "Sök i hela databasen efter kategori, storlek eller exemplarnummer."
                : "Markera en uthyrning och klicka på Hantera vald uthyrning för att lämna ut eller återlämna utrustning.";
            RentalsGrid.SelectedItem = null;
            UpdatePaging();
            if (manageRentalButton != null) UpdateManageButton();
            ReturnToCategoriesButton.Visibility = tab == "Equipment" && cameFromAllCategories ? Visibility.Visible : Visibility.Collapsed;
            ClearCategoryButton.Visibility = tab == "Equipment" && selectedCategory.Length > 0
                ? Visibility.Visible : Visibility.Collapsed;
            if (tab == "Equipment" && selectedCategory.Length > 0)
                SectionTitle.Text = selectedCategory;
        }

        private async void CategoryCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;
            cameFromAllCategories = false;
            await ApplyCategorySelectionAsync(button.Tag?.ToString() ?? "");
        }

        private async void AllCategoryCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button button) return;
            cameFromAllCategories = true;
            await ApplyCategorySelectionAsync(button.Tag?.ToString() ?? "");
        }

        private void OpenAllCategories_Click(object sender, RoutedEventArgs e)
        {
            searchTimer.Stop();
            equipmentRequestId++; // Ignorera gamla sidresultat vid växling.
            AllCategoriesPanel.Visibility = Visibility.Visible;
            OverviewPanel.Visibility = Visibility.Collapsed;
            RentalListPanel.Visibility = Visibility.Collapsed;
            RentalFormHost.Visibility = Visibility.Collapsed;
            EquipmentEditHost.Visibility = Visibility.Collapsed;
            AllCategoriesPanel.ScrollToTop();
        }

        private void BackFromCategories_Click(object sender, RoutedEventArgs e)
        {
            cameFromAllCategories = false;
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            OverviewPanel.Visibility = Visibility.Visible;
            OverviewPanel.ScrollToTop();
            ReturnToCategoriesButton.Visibility = Visibility.Collapsed;
        }

        private async Task ApplyCategorySelectionAsync(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            selectedCategory = name;
            filtersInitializing = true;
            CategoryFilter.SelectedItem = name;
            SizeFilter.SelectedIndex = 0;
            EquipmentStatusFilter.SelectedIndex = 0;
            SearchBox.Clear();
            filtersInitializing = false;
            await UpdateSizeOptionsAsync();
            currentPage = 0;
            searchTimer.Stop();
            SetTab("Equipment");
            ReturnToCategoriesButton.Visibility = cameFromAllCategories ? Visibility.Visible : Visibility.Collapsed;
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            OverviewPanel.Visibility = Visibility.Visible;
            await LoadEquipmentPageAsync();
            OverviewPanel.ScrollToEnd();
        }

        private async void ShowAllCategories_Click(object sender, RoutedEventArgs e)
        {
            cameFromAllCategories = false;
            ReturnToCategoriesButton.Visibility = Visibility.Collapsed;
            selectedCategory = "";
            filtersInitializing = true;
            CategoryFilter.SelectedIndex = 0;
            filtersInitializing = false;
            await UpdateSizeOptionsAsync();
            currentPage = 0;
            searchTimer.Stop();
            SetTab("Equipment");
            await LoadEquipmentPageAsync();
        }


        private async void EquipmentFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (filtersInitializing || CategoryFilter == null || SizeFilter == null || EquipmentStatusFilter == null) return;
            if (ReferenceEquals(sender, CategoryFilter))
            {
                selectedCategory = CategoryFilter.SelectedItem is string value && value != "Alla kategorier" ? value : "";
                await UpdateSizeOptionsAsync();
                SetTab("Equipment");
            }
            currentPage = 0;
            await LoadEquipmentPageAsync();
        }

        private async Task UpdateSizeOptionsAsync()
        {
            // Hämta bara distinkta storleksvärden, inte alla 1 990 exemplar.
            try
            {
                // Hämtar storlekarna via servicen (vyn känner inte till databasen).
                var sizes = await skiShopService.GetSizesAsync(selectedCategory);
                filtersInitializing = true;
                SizeFilter.ItemsSource = new[] { "Alla storlekar", "Ej angiven" }.Concat(sizes.OrderBy(s => s)).ToList();
                SizeFilter.SelectedIndex = 0;
                filtersInitializing = false;
            }
            catch (Exception ex) { filtersInitializing = false; Debug.WriteLine("[Skidshop] Storleksfilter: " + ex); }
        }

        private async void ResetEquipmentFilters_Click(object sender, RoutedEventArgs e)
        {
            filtersInitializing = true;
            selectedCategory = "";
            CategoryFilter.SelectedIndex = 0;
            EquipmentStatusFilter.SelectedIndex = 0;
            SearchBox.Clear();
            filtersInitializing = false;
            await UpdateSizeOptionsAsync();
            currentPage = 0;
            SetTab("Equipment");
            await LoadEquipmentPageAsync();
        }

        private void EquipmentGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (EditEquipmentButton != null) EditEquipmentButton.IsEnabled = EquipmentGrid.SelectedItem is EquipmentRow;
        }
        private void EquipmentGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => OpenEquipmentEditor();
        private void EditEquipment_Click(object sender, RoutedEventArgs e) => OpenEquipmentEditor();

        private void OpenEquipmentEditor()
        {
            if (EquipmentGrid.SelectedItem is not EquipmentRow row) return;
            var editor = new EquipmentEditView(row.EquipmentItemId);
            editor.CloseRequested += (s, e) =>
            {
                EquipmentEditHost.Visibility = Visibility.Collapsed;
                EquipmentEditHost.Content = null;
                OverviewPanel.Visibility = Visibility.Visible;
                OverviewPanel.ScrollToEnd();
            };
            editor.EquipmentSaved += async (s, e) =>
            {
                equipmentLoaded = false;
                await UpdateSizeOptionsAsync();
                await LoadEquipmentPageAsync();
            };
            AllCategoriesPanel.Visibility = Visibility.Collapsed;
            EquipmentEditHost.Content = editor;
            EquipmentEditHost.Visibility = Visibility.Visible;
            OverviewPanel.Visibility = Visibility.Collapsed;
            RentalListPanel.Visibility = Visibility.Collapsed;
        }

        public sealed class EquipmentRow
        {
            public int EquipmentItemId { get; set; }
            public string SizeDisplay => string.IsNullOrWhiteSpace(Size) ? "Ej angiven" : Size;
            public string ItemNumber { get; set; } = "";
            public string Category { get; set; } = "";
            public string Brand { get; set; } = "";
            public string Model { get; set; } = "";
            public string Size { get; set; } = "";
            public string Status { get; set; } = "";
            public string BrandAndModel => string.IsNullOrWhiteSpace(Brand + Model) ? "–" : (Brand + " " + Model).Trim();
        }
        public sealed class RentalRow
        {
            public int RentalId { get; set; }
            public string Number { get; set; } = "";
            public string CustomerName { get; set; } = "";
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public string Status { get; set; } = "";
            public decimal TotalPrice { get; set; }
            public int? BookingId { get; set; }
            public string BookingType => BookingId.HasValue ? $"Med boende · #{BookingId.Value}" : "Fristående";
        }
    }
}