using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class BookingDetailsView : UserControl
    {
        // Visar endast vald flik. Alla kontroller finns kvar och behåller sina namn.
        private void ShowDetailsTab(string selectedTab)
        {
            if (BookingTabPanel == null || PaymentTabPanel == null || EmailTabPanel == null)
                return;

            BookingTabPanel.Visibility = selectedTab == "Bokning" ? Visibility.Visible : Visibility.Collapsed;
            PaymentTabPanel.Visibility = selectedTab == "Betalning" ? Visibility.Visible : Visibility.Collapsed;
            EmailTabPanel.Visibility = selectedTab == "E-post" ? Visibility.Visible : Visibility.Collapsed;

            StyleTabButton(BookingTabButton, selectedTab == "Bokning");
            StyleTabButton(PaymentTabButton, selectedTab == "Betalning");
            StyleTabButton(EmailTabButton, selectedTab == "E-post");
        }

        private static void StyleTabButton(Button button, bool active)
        {
            if (button == null) return;
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Colors.Transparent);
            button.Foreground = new System.Windows.Media.SolidColorBrush(
                active ? System.Windows.Media.Color.FromRgb(30, 79, 140)
                       : System.Windows.Media.Color.FromRgb(100, 116, 139));
            button.BorderBrush = new System.Windows.Media.SolidColorBrush(
                active ? System.Windows.Media.Color.FromRgb(30, 79, 140)
                       : System.Windows.Media.Colors.Transparent);
            button.BorderThickness = new Thickness(0, 0, 0, active ? 2 : 0);
        }

        private void BookingTabButton_Click(object sender, RoutedEventArgs e) => ShowDetailsTab("Bokning");
        private void PaymentTabButton_Click(object sender, RoutedEventArgs e) => ShowDetailsTab("Betalning");
        private void EmailTabButton_Click(object sender, RoutedEventArgs e) => ShowDetailsTab("E-post");

        private readonly BookingService bookingService;
        private readonly CustomerService customerService;
        private readonly Booking booking;
        private readonly bool readOnly;

        // Ekonomi får se bokningen och dess betalnings- och e-posthistorik,
        // men inga operationer som ändrar bokning, betalningar eller mejl.
        private void ApplyReadOnlyMode()
        {
            if (!readOnly) return;
            LockForViewing(BookingTabPanel);
            LockForViewing(PaymentTabPanel);
            LockForViewing(EmailTabPanel);
            if (changeAccommodationButton != null)
                changeAccommodationButton.Visibility = Visibility.Collapsed;
        }

        private static void LockForViewing(DependencyObject root)
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
                LockForViewing(System.Windows.Media.VisualTreeHelper.GetChild(root, i));
            if (root is TextBox input) input.IsReadOnly = true;
            else if (root is ComboBox choice) choice.IsEnabled = false;
            else if (root is DatePicker date) date.IsEnabled = false;
            else if (root is Button action) action.Visibility = Visibility.Collapsed;
        }

        private bool isLoadingBooking;
        private bool isSendingEmailAgain;
        private AccommodationChoice? pendingAccommodation;
        private Button? changeAccommodationButton;

        private sealed class AccommodationChoice
        {
            public int Id { get; set; }
            public string Number { get; set; } = "";
            public string Type { get; set; } = "";
            public int Capacity { get; set; }
            public override string ToString() => $"{Number} – {Type} ({Capacity} bäddar)";
        }

        private void SetupAccommodationChange()
        {
            if (changeAccommodationButton != null) return;
            if (AccommodationTextBox.Parent is not Panel panel) return;
            var button = new Button
            {
                Content = "Byt boende  →",
                Height = 35,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(0, 9, 0, 0),
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(30, 79, 140)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            int index = panel.Children.IndexOf(AccommodationTextBox);
            panel.Children.Insert(index + 1, button);
            changeAccommodationButton = button;
            button.Click += async (_, _) => await OpenAccommodationChangeAsync();
            UpdateChangeAccommodationButton();
        }

        private void UpdateChangeAccommodationButton()
        {
            if (changeAccommodationButton != null)
                changeAccommodationButton.IsEnabled = booking.Status != "Avbokad" &&
                    !booking.CheckedInAt.HasValue && !booking.CheckedOutAt.HasValue;
        }

        private async System.Threading.Tasks.Task OpenAccommodationChangeAsync()
        {
            if (readOnly) return;
            if (booking.Status == "Avbokad" || booking.CheckedInAt.HasValue ||
                booking.CheckedOutAt.HasValue) return;

            if (CheckInDatePicker.SelectedDate == null ||
                !int.TryParse(NumberOfGuestsTextBox.Text, out int guests) || guests < 1)
            {
                MessageBox.Show("Välj giltigt datum och antal gäster först.", "Byt boende",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string period = GetSelectedBookingPeriod();
            DateTime from = GetNextOrSameDay(CheckInDatePicker.SelectedDate.Value.Date,
                GetRequiredCheckInDay(period));
            DateTime until = GetCheckOutDate(from, period);

            List<AccommodationChoice> available;
            try
            {
                // Upptagna och möjliga boenden hämtas via servicen (vyn känner inte till databasen).
                var changeData = await new BookingDetailsService()
                    .GetAccommodationChangeDataAsync(booking.BookingId, from, until, guests);
                var takenIds = changeData.TakenIds;
                var accommodations = changeData.Accommodations;
                available = accommodations
                    .Where(a => !takenIds.Contains(a.AccommodationId) && a.AccommodationType != null &&
                        (string.Equals(a.AccommodationType.Name, "Lägenhet I", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(a.AccommodationType.Name, "Lägenhet II", StringComparison.OrdinalIgnoreCase)) &&
                        a.AccommodationNumber != booking.AccommodationNumber)
                    .Select(a => new AccommodationChoice
                    {
                        Id = a.AccommodationId,
                        Number = a.AccommodationNumber,
                        Type = a.AccommodationType!.Name,
                        Capacity = a.Capacity
                    }).ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Det gick inte att hämta lediga boenden.\n\n" + ex.Message,
                    "Byt boende", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (available.Count == 0)
            {
                MessageBox.Show("Inga andra lediga boenden passar valda datum och antal gäster.",
                    "Byt boende", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new Window
            {
                Title = "Välj nytt boende – " + booking.BookingNumber,
                Width = 540,
                Height = 385,
                MinWidth = 440,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                Background = System.Windows.Media.Brushes.White,
                ShowInTaskbar = false
            };
            Window? owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            var body = new StackPanel { Margin = new Thickness(24) };
            body.Children.Add(new TextBlock
            {
                Text = "Välj ett ledigt boende",
                FontWeight = FontWeights.Bold,
                FontSize = 19,
                Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(23, 63, 104))
            });
            body.Children.Add(new TextBlock
            {
                Text = $"Period: {from:yyyy-MM-dd} – {until:yyyy-MM-dd} · {guests} gäster",
                Margin = new Thickness(0, 8, 0, 18),
                Foreground = System.Windows.Media.Brushes.DimGray
            });
            var list = new ListBox
            {
                ItemsSource = available,
                Height = 170,
                FontSize = 13,
                BorderBrush = System.Windows.Media.Brushes.LightGray
            };
            list.SelectedIndex = 0;
            body.Children.Add(list);
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var cancel = new Button { Content = "Avbryt", Width = 100, Height = 36, Margin = new Thickness(0, 0, 10, 0) };
            cancel.Click += (_, _) => dialog.Close();
            var choose = new Button
            {
                Content = "Välj boende",
                Width = 125,
                Height = 36,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(30, 79, 140)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0)
            };
            choose.Click += (_, _) =>
            {
                if (list.SelectedItem is not AccommodationChoice choice) return;
                pendingAccommodation = choice;
                AccommodationTextBox.Text = $"{choice.Number} – {choice.Type} (valt, ej sparat)";
                dialog.DialogResult = true;
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(choose);
            body.Children.Add(buttons);
            dialog.Content = body;
            dialog.ShowDialog();
        }


        public event EventHandler? BackRequested;
        public event EventHandler? CheckoutCompleted;
        public event EventHandler? BookingChanged;
        public event EventHandler? BookingDeleted;


        // =========================================================
        // KONSTRUKTOR
        // =========================================================

        public BookingDetailsView(
            BookingService bookingService,
            CustomerService customerService,
            Booking selectedBooking,
            bool readOnly = false)
        {
            InitializeComponent();
            this.readOnly = readOnly;

            ShowDetailsTab("Bokning");

            this.bookingService = bookingService;
            this.customerService = customerService;
            booking = selectedBooking;
            if (!readOnly) SetupAccommodationChange();

            Loaded += BookingDetailsView_Loaded;
        }


        // =========================================================
        // LADDA SIDAN
        // =========================================================

        private async void BookingDetailsView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                CustomerComboBox.ItemsSource =
                    await customerService.GetAllCustomersAsync();

                LoadBooking();
                await RefreshStayStatusAsync();

                await LoadPaymentInformationAsync();
                await LoadSkiShopPaymentsAsync();

                await LoadEmailHistoryAsync();
                ApplyReadOnlyMode();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningsuppgifterna kunde inte laddas.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // Faktiska in-/utcheckningstider hämtas direkt ur databasen.
        private async System.Threading.Tasks.Task RefreshStayStatusAsync()
        {
            // Hämtar bokningens aktuella in-/utcheckningstider via servicen.
            var current = await new BookingDetailsService().GetBookingAsync(booking.BookingId);
            if (current == null)
            {
                StayActionStatusText.Text = "Bokningen finns inte längre.";
                StayActionHelpText.Text = "Återgå till bokningslistan.";
                CheckInGuestButton.IsEnabled = false;
                CheckOutGuestButton.IsEnabled = false;
                return;
            }

            booking.CheckedInAt = current.CheckedInAt;
            booking.CheckedOutAt = current.CheckedOutAt;
            booking.Status = current.Status;

            bool inHouse = current.CheckedInAt.HasValue && !current.CheckedOutAt.HasValue;
            bool checkedOut = current.CheckedOutAt.HasValue;
            if (checkedOut)
            {
                StayActionStatusText.Text = $"Utcheckad {current.CheckedOutAt:yyyy-MM-dd HH:mm}";
                StayActionHelpText.Text = "Boendet ska kontrolleras i städvyn.";
            }
            else if (inHouse)
            {
                StayActionStatusText.Text = $"Incheckad {current.CheckedInAt:yyyy-MM-dd HH:mm}";
                StayActionHelpText.Text = "Utcheckning kräver att boende och kostnader på rummet är betalda.";
            }
            else
            {
                StayActionStatusText.Text = "Ej incheckad";
                StayActionHelpText.Text = $"Ankomst {current.CheckInDate:yyyy-MM-dd}. Incheckning görs endast på plats under vistelseperioden.";
            }
            bool inDateRange = DateTime.Today >= current.CheckInDate.Date &&
                               DateTime.Today < current.CheckOutDate.Date;
            CheckInGuestButton.IsEnabled = current.Status == "Definitiv" &&
                !current.CheckedInAt.HasValue && !checkedOut && inDateRange;
            CheckOutGuestButton.IsEnabled = current.Status == "Definitiv" && inHouse;

            if (!inHouse && !checkedOut && current.Status == "Definitiv")
            {
                if (DateTime.Today < current.CheckInDate.Date)
                    StayActionHelpText.Text = $"Incheckning möjlig tidigast {current.CheckInDate:yyyy-MM-dd}. Gästen måste vara på plats.";
                else if (DateTime.Today >= current.CheckOutDate.Date)
                    StayActionHelpText.Text = "Vistelseperioden har passerat. Kontrollera bokningen.";
            }
            StatusSummaryTextBlock.Text = current.Status;
        }

        private async void CheckInGuestButton_Click(object sender, RoutedEventArgs e)
        {
            if (readOnly) return;
            // Kontrollera den aktuella bokningen INNAN personalen ombeds bekräfta.
            await RefreshStayStatusAsync();
            if (booking.Status != "Definitiv" || booking.CheckedInAt.HasValue ||
                booking.CheckedOutAt.HasValue || DateTime.Today < booking.CheckInDate.Date ||
                DateTime.Today >= booking.CheckOutDate.Date)
            {
                string message = DateTime.Today < booking.CheckInDate.Date
                    ? $"Incheckning är möjlig tidigast {booking.CheckInDate:yyyy-MM-dd}."
                    : DateTime.Today >= booking.CheckOutDate.Date
                        ? "Bokningens vistelseperiod har passerat."
                        : "Bokningen kan inte checkas in i nuvarande status.";
                MessageBox.Show(message, "Incheckning inte möjlig",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show(
                    "Bekräftar du att gästen är på plats och ska checkas in?",
                    "Checka in", MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes) return;

            CheckInGuestButton.IsEnabled = false;
            try
            {
                await bookingService.CheckInBookingAsync(booking.BookingId);
                await RefreshStayStatusAsync();
                BookingChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show("Incheckningen är registrerad.", "Incheckad",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Incheckning kunde inte genomföras",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { await RefreshStayStatusAsync(); }
        }

        private async void CheckOutGuestButton_Click(object sender, RoutedEventArgs e)
        {
            if (readOnly) return;
            // En enkel förhandskontroll förbättrar UX; repositoryt gör om
            // alla kontroller vid själva sparandet för att förhindra race conditions.
            await RefreshStayStatusAsync();
            if (booking.Status != "Definitiv" || !booking.CheckedInAt.HasValue ||
                booking.CheckedOutAt.HasValue)
            {
                MessageBox.Show("Bokningen är inte incheckad eller kan inte checkas ut.",
                    "Utcheckning inte möjlig", MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }
            try
            {
                // Obetalda kostnader (boende, skidshop och skidskola) räknas av servicen.
                var unpaidRows = await new BookingDetailsService()
                    .GetUnpaidCheckoutRowsAsync(booking.BookingId, booking.TotalPrice, booking.AccommodationNumber);

                if (unpaidRows.Count > 0)
                {

                    bool goToPayment = ShowUnpaidCheckoutDialog(unpaidRows);
                    if (goToPayment)
                    {
                        ShowDetailsTab("Betalning");
                        await LoadPaymentInformationAsync();
                        await LoadSkiShopPaymentsAsync();
                    }
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Betalningarna kunde inte kontrolleras: " + ex.Message,
                    "Utcheckning inte möjlig", MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show(
                    "Checka ut gästen? Systemet kontrollerar alla obetalda kostnader och markerar boendet för städning.",
                    "Checka ut", MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes) return;

            CheckOutGuestButton.IsEnabled = false;
            bool checkoutSucceeded = false;
            try
            {
                await bookingService.CheckOutBookingAsync(booking.BookingId);
                await RefreshStayStatusAsync();
                BookingChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show("Utcheckningen är registrerad. Boendet behöver städas.",
                    "Utcheckad", MessageBoxButton.OK, MessageBoxImage.Information);
                checkoutSucceeded = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Utcheckning blockerad",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                await RefreshStayStatusAsync();
                await LoadPaymentInformationAsync();
                await LoadSkiShopPaymentsAsync();
            }

            // Navigera först efter att lyckad utcheckning har sparats och
            // användaren har stängt bekräftelsen. Vid fel stannar vi här.
            if (checkoutSucceeded)
                CheckoutCompleted?.Invoke(this, EventArgs.Empty);
        }

        // Tydligt betalningsmeddelande med en rad per obetald kostnad.
        // Dialogen ändrar ingen betalning och genomför aldrig utcheckning.
        private bool ShowUnpaidCheckoutDialog(List<(string Description, decimal Amount)> unpaidRows)
        {
            var darkBlue = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(30, 79, 140));
            var normalText = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(42, 47, 54));
            var lightBackground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(248, 250, 252));
            var red = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(172, 35, 42));

            var dialog = new Window
            {
                Title = "Utcheckning kan inte genomföras",
                Width = 520,
                SizeToContent = SizeToContent.Height,
                MaxHeight = 650,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Background = System.Windows.Media.Brushes.White
            };
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            var content = new StackPanel { Margin = new Thickness(24) };
            content.Children.Add(new TextBlock
            {
                Text = "Utcheckning kan inte genomföras",
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                Foreground = red,
                TextWrapping = TextWrapping.Wrap
            });
            content.Children.Add(new TextBlock
            {
                Text = "Följande kostnader är fortfarande obetalda:",
                Margin = new Thickness(0, 12, 0, 12),
                FontSize = 14,
                Foreground = normalText,
                TextWrapping = TextWrapping.Wrap
            });

            var rowsPanel = new StackPanel();
            foreach (var item in unpaidRows)
            {
                var row = new Grid { Margin = new Thickness(0, 6, 0, 6) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var description = new TextBlock
                {
                    Text = item.Description,
                    FontSize = 13,
                    Foreground = normalText,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var amount = new TextBlock
                {
                    Text = $"{item.Amount:N2} kr",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = normalText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(amount, 1);
                row.Children.Add(description);
                row.Children.Add(amount);
                rowsPanel.Children.Add(row);
            }
            var totalRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            totalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            totalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            totalRow.Children.Add(new TextBlock
            {
                Text = "Totalt kvar att betala",
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                Foreground = normalText
            });
            var totalAmount = new TextBlock
            {
                Text = $"{unpaidRows.Sum(x => x.Amount):N2} kr",
                FontWeight = FontWeights.Bold,
                FontSize = 15,
                Foreground = red
            };
            Grid.SetColumn(totalAmount, 1);
            totalRow.Children.Add(totalAmount);
            rowsPanel.Children.Add(new Separator { Margin = new Thickness(0, 8, 0, 0) });
            rowsPanel.Children.Add(totalRow);
            content.Children.Add(new Border
            {
                Background = lightBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                Child = rowsPanel
            });
            content.Children.Add(new TextBlock
            {
                Text = "Gå till fliken Betalning och registrera de återstående betalningarna innan utcheckning.",
                Margin = new Thickness(0, 16, 0, 18),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                Foreground = normalText
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var closeButton = new Button
            {
                Content = "Stäng",
                MinWidth = 90,
                Height = 38,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(0, 0, 10, 0)
            };
            closeButton.Click += (_, _) => { dialog.DialogResult = false; dialog.Close(); };
            var paymentButton = new Button
            {
                Content = "Gå till betalning",
                MinWidth = 156,
                Height = 38,
                Padding = new Thickness(12, 0, 12, 0),
                Background = darkBlue,
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold
            };
            paymentButton.Click += (_, _) => { dialog.DialogResult = true; dialog.Close(); };
            buttons.Children.Add(closeButton);
            buttons.Children.Add(paymentButton);
            content.Children.Add(buttons);
            dialog.Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = content
            };
            return dialog.ShowDialog() == true;
        }

        // =========================================================
        // LADDA BOKNING
        // =========================================================

        private void PaymentProgressTrack_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is Grid g && g.Tag is double percent)
                PaymentProgressBar.Width = Math.Max(0, e.NewSize.Width * percent);
        }

        private void LoadBooking()
        {
            isLoadingBooking = true;

            try
            {
                BookingNumberTextBox.Text =
                    booking.BookingNumber;

                BookingNumberSummaryTextBlock.Text =
                    booking.BookingNumber;

                BookingCustomerHeaderText.Text = string.IsNullOrWhiteSpace(booking.CustomerName)
                    ? booking.Customer?.Name ?? "Okänd kund"
                    : booking.CustomerName;
                BookingStayHeaderText.Text =
                    $" · {booking.CheckInDate:dd MMM} – {booking.CheckOutDate:dd MMM yyyy}";

                CustomerComboBox.SelectedValuePath =
                    "CustomerId";

                CustomerComboBox.SelectedValue =
                    booking.CustomerId;

                string accommodationType =
                    booking.AccommodationType;

                string accommodationNumber =
                    booking.AccommodationNumber;

                if (booking.BookingItems != null &&
                    booking.BookingItems.Count > 0)
                {
                    BookingItem? accommodationItem =
                        booking.BookingItems.Find(
                            item =>
                                item.ServiceType == "Accommodation");

                    if (accommodationItem?.Accommodation != null)
                    {
                        accommodationNumber =
                            accommodationItem
                                .Accommodation
                                .AccommodationNumber;

                        accommodationType =
                            accommodationItem
                                .Accommodation
                                .AccommodationType?.Name
                            ?? accommodationType;
                    }
                }

                string accommodationText =
                    string.IsNullOrWhiteSpace(accommodationType)
                        ? accommodationNumber
                        : $"{accommodationNumber} – {accommodationType}";

                AccommodationTextBox.Text =
                    accommodationText;

                AccommodationSummaryTextBlock.Text =
                    accommodationNumber;
                UpdateChangeAccommodationButton();

                string bookingPeriod =
                    GetBookingPeriod(
                        booking.CheckInDate,
                        booking.CheckOutDate);

                SelectComboBoxItem(
                    BookingPeriodComboBox,
                    bookingPeriod);

                CheckInDatePicker.SelectedDate =
                    booking.CheckInDate.Date;

                CheckOutDatePicker.SelectedDate =
                    booking.CheckOutDate.Date;

                NumberOfGuestsTextBox.Text =
                    booking.NumberOfGuests.ToString();

                SelectComboBoxItem(
                    StatusComboBox,
                    booking.Status);

                StatusSummaryTextBlock.Text =
                    booking.Status;

                bool isCancelled =
                    booking.Status == "Avbokad";

                CancelBookingButton.IsEnabled =
                    !isCancelled;

                CancelBookingButton.Content =
                    isCancelled
                        ? "Bokningen är avbokad"
                        : "Avboka bokning";

                CustomerComboBox.IsEnabled =
                    !isCancelled;

                NumberOfGuestsTextBox.IsReadOnly =
                    isCancelled;

                BookingPeriodComboBox.IsEnabled =
                    !isCancelled;

                CheckInDatePicker.IsEnabled =
                    !isCancelled;

                StatusComboBox.IsEnabled =
                    !isCancelled;

                CommentTextBox.IsReadOnly =
                    isCancelled;

                SaveChangesButton.IsEnabled =
                    !isCancelled;

                TotalPriceTextBox.Text =
                    booking.TotalPrice.ToString("0.##");

                CommentTextBox.Text =
                    GetCleanComment(
                        booking.Comment);
            }
            finally
            {
                isLoadingBooking = false;
            }
        }


        // Boendets betalningar ska INTE innehålla skidshopsbetalningar
        // även när betalningsposten har både BookingId och RentalId.
        private async System.Threading.Tasks.Task<decimal> GetAccommodationPaidAmountAsync()
        {
            return await new BookingDetailsService().GetAccommodationPaidAmountAsync(booking.BookingId);
        }

        // Gemensam lägesbild: boende + Skidshop som separata fordringar.
        // Använd endast betalningar utan RentalId när boendet beräknas.
        private async System.Threading.Tasks.Task LoadCombinedPaymentSummaryAsync()
        {
            var payments = await new BookingDetailsService().GetBookingPaymentRowsAsync(booking.BookingId);

            decimal lodgingPaid = payments.Where(p => p.RentalId == null && p.SkiSchoolEnrollmentId == null && (p.Status == "Betald" || p.Status == "Delbetald"))
                .Sum(p => p.Amount);
            decimal shopTotal = payments.Where(p => p.RentalId != null && p.Status != "Återbetald")
                .Sum(p => p.Amount);
            decimal shopPaid = payments.Where(p => p.RentalId != null && p.Status == "Betald")
                .Sum(p => p.Amount);
            decimal schoolTotal = payments.Where(p => p.SkiSchoolEnrollmentId != null && p.Status != "Återbetald")
                .Sum(p => p.Amount);
            decimal schoolPaid = payments.Where(p => p.SkiSchoolEnrollmentId != null && p.Status == "Betald")
                .Sum(p => p.Amount);
            decimal total = booking.TotalPrice + shopTotal + schoolTotal;
            decimal paid = Math.Min(booking.TotalPrice, lodgingPaid) + shopPaid + schoolPaid;
            AllPaymentsTotalText.Text = $"{total:N2} kr";
            AllPaymentsPaidText.Text = $"{paid:N2} kr";
            AllPaymentsRemainingText.Text = $"{Math.Max(0m, total - paid):N2} kr";
            double pct = total > 0m ? (double)(Math.Min(total, Math.Max(0m, paid)) / total) : 0.0;
            PaymentProgressText.Text = $"{pct:P0} betalt";
            decimal lodgingRemaining = Math.Max(0m, booking.TotalPrice - lodgingPaid);
            // Bredden följer aktuell sammanställning, utan globala tillstånd.
            if (PaymentProgressBar.Parent is Grid progressTrack)
            {
                progressTrack.SizeChanged -= PaymentProgressTrack_SizeChanged;
                progressTrack.Tag = pct;
                progressTrack.SizeChanged += PaymentProgressTrack_SizeChanged;
                PaymentProgressBar.Width = Math.Max(0, progressTrack.ActualWidth * pct);
            }
        }

        private sealed class SkiShopPaymentRow
        {
            public int PaymentId { get; set; }
            public int RentalId { get; set; }
            public string RentalNumber { get; set; } = "";
            public string EquipmentDescription { get; set; } = "";
            public string RentalPeriod { get; set; } = "";
            public decimal Amount { get; set; }
            public string AmountDisplay => $"{Amount:N2} kr";
            public string Status { get; set; } = "";
            public string PaymentMethod { get; set; } = "";
            public bool CanRegister => Status == "Obetald" && PaymentMethod == "På rummet";
        }

        private async System.Threading.Tasks.Task LoadSkiShopPaymentsAsync()
        {
            // Hämtar skidshopsbetalningarna via servicen (vyn känner inte till databasen).
            var records = await new BookingDetailsService().GetRoomSkiShopPaymentsAsync(booking.BookingId);

            var rows = records.Select(p => new SkiShopPaymentRow
            {
                PaymentId = p.PaymentId,
                RentalId = p.RentalId ?? 0,
                RentalNumber = p.RentalNumber,
                Amount = p.Amount,
                Status = p.Status,
                PaymentMethod = p.PaymentMethod,
                EquipmentDescription = "Utrustning hämtas...",
                RentalPeriod = p.StartDate.HasValue && p.EndDate.HasValue
                    ? $"Hyresperiod: {p.StartDate.Value:yyyy-MM-dd} – {p.EndDate.Value:yyyy-MM-dd}"
                    : "Hyresperiod saknas"
            }).ToList();

            // Hämta faktiska fysiska exemplar till varje uthyrning.
            // Visas direkt i Reception så personalen slipper öppna Skidshop.
            var rentalIds = rows.Select(r => r.RentalId).Distinct().ToArray();
            if (rentalIds.Length > 0)
            {
                var equipment = await new BookingDetailsService().GetRentalEquipmentLinesAsync(rentalIds);
                var descriptions = equipment.GroupBy(e => e.RentalId)
                    .ToDictionary(g => g.Key, g => string.Join(" · ", g.Select(e =>
                        $"{e.Category} ({e.Number}{(string.IsNullOrWhiteSpace(e.Size) ? "" : ", " + e.Size)})")));
                foreach (var row in rows)
                    row.EquipmentDescription = descriptions.TryGetValue(row.RentalId, out string? description)
                        ? description : "Inga exemplar registrerade";
            }
            SkiShopPaymentsList.ItemsSource = rows;
            SkiShopBookingIdText.Text = $"{booking.BookingNumber} · {booking.AccommodationNumber}";
            PaymentBookingCustomerText.Text = string.IsNullOrWhiteSpace(booking.CustomerName)
                ? (booking.Customer?.Name ?? "Kund ej angiven") : booking.CustomerName;
            PaymentBookingStayText.Text = $"Boende: {booking.AccommodationNumber}  ·  {booking.CheckInDate:yyyy-MM-dd} – {booking.CheckOutDate:yyyy-MM-dd}";
            decimal total = rows.Sum(x => x.Amount);
            decimal paid = rows.Where(x => x.Status == "Betald").Sum(x => x.Amount);
            decimal remaining = rows.Where(x => x.Status != "Betald" && x.Status != "Återbetald")
                .Sum(x => x.Amount);

            SkiShopTotalText.Text = $"{total:N2} kr";
            SkiShopPaidText.Text = $"{paid:N2} kr";
            SkiShopRemainingText.Text = $"{remaining:N2} kr";
            SkiShopEmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SkiShopEmptyText.Text = rows.Count == 0
                ? $"Inga betalningsposter från Skidshop är kopplade till bokning {booking.BookingNumber} (ID {booking.BookingId}). Kontrollera att uthyrningens BookingId är samma."
                : "";
            SkiShopSummaryText.Text = $"Boende: {booking.TotalPrice:N2} kr  ·  Skidshop: {total:N2} kr  ·  Totalt: {booking.TotalPrice + total:N2} kr";
            SkiShopOutstandingText.Text = remaining > 0m
                ? $"Obetalt: {remaining:N2} kr"
                : "Inga obetalda poster";
            await LoadSkiSchoolPaymentsAsync();
            await LoadCombinedPaymentSummaryAsync();
        }

        private sealed class SkiSchoolRoomPaymentRow
        {
            public int PaymentId { get; set; }
            public string ParticipantName { get; set; } = "";
            public string CourseName { get; set; } = "";
            public decimal Amount { get; set; }
            public string AmountDisplay => $"{Amount:N2} kr";
            public string Status { get; set; } = "";
            public bool CanRegister => Status == "Obetald";
        }

        private async Task LoadSkiSchoolPaymentsAsync()
        {
            // Hämtar skidskolebetalningarna via servicen (vyn känner inte till databasen).
            var rows = (await new BookingDetailsService().GetSkiSchoolRoomPaymentsAsync(booking.BookingId))
                .Select(p => new SkiSchoolRoomPaymentRow
                {
                    PaymentId = p.PaymentId,
                    ParticipantName = p.ParticipantName,
                    CourseName = p.CourseName,
                    Amount = p.Amount,
                    Status = p.Status
                }).ToList();
            SkiSchoolPaymentsList.ItemsSource = rows;
            var current = rows.Where(p => p.Status != "Återbetald").ToList();
            decimal total = current.Sum(p => p.Amount);
            decimal paid = current.Where(p => p.Status == "Betald").Sum(p => p.Amount);
            SkiSchoolTotalText.Text = $"{total:N2} kr";
            SkiSchoolPaidText.Text = $"{paid:N2} kr";
            SkiSchoolRemainingText.Text = $"{Math.Max(0m, total - paid):N2} kr";
            SkiSchoolEmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            // Visa tydlig sammanfattning i stället för inaktiva betalningsknappar.
            bool allPaid = current.Count > 0 && current.All(p => p.Status == "Betald");
            SkiSchoolOverallStatusBorder.Visibility = allPaid ? Visibility.Visible : Visibility.Collapsed;

        }

        private async void RegisterSkiSchoolPayment_Click(object sender, RoutedEventArgs e)
        {
            if (readOnly) return;
            if (sender is not Button button || button.Tag is not int paymentId) return;
            if (booking.Status == "Avbokad") return;
            if (MessageBox.Show("Har kunden verkligen betalat skidskoleavgiften utanför systemet?",
                "Bekräfta betalning", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            button.IsEnabled = false;
            try
            {
                // Kontroll och sparande görs av servicen (vyn känner inte till databasen).
                await new BookingDetailsService().ConfirmSkiSchoolRoomPaymentAsync(paymentId, booking.BookingId);
                await LoadSkiShopPaymentsAsync();
                await LoadPaymentInformationAsync();
                BookingChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kunde inte bekräfta betalningen: " + ex.Message, "Betalningsfel",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                await LoadSkiSchoolPaymentsAsync();
            }
            finally { button.IsEnabled = true; }
        }

        private async void RegisterSkiShopPayment_Click(object sender, RoutedEventArgs e)
        {
            if (readOnly) return;
            if (sender is not Button button || button.Tag is not int paymentId) return;
            if (booking.Status == "Avbokad")
            {
                MessageBox.Show("Bokningen är avbokad. Kontakta ekonomi innan betalning hanteras.");
                return;
            }
            if (MessageBox.Show(
                "Bekräfta bara om betalningen verkligen har genomförts utanför Ski-Center.\n\n" +
                "Registrera denna skidshopskostnad som betald?",
                "Bekräfta skidshopsbetalning", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            button.IsEnabled = false;
            try
            {
                // Kontroll och sparande görs av servicen (vyn känner inte till databasen).
                await new BookingDetailsService().ConfirmSkiShopRoomPaymentAsync(paymentId, booking.BookingId);
                await LoadSkiShopPaymentsAsync();
                await LoadPaymentInformationAsync();
                BookingChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show("Skidshopsbetalningen har registrerats som betald.",
                    "Betalning registrerad", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Betalningen kunde inte registreras.\n\n" + ex.Message,
                    "Betalningsfel", MessageBoxButton.OK, MessageBoxImage.Error);
                await LoadSkiShopPaymentsAsync();
            }
            finally { button.IsEnabled = true; }
        }

        // =========================================================
        // BETALNINGSINFORMATION
        // =========================================================

        private async Task LoadPaymentInformationAsync()
        {
            decimal totalAmount =
                booking.TotalPrice;

            decimal paidAmount =
                await GetAccommodationPaidAmountAsync();

            if (paidAmount < 0)
            {
                paidAmount = 0;
            }

            if (paidAmount > totalAmount)
            {
                paidAmount = totalAmount;
            }

            decimal remainingAmount =
                totalAmount - paidAmount;

            decimal firstPaymentAmount =
                Math.Round(
                    totalAmount * 0.20m,
                    2,
                    MidpointRounding.AwayFromZero);

            decimal finalPaymentAmount =
                totalAmount - firstPaymentAmount;

            DateTime firstDueDate =
                booking.CreatedAt.Date.AddDays(30);

            bool hasCancellationProtection =
                booking.BookingItems != null &&
                booking.BookingItems.Any(item =>
                    item.ServiceType == "CancellationProtection");

            DateTime finalDueDate =
                hasCancellationProtection
                    ? booking.CheckInDate.Date.AddDays(-5)
                    : booking.CheckInDate.Date.AddDays(-30);

            bool immediatePayment =
                booking.CreatedAt.Date >=
                booking.CheckInDate.Date.AddDays(-30);

            PaymentTotalTextBlock.Text =
                $"{totalAmount:N0} kr";

            PaidAmountTextBlock.Text =
                $"{paidAmount:N0} kr";

            RemainingAmountTextBlock.Text =
                $"{remainingAmount:N0} kr";

            if (immediatePayment)
            {
                FirstPaymentTitleTextBlock.Text =
                    "Hela beloppet – förfaller direkt";

                FirstPaymentAmountTextBlock.Text =
                    $"{totalAmount:N0} kr";

                FirstPaymentDueDateTextBlock.Text =
                    $"Förfallodatum: {booking.CreatedAt:yyyy-MM-dd}";

                FinalPaymentPanel.Visibility =
                    Visibility.Collapsed;

                FinalPaymentDivider.Visibility =
                    Visibility.Collapsed;

                ImmediatePaymentBorder.Visibility =
                    Visibility.Visible;

                ImmediatePaymentTextBlock.Text =
                    "Bokningen gjordes mindre än 30 dagar före vistelsen. " +
                    "Därför förfaller hela beloppet till betalning omedelbart.";
            }
            else
            {
                FirstPaymentTitleTextBlock.Text =
                    "Första betalning – 20 %";

                FirstPaymentAmountTextBlock.Text =
                    $"{firstPaymentAmount:N0} kr";

                FirstPaymentDueDateTextBlock.Text =
                    $"Förfallodatum: {firstDueDate:yyyy-MM-dd}";

                FinalPaymentPanel.Visibility =
                    Visibility.Visible;

                FinalPaymentDivider.Visibility =
                    Visibility.Visible;

                FinalPaymentAmountTextBlock.Text =
                    $"{finalPaymentAmount:N0} kr";

                FinalPaymentDueDateTextBlock.Text =
                    hasCancellationProtection
                        ? $"Förfallodatum: {finalDueDate:yyyy-MM-dd} • Avbeställningsskydd"
                        : $"Förfallodatum: {finalDueDate:yyyy-MM-dd}";

                ImmediatePaymentBorder.Visibility =
                    Visibility.Collapsed;
            }

            // Gemensam betalningsvarning: samma delbetalningsdatum och belopp
            // som används för boendets betalningsstatus nedanför.
            // Ingen varning för preliminära eller avbokade bokningar.
            DateTime today = DateTime.Today;
            decimal overdueAmount = 0m;
            DateTime? overdueDate = null;

            if (booking.Status == "Definitiv" && remainingAmount > 0m)
            {
                if (immediatePayment)
                {
                    if (booking.CreatedAt.Date < today)
                    {
                        overdueAmount = remainingAmount;
                        overdueDate = booking.CreatedAt.Date;
                    }
                }
                else
                {
                    // Om slutbetalningen förfallit omfattar förseningen hela
                    // kvarstående boendebeloppet. Annars bara obetald handpenning.
                    if (finalDueDate < today)
                    {
                        overdueAmount = remainingAmount;
                        overdueDate = finalDueDate;
                    }
                    else if (firstDueDate < today && paidAmount < firstPaymentAmount)
                    {
                        overdueAmount = firstPaymentAmount - paidAmount;
                        overdueDate = firstDueDate;
                    }
                }
            }

            PaymentAlertBorder.Visibility = overdueAmount > 0m
                ? Visibility.Visible
                : Visibility.Collapsed;
            PaymentAlertText.Text = overdueAmount > 0m && overdueDate.HasValue
                ? $"{overdueAmount:N2} kr i boendebetalning är försenat. " +
                  $"Förfallodatum: {overdueDate.Value:yyyy-MM-dd}. " +
                  $"Totalt kvar för boendet: {remainingAmount:N2} kr."
                : "";

            if (booking.Status == "Avbokad")
            {
                PaymentStatusTextBlock.Text =
                    "Avbokad";

                PaymentStatusTextBlock.Foreground =
                    System.Windows.Media.Brushes.Gray;

                NextPaymentTextBlock.Text =
                    "Bokningen är avbokad. Inga nya betalningar kan registreras.";

                RegisterPaymentButton.IsEnabled =
                    false;

                return;
            }

            if (remainingAmount <= 0)
            {
                PaymentStatusTextBlock.Text =
                    "Betald";

                PaymentStatusTextBlock.Foreground =
                    new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 59, 94));

                NextPaymentTextBlock.Text =
                    "Hela bokningen är registrerad som betald.";

                RegisterPaymentButton.IsEnabled =
                    false;

                return;
            }

            DateTime currentDueDate;
            decimal nextAmount;

            if (immediatePayment)
            {
                currentDueDate =
                    booking.CreatedAt.Date;

                nextAmount =
                    remainingAmount;
            }
            else if (paidAmount < firstPaymentAmount)
            {
                currentDueDate =
                    firstDueDate;

                nextAmount =
                    firstPaymentAmount - paidAmount;
            }
            else
            {
                currentDueDate =
                    finalDueDate;

                nextAmount =
                    remainingAmount;
            }

            bool isOverdue = overdueAmount > 0m;

            PaymentStatusTextBlock.Text =
                isOverdue
                    ? "Försenad"
                    : paidAmount > 0
                        ? "Delbetald"
                        : "Obetald";

            PaymentStatusTextBlock.Foreground =
                isOverdue
                    ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(185, 28, 28))
                    : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 116, 139));

            NextPaymentTextBlock.Text =
                $"Nästa belopp: {nextAmount:N0} kr • " +
                $"Förfallodatum: {currentDueDate:yyyy-MM-dd}";

            RegisterPaymentButton.IsEnabled =
                booking.Status != "Avbokad";
        }


        private async void RegisterPaymentButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (readOnly) return;
            if (booking.Status == "Avbokad")
            {
                MessageBox.Show(
                    "Det går inte att registrera en ny betalning på en avbokad bokning.",
                    "Bokningen är avbokad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            decimal totalAmount =
                booking.TotalPrice;

            decimal paidAmount =
                await GetAccommodationPaidAmountAsync();

            decimal remainingAmount =
                totalAmount - paidAmount;

            if (remainingAmount <= 0)
            {
                MessageBox.Show(
                    "Bokningen är redan fullt betald.",
                    "Betalning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                await LoadPaymentInformationAsync();

                return;
            }

            decimal firstPaymentAmount =
                Math.Round(
                    totalAmount * 0.20m,
                    2,
                    MidpointRounding.AwayFromZero);

            bool immediatePayment =
                booking.CreatedAt.Date >=
                booking.CheckInDate.Date.AddDays(-30);

            decimal amountToRegister;

            string paymentDescription;

            if (immediatePayment)
            {
                amountToRegister =
                    remainingAmount;

                paymentDescription =
                    "hela återstående beloppet";
            }
            else if (paidAmount < firstPaymentAmount)
            {
                amountToRegister =
                    firstPaymentAmount - paidAmount;

                paymentDescription =
                    "första betalningen";
            }
            else
            {
                amountToRegister =
                    remainingAmount;

                paymentDescription =
                    "slutbetalningen";
            }

            MessageBoxResult result =
                MessageBox.Show(
                    $"Har betalningen kontrollerats utanför systemet?\n\n" +
                    $"Du kommer att registrera {amountToRegister:N0} kr " +
                    $"som {paymentDescription} för bokning " +
                    $"{booking.BookingNumber}.",
                    "Registrera betalning",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await bookingService.RegisterPaymentAsync(
                    booking.BookingId,
                    amountToRegister,
                    $"Manuellt registrerad {paymentDescription}.");

                await LoadPaymentInformationAsync();
                await LoadSkiShopPaymentsAsync();

                MessageBox.Show(
                    $"{amountToRegister:N0} kr har registrerats som betalt.",
                    "Betalning registrerad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                BookingChanged?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Betalningen kunde inte registreras.\n\n" +
                    ex.Message,
                    "Betalningsfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // PERIOD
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

            if (checkIn.DayOfWeek == DayOfWeek.Sunday &&
                checkOut.DayOfWeek == DayOfWeek.Sunday &&
                numberOfDays == 7)
            {
                return "Vecka";
            }

            if (checkIn.DayOfWeek == DayOfWeek.Sunday &&
                checkOut.DayOfWeek == DayOfWeek.Friday &&
                numberOfDays == 5)
            {
                return "Sön-fre";
            }

            if (checkIn.DayOfWeek == DayOfWeek.Friday &&
                checkOut.DayOfWeek == DayOfWeek.Sunday &&
                numberOfDays == 2)
            {
                return "Fre-sön";
            }

            // Äldre bokningar som inte följer de tre perioderna.
            // Vi väljer närmaste giltiga period utifrån startdagen.
            return checkIn.DayOfWeek == DayOfWeek.Friday
                ? "Fre-sön"
                : "Vecka";
        }


        private static DateTime GetCheckOutDate(
            DateTime checkInDate,
            string bookingPeriod)
        {
            DateTime checkIn =
                checkInDate.Date;

            return bookingPeriod switch
            {
                "Vecka" =>
                    checkIn.AddDays(7),

                "Sön-fre" =>
                    checkIn.AddDays(5),

                "Fre-sön" =>
                    checkIn.AddDays(2),

                _ =>
                    checkIn.AddDays(7)
            };
        }


        private static DayOfWeek GetRequiredCheckInDay(
            string bookingPeriod)
        {
            return bookingPeriod == "Fre-sön"
                ? DayOfWeek.Friday
                : DayOfWeek.Sunday;
        }


        private static DateTime GetNextOrSameDay(
            DateTime date,
            DayOfWeek requiredDay)
        {
            int daysForward =
                ((int)requiredDay -
                 (int)date.DayOfWeek +
                 7) % 7;

            return date.Date.AddDays(
                daysForward);
        }


        private string GetSelectedBookingPeriod()
        {
            if (BookingPeriodComboBox.SelectedItem
                is ComboBoxItem periodItem)
            {
                return periodItem.Content?.ToString()
                    ?? "Vecka";
            }

            return "Vecka";
        }


        private void BookingPeriodComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (isLoadingBooking ||
                !IsLoaded)
            {
                return;
            }

            NormalizeBookingDates();
        }


        private void CheckInDatePicker_SelectedDateChanged(
            object? sender,
            SelectionChangedEventArgs e)
        {
            if (isLoadingBooking ||
                !IsLoaded ||
                CheckInDatePicker.SelectedDate == null)
            {
                return;
            }

            NormalizeBookingDates();
        }


        private void NormalizeBookingDates()
        {
            if (CheckInDatePicker.SelectedDate == null)
            {
                return;
            }

            string bookingPeriod =
                GetSelectedBookingPeriod();

            DayOfWeek requiredDay =
                GetRequiredCheckInDay(
                    bookingPeriod);

            DateTime selectedCheckIn =
                CheckInDatePicker
                    .SelectedDate
                    .Value
                    .Date;

            DateTime correctedCheckIn =
                GetNextOrSameDay(
                    selectedCheckIn,
                    requiredDay);

            DateTime correctedCheckOut =
                GetCheckOutDate(
                    correctedCheckIn,
                    bookingPeriod);

            isLoadingBooking = true;

            try
            {
                CheckInDatePicker.SelectedDate =
                    correctedCheckIn;

                CheckOutDatePicker.SelectedDate =
                    correctedCheckOut;
            }
            finally
            {
                isLoadingBooking = false;
            }
        }


        // =========================================================
        // KOMMENTAR
        // =========================================================

        private static string GetCleanComment(
            string? comment)
        {
            if (string.IsNullOrWhiteSpace(comment))
            {
                return "";
            }

            string trimmed =
                comment.Trim();

            if (trimmed.Equals(
                    "Veckobokning: söndag till söndag.",
                    StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals(
                    "Sön-fre-bokning: söndag till fredag.",
                    StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals(
                    "Fre-sön-bokning: fredag till söndag.",
                    StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals(
                    "Preliminär Sön-fre-bokning.",
                    StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals(
                    "Preliminär Fre-sön-bokning.",
                    StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }

            return trimmed;
        }


        // =========================================================
        // HJÄLPMETOD FÖR COMBOBOX
        // =========================================================

        private void SelectComboBoxItem(
            ComboBox comboBox,
            string value)
        {
            foreach (object item in comboBox.Items)
            {
                if (item is ComboBoxItem comboBoxItem &&
                    comboBoxItem.Content?.ToString() == value)
                {
                    comboBox.SelectedItem =
                        comboBoxItem;

                    return;
                }
            }

            if (comboBox.Items.Count > 0)
            {
                comboBox.SelectedIndex = 0;
            }
        }


        // =========================================================
        // SPARA
        // =========================================================

        private async void SaveButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (readOnly) return;
            if (booking.Status == "Avbokad")
            {
                MessageBox.Show(
                    "En avbokad bokning är låst och kan inte ändras.",
                    "Bokningen är avbokad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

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

            if (CheckInDatePicker.SelectedDate == null)
            {
                MessageBox.Show(
                    "Välj ett incheckningsdatum.",
                    "Datum saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            string bookingPeriod =
                GetSelectedBookingPeriod();

            DateTime checkIn =
                CheckInDatePicker
                    .SelectedDate
                    .Value
                    .Date;

            DayOfWeek requiredDay =
                GetRequiredCheckInDay(
                    bookingPeriod);

            if (checkIn.DayOfWeek != requiredDay)
            {
                string requiredDayText =
                    requiredDay == DayOfWeek.Friday
                        ? "fredag"
                        : "söndag";

                MessageBox.Show(
                    $"{bookingPeriod} måste börja på {requiredDayText}.",
                    "Felaktigt incheckningsdatum",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                NormalizeBookingDates();

                return;
            }

            DateTime checkOut =
                GetCheckOutDate(
                    checkIn,
                    bookingPeriod);

            CheckOutDatePicker.SelectedDate =
                checkOut;

            if (!int.TryParse(
                    NumberOfGuestsTextBox.Text,
                    out int numberOfGuests) ||
                numberOfGuests <= 0)
            {
                MessageBox.Show(
                    "Antal gäster måste vara ett positivt heltal.",
                    "Felaktigt antal gäster",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                NumberOfGuestsTextBox.Focus();

                return;
            }

            string status =
                GetSelectedStatus();

            // Normala ändringar behåller det avtalade priset.
            // Endast ändring av vistelsedatum eller bokningsperiod är ombokning.
            bool changingAccommodation = pendingAccommodation != null &&
                (pendingAccommodation.Number != booking.AccommodationNumber ||
                 pendingAccommodation.Type != booking.AccommodationType);
            bool isRebooking =
                booking.CheckInDate.Date != checkIn ||
                booking.CheckOutDate.Date != checkOut || changingAccommodation;

            decimal totalPrice = booking.TotalPrice;
            decimal newDiscountAmount = booking.DiscountAmount;
            decimal originalAccommodationPrice = 0m;
            decimal newAccommodationPrice = 0m;

            if (isRebooking)
            {
                if (booking.CheckedInAt.HasValue || booking.CheckedOutAt.HasValue)
                {
                    MessageBox.Show(
                        "En incheckad eller utcheckad bokning kan inte ombokas här.",
                        "Ombokning stoppad", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                BookingItem? accommodationItem = booking.BookingItems?
                    .FirstOrDefault(item => item.ServiceType == "Accommodation" &&
                                            item.Status != "Avbokad");
                if (accommodationItem == null)
                {
                    MessageBox.Show(
                        "Bokningen saknar en aktiv boenderad. Ombokningen har inte sparats.",
                        "Ombokning stoppad", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                decimal cancellationProtectionAmount = booking.BookingItems!
                    .Where(item => item.ServiceType == "CancellationProtection" &&
                                   item.Status != "Avbokad")
                    .Sum(item => item.TotalAmount);
                try
                {
                    var recalculated = new AccommodationPriceService().GetRebookingPrice(
                        changingAccommodation ? pendingAccommodation!.Type : booking.AccommodationType,
                        bookingPeriod, checkIn,
                        accommodationItem.UnitPrice, accommodationItem.DiscountAmount,
                        cancellationProtectionAmount);
                    originalAccommodationPrice = recalculated.OriginalPrice;
                    newDiscountAmount = recalculated.DiscountAmount;
                    totalPrice = recalculated.TotalPrice;
                    newAccommodationPrice = originalAccommodationPrice - newDiscountAmount;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Det gick inte att beräkna det nya priset. Inget har sparats.\n\n" + ex.Message,
                        "Ombokning stoppad", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }


            // =====================================================
            // KREDITKONTROLL NÄR BEFINTLIG BOKNING BLIR DEFINITIV
            // Gäller privatkunder (12 000 kr) och företagskunder.
            // =====================================================

            if (status == "Definitiv")
            {
                bool isCompany = selectedCustomer.CustomerType == "Företagskund";
                if (isCompany && !selectedCustomer.IsApproved)
                {
                    SelectComboBoxItem(StatusComboBox, "Preliminär");
                    MessageBox.Show(
                        "Företagskunden är inte godkänd av behörig chef. " +
                        "Bokningen kan därför bara vara preliminär.",
                        "Företagskund väntar på godkännande",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                try
                {
                    decimal creditLimit = isCompany
                        ? selectedCustomer.CreditLimit
                        : BookingService.PrivateCustomerCreditLimit;

                    // Aktuell skuld för den valda kunden, på samtliga
                    // definitiva bokningar. Skidshop/skidskola blandas inte
                    // in i den befintliga boendekreditberäkningen.
                    decimal usedCredit = await bookingService.GetUsedCreditAsync(
                        selectedCustomer.CustomerId);

                    // Om samma kund redan har en definitiv bokning är dess
                    // återstående skuld redan inräknad. Ta först bort den,
                    // så att bokningen inte räknas dubbelt vid redigering.
                    if (booking.Status == "Definitiv" &&
                        booking.CustomerId == selectedCustomer.CustomerId)
                    {
                        decimal paidOnCurrentBooking =
                            await bookingService.GetPaidAmountAsync(booking.BookingId);
                        decimal existingRemaining = Math.Max(0m,
                            booking.TotalPrice - paidOnCurrentBooking);
                        usedCredit = Math.Max(0m, usedCredit - existingRemaining);
                    }

                    // Beräkna skuld som denna bokning kommer att bidra med,
                    // med hänsyn till eventuellt redan registrerade betalningar.
                    decimal alreadyPaid =
                        await bookingService.GetPaidAmountAsync(booking.BookingId);
                    decimal newRemaining = Math.Max(0m, totalPrice - alreadyPaid);
                    decimal creditAfterSaving = usedCredit + newRemaining;

                    if (creditAfterSaving > creditLimit)
                    {
                        decimal availableCredit = Math.Max(0m, creditLimit - usedCredit);
                        decimal exceededAmount = creditAfterSaving - creditLimit;

                        SelectComboBoxItem(StatusComboBox, "Preliminär");
                        MessageBox.Show(
                            $"{(isCompany ? "Företagets" : "Privatkundens")} kreditgräns överskrids.\n\n" +
                            $"Kreditgräns: {creditLimit:N0} kr\n" +
                            $"Utnyttjad kredit, exklusive aktuell bokning: {usedCredit:N0} kr\n" +
                            $"Tillgänglig kredit: {availableCredit:N0} kr\n" +
                            $"Denna boknings obetalda belopp: {newRemaining:N0} kr\n" +
                            $"Gränsen överskrids med: {exceededAmount:N0} kr.\n\n" +
                            "Bokningen kan inte sparas som definitiv. Status har " +
                            "ändrats till Preliminär. Spara igen om du vill behålla reservationen.",
                            "Kreditgränsen överskrids",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Kreditkontrollen kunde inte genomföras. Bokningen har inte sparats.\n\n" + ex.Message,
                        "Kreditkontroll misslyckades",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return;
                }
            }


            // Skicka uppdaterad bekräftelse endast om kunden behöver nya uppgifter.
            // En intern kommentar eller en registrerad betalning skapar inget nytt mejl.
            bool shouldSendBookingUpdate =
                booking.CustomerId != selectedCustomer.CustomerId ||
                booking.CheckInDate.Date != checkIn.Date ||
                booking.CheckOutDate.Date != checkOut.Date || changingAccommodation ||
                booking.NumberOfGuests != numberOfGuests ||
                booking.Status != status;

            if (isRebooking)
            {
                // Informera om redan registrerade betalningar: de ändras inte automatiskt.
                decimal paidAccommodation;
                try
                {
                    paidAccommodation = await GetAccommodationPaidAmountAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Betalningarna kunde inte kontrolleras. Inget har sparats.\n\n" + ex.Message,
                        "Ombokning stoppad", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                decimal priceDifference = totalPrice - booking.TotalPrice;
                string differenceText = priceDifference > 0m
                    ? $"Ökning: {priceDifference:N2} kr"
                    : priceDifference < 0m
                        ? $"Minskning: {-priceDifference:N2} kr"
                        : "Ingen prisskillnad";
                string paymentWarning = paidAccommodation > totalPrice
                    ? "\nOBS! Betalat belopp överstiger det nya priset. Eventuell återbetalning hanteras manuellt.\n"
                    : "";

                if (MessageBox.Show(
                    $"Vill du omboka {booking.BookingNumber}?\n\n" +
                    $"Ny period: {checkIn:yyyy-MM-dd} – {checkOut:yyyy-MM-dd}\n" +
                    (changingAccommodation ? $"Nytt boende: {pendingAccommodation!.Number} – {pendingAccommodation.Type}\n" : "") +
                    $"Gammalt pris: {booking.TotalPrice:N2} kr\n" +
                    $"Nytt pris: {totalPrice:N2} kr\n" +
                    $"{differenceText}\n" +
                    $"Ursprunglig rabatt behålls: {newDiscountAmount:N2} kr på nytt boendepris\n" +
                    $"Redan betalt för boende: {paidAccommodation:N2} kr\n" +
                    paymentWarning + "\nSpara ombokningen med nytt pris?",
                    "Bekräfta ombokning", MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
            }

            Booking updatedBooking =
                new Booking
                {
                    BookingId =
                        booking.BookingId,

                    BookingNumber =
                        booking.BookingNumber,

                    CustomerId =
                        selectedCustomer.CustomerId,

                    CustomerName =
                        selectedCustomer.Name,

                    AccommodationType =
                        changingAccommodation ? pendingAccommodation!.Type : booking.AccommodationType,

                    AccommodationNumber =
                        changingAccommodation ? pendingAccommodation!.Number : booking.AccommodationNumber,

                    CheckInDate =
                        checkIn,

                    CheckOutDate =
                        checkOut,

                    CheckedInAt =
                        booking.CheckedInAt,

                    CheckedOutAt =
                        booking.CheckedOutAt,

                    NumberOfGuests =
                        numberOfGuests,

                    Status =
                        status,

                    Comment =
                        CommentTextBox.Text.Trim(),

                    TotalPrice =
                        totalPrice,

                    DiscountAmount =
                        newDiscountAmount,

                    VatAmount =
                        booking.VatAmount,

                    CreatedAt =
                        booking.CreatedAt,

                    UpdatedAt =
                        DateTime.Now
                };

            try
            {
                await bookingService.UpdateBookingAsync(
                    updatedBooking);

                booking.CustomerId =
                    updatedBooking.CustomerId;

                booking.CustomerName =
                    updatedBooking.CustomerName;
                booking.AccommodationType = updatedBooking.AccommodationType;
                booking.AccommodationNumber = updatedBooking.AccommodationNumber;
                AccommodationTextBox.Text = $"{booking.AccommodationNumber} – {booking.AccommodationType}";
                AccommodationSummaryTextBlock.Text = booking.AccommodationNumber;
                pendingAccommodation = null;

                booking.CheckInDate =
                    updatedBooking.CheckInDate;

                booking.CheckOutDate =
                    updatedBooking.CheckOutDate;

                booking.NumberOfGuests =
                    updatedBooking.NumberOfGuests;

                booking.Status =
                    updatedBooking.Status;

                booking.Comment =
                    updatedBooking.Comment;

                // Uppdatera visningen även efter lyckad ombokning.
                booking.TotalPrice = updatedBooking.TotalPrice;
                booking.DiscountAmount = updatedBooking.DiscountAmount;
                booking.VatAmount = updatedBooking.VatAmount;
                TotalPriceTextBox.Text = booking.TotalPrice.ToString("0.##");
                if (isRebooking && booking.BookingItems != null)
                {
                    BookingItem? localAccommodationItem = booking.BookingItems
                        .FirstOrDefault(item => item.ServiceType == "Accommodation" &&
                                                item.Status != "Avbokad");
                    if (localAccommodationItem != null)
                    {
                        localAccommodationItem.UnitPrice = originalAccommodationPrice;
                        localAccommodationItem.DiscountAmount = newDiscountAmount;
                        localAccommodationItem.TotalAmount = newAccommodationPrice;
                        localAccommodationItem.StartDate = checkIn;
                        localAccommodationItem.EndDate = checkOut;
                    }
                }
                BookingStayHeaderText.Text =
                    $" · {booking.CheckInDate:dd MMM} – {booking.CheckOutDate:dd MMM yyyy}";

                StatusSummaryTextBlock.Text =
                    booking.Status;

                string emailResult = shouldSendBookingUpdate
                    ? await TrySendBookingEmailAsync(selectedCustomer)
                    : "Ingen ny bokningsbekräftelse behövdes.";

                MessageBox.Show(
                    "Bokningsuppgifterna har uppdaterats.\n\n" + emailResult,
                    "Ändringar sparade",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                BookingChanged?.Invoke(
                    this,
                    EventArgs.Empty);

                BackRequested?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningen kunde inte uppdateras.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // AVBOKA BOKNING
        // =========================================================

        private async void DeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (readOnly) return;
            if (booking.Status == "Avbokad")
            {
                MessageBox.Show(
                    "Bokningen är redan avbokad.",
                    "Bokning avbokad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            bool hasCancellationProtection =
                booking.BookingItems != null &&
                booking.BookingItems.Any(item =>
                    item.ServiceType == "CancellationProtection" &&
                    item.Status != "Avbokad");

            DateTime cancellationDeadline =
                hasCancellationProtection
                    ? booking.CheckInDate.Date.AddDays(-5)
                    : booking.CheckInDate.Date.AddDays(-30);

            // Kontrollera den faktiska registrerade boendebetalningen före avbokning.
            // Skidshop och Skidskola räknas inte in i boendets 20 %-villkor.
            decimal accommodationPaid;
            try
            {
                accommodationPaid = await GetAccommodationPaidAmountAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Betalningshistoriken kunde inte kontrolleras. Avbokningen har inte genomförts.\n\n" + ex.Message,
                    "Kunde inte kontrollera betalning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            decimal firstTwentyPercent = Math.Round(
                booking.TotalPrice * 0.20m, 2, MidpointRounding.AwayFromZero);

            // Ett kort, lättläst meddelande. Ingen återbetalning sker här.
            string cancellationMessage;
            if (hasCancellationProtection)
            {
                decimal nonRefundablePaid = Math.Min(accommodationPaid, firstTwentyPercent);
                cancellationMessage =
                    $"Du håller på att avboka bokning {booking.BookingNumber}.\n\n" +
                    $"Betalat hittills: {accommodationPaid:N2} kr\n" +
                    $"Ej återbetalningsbart av inbetalt belopp: {nonRefundablePaid:N2} kr\n\n" +
                    "De första 20 % återbetalas inte enligt bokningsvillkoren.\n" +
                    (accommodationPaid > firstTwentyPercent
                        ? "Eventuell återbetalning av resterande belopp hanteras manuellt.\n"
                        : "") +
                    "Vill du fortsätta?";
            }
            else
            {
                cancellationMessage =
                    $"Du håller på att avboka bokning {booking.BookingNumber}.\n\n" +
                    "Avbeställningsskydd: Nej\n" +
                    $"Betalat hittills: {accommodationPaid:N2} kr\n" +
                    $"Sista avbokningsdag: {cancellationDeadline:yyyy-MM-dd}\n\n" +
                    "Eventuell återbetalning hanteras manuellt.\n" +
                    "Vill du fortsätta?";
            }

            MessageBoxResult result = MessageBox.Show(
                cancellationMessage,
                $"Avbokning av bokning {booking.BookingNumber}",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await bookingService.CancelBookingAsync(
                    booking.BookingId);

                booking.Status =
                    "Avbokad";

                if (booking.BookingItems != null)
                {
                    foreach (BookingItem item in booking.BookingItems)
                    {
                        item.Status =
                            "Avbokad";
                    }
                }

                StatusSummaryTextBlock.Text =
                    "Avbokad";

                SelectComboBoxItem(
                    StatusComboBox,
                    "Avbokad");

                CancelBookingButton.IsEnabled =
                    false;

                CancelBookingButton.Content =
                    "Bokningen är avbokad";

                CustomerComboBox.IsEnabled =
                    false;

                NumberOfGuestsTextBox.IsReadOnly =
                    true;

                BookingPeriodComboBox.IsEnabled =
                    false;

                CheckInDatePicker.IsEnabled =
                    false;

                StatusComboBox.IsEnabled =
                    false;

                CommentTextBox.IsReadOnly =
                    true;

                SaveChangesButton.IsEnabled =
                    false;

                RegisterPaymentButton.IsEnabled =
                    false;

                PaymentStatusTextBlock.Text =
                    "Avbokad";

                PaymentStatusTextBlock.Foreground =
                    System.Windows.Media.Brushes.Gray;

                NextPaymentTextBlock.Text =
                    "Bokningen är avbokad. Inga nya betalningar kan registreras.";

                // Bokningen är redan sparad som avbokad; ett mejlfel kan
                // därför aldrig göra avbokningen ogjord.
                string cancellationEmailResult = CustomerComboBox.SelectedItem is Customer customer
                    ? await TrySendBookingEmailAsync(customer)
                    : "Avbokningsmejl kunde inte skickas: kunduppgifter saknas i vyn.";

                MessageBox.Show(
                    "Bokningen har markerats som avbokad.\n\n" +
                    "Bokningen och betalningshistoriken finns kvar i systemet.\n" +
                    "Eventuell återbetalning hanteras manuellt.\n\n" +
                    cancellationEmailResult,
                    "Bokning avbokad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                BookingChanged?.Invoke(
                    this,
                    EventArgs.Empty);

                BackRequested?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bokningen kunde inte avbokas.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // AUTOMATISKT MEJL – EFTER LYCKAD DATABASUPPDATERING
        // =========================================================

        private async Task<string> TrySendBookingEmailAsync(Customer customer)
        {
            try
            {
                await new BookingConfirmationEmailService()
                    .SendAsync(booking, customer);
                return "E-post skickad till: " + customer.Email;
            }
            catch (Exception ex)
            {
                // Viktigt: befintlig bokning/avbokning påverkas inte.
                return "Bokningen är sparad, men e-post kunde inte skickas.\nOrsak: " + ex.Message;
            }
        }

        // =========================================================
        // TILLBAKA
        // =========================================================

        private void BackButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            BackRequested?.Invoke(
                this,
                EventArgs.Empty);
        }


        // =========================================================
        // STATUS
        // =========================================================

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

        // =========================================================
        // E-POSTHISTORIK OCH NYTT UTSKICK
        // =========================================================

        private sealed class EmailHistoryRow
        {
            public int BookingEmailLogId { get; set; }
            public string RecipientEmail { get; set; } = "";
            public string EmailType { get; set; } = "";
            public string Status { get; set; } = "";
            public int AttemptCount { get; set; }
            public string? ErrorMessage { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime? SentAt { get; set; }
            public string DateDisplay => (SentAt ?? CreatedAt).ToString("yyyy-MM-dd HH:mm");
        }

        private async Task LoadEmailHistoryAsync()
        {
            RetryFailedEmailButton.IsEnabled = false;
            EmailHistoryDataGrid.Visibility = Visibility.Collapsed;
            EmailHistoryMessageTextBlock.Text = "Laddar e-posthistorik...";
            EmailHistoryErrorTextBlock.Visibility = Visibility.Collapsed;

            try
            {
                // Hämtar e-posthistoriken via servicen (vyn känner inte till databasen).
                var rows = (await new BookingDetailsService().GetEmailLogsAsync(booking.BookingId))
                    .Select(x => new EmailHistoryRow
                    {
                        BookingEmailLogId = x.BookingEmailLogId,
                        RecipientEmail = x.RecipientEmail,
                        EmailType = x.EmailType,
                        Status = x.Status,
                        AttemptCount = x.AttemptCount,
                        CreatedAt = x.CreatedAt,
                        SentAt = x.SentAt,
                        ErrorMessage = x.ErrorMessage
                    })
                    .ToList();

                EmailHistoryDataGrid.ItemsSource = rows;
                EmailHistoryDataGrid.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                EmailHistoryMessageTextBlock.Text = rows.Count == 0
                    ? "Inga e-postutskick har registrerats för den här bokningen."
                    : $"{rows.Count} registrerade utskick. Markera ett misslyckat utskick för att skicka igen.";
            }
            catch (Exception ex)
            {
                EmailHistoryMessageTextBlock.Text = "Det gick inte att hämta historiken.";
                EmailHistoryErrorTextBlock.Text = ex.Message;
                EmailHistoryErrorTextBlock.Visibility = Visibility.Visible;
            }
        }

        private void EmailHistoryDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var row = EmailHistoryDataGrid.SelectedItem as EmailHistoryRow;
            RetryFailedEmailButton.IsEnabled =
                !isSendingEmailAgain && row?.Status == "Misslyckat";

            if (row?.Status == "Misslyckat" && !string.IsNullOrWhiteSpace(row.ErrorMessage))
            {
                EmailHistoryErrorTextBlock.Text = "Senaste fel: " + row.ErrorMessage;
                EmailHistoryErrorTextBlock.Visibility = Visibility.Visible;
            }
            else
            {
                EmailHistoryErrorTextBlock.Visibility = Visibility.Collapsed;
            }
        }

        private async void RetryFailedEmailButton_Click(object sender, RoutedEventArgs e)
        {
            if (readOnly) return;
            if (isSendingEmailAgain ||
                EmailHistoryDataGrid.SelectedItem is not EmailHistoryRow selected ||
                selected.Status != "Misslyckat")
                return;

            // Innehållet skapas från bokningens NUVARANDE uppgifter.
            // En tidigare mejlsnapshot finns inte i databasen.
            if (MessageBox.Show(
                "Skicka ett nytt bokningsmejl till " + selected.RecipientEmail + "?\n\n" +
                "Mejlet innehåller bokningens aktuella uppgifter. " +
                "Ett nytt utskick registreras separat i historiken.",
                "Skicka igen", MessageBoxButton.YesNo, MessageBoxImage.Question)
                != MessageBoxResult.Yes)
                return;

            isSendingEmailAgain = true;
            RetryFailedEmailButton.IsEnabled = false;
            try
            {
                // Bokning och kund hämtas av servicen. Mejlet skickas till den ursprungliga adressen i loggen.
                var (currentBooking, customer) = await new BookingDetailsService()
                    .PrepareEmailRetryAsync(selected.BookingEmailLogId, booking.BookingId);

                await new BookingConfirmationEmailService().SendAsync(currentBooking, customer);

                MessageBox.Show("Ett nytt utskick har skickats och registrerats i historiken.",
                    "Mejl skickat", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Mejlet kunde inte skickas.\n\n" + ex.Message,
                    "E-postfel", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                isSendingEmailAgain = false;
                await LoadEmailHistoryAsync();
            }
        }
    }
}