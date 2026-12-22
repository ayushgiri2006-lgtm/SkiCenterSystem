using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class BookingFormView : UserControl
    {
        private readonly BookingService bookingService;
        private readonly CustomerService customerService;
        private readonly AccommodationService accommodationService;
        private readonly AccommodationPriceService accommodationPriceService;

        private List<Accommodation> availableAccommodations = new();

        private bool isAdjustingDate;

        // Rabatt som gäller för den kund som är vald just nu.
        private decimal currentDiscountPercentage = 0;

        // Kundkravet anger 300 kr per bokning.
        private const decimal CancellationProtectionPrice = 300m;

        // Senaste beräknade logipris används när användaren
        // markerar eller avmarkerar avbeställningsskyddet.
        private decimal currentOriginalAccommodationPrice = 0m;
        private decimal currentAccommodationPriceAfterDiscount = 0m;

        public event EventHandler? BookingSaved;
        public event EventHandler? CancelRequested;
        public event EventHandler? NewCustomerRequested;

        public BookingFormView(
            BookingService bookingService,
            CustomerService customerService)
        {
            InitializeComponent();

            this.bookingService = bookingService;
            this.customerService = customerService;

            accommodationService =
                new AccommodationService();

            accommodationPriceService =
                new AccommodationPriceService();

            Loaded += BookingFormView_Loaded;

            StatusComboBox.SelectedIndex = 0;
            BookingPeriodComboBox.SelectedIndex = 0;

            NumberOfGuestsTextBox.Text = "1";
            TotalPriceTextBox.Text = "0";
        }

        private async void BookingFormView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await LoadCustomersAsync();

            SetNextValidArrivalDate();

            UpdatePeriodInformation();
            UpdateAccommodationRecommendation();

            ClearAccommodationSelection();
        }

        private async Task LoadCustomersAsync()
        {
            try
            {
                CustomerComboBox.ItemsSource =
                    await customerService
                        .GetAllCustomersAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Kunderna kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ---------------------------------------------------------
        // NY KUND
        // ---------------------------------------------------------

        private void NewCustomerButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            NewCustomerRequested?.Invoke(
                this,
                EventArgs.Empty);
        }

        // ---------------------------------------------------------
        // VALD KUND / RABATT / FÖRETAGSKUND
        // ---------------------------------------------------------

        private async void CustomerComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            await UpdateSelectedCustomerInformationAsync();

            // Om ett boende redan är valt räknas priset om
            // direkt när kunden ändras.
            RecalculateSelectedAccommodationPrice();
        }

        private async Task UpdateSelectedCustomerInformationAsync()
        {
            currentDiscountPercentage = 0;

            if (CustomerStatusBorder == null ||
                CustomerStatusTitleTextBlock == null ||
                CustomerStatusDescriptionTextBlock == null ||
                CustomerApprovalBadge == null ||
                CustomerApprovalTextBlock == null)
            {
                return;
            }

            if (CustomerComboBox.SelectedItem is not Customer customer)
            {
                CustomerStatusBorder.Visibility =
                    Visibility.Collapsed;

                return;
            }

            CustomerStatusBorder.Visibility =
                Visibility.Visible;

            // Förvald bokningsstatus baserat på vald kund.
            // Reception kan fortfarande manuellt välja Preliminär.
            // Ej godkända företag får aldrig vara förvalda som Definitiv.
            SetDefaultBookingStatusForCustomer(customer);

            // =====================================================
            // PRIVATKUND
            // =====================================================

            if (customer.CustomerType != "Företagskund")
            {
                CustomerStatusTitleTextBlock.Text =
                    $"{customer.Name} · Privatkund";

                bool hasDiscount = false;

                try
                {
                    hasDiscount =
                        await bookingService
                            .HasPrivateCustomerDiscountAsync(
                                customer.CustomerId);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Kundens rabatträtt kunde inte kontrolleras.\n\n" +
                        ex.Message,
                        "Kunde inte kontrollera rabatt",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }

                if (hasDiscount)
                {
                    currentDiscountPercentage = 8;

                    CustomerStatusDescriptionTextBlock.Text =
                        "Kunden har en tidigare bokning inom de senaste " +
                        "12 månaderna och har därför 8 % rabatt.";

                    CustomerApprovalBadge.Background =
                        new SolidColorBrush(
                            Color.FromRgb(220, 252, 231));

                    CustomerApprovalTextBlock.Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(22, 101, 52));

                    CustomerApprovalTextBlock.Text =
                        "8 % rabatt";
                }
                else
                {
                    currentDiscountPercentage = 0;

                    CustomerStatusDescriptionTextBlock.Text =
                        "Ingen 8 % rabatt. Kunden har ingen tidigare " +
                        "giltig bokning inom de senaste 12 månaderna.";

                    CustomerApprovalBadge.Background =
                        new SolidColorBrush(
                            Color.FromRgb(232, 242, 255));

                    CustomerApprovalTextBlock.Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(30, 79, 140));

                    CustomerApprovalTextBlock.Text =
                        "Ingen rabatt";
                }

                return;
            }

            // =====================================================
            // FÖRETAGSKUND
            // =====================================================

            CustomerStatusTitleTextBlock.Text =
                $"{customer.Name} · Företagskund";

            if (customer.IsApproved)
            {
                currentDiscountPercentage =
                    customer.Discount;

                CustomerStatusDescriptionTextBlock.Text =
                    $"Rabatt: {customer.Discount:0.##} %   ·   " +
                    $"Kreditgräns: {customer.CreditLimit:N0} kr   ·   " +
                    "Företaget är godkänt för definitiv bokning.";

                CustomerApprovalBadge.Background =
                    new SolidColorBrush(
                        Color.FromRgb(220, 252, 231));

                CustomerApprovalTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(22, 101, 52));

                CustomerApprovalTextBlock.Text =
                    "✓ Godkänd";
            }
            else
            {
                currentDiscountPercentage = 0;

                CustomerStatusDescriptionTextBlock.Text =
                    "Företaget väntar på godkännande av behörig chef. " +
                    "Bokningen kan endast sparas som preliminär.";

                CustomerApprovalBadge.Background =
                    new SolidColorBrush(
                        Color.FromRgb(254, 243, 199));

                CustomerApprovalTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(180, 83, 9));

                CustomerApprovalTextBlock.Text =
                    "Ej godkänd";

                StatusComboBox.SelectedIndex = 0;
            }
        }

        // ---------------------------------------------------------
        // AUTOMATISK FÖRVALD STATUS UTIFRÅN KUNDTYP
        // ---------------------------------------------------------
        private void SetDefaultBookingStatusForCustomer(Customer customer)
        {
            string defaultStatus =
                customer.CustomerType == "Företagskund" && !customer.IsApproved
                    ? "Preliminär"
                    : "Definitiv";

            foreach (object item in StatusComboBox.Items)
            {
                if (item is ComboBoxItem option &&
                    string.Equals(option.Content?.ToString()?.Trim(),
                        defaultStatus, StringComparison.OrdinalIgnoreCase))
                {
                    StatusComboBox.SelectedItem = option;
                    return;
                }
            }

            // Om statusalternativet saknas i XAML ska vi inte välja fel status.
            throw new InvalidOperationException(
                $"Bokningsstatus '{defaultStatus}' saknas i StatusComboBox.");
        }

        // ---------------------------------------------------------
        // BOKNINGSPERIOD / DATUM
        // ---------------------------------------------------------

        private void BookingPeriodComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            SetNextValidArrivalDate();

            UpdatePeriodInformation();
            UpdateAccommodationRecommendation();
            ClearAccommodationSelection();
        }

        private void BookingSearchCriteria_Changed(
            object sender,
            RoutedEventArgs e)
        {
            if (!IsLoaded || isAdjustingDate)
            {
                return;
            }

            if (CheckInDatePicker.SelectedDate != null)
            {
                DateTime selectedDate =
                    CheckInDatePicker.SelectedDate.Value.Date;

                DateTime adjustedDate =
                    GetNextValidArrivalDate(
                        selectedDate,
                        GetSelectedBookingPeriod());

                if (selectedDate != adjustedDate)
                {
                    isAdjustingDate = true;

                    CheckInDatePicker.SelectedDate =
                        adjustedDate;

                    isAdjustingDate = false;
                }
            }

            UpdatePeriodInformation();
            UpdateAccommodationRecommendation();
            ClearAccommodationSelection();
        }

        private void SetNextValidArrivalDate()
        {
            if (CheckInDatePicker == null ||
                BookingPeriodComboBox == null)
            {
                return;
            }

            string bookingPeriod =
                GetSelectedBookingPeriod();

            if (string.IsNullOrWhiteSpace(bookingPeriod))
            {
                return;
            }

            // När bokningsperioden ändras utgår vi från dagens datum.
            // Då hoppar inte Fre-sön en extra vecka på grund av ett
            // datum som hörde till den tidigare valda perioden.
            DateTime baseDate =
                DateTime.Today;

            DateTime validDate =
                GetNextValidArrivalDate(
                    baseDate,
                    bookingPeriod);

            isAdjustingDate = true;

            CheckInDatePicker.SelectedDate =
                validDate;

            isAdjustingDate = false;
        }

        private DateTime GetNextValidArrivalDate(
            DateTime date,
            string bookingPeriod)
        {
            DayOfWeek requiredDay;

            switch (bookingPeriod)
            {
                case "Vecka":
                case "Sön-fre":
                    requiredDay =
                        DayOfWeek.Sunday;
                    break;

                case "Fre-sön":
                    requiredDay =
                        DayOfWeek.Friday;
                    break;

                default:
                    return date.Date;
            }

            DateTime result =
                date.Date;

            while (result.DayOfWeek != requiredDay)
            {
                result =
                    result.AddDays(1);
            }

            return result;
        }

        private void UpdatePeriodInformation()
        {
            if (CheckInDatePicker == null ||
                BookingPeriodComboBox == null)
            {
                return;
            }

            if (CheckInDatePicker.SelectedDate == null)
            {
                if (SelectedPeriodTextBlock != null)
                {
                    SelectedPeriodTextBlock.Text =
                        "Välj ankomstdatum";
                }

                if (SelectedWeekTextBlock != null)
                {
                    SelectedWeekTextBlock.Text =
                        "-";
                }

                return;
            }

            string bookingPeriod =
                GetSelectedBookingPeriod();

            if (string.IsNullOrWhiteSpace(bookingPeriod))
            {
                if (SelectedPeriodTextBlock != null)
                {
                    SelectedPeriodTextBlock.Text =
                        "Välj bokningsperiod";
                }

                if (SelectedWeekTextBlock != null)
                {
                    SelectedWeekTextBlock.Text =
                        "-";
                }

                return;
            }

            DateTime checkIn =
                CheckInDatePicker.SelectedDate.Value.Date;

            DateTime checkOut =
                accommodationPriceService
                    .GetEndDate(
                        bookingPeriod,
                        checkIn);

            int weekNumber =
                ISOWeek.GetWeekOfYear(checkIn);

            if (SelectedPeriodTextBlock != null)
            {
                SelectedPeriodTextBlock.Text =
                    $"{bookingPeriod} · " +
                    $"{checkIn:yyyy-MM-dd} – {checkOut:yyyy-MM-dd}";
            }

            if (SelectedWeekTextBlock != null)
            {
                SelectedWeekTextBlock.Text =
                    $"Vecka {weekNumber}";
            }
        }

        // ---------------------------------------------------------
        // REKOMMENDATION
        // ---------------------------------------------------------

        private void UpdateAccommodationRecommendation()
        {
            if (RecommendationTitleTextBlock == null ||
                RecommendationTypeTextBlock == null ||
                RecommendationGuestRangeTextBlock == null ||
                RecommendationBedsTextBlock == null ||
                RecommendationSizeTextBlock == null ||
                NumberOfGuestsTextBox == null)
            {
                return;
            }

            if (!int.TryParse(
                    NumberOfGuestsTextBox.Text.Trim(),
                    out int numberOfGuests) ||
                numberOfGuests <= 0)
            {
                RecommendationTitleTextBlock.Text =
                    "Ange antal gäster";

                RecommendationTypeTextBlock.Text =
                    "Lämpligt boende visas här";

                RecommendationGuestRangeTextBlock.Text = "-";
                RecommendationBedsTextBlock.Text = "-";
                RecommendationSizeTextBlock.Text = "-";

                if (RecommendationDescriptionTextBlock != null)
                {
                    RecommendationDescriptionTextBlock.Text = "";
                }

                if (RecommendationTotalTextBlock != null)
                {
                    RecommendationTotalTextBlock.Text = "";
                }

                return;
            }

            if (numberOfGuests <= 4)
            {
                RecommendationTitleTextBlock.Text =
                    numberOfGuests == 1
                        ? "För 1 gäst"
                        : $"För {numberOfGuests} gäster";

                RecommendationTypeTextBlock.Text =
                    "Lägenhet I";

                RecommendationGuestRangeTextBlock.Text =
                    "1–4 gäster";

                RecommendationBedsTextBlock.Text =
                    "4 bäddar";

                RecommendationSizeTextBlock.Text =
                    "50 m²";

                if (RecommendationDescriptionTextBlock != null)
                {
                    RecommendationDescriptionTextBlock.Text =
                        "Enrumslägenhet med kök";
                }

                if (RecommendationTotalTextBlock != null)
                {
                    RecommendationTotalTextBlock.Text =
                        "50 lägenheter";
                }

                return;
            }

            if (numberOfGuests <= 6)
            {
                RecommendationTitleTextBlock.Text =
                    $"För {numberOfGuests} gäster";

                RecommendationTypeTextBlock.Text =
                    "Lägenhet II";

                RecommendationGuestRangeTextBlock.Text =
                    "5–6 gäster";

                RecommendationBedsTextBlock.Text =
                    "6 bäddar";

                RecommendationSizeTextBlock.Text =
                    "70 m²";

                if (RecommendationDescriptionTextBlock != null)
                {
                    RecommendationDescriptionTextBlock.Text =
                        "Tvårumslägenhet med kök";
                }

                if (RecommendationTotalTextBlock != null)
                {
                    RecommendationTotalTextBlock.Text =
                        "35 lägenheter";
                }

                return;
            }

            RecommendationTitleTextBlock.Text =
                $"För {numberOfGuests} gäster";

            RecommendationTypeTextBlock.Text =
                "Inget lämpligt lägenhetsboende";

            RecommendationGuestRangeTextBlock.Text =
                "Max 6 gäster";

            RecommendationBedsTextBlock.Text = "-";
            RecommendationSizeTextBlock.Text = "-";

            if (RecommendationDescriptionTextBlock != null)
            {
                RecommendationDescriptionTextBlock.Text = "";
            }

            if (RecommendationTotalTextBlock != null)
            {
                RecommendationTotalTextBlock.Text = "";
            }
        }

        // ---------------------------------------------------------
        // BOENDE
        // ---------------------------------------------------------

        private void ClearAccommodationSelection()
        {
            availableAccommodations.Clear();

            if (AvailableAccommodationsDataGrid != null)
            {
                AvailableAccommodationsDataGrid.ItemsSource =
                    null;

                AvailableAccommodationsDataGrid.SelectedItem =
                    null;
            }

            if (AccommodationComboBox != null)
            {
                AccommodationComboBox.ItemsSource =
                    null;

                AccommodationComboBox.SelectedItem =
                    null;
            }

            if (SelectedAccommodationInfoTextBlock != null)
            {
                SelectedAccommodationInfoTextBlock.Text =
                    "Inget boende valt";
            }

            if (AvailableCountTextBlock != null)
            {
                AvailableCountTextBlock.Text =
                    "Sök för att visa resultat";
            }

            ClearPriceDisplay();
        }

        private async void ShowAvailableAccommodationsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!TryGetBookingPeriod(
                    out string bookingPeriod,
                    out DateTime checkIn,
                    out DateTime checkOut))
            {
                return;
            }

            if (!TryGetNumberOfGuests(
                    out int numberOfGuests))
            {
                return;
            }

            try
            {
                ShowAvailableAccommodationsButton.IsEnabled =
                    false;

                ShowAvailableAccommodationsButton.Content =
                    "Söker...";

                List<Accommodation> accommodations =
                    await accommodationService
                        .GetAvailableAccommodationsAsync(
                            checkIn,
                            checkOut);

                availableAccommodations =
                    accommodations
                        .Where(a =>
                            a.IsActive &&
                            a.Capacity >= numberOfGuests &&
                            IsPriceAvailable(
                                a,
                                bookingPeriod,
                                checkIn))
                        .OrderBy(a =>
                            a.Capacity)
                        .ThenBy(a =>
                            GetAccommodationPrefix(
                                a.AccommodationNumber))
                        .ThenBy(a =>
                            GetAccommodationNumber(
                                a.AccommodationNumber))
                        .ToList();

                AvailableAccommodationsDataGrid.ItemsSource =
                    availableAccommodations;

                AvailableAccommodationsDataGrid.SelectedItem =
                    null;

                AccommodationComboBox.ItemsSource =
                    availableAccommodations;

                AccommodationComboBox.SelectedItem =
                    null;

                if (availableAccommodations.Count == 0)
                {
                    AvailableCountTextBlock.Text =
                        "0 lediga";

                    SelectedAccommodationInfoTextBlock.Text =
                        "Inget boende tillgängligt";

                    MessageBox.Show(
                        "Det finns inga lediga boenden med rätt kapacitet " +
                        "och pris för den valda perioden.",
                        "Inga lediga boenden",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    return;
                }

                AvailableCountTextBlock.Text =
                    $"{availableAccommodations.Count} lediga";

                SelectedAccommodationInfoTextBlock.Text =
                    "Välj ett boende i listan.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Lediga boenden kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                ShowAvailableAccommodationsButton.IsEnabled =
                    true;

                ShowAvailableAccommodationsButton.Content =
                    "Sök lediga boenden";
            }
        }

        private bool IsPriceAvailable(
            Accommodation accommodation,
            string bookingPeriod,
            DateTime checkIn)
        {
            string? accommodationType =
                accommodation.AccommodationType?.Name;

            if (string.IsNullOrWhiteSpace(accommodationType))
            {
                return false;
            }

            try
            {
                return accommodationPriceService
                    .IsPeriodAvailable(
                        accommodationType,
                        bookingPeriod,
                        checkIn);
            }
            catch
            {
                return false;
            }
        }

        private void AvailableAccommodationsDataGrid_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (AvailableAccommodationsDataGrid.SelectedItem
                is not Accommodation accommodation)
            {
                AccommodationComboBox.SelectedItem = null;

                SelectedAccommodationInfoTextBlock.Text =
                    "Inget boende valt";

                ClearPriceDisplay();

                return;
            }

            AccommodationComboBox.SelectedItem =
                accommodation;

            ShowSelectedAccommodation(
                accommodation);
        }

        private void AccommodationComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (AccommodationComboBox.SelectedItem
                is not Accommodation accommodation)
            {
                return;
            }

            ShowSelectedAccommodation(
                accommodation);
        }

        private void ShowSelectedAccommodation(
            Accommodation accommodation)
        {
            string typeName =
                accommodation.AccommodationType?.Name
                ?? "Okänd typ";

            string bookingPeriod =
                GetSelectedBookingPeriod();

            if (CheckInDatePicker.SelectedDate == null)
            {
                return;
            }

            DateTime checkIn =
                CheckInDatePicker.SelectedDate.Value.Date;

            int weekNumber =
                ISOWeek.GetWeekOfYear(checkIn);

            try
            {
                decimal originalPrice =
                    accommodationPriceService.GetPrice(
                        typeName,
                        bookingPeriod,
                        checkIn);

                SelectedAccommodationInfoTextBlock.Text =
                    $"{accommodation.AccommodationNumber} · " +
                    $"{typeName}\n" +
                    $"{accommodation.Capacity} bäddar";

                if (SelectedPeriodTextBlock != null)
                {
                    DateTime checkOut =
                        accommodationPriceService.GetEndDate(
                            bookingPeriod,
                            checkIn);

                    SelectedPeriodTextBlock.Text =
                        $"{bookingPeriod} · " +
                        $"{checkIn:yyyy-MM-dd} – {checkOut:yyyy-MM-dd}";
                }

                if (SelectedWeekTextBlock != null)
                {
                    SelectedWeekTextBlock.Text =
                        $"Vecka {weekNumber}";
                }

                SetPrice(
                    originalPrice,
                    currentDiscountPercentage);
            }
            catch (Exception ex)
            {
                ClearPriceDisplay();

                MessageBox.Show(
                    "Priset kunde inte beräknas.\n\n" +
                    ex.Message,
                    "Pris saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void RecalculateSelectedAccommodationPrice()
        {
            if (AvailableAccommodationsDataGrid?.SelectedItem
                is Accommodation accommodation)
            {
                ShowSelectedAccommodation(
                    accommodation);
            }
        }

        // ---------------------------------------------------------
        // PRIS / RABATT
        // ---------------------------------------------------------

        private void SetPrice(
            decimal originalPrice,
            decimal discountPercentage)
        {
            if (discountPercentage < 0)
            {
                discountPercentage = 0;
            }

            if (discountPercentage > 100)
            {
                discountPercentage = 100;
            }

            decimal discountAmount =
                Math.Round(
                    originalPrice *
                    (discountPercentage / 100m),
                    2,
                    MidpointRounding.AwayFromZero);

            currentOriginalAccommodationPrice =
                originalPrice;

            currentAccommodationPriceAfterDiscount =
                originalPrice - discountAmount;

            OriginalPriceTextBlock.Text =
                $"{originalPrice:N0} kr";

            if (discountAmount > 0)
            {
                DiscountPriceRow.Visibility =
                    Visibility.Visible;

                DiscountLabelTextBlock.Text =
                    $"Rabatt ({discountPercentage:0.##} %)";

                DiscountAmountTextBlock.Text =
                    $"-{discountAmount:N0} kr";
            }
            else
            {
                DiscountPriceRow.Visibility =
                    Visibility.Collapsed;

                DiscountLabelTextBlock.Text =
                    "Rabatt";

                DiscountAmountTextBlock.Text =
                    "-";
            }

            UpdateTotalPriceWithCancellationProtection();
        }


        private void CancellationProtectionCheckBox_Changed(
            object sender,
            RoutedEventArgs e)
        {
            UpdateTotalPriceWithCancellationProtection();
        }


        private void UpdateTotalPriceWithCancellationProtection()
        {
            bool hasCancellationProtection =
                CancellationProtectionCheckBox?.IsChecked == true;

            if (CancellationProtectionPriceRow != null)
            {
                CancellationProtectionPriceRow.Visibility =
                    hasCancellationProtection
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }

            if (currentOriginalAccommodationPrice <= 0)
            {
                if (CalculatedTotalPriceTextBlock != null)
                {
                    CalculatedTotalPriceTextBlock.Text =
                        "-";
                }

                if (TotalPriceTextBox != null)
                {
                    TotalPriceTextBox.Text =
                        "0";
                }

                return;
            }

            decimal cancellationProtectionAmount =
                hasCancellationProtection
                    ? CancellationProtectionPrice
                    : 0m;

            decimal totalPrice =
                currentAccommodationPriceAfterDiscount +
                cancellationProtectionAmount;

            CalculatedTotalPriceTextBlock.Text =
                $"{totalPrice:N0} kr";

            TotalPriceTextBox.Text =
                totalPrice.ToString(
                    CultureInfo.InvariantCulture);
        }


        private void ClearPriceDisplay()
        {
            currentOriginalAccommodationPrice = 0m;
            currentAccommodationPriceAfterDiscount = 0m;

            if (OriginalPriceTextBlock != null)
            {
                OriginalPriceTextBlock.Text = "-";
            }

            if (DiscountPriceRow != null)
            {
                DiscountPriceRow.Visibility =
                    Visibility.Collapsed;
            }

            if (DiscountLabelTextBlock != null)
            {
                DiscountLabelTextBlock.Text =
                    "Rabatt";
            }

            if (DiscountAmountTextBlock != null)
            {
                DiscountAmountTextBlock.Text =
                    "-";
            }

            if (CancellationProtectionPriceRow != null)
            {
                CancellationProtectionPriceRow.Visibility =
                    CancellationProtectionCheckBox?.IsChecked == true
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }

            if (CalculatedTotalPriceTextBlock != null)
            {
                CalculatedTotalPriceTextBlock.Text =
                    "-";
            }

            if (TotalPriceTextBox != null)
            {
                TotalPriceTextBox.Text =
                    "0";
            }
        }

        // ---------------------------------------------------------
        // SPARA BOKNING
        // ---------------------------------------------------------

        private async void SaveButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (CustomerComboBox.SelectedItem
                is not Customer selectedCustomer)
            {
                MessageBox.Show(
                    "Välj en kund.",
                    "Kund saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            if (!TryGetBookingPeriod(
                    out string bookingPeriod,
                    out DateTime checkIn,
                    out DateTime checkOut))
            {
                return;
            }

            if (!TryGetNumberOfGuests(
                    out int numberOfGuests))
            {
                return;
            }

            if (AvailableAccommodationsDataGrid.SelectedItem
                is not Accommodation selectedAccommodation)
            {
                MessageBox.Show(
                    "Sök efter lediga boenden och välj ett boende i listan.",
                    "Boende saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            if (numberOfGuests >
                selectedAccommodation.Capacity)
            {
                MessageBox.Show(
                    "Det valda boendet har plats för högst " +
                    $"{selectedAccommodation.Capacity} gäster.",
                    "För många gäster",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            string typeName =
                selectedAccommodation
                    .AccommodationType?.Name ?? "";

            decimal originalPrice;

            try
            {
                originalPrice =
                    accommodationPriceService.GetPrice(
                        typeName,
                        bookingPeriod,
                        checkIn);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningen kan inte sparas eftersom priset " +
                    "inte kunde beräknas.\n\n" +
                    ex.Message,
                    "Pris saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            decimal discountPercentage =
                currentDiscountPercentage;

            if (discountPercentage < 0)
            {
                discountPercentage = 0;
            }

            if (discountPercentage > 100)
            {
                discountPercentage = 100;
            }

            decimal discountAmount =
                Math.Round(
                    originalPrice *
                    (discountPercentage / 100m),
                    2,
                    MidpointRounding.AwayFromZero);

            decimal accommodationPriceAfterDiscount =
                originalPrice - discountAmount;

            // Moms beräknas från det rabatterade priset inklusive moms.
            // Korttidslogi: 12 %. Kontrollera att tjänsten är klassificerad
            // som momspliktig logi enligt verksamhetens beslut.
            const decimal accommodationVatRate = 12m;
            var accommodationVat = VatCalculationService.FromGross(
                accommodationPriceAfterDiscount, accommodationVatRate);

            bool hasCancellationProtection =
                CancellationProtectionCheckBox.IsChecked == true;

            decimal cancellationProtectionAmount =
                hasCancellationProtection
                    ? CancellationProtectionPrice
                    : 0m;

            // Rabatt gäller logi. Avbeställningsskyddet läggs
            // som separat tjänst efter logirabatten.
            decimal totalPrice =
                accommodationPriceAfterDiscount +
                cancellationProtectionAmount;

            string status =
                GetSelectedStatus();

            // =====================================================
            // EJ GODKÄND FÖRETAGSKUND
            // =====================================================

            if (selectedCustomer.CustomerType == "Företagskund" &&
                !selectedCustomer.IsApproved &&
                status == "Definitiv")
            {
                StatusComboBox.SelectedIndex = 0;

                MessageBox.Show(
                    "Företagskunden är ännu inte godkänd.\n\n" +
                    "Bokningen kan endast sparas som preliminär tills " +
                    "behörig chef har fastställt rabatt och kreditgräns " +
                    "och godkänt företaget.",
                    "Företagskund väntar på godkännande",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // =====================================================
            // PRIVATKUND – SAMMANLAGD KREDITGRÄNS 12 000 KR
            // =====================================================
            // Bara definitiva kreditbokningar ingår. Preliminära
            // bokningar godtas utan att kreditgränsen förbrukas.
            if (selectedCustomer.CustomerType != "Företagskund" &&
                status == "Definitiv")
            {
                try
                {
                    decimal usedCredit = await bookingService
                        .GetUsedCreditAsync(selectedCustomer.CustomerId);

                    bool withinLimit = await bookingService
                        .IsWithinCreditLimitAsync(selectedCustomer, totalPrice);

                    if (!withinLimit)
                    {
                        decimal availableCredit = await bookingService
                            .GetAvailableCreditAsync(selectedCustomer);

                        decimal exceeded = Math.Max(0m,
                            usedCredit + totalPrice - BookingService.PrivateCustomerCreditLimit);

                        StatusComboBox.SelectedIndex = 0;

                        MessageBox.Show(
                            "Privatkundens sammanlagda kreditgräns överskrids.\n\n" +
                            $"Kreditgräns: {BookingService.PrivateCustomerCreditLimit:N0} kr\n" +
                            $"Obetald kredit: {usedCredit:N0} kr\n" +
                            $"Tillgänglig kredit: {availableCredit:N0} kr\n" +
                            $"Ny bokning: {totalPrice:N0} kr\n\n" +
                            $"Gränsen skulle överskridas med {exceeded:N0} kr.\n\n" +
                            "Status har ändrats till Preliminär. Kontrollera status och " +
                            "spara bokningen igen om du vill behålla reservationen.",
                            "Privatkund – kreditgränsen överskrids",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Privatkundens kredit kunde inte kontrolleras.\n\n" + ex.Message,
                        "Kreditkontroll misslyckades",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }
            }

            // =====================================================
            // KREDITKONTROLL FÖR GODKÄND FÖRETAGSKUND
            // =====================================================

            if (selectedCustomer.CustomerType == "Företagskund" &&
                selectedCustomer.IsApproved &&
                status == "Definitiv")
            {
                try
                {
                    decimal usedCredit =
                        await bookingService.GetUsedCreditAsync(
                            selectedCustomer.CustomerId);

                    decimal availableCredit =
                        await bookingService.GetAvailableCreditAsync(
                            selectedCustomer);

                    bool isWithinCreditLimit =
                        await bookingService.IsWithinCreditLimitAsync(
                            selectedCustomer,
                            totalPrice);

                    if (!isWithinCreditLimit)
                    {
                        decimal totalAfterBooking =
                            usedCredit + totalPrice;

                        decimal exceededAmount =
                            totalAfterBooking -
                            selectedCustomer.CreditLimit;

                        StatusComboBox.SelectedIndex = 0;

                        MessageBox.Show(
                            $"Företagets kreditgräns överskrids.\n\n" +
                            $"Kreditgräns: {selectedCustomer.CreditLimit:N0} kr\n" +
                            $"Utnyttjad kredit: {usedCredit:N0} kr\n" +
                            $"Tillgänglig kredit: {availableCredit:N0} kr\n" +
                            $"Ny bokning: {totalPrice:N0} kr\n\n" +
                            $"Kreditgränsen skulle överskridas med " +
                            $"{exceededAmount:N0} kr.\n\n" +
                            "Bokningen kan därför inte sparas som definitiv. " +
                            "Status har ändrats till Preliminär.",
                            "Kreditgränsen överskrids",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);

                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Företagets kreditgräns kunde inte kontrolleras.\n\n" +
                        ex.Message,
                        "Kreditkontroll misslyckades",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }
            }

            try
            {
                bool isStillAvailable =
                    await accommodationService
                        .IsAccommodationAvailableAsync(
                            selectedAccommodation
                                .AccommodationId,
                            checkIn,
                            checkOut);

                if (!isStillAvailable)
                {
                    MessageBox.Show(
                        "Boendet är inte längre ledigt under den " +
                        "valda perioden. Sök efter lediga boenden igen.",
                        "Boendet är inte tillgängligt",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    ClearAccommodationSelection();

                    return;
                }

                Booking booking =
                    new Booking
                    {
                        CustomerId =
                            selectedCustomer.CustomerId,

                        CustomerName =
                            selectedCustomer.Name,

                        AccommodationType =
                            typeName,

                        AccommodationNumber =
                            selectedAccommodation
                                .AccommodationNumber,

                        CheckInDate =
                            checkIn,

                        CheckOutDate =
                            checkOut,

                        NumberOfGuests =
                            numberOfGuests,

                        Status =
                            status,

                        Comment =
                            CommentTextBox.Text.Trim(),

                        // Slutpriset efter rabatt.
                        TotalPrice =
                            totalPrice,

                        // Rabattens faktiska belopp sparas
                        // på bokningen.
                        DiscountAmount =
                            discountAmount,

                        // Separat momsfritt avbeställningsskydd påverkar inte logins moms.
                        VatAmount = accommodationVat.VatAmount,

                        BookingItems =
                            new List<BookingItem>
                            {
                                new BookingItem
                                {
                                    ServiceType =
                                        "Accommodation",

                                    AccommodationId =
                                        selectedAccommodation
                                            .AccommodationId,

                                    StartDate =
                                        checkIn,

                                    EndDate =
                                        checkOut,

                                    Quantity =
                                        1,

                                    // Ordinarie pris sparas.
                                    UnitPrice =
                                        originalPrice,

                                    // Rabatt i kronor sparas.
                                    DiscountAmount =
                                        discountAmount,

                                    VatRate =
                                        accommodationVatRate,

                                    VatClassification =
                                        "Taxable",

                                    VatAmount =
                                        accommodationVat.VatAmount,

                                    // Endast logins slutpris efter rabatt.
                                    // Avbeställningsskydd sparas som egen tjänst.
                                    TotalAmount =
                                        accommodationPriceAfterDiscount,

                                    Status =
                                        status,

                                    Comment =
                                        ""
                                }
                            }
                    };

                if (hasCancellationProtection)
                {
                    booking.BookingItems.Add(
                        new BookingItem
                        {
                            ServiceType =
                                "CancellationProtection",

                            AccommodationId =
                                null,

                            StartDate =
                                checkIn,

                            EndDate =
                                checkOut,

                            Quantity =
                                1,

                            UnitPrice =
                                CancellationProtectionPrice,

                            DiscountAmount =
                                0,

                            // Frivilligt, separat debiterat avbeställningsskydd:
                            // momsfri försäkringstjänst enligt Skatteverkets vägledning.
                            // 0 % i kombination med Exempt betyder fastställd momsfrihet.
                            VatRate = 0m,

                            VatClassification = "Exempt",

                            VatAmount = 0m,

                            TotalAmount =
                                CancellationProtectionPrice,

                            Status =
                                status,

                            Comment =
                                "Avbeställningsskydd 300 kr. " +
                                "Sista betalnings- och avbokningsdag " +
                                "är 5 dagar före ankomst."
                        });
                }

                await bookingService
                    .AddBookingAsync(
                        booking);

                // Mejlet skickas först efter att bokningen är sparad.
                // E-postfel ska aldrig radera eller ångra en lyckad bokning.
                string emailInformation;
                try
                {
                    await new BookingConfirmationEmailService()
                        .SendAsync(booking, selectedCustomer);
                    emailInformation = "Bokningsmejl skickat till: " + selectedCustomer.Email;
                }
                catch (Exception emailEx)
                {
                    emailInformation = "Bokningen är sparad, men mejlet kunde inte skickas.\n" +
                                       "Orsak: " + emailEx.Message;
                }

                string discountInformation =
                    discountAmount > 0
                        ? $"Ordinarie pris: {originalPrice:N0} kr\n" +
                          $"Rabatt ({discountPercentage:0.##} %): " +
                          $"-{discountAmount:N0} kr\n"
                        : "";

                string cancellationProtectionInformation =
                    hasCancellationProtection
                        ? $"Avbeställningsskydd: +{CancellationProtectionPrice:N0} kr\n"
                        : "Avbeställningsskydd: Nej\n";

                MessageBox.Show(
                    $"Bokningen har registrerats.\n\n" +
                    $"Bokningsnummer: {booking.BookingNumber}\n" +
                    $"Boende: {selectedAccommodation.AccommodationNumber}\n" +
                    $"Period: {bookingPeriod}\n" +
                    $"Ankomst: {checkIn:yyyy-MM-dd}\n" +
                    $"Avresa: {checkOut:yyyy-MM-dd}\n" +
                    discountInformation +
                    cancellationProtectionInformation +
                    $"Totalpris: {totalPrice:N0} kr\n\n" +
                    emailInformation,
                    "Bokning sparad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                BookingSaved?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningen kunde inte sparas.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ---------------------------------------------------------
        // AVBRYT
        // ---------------------------------------------------------

        private void CancelButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            CancelRequested?.Invoke(
                this,
                EventArgs.Empty);
        }

        // ---------------------------------------------------------
        // HJÄLPMETODER
        // ---------------------------------------------------------

        private bool TryGetBookingPeriod(
            out string bookingPeriod,
            out DateTime checkIn,
            out DateTime checkOut)
        {
            bookingPeriod =
                GetSelectedBookingPeriod();

            checkIn = default;
            checkOut = default;

            if (string.IsNullOrWhiteSpace(
                    bookingPeriod))
            {
                MessageBox.Show(
                    "Välj en bokningsperiod.",
                    "Bokningsperiod saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return false;
            }

            if (CheckInDatePicker.SelectedDate == null)
            {
                SetNextValidArrivalDate();
            }

            if (CheckInDatePicker.SelectedDate == null)
            {
                MessageBox.Show(
                    "Ankomstdatum kunde inte bestämmas.",
                    "Ankomstdatum saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return false;
            }

            checkIn =
                CheckInDatePicker
                    .SelectedDate.Value.Date;

            if (!accommodationPriceService
                    .IsValidStartDate(
                        bookingPeriod,
                        checkIn))
            {
                checkIn =
                    GetNextValidArrivalDate(
                        checkIn,
                        bookingPeriod);

                isAdjustingDate = true;

                CheckInDatePicker.SelectedDate =
                    checkIn;

                isAdjustingDate = false;

                UpdatePeriodInformation();
                ClearAccommodationSelection();
            }

            checkOut =
                accommodationPriceService
                    .GetEndDate(
                        bookingPeriod,
                        checkIn);

            return true;
        }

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

        private bool TryGetNumberOfGuests(
            out int numberOfGuests)
        {
            if (!int.TryParse(
                    NumberOfGuestsTextBox.Text,
                    out numberOfGuests) ||
                numberOfGuests <= 0)
            {
                MessageBox.Show(
                    "Antal gäster måste vara ett positivt heltal.",
                    "Felaktigt antal gäster",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                NumberOfGuestsTextBox.Focus();

                return false;
            }

            return true;
        }

        private string GetSelectedStatus()
        {
            if (StatusComboBox.SelectedItem
                is ComboBoxItem statusItem)
            {
                return statusItem.Content?.ToString()
                    ?? "Preliminär";
            }

            return "Preliminär";
        }

        private static string GetAccommodationPrefix(
            string accommodationNumber)
        {
            if (string.IsNullOrWhiteSpace(
                    accommodationNumber))
            {
                return "";
            }

            return new string(
                accommodationNumber
                    .TakeWhile(char.IsLetter)
                    .ToArray());
        }

        private static int GetAccommodationNumber(
            string accommodationNumber)
        {
            if (string.IsNullOrWhiteSpace(
                    accommodationNumber))
            {
                return 0;
            }

            string numberPart =
                new string(
                    accommodationNumber
                        .SkipWhile(char.IsLetter)
                        .ToArray());

            return int.TryParse(
                numberPart,
                out int number)
                    ? number
                    : 0;
        }
    }
}