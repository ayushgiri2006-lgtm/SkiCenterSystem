using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class AccommodationsView : UserControl
    {
        private readonly AccommodationService accommodationService;
        private readonly AccommodationPriceService accommodationPriceService;
        private readonly User currentUser;

        // Senast inlästa boenden visas direkt medan aktuell data hämtas.
        // Samtliga instanser delar på en pågående hämtning för att undvika
        // att samma SQL-fråga körs flera gånger samtidigt.
        private static readonly object cacheLock = new();
        private static List<Accommodation>? cachedAccommodations;
        private static Task<List<Accommodation>>? activeLoadTask;

        private static Task<List<Accommodation>> GetOrStartLoadTask()
        {
            lock (cacheLock)
            {
                // Återanvänd BARA en fråga som fortfarande pågår.
                // Avslutade frågor återanvänds inte: då hämtas färsk data.
                if (activeLoadTask != null && !activeLoadTask.IsCompleted)
                    return activeLoadTask;

                activeLoadTask =
                    ReadAccommodationListWithoutJoinAsync();
                return activeLoadTask;
            }
        }

        // Hämtar boendelistan via servicen (vyn känner inte till databasen).
        // Själva frågan ligger i AccommodationRepository.
        private static Task<List<Accommodation>> ReadAccommodationListWithoutJoinAsync()
            => new AccommodationService().GetAccommodationListWithoutCampingAsync();

        // Behåller anropsmöjligheten från Dashboard om den används senare.
        public static async Task PreloadAccommodationsAsync()
        {
            lock (cacheLock)
            {
                if (cachedAccommodations != null)
                    return;
            }

            Task<List<Accommodation>> task = GetOrStartLoadTask();
            try
            {
                List<Accommodation> data = await task.ConfigureAwait(false);
                lock (cacheLock)
                {
                    // Låt inte en äldre hämtning skriva över en nyare cache.
                    if (ReferenceEquals(activeLoadTask, task))
                        cachedAccommodations = data;
                }
            }
            catch
            {
                // Om förladdning misslyckas får vyn göra ett nytt försök.
                lock (cacheLock)
                {
                    if (ReferenceEquals(activeLoadTask, task))
                        activeLoadTask = null;
                }
            }
        }

        private int loadVersion;

        private List<Accommodation> allAccommodations = new();

        private string currentStatusFilter = "Alla";

        private bool showingAvailableForPeriod = false;

        private string selectedBookingPeriod = "";

        private DateTime? selectedStartDate;

        public event EventHandler? NewAccommodationRequested;

        public event EventHandler<Accommodation>?
            AccommodationDetailsRequested;

        public AccommodationsView(User loggedInUser)
        {
            InitializeComponent();

            currentUser = loggedInUser;

            accommodationService =
                new AccommodationService();

            accommodationPriceService =
                new AccommodationPriceService();

            ConfigurePermissions();

            BookingPeriodComboBox.SelectedIndex = 0;

            Loaded += AccommodationsView_Loaded;
            Unloaded += (sender, e) => ++loadVersion;
        }

        // =========================================================
        // BEHÖRIGHET
        // =========================================================

        private void ConfigurePermissions()
        {
            bool canManageAccommodations =
                currentUser.Role == UserRole.Administrator;

            NewAccommodationButton.Visibility =
                canManageAccommodations
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // =========================================================
        // LADDA SIDAN
        // =========================================================

        private async void AccommodationsView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await LoadAccommodationsAsync();
        }

        // =========================================================
        // HÄMTA ALLA BOENDEN
        // =========================================================

        private async Task LoadAccommodationsAsync()
        {
            int currentLoad = ++loadVersion;
            List<Accommodation>? cached;

            lock (cacheLock)
            {
                cached = cachedAccommodations;
            }

            // Visa redan inlästa boenden direkt vid återbesök.
            // Samtidigt hämtas alltid aktuella värden från databasen.
            if (cached != null)
            {
                allAccommodations = cached;
                ShowNormalAccommodationList();
                LoadingBorder.Visibility = Visibility.Collapsed;
            }
            else
            {
                LoadingBorder.Visibility = Visibility.Visible;
                TotalCountTextBlock.Text = "…";
                AvailableCountTextBlock.Text = "…";
                OccupiedCountTextBlock.Text = "…";
                InactiveCountTextBlock.Text = "…";
            }

            try
            {
                // Om flera öppningar/uppdateringar sker samtidigt delas
                // en enda SQL-hämtning av alla som väntar på resultatet.
                Task<List<Accommodation>> task = GetOrStartLoadTask();
                List<Accommodation> fresh = await task;

                // Spara färsk data för nästa öppning, även om vyn
                // hunnit stängas medan databasfrågan kördes.
                lock (cacheLock)
                {
                    if (ReferenceEquals(activeLoadTask, task))
                        cachedAccommodations = fresh;
                }

                // En äldre hämtning får inte skriva över en nyare sökning
                // eller en annan sida som användaren gått vidare till.
                if (!IsLoaded || currentLoad != loadVersion)
                {
                    return;
                }

                allAccommodations = fresh;
                ShowNormalAccommodationList();
            }
            catch (Exception ex)
            {
                if (IsLoaded && currentLoad == loadVersion)
                {
                    MessageBox.Show(
                        "Boendena kunde inte hämtas från databasen.\n\n" +
                        ex.Message,
                        "Databasfel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
            finally
            {
                if (currentLoad == loadVersion)
                {
                    LoadingBorder.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void ShowNormalAccommodationList()
        {
            showingAvailableForPeriod = false;
            selectedStartDate = null;
            PriceColumn.Visibility = Visibility.Collapsed;
            NoResultsBorder.Visibility = Visibility.Collapsed;
            UpdateStatistics();
            ApplyFilters();
        }

        // =========================================================
        // STATISTIK
        // =========================================================

        private void UpdateStatistics()
        {
            TotalCountTextBlock.Text =
                allAccommodations.Count.ToString();

            AvailableCountTextBlock.Text =
                allAccommodations.Count(a =>
                    a.IsActive &&
                    a.Status.Equals(
                        "Tillgänglig",
                        StringComparison.OrdinalIgnoreCase))
                .ToString();

            OccupiedCountTextBlock.Text =
                allAccommodations.Count(a =>
                    a.IsActive &&
                    a.Status.Equals(
                        "Upptagen",
                        StringComparison.OrdinalIgnoreCase))
                .ToString();

            InactiveCountTextBlock.Text =
                allAccommodations.Count(a =>
                    !a.IsActive ||
                    a.Status.Equals(
                        "Ur drift",
                        StringComparison.OrdinalIgnoreCase))
                .ToString();
        }

        // =========================================================
        // SÖKNING OCH FILTER
        // =========================================================

        // Sidindelning görs EFTER sökning, filter och prisberäkning.
        // Statistiken påverkas inte av vilken sida som visas.
        private const int AccommodationPageSize = 30;
        private int accommodationPageIndex = 0;
        private int accommodationResultCount = 0;

        private void ShowAccommodationPage(List<AccommodationAvailabilityRow> rows)
        {
            accommodationResultCount = rows.Count;
            int pageCount = Math.Max(1,
                (rows.Count + AccommodationPageSize - 1) / AccommodationPageSize);
            accommodationPageIndex = Math.Clamp(accommodationPageIndex, 0, pageCount - 1);

            AccommodationsDataGrid.ItemsSource = rows
                .Skip(accommodationPageIndex * AccommodationPageSize)
                .Take(AccommodationPageSize)
                .ToList();

            int start = rows.Count == 0 ? 0 : accommodationPageIndex * AccommodationPageSize + 1;
            int end = Math.Min(rows.Count, (accommodationPageIndex + 1) * AccommodationPageSize);
            AccommodationPagingTextBlock.Text =
                $"Visar {start}–{end} av {rows.Count} | Sida {accommodationPageIndex + 1} av {pageCount}";
            PreviousAccommodationPageButton.IsEnabled = accommodationPageIndex > 0;
            NextAccommodationPageButton.IsEnabled = accommodationPageIndex < pageCount - 1;
        }

        private void PreviousAccommodationPageButton_Click(object sender, RoutedEventArgs e)
        {
            if (accommodationPageIndex <= 0) return;
            accommodationPageIndex--;
            ApplyFilters(resetPage: false);
        }

        private void NextAccommodationPageButton_Click(object sender, RoutedEventArgs e)
        {
            if ((accommodationPageIndex + 1) * AccommodationPageSize >= accommodationResultCount)
                return;
            accommodationPageIndex++;
            ApplyFilters(resetPage: false);
        }

        private void ApplyFilters(bool resetPage = true)
        {
            if (resetPage) accommodationPageIndex = 0;
            IEnumerable<Accommodation> filtered =
                allAccommodations;

            string searchText =
                SearchTextBox.Text?.Trim() ?? "";

            // =====================================================
            // SMART SÖKNING
            // =====================================================

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                string normalizedSearch =
                    searchText
                        .Replace(" ", "")
                        .ToUpperInvariant();

                /*
                 * Kompletta boendenummer ska sökas exakt.
                 *
                 * Exempel:
                 *
                 * LI2
                 * LI15
                 * LII2
                 * LII20
                 *
                 * LII2 ska alltså INTE matcha:
                 *
                 * LII20
                 * LII21
                 * LII22
                 */

                bool startsWithValidPrefix =
                    normalizedSearch.StartsWith("LI");

                bool containsNumber =
                    normalizedSearch.Any(char.IsDigit);

                bool lettersBeforeNumbersAreValid =
                    normalizedSearch
                        .TakeWhile(char.IsLetter)
                        .All(c => c == 'L' || c == 'I');

                string numberPart =
                    new string(
                        normalizedSearch
                            .SkipWhile(char.IsLetter)
                            .ToArray());

                bool numberPartIsValid =
                    !string.IsNullOrWhiteSpace(numberPart) &&
                    numberPart.All(char.IsDigit);

                bool looksLikeExactAccommodationNumber =
                    startsWithValidPrefix &&
                    containsNumber &&
                    lettersBeforeNumbersAreValid &&
                    numberPartIsValid;

                if (looksLikeExactAccommodationNumber)
                {
                    // Exakt sökning.

                    filtered =
                        filtered.Where(a =>
                            a.AccommodationNumber
                                .Replace(" ", "")
                                .Equals(
                                    normalizedSearch,
                                    StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    // Bred sökning.
                    //
                    // Exempel:
                    //
                    // LI
                    // LII
                    // Lägenhet II
                    // Tillgänglig

                    filtered =
                        filtered.Where(a =>
                            a.AccommodationNumber.Contains(
                                searchText,
                                StringComparison.OrdinalIgnoreCase) ||

                            a.Status.Contains(
                                searchText,
                                StringComparison.OrdinalIgnoreCase) ||

                            a.Description.Contains(
                                searchText,
                                StringComparison.OrdinalIgnoreCase) ||

                            (a.AccommodationType != null &&
                             a.AccommodationType.Name.Contains(
                                 searchText,
                                 StringComparison.OrdinalIgnoreCase)));
                }
            }

            // =====================================================
            // STATUSFILTER
            // =====================================================

            if (!showingAvailableForPeriod)
            {
                if (currentStatusFilter == "Tillgänglig")
                {
                    filtered =
                        filtered.Where(a =>
                            a.IsActive &&
                            a.Status.Equals(
                                "Tillgänglig",
                                StringComparison.OrdinalIgnoreCase));
                }
                else if (currentStatusFilter == "Upptagen")
                {
                    filtered =
                        filtered.Where(a =>
                            a.IsActive &&
                            a.Status.Equals(
                                "Upptagen",
                                StringComparison.OrdinalIgnoreCase));
                }
                else if (currentStatusFilter == "Behöver städas")
                {
                    filtered =
                        filtered.Where(a =>
                            a.IsActive &&
                            a.Status.Equals(
                                "Behöver städas",
                                StringComparison.OrdinalIgnoreCase));
                }
                else if (currentStatusFilter == "Ur drift")
                {
                    filtered =
                        filtered.Where(a =>
                            !a.IsActive ||
                            a.Status.Equals(
                                "Ur drift",
                                StringComparison.OrdinalIgnoreCase));
                }
            }

            List<Accommodation> filteredList =
                filtered
                    .OrderBy(a => a.AccommodationNumber)
                    .ToList();

            // =====================================================
            // TILLGÄNGLIGHETSSÖKNING MED PRIS
            // =====================================================

            if (showingAvailableForPeriod &&
                selectedStartDate.HasValue &&
                !string.IsNullOrWhiteSpace(
                    selectedBookingPeriod))
            {
                List<AccommodationAvailabilityRow> rows =
                    new();

                foreach (Accommodation accommodation
                         in filteredList)
                {
                    string accommodationTypeName =
                        accommodation
                            .AccommodationType?
                            .Name ?? "";

                    if (string.IsNullOrWhiteSpace(
                            accommodationTypeName))
                    {
                        continue;
                    }

                    try
                    {
                        bool periodHasPrice =
                            accommodationPriceService
                                .IsPeriodAvailable(
                                    accommodationTypeName,
                                    selectedBookingPeriod,
                                    selectedStartDate.Value);

                        if (!periodHasPrice)
                        {
                            continue;
                        }

                        decimal price =
                            accommodationPriceService
                                .GetPrice(
                                    accommodationTypeName,
                                    selectedBookingPeriod,
                                    selectedStartDate.Value);

                        AccommodationAvailabilityRow row =
                            new AccommodationAvailabilityRow
                            {
                                Accommodation =
                                    accommodation,

                                AccommodationNumber =
                                    accommodation
                                        .AccommodationNumber,

                                AccommodationTypeName =
                                    accommodationTypeName,

                                Capacity =
                                    accommodation.Capacity,

                                Status =
                                    accommodation.Status,

                                Description =
                                    accommodation.Description,

                                IsActive =
                                    accommodation.IsActive,

                                PeriodPrice =
                                    price,

                                PeriodPriceText =
                                    $"{price:N0} kr"
                            };

                        rows.Add(row);
                    }
                    catch
                    {
                        /*
                         * Om giltigt pris saknas för perioden
                         * visas boendet inte som bokningsbart.
                         */
                    }
                }

                ShowAccommodationPage(rows);

                // =================================================
                // INGA LEDIGA RESULTAT
                // =================================================

                if (rows.Count == 0)
                {
                    NoResultsTitleTextBlock.Text =
                        "Inget ledigt boende hittades";

                    if (!string.IsNullOrWhiteSpace(
                            searchText))
                    {
                        NoResultsDescriptionTextBlock.Text =
                            $"Boende \"{searchText}\" är inte ledigt " +
                            "för den valda perioden eller matchar " +
                            "inte sökningen.";
                    }
                    else
                    {
                        NoResultsDescriptionTextBlock.Text =
                            "Det finns inget ledigt boende för " +
                            "den valda perioden.";
                    }

                    NoResultsBorder.Visibility =
                        Visibility.Visible;
                }
                else
                {
                    NoResultsBorder.Visibility =
                        Visibility.Collapsed;
                }

                return;
            }

            // =====================================================
            // VANLIG BOENDELISTA
            // =====================================================

            List<AccommodationAvailabilityRow> normalRows =
                filteredList
                    .Select(a =>
                        new AccommodationAvailabilityRow
                        {
                            Accommodation =
                                a,

                            AccommodationNumber =
                                a.AccommodationNumber,

                            AccommodationTypeName =
                                a.AccommodationType?.Name ?? "-",

                            Capacity =
                                a.Capacity,

                            Status =
                                a.Status,

                            Description =
                                a.Description,

                            IsActive =
                                a.IsActive,

                            PeriodPrice =
                                null,

                            PeriodPriceText =
                                ""
                        })
                    .ToList();

            ShowAccommodationPage(normalRows);

            // =====================================================
            // INGA RESULTAT I VANLIG SÖKNING
            // =====================================================

            if (normalRows.Count == 0)
            {
                NoResultsTitleTextBlock.Text =
                    "Inget boende hittades";

                if (!string.IsNullOrWhiteSpace(
                        searchText))
                {
                    NoResultsDescriptionTextBlock.Text =
                        $"Inget boende matchar sökningen " +
                        $"\"{searchText}\".";
                }
                else
                {
                    NoResultsDescriptionTextBlock.Text =
                        "Det finns inga boenden att visa.";
                }

                NoResultsBorder.Visibility =
                    Visibility.Visible;
            }
            else
            {
                NoResultsBorder.Visibility =
                    Visibility.Collapsed;
            }
        }

        // =========================================================
        // BOKNINGSPERIOD ÄNDRAS
        // =========================================================

        private void BookingPeriodComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            selectedBookingPeriod =
                GetSelectedBookingPeriod();

            AvailabilityStartDatePicker.SelectedDate =
                null;

            AvailabilityEndDatePicker.SelectedDate =
                null;

            selectedStartDate =
                null;
        }

        // =========================================================
        // INCHECKNINGSDATUM ÄNDRAS
        // =========================================================

        private void AvailabilityStartDatePicker_SelectedDateChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (AvailabilityStartDatePicker.SelectedDate ==
                null)
            {
                AvailabilityEndDatePicker.SelectedDate =
                    null;

                selectedStartDate =
                    null;

                return;
            }

            string bookingPeriod =
                GetSelectedBookingPeriod();

            if (string.IsNullOrWhiteSpace(
                    bookingPeriod))
            {
                MessageBox.Show(
                    "Välj först en bokningsperiod.",
                    "Bokningsperiod saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                AvailabilityStartDatePicker.SelectedDate =
                    null;

                return;
            }

            DateTime startDate =
                AvailabilityStartDatePicker
                    .SelectedDate.Value.Date;

            bool validStartDate =
                accommodationPriceService
                    .IsValidStartDate(
                        bookingPeriod,
                        startDate);

            if (!validStartDate)
            {
                string expectedDay =
                    accommodationPriceService
                        .GetExpectedStartDay(
                            bookingPeriod);

                MessageBox.Show(
                    $"För perioden {bookingPeriod} " +
                    $"måste incheckningen vara en {expectedDay}.",
                    "Fel incheckningsdag",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                AvailabilityStartDatePicker.SelectedDate =
                    null;

                AvailabilityEndDatePicker.SelectedDate =
                    null;

                selectedStartDate =
                    null;

                return;
            }

            DateTime endDate =
                accommodationPriceService
                    .GetEndDate(
                        bookingPeriod,
                        startDate);

            selectedBookingPeriod =
                bookingPeriod;

            selectedStartDate =
                startDate;

            AvailabilityEndDatePicker.SelectedDate =
                endDate;
        }

        // =========================================================
        // VISA LEDIGA
        // =========================================================

        private async void ShowAvailableButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            string bookingPeriod =
                GetSelectedBookingPeriod();

            if (string.IsNullOrWhiteSpace(
                    bookingPeriod))
            {
                MessageBox.Show(
                    "Välj en bokningsperiod.",
                    "Bokningsperiod saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            if (AvailabilityStartDatePicker.SelectedDate ==
                null)
            {
                MessageBox.Show(
                    "Välj ett incheckningsdatum.",
                    "Datum saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            if (AvailabilityEndDatePicker.SelectedDate ==
                null)
            {
                MessageBox.Show(
                    "Utcheckningsdatum kunde inte beräknas.",
                    "Datum saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            DateTime startDate =
                AvailabilityStartDatePicker
                    .SelectedDate.Value.Date;

            DateTime endDate =
                AvailabilityEndDatePicker
                    .SelectedDate.Value.Date;

            bool validStartDate =
                accommodationPriceService
                    .IsValidStartDate(
                        bookingPeriod,
                        startDate);

            if (!validStartDate)
            {
                string expectedDay =
                    accommodationPriceService
                        .GetExpectedStartDay(
                            bookingPeriod);

                MessageBox.Show(
                    $"För perioden {bookingPeriod} " +
                    $"måste incheckningen vara en {expectedDay}.",
                    "Fel incheckningsdag",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            DateTime expectedEndDate =
                accommodationPriceService
                    .GetEndDate(
                        bookingPeriod,
                        startDate);

            if (endDate != expectedEndDate)
            {
                endDate =
                    expectedEndDate;

                AvailabilityEndDatePicker.SelectedDate =
                    expectedEndDate;
            }

            // Förhindra att en pågående bakgrundsladdning återställer
            // resultatet från tillgänglighetssökningen.
            ++loadVersion;

            try
            {
                allAccommodations =
                    await accommodationService
                        .GetAvailableAccommodationsAsync(
                            startDate,
                            endDate);

                showingAvailableForPeriod =
                    true;

                selectedBookingPeriod =
                    bookingPeriod;

                selectedStartDate =
                    startDate;

                currentStatusFilter =
                    "Alla";

                PriceColumn.Visibility =
                    Visibility.Visible;

                ApplyFilters();

                int displayedCount = accommodationResultCount;

                /*
                 * Vi visar endast popup när det faktiskt
                 * finns resultat.
                 *
                 * Vid 0 resultat visas istället det tydliga
                 * meddelandet direkt på sidan.
                 */

                if (displayedCount > 0)
                {
                    MessageBox.Show(
                        $"Hittade {displayedCount} lediga " +
                        $"boenden för {bookingPeriod} " +
                        $"mellan {startDate:yyyy-MM-dd} " +
                        $"och {endDate:yyyy-MM-dd}.",
                        "Tillgängliga boenden",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Tillgängligheten kunde inte kontrolleras.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================================================
        // RENSA
        // =========================================================

        private async void ClearAvailabilityButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            AvailabilityStartDatePicker.SelectedDate =
                null;

            AvailabilityEndDatePicker.SelectedDate =
                null;

            BookingPeriodComboBox.SelectedIndex =
                0;

            SearchTextBox.Text =
                "";

            selectedBookingPeriod =
                GetSelectedBookingPeriod();

            selectedStartDate =
                null;

            currentStatusFilter =
                "Alla";

            showingAvailableForPeriod =
                false;

            PriceColumn.Visibility =
                Visibility.Collapsed;

            NoResultsBorder.Visibility =
                Visibility.Collapsed;

            await LoadAccommodationsAsync();
        }

        // =========================================================
        // HÄMTA BOKNINGSPERIOD
        // =========================================================

        private string GetSelectedBookingPeriod()
        {
            if (BookingPeriodComboBox.SelectedItem
                is ComboBoxItem selectedItem)
            {
                return selectedItem.Content?.ToString()
                       ?? "";
            }

            return "";
        }

        // =========================================================
        // SÖKRUTA
        // =========================================================

        private void SearchTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            ApplyFilters();
        }

        // =========================================================
        // FILTER - ALLA
        // =========================================================

        private void AllFilterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentStatusFilter =
                "Alla";

            ApplyFilters();
        }

        // =========================================================
        // FILTER - TILLGÄNGLIGA
        // =========================================================

        private void AvailableFilterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentStatusFilter =
                "Tillgänglig";

            ApplyFilters();
        }

        // =========================================================
        // FILTER - UPPTAGNA
        // =========================================================

        private void OccupiedFilterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentStatusFilter =
                "Upptagen";

            ApplyFilters();
        }

        // =========================================================
        // FILTER - BEHÖVER STÄDAS
        // =========================================================

        private void CleaningFilterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentStatusFilter =
                "Behöver städas";

            ApplyFilters();
        }

        // =========================================================
        // FILTER - UR DRIFT
        // =========================================================

        private void InactiveFilterButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentStatusFilter =
                "Ur drift";

            ApplyFilters();
        }

        // =========================================================
        // NYTT BOENDE
        // =========================================================

        private void NewAccommodationButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role !=
                UserRole.Administrator)
            {
                MessageBox.Show(
                    "Du har inte behörighet att lägga till boenden.",
                    "Åtkomst nekad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            NewAccommodationRequested?.Invoke(
                this,
                EventArgs.Empty);
        }

        // =========================================================
        // DUBBELKLICK PÅ BOENDE
        // =========================================================

        private void AccommodationsDataGrid_MouseDoubleClick(
            object sender,
            MouseButtonEventArgs e)
        {
            if (AccommodationsDataGrid.SelectedItem
                is not AccommodationAvailabilityRow
                    selectedRow)
            {
                return;
            }

            AccommodationDetailsRequested?.Invoke(
                this,
                selectedRow.Accommodation);
        }

        // =========================================================
        // RADMODELL
        // =========================================================

        private class AccommodationAvailabilityRow
        {
            public Accommodation Accommodation
            {
                get;
                set;
            } = null!;

            public string AccommodationNumber
            {
                get;
                set;
            } = "";

            public string AccommodationTypeName
            {
                get;
                set;
            } = "";

            public int Capacity
            {
                get;
                set;
            }

            public string Status
            {
                get;
                set;
            } = "";

            public string Description
            {
                get;
                set;
            } = "";

            public bool IsActive
            {
                get;
                set;
            }

            public decimal? PeriodPrice
            {
                get;
                set;
            }

            public string PeriodPriceText
            {
                get;
                set;
            } = "";
        }
    }
}