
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
    public partial class BookingsView : UserControl
    {
        private readonly BookingService bookingService;

        private List<Booking> allBookings =
            new List<Booking>();

        // En pågående hämtning delas av alla anrop till samma vy.
        private Task? currentLoadTask;

        public event EventHandler? NewBookingRequested;

        public event EventHandler<Booking>? BookingDetailsRequested;


        // =========================================================
        // KONSTRUKTOR
        // =========================================================

        private readonly bool readOnly;

        public BookingsView(bool readOnly = false)
        {
            InitializeComponent();
            this.readOnly = readOnly;
            if (readOnly)
                NewBookingButton.Visibility = Visibility.Collapsed;

            bookingService =
                new BookingService();

            Loaded +=
                BookingsView_Loaded;
        }


        // =========================================================
        // LADDA SIDAN
        // =========================================================

        private async void BookingsView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await LoadBookingsAsync();
        }


        // =========================================================
        // LADDA ALLA BOKNINGAR
        // =========================================================

        private Task LoadBookingsAsync()
        {
            // Starta inte en ny SQL-hämtning om en redan pågår.
            if (currentLoadTask != null && !currentLoadTask.IsCompleted)
            {
                return currentLoadTask;
            }

            currentLoadTask = LoadBookingsCoreAsync();
            return currentLoadTask;
        }

        private async Task LoadBookingsCoreAsync()
        {
            try
            {
                List<Booking> bookings =
                    await bookingService.GetAllBookingsAsync();

                allBookings = bookings;

                // Behåll användarens sökning även när laddningen är färdig.
                string searchText = SearchTextBox.Text.Trim();

                if (string.IsNullOrWhiteSpace(searchText))
                {
                    ShowBookings(allBookings);
                }
                else
                {
                    ShowBookings(allBookings.Where(b =>
                        ContainsSearchText(b, searchText.ToLowerInvariant())));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningarna kunde inte hämtas.\n\n" + ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // =========================================================
        // VISA BOKNINGAR
        // =========================================================

        private void ShowBookings(
            IEnumerable<Booking> bookings)
        {
            List<BookingListItem> bookingItems =
                bookings
                    .OrderBy(b =>
                        b.CheckInDate)
                    .ThenBy(b =>
                        b.CheckOutDate)
                    .ThenBy(b =>
                        b.BookingNumber)
                    .Select(b =>
                        new BookingListItem
                        {
                            BookingId =
                                b.BookingId,

                            BookingNumber =
                                b.BookingNumber,

                            CustomerName =
                                b.CustomerName,

                            AccommodationNumber =
                                b.AccommodationNumber,

                            AccommodationType =
                                b.AccommodationType,

                            BookingPeriod =
                                GetBookingPeriod(
                                    b.CheckInDate,
                                    b.CheckOutDate),

                            CheckInDate =
                                b.CheckInDate,

                            CheckOutDate =
                                b.CheckOutDate,

                            NumberOfGuests =
                                b.NumberOfGuests,

                            Status =
                                b.Status,

                            PaymentStatus =
                                GetPaymentStatus(b),

                            TotalPrice =
                                b.TotalPrice
                        })
                    .ToList();

            BookingsDataGrid.ItemsSource =
                bookingItems;
        }


        // =========================================================
        // BETALNINGSSTATUS – ENDAST BOENDE, INTE SKIDSHOP/SKIDSKOLA
        // Samma förfalloregler som BookingDetailsView.
        // Beräknas vid varje hämtning, sparas inte i databasen.
        // =========================================================
        private static string GetPaymentStatus(Booking booking)
        {
            // Preliminära och avbokade bokningar följs upp separat.
            if (booking.Status == "Avbokad" || booking.Status == "Preliminär")
                return "Ej aktuell";

            decimal paidAmount = booking.Payments?
                .Where(p => p.RentalId == null &&
                            p.SkiSchoolEnrollmentId == null &&
                            (p.Status == "Betald" || p.Status == "Delbetald"))
                .Sum(p => p.Amount) ?? 0m;

            decimal total = Math.Max(0m, booking.TotalPrice);
            decimal remaining = Math.Max(0m, total - paidAmount);
            if (remaining <= 0.009m)
                return "Betald";

            bool immediatePayment =
                booking.CreatedAt.Date >= booking.CheckInDate.Date.AddDays(-30);

            DateTime dueDate;
            if (immediatePayment)
            {
                dueDate = booking.CreatedAt.Date;
            }
            else
            {
                decimal firstPayment = Math.Round(total * 0.20m, 2,
                    MidpointRounding.AwayFromZero);

                if (paidAmount + 0.009m < firstPayment)
                {
                    dueDate = booking.CreatedAt.Date.AddDays(30);
                }
                else
                {
                    bool hasCancellationProtection = booking.BookingItems?.Any(item =>
                        item.ServiceType == "CancellationProtection" &&
                        item.Status != "Avbokad") == true;
                    dueDate = booking.CheckInDate.Date.AddDays(
                        hasCancellationProtection ? -5 : -30);
                }
            }

            if (dueDate < DateTime.Today)
                return "Försenad";

            return paidAmount > 0m ? "Delbetald" : "Obetald";
        }

        // =========================================================
        // RÄKNA UT BOKNINGSPERIOD
        // =========================================================

        private static string GetBookingPeriod(
            DateTime checkInDate,
            DateTime checkOutDate)
        {
            DateTime checkIn =
                checkInDate.Date;

            DateTime checkOut =
                checkOutDate.Date;

            int numberOfDays =
                (checkOut - checkIn).Days;


            // VECKA: söndag till söndag
            if (checkIn.DayOfWeek ==
                    DayOfWeek.Sunday &&
                checkOut.DayOfWeek ==
                    DayOfWeek.Sunday &&
                numberOfDays == 7)
            {
                return "Vecka";
            }


            // SÖN-FRE: söndag till fredag
            if (checkIn.DayOfWeek ==
                    DayOfWeek.Sunday &&
                checkOut.DayOfWeek ==
                    DayOfWeek.Friday &&
                numberOfDays == 5)
            {
                return "Sön-fre";
            }


            // FRE-SÖN: fredag till söndag
            if (checkIn.DayOfWeek ==
                    DayOfWeek.Friday &&
                checkOut.DayOfWeek ==
                    DayOfWeek.Sunday &&
                numberOfDays == 2)
            {
                return "Fre-sön";
            }


            // Äldre eller annan bokning
            return "Annan";
        }


        // =========================================================
        // SÖKNING
        // =========================================================

        private void SearchTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            try
            {
                string searchText =
                    SearchTextBox.Text
                        .Trim();

                if (string.IsNullOrWhiteSpace(
                        searchText))
                {
                    ShowBookings(
                        allBookings);

                    return;
                }

                string search =
                    searchText.ToLower();

                List<Booking> filteredBookings =
                    allBookings
                        .Where(b =>
                            ContainsSearchText(
                                b,
                                search))
                        .ToList();

                ShowBookings(
                    filteredBookings);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Sökningen kunde inte genomföras.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // KONTROLLERA SÖKTEXT
        // =========================================================

        private static bool ContainsSearchText(
            Booking booking,
            string searchText)
        {
            string bookingPeriod =
                GetBookingPeriod(
                    booking.CheckInDate,
                    booking.CheckOutDate);

            return
                Contains(
                    booking.BookingNumber,
                    searchText) ||

                Contains(
                    booking.CustomerName,
                    searchText) ||

                Contains(
                    booking.AccommodationNumber,
                    searchText) ||

                Contains(
                    booking.AccommodationType,
                    searchText) ||

                Contains(
                    booking.Status,
                    searchText) ||

                Contains(
                    GetPaymentStatus(booking),
                    searchText) ||

                Contains(
                    bookingPeriod,
                    searchText) ||

                booking.CheckInDate
                    .ToString("yyyy-MM-dd")
                    .Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase) ||

                booking.CheckOutDate
                    .ToString("yyyy-MM-dd")
                    .Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase);
        }


        private static bool Contains(
            string? value,
            string searchText)
        {
            if (string.IsNullOrWhiteSpace(
                    value))
            {
                return false;
            }

            return value.Contains(
                searchText,
                StringComparison.OrdinalIgnoreCase);
        }


        // =========================================================
        // NY BOKNING
        // =========================================================

        private void NewBookingButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (readOnly) return;
            NewBookingRequested?.Invoke(
                this,
                EventArgs.Empty);
        }


        // =========================================================
        // ÖPPNA BOKNING
        // =========================================================

        private async void BookingsDataGrid_MouseDoubleClick(
            object sender,
            MouseButtonEventArgs e)
        {
            if (BookingsDataGrid.SelectedItem
                is not BookingListItem selectedBooking)
            {
                return;
            }

            try
            {
                Booking? booking =
                    await bookingService
                        .GetBookingByIdAsync(
                            selectedBooking.BookingId);

                if (booking == null)
                {
                    MessageBox.Show(
                        "Bokningen kunde inte hittas.",
                        "Bokning saknas",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    await LoadBookingsAsync();

                    return;
                }

                BookingDetailsRequested?.Invoke(
                    this,
                    booking);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningen kunde inte öppnas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // UPPDATERA LISTAN
        // =========================================================

        public async Task RefreshAsync()
        {
            // Om en hämtning redan pågår, vänta klart och hämta sedan
            // på nytt så att ändringar alltid syns i listan.
            if (currentLoadTask != null && !currentLoadTask.IsCompleted)
            {
                await currentLoadTask;
            }

            await LoadBookingsAsync();
        }


        // =========================================================
        // VISNINGSMODELL FÖR BOKNINGSLISTAN
        // =========================================================

        private class BookingListItem
        {
            public int BookingId
            {
                get;
                set;
            }

            public string BookingNumber
            {
                get;
                set;
            } = "";

            public string CustomerName
            {
                get;
                set;
            } = "";

            public string AccommodationNumber
            {
                get;
                set;
            } = "";

            public string AccommodationType
            {
                get;
                set;
            } = "";

            public string BookingPeriod
            {
                get;
                set;
            } = "";

            public DateTime CheckInDate
            {
                get;
                set;
            }

            public DateTime CheckOutDate
            {
                get;
                set;
            }

            public int NumberOfGuests
            {
                get;
                set;
            }

            public string Status
            {
                get;
                set;
            } = "";

            public string PaymentStatus { get; set; } = "";

            public decimal TotalPrice
            {
                get;
                set;
            }
        }
    }
}
