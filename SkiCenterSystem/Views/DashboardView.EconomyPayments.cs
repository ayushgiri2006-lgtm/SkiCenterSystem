using System;
using System.Collections.Generic;
using System.Data;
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
    public partial class DashboardView
    {
        // PB10 – läsvy. Ändrar inte befintliga betalningar.
        private sealed class EconomyPaymentRow
        {
            public int Id { get; init; }
            public bool IsBookingBalance { get; init; }
            public string Source { get; init; } = "";
            public string Reference { get; init; } = "";
            public string Customer { get; init; } = "";
            public string Status { get; init; } = "";
            public string Method { get; init; } = "";
            public decimal Amount { get; init; }
            public DateTime? PaidAt { get; init; }
            public DateTime? DueAt { get; init; }
            public int? BookingId { get; init; }
            public int? RentalId { get; init; }
            public int? EnrollmentId { get; init; }
            public DateTime CreatedAt { get; init; }
        }

        private void EconomyPaymentsButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role != UserRole.Ekonomi && currentUser.Role != UserRole.Administrator)
            {
                MessageBox.Show("Du saknar behörighet till betalningsöversikten.",
                    "Behörighet", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            ShowEconomyPayments();
        }

        // PB10: Helsideslista med samma navigering som Fakturaunderlag.
        private async void ShowEconomyPayments(string? initialStatus = null, string? initialSource = null, bool focusSearch = false)
        {
            if (currentUser.Role != UserRole.Ekonomi && currentUser.Role != UserRole.Administrator) return;
            SetActiveMenuButton(EconomyPaymentsButton);

            var root = new Grid { Margin = new Thickness(27, 19, 27, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            heading.Children.Add(PaymentText("Betalningar", 27, true, "#143B63"));
            heading.Children.Add(PaymentText("Ekonomi  /  PB10  /  Betalningsuppföljning för alla verksamhetsområden", 12, false, "#7185A0"));
            Grid.SetRow(heading, 0); root.Children.Add(heading);

            var statistics = new Grid { Margin = new Thickness(0, 0, 0, 13) };
            for (int i = 0; i < 3; i++) statistics.ColumnDefinitions.Add(new ColumnDefinition());
            var cardCount = PaymentMetricCard("POSTER OCH BOENDESKULDER", "…", "Betalningsposter och obetalda boendebokningar");
            var cardPaid = PaymentMetricCard("REGISTRERAT BETALT", "…", "Poster med status Betald eller Delbetald");
            var cardUnpaid = PaymentMetricCard("OBETALT ATT FÖLJA UPP", "…", "Obetalda boenden samt obetalda Skidshop-/skidskoleposter");
            cardCount.Margin = new Thickness(0, 0, 7, 0);
            cardPaid.Margin = new Thickness(3, 0, 3, 0);
            cardUnpaid.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(cardPaid, 1); Grid.SetColumn(cardUnpaid, 2);
            statistics.Children.Add(cardCount); statistics.Children.Add(cardPaid); statistics.Children.Add(cardUnpaid);
            Grid.SetRow(statistics, 1); root.Children.Add(statistics);

            var filterCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = PaymentBrush("#DEE8F2"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(17, 11, 17, 13),
                Margin = new Thickness(0, 0, 0, 13)
            };
            var filterGrid = new Grid();
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition());
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
            var searchPanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            searchPanel.Children.Add(PaymentText("SÖK KUND ELLER BETALNING", 10, true, "#7489A3"));
            var search = new TextBox
            {
                Height = 36,
                FontSize = 13,
                Padding = new Thickness(10, 7, 10, 5),
                BorderBrush = PaymentBrush("#CCD9E9"),
                Margin = new Thickness(0, 5, 0, 0),
                ToolTip = "Sök kundnamn, referens eller betalnings-ID"
            };
            searchPanel.Children.Add(search);
            var sourcePanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            sourcePanel.Children.Add(PaymentText("VERKSAMHET", 10, true, "#7489A3"));
            var sourceFilter = new ComboBox { Height = 36, Margin = new Thickness(0, 5, 0, 0) };
            foreach (string s in new[] { "Alla områden", "Boende", "Skidshop", "Skidskola", "Övrigt" }) sourceFilter.Items.Add(s);
            sourceFilter.SelectedIndex = 0; sourcePanel.Children.Add(sourceFilter);
            var statusPanel = new StackPanel();
            statusPanel.Children.Add(PaymentText("STATUS", 10, true, "#7489A3"));
            var statusFilter = new ComboBox { Height = 36, Margin = new Thickness(0, 5, 0, 0) };
            foreach (string s in new[] { "Alla statusar", "Betald", "Delbetald", "Obetald", "Återbetald", "Övriga" }) statusFilter.Items.Add(s);
            statusFilter.SelectedIndex = initialStatus is null ? 0 : Math.Max(0, statusFilter.Items.IndexOf(initialStatus));
            if (!string.IsNullOrWhiteSpace(initialSource))
                sourceFilter.SelectedIndex = Math.Max(0, sourceFilter.Items.IndexOf(initialSource));
            statusPanel.Children.Add(statusFilter);
            if (focusSearch) root.Loaded += (_, _) => { search.Focus(); System.Windows.Input.Keyboard.Focus(search); };
            Grid.SetColumn(sourcePanel, 1); Grid.SetColumn(statusPanel, 2);
            filterGrid.Children.Add(searchPanel); filterGrid.Children.Add(sourcePanel); filterGrid.Children.Add(statusPanel);
            filterCard.Child = filterGrid; Grid.SetRow(filterCard, 2); root.Children.Add(filterCard);

            var listCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = PaymentBrush("#DEE8F2"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15)
            };
            var listLayout = new Grid { Margin = new Thickness(15, 13, 15, 13) };
            listLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var listHeader = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            listHeader.ColumnDefinitions.Add(new ColumnDefinition());
            listHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var labelPanel = new StackPanel();
            labelPanel.Children.Add(PaymentText("Betalningsposter", 17, true, "#1E4F8C"));
            labelPanel.Children.Add(PaymentText("Välj en betalning för att visa detaljer på hela sidan", 11, false, "#7288A2"));
            var countLabel = PaymentText("Laddar…", 11, false, "#7187A0");
            countLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(countLabel, 1);
            listHeader.Children.Add(labelPanel); listHeader.Children.Add(countLabel);
            listLayout.Children.Add(listHeader);
            var list = new ListBox
            {
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(0),
                SelectionMode = SelectionMode.Single
            };
            var listItemStyle = new Style(typeof(ListBoxItem));
            listItemStyle.Setters.Add(new Setter(ListBoxItem.PaddingProperty, new Thickness(0)));
            listItemStyle.Setters.Add(new Setter(ListBoxItem.MarginProperty, new Thickness(0, 0, 0, 7)));
            listItemStyle.Setters.Add(new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            listItemStyle.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent));
            listItemStyle.Setters.Add(new Setter(ListBoxItem.BorderThicknessProperty, new Thickness(0)));
            list.ItemContainerStyle = listItemStyle;
            Grid.SetRow(list, 1); listLayout.Children.Add(list); listCard.Child = listLayout;
            Grid.SetRow(listCard, 3); root.Children.Add(listCard);
            MainContent.Content = root;

            try
            {
                // Hämtar betalningarna via servicen (vyn känner inte till databasen).
                var payments = await new EconomyPaymentService().GetPaymentsWithCustomersAsync();
                if (!ReferenceEquals(MainContent.Content, root)) return;
                var all = payments.Select(p =>
                {
                    string source = p.SkiSchoolEnrollmentId.HasValue ? "Skidskola"
                        : p.RentalId.HasValue ? "Skidshop"
                        : p.BookingId.HasValue ? "Boende" : "Övrigt";
                    string reference = p.SkiSchoolEnrollmentId.HasValue ? "Skidskola #" + p.SkiSchoolEnrollmentId
                        : p.RentalId.HasValue ? (p.Rental?.RentalNumber ?? ("Uthyrning #" + p.RentalId))
                        : p.BookingId.HasValue ? (p.Booking?.BookingNumber ?? ("Bokning #" + p.BookingId))
                        : (!string.IsNullOrWhiteSpace(p.Reference) ? p.Reference : "Betalning #" + p.PaymentId);
                    string customer = p.SkiSchoolEnrollment?.Customer?.Name ?? p.Rental?.Customer?.Name
                        ?? p.Booking?.Customer?.Name ?? p.Booking?.CustomerName ?? "–";
                    return new EconomyPaymentRow
                    {
                        Id = p.PaymentId,
                        Source = source,
                        Reference = reference,
                        Customer = customer,
                        Status = p.Status ?? "",
                        Method = p.PaymentMethod ?? "",
                        Amount = p.Amount,
                        PaidAt = p.PaymentDate,
                        DueAt = p.DueDate,
                        CreatedAt = p.CreatedAt,
                        BookingId = p.BookingId,
                        RentalId = p.RentalId,
                        EnrollmentId = p.SkiSchoolEnrollmentId
                    };
                }).ToList();
                // Skapa läsrader för återstående boendeskulder, även utan någon betalningspost.
                // Dessa rader läggs ENDAST i gränssnittet, aldrig i tabellen Payments.
                var bookings = await new EconomyPaymentService().GetActiveBookingsAsync();
                var housingPaid = payments
                    .Where(p => p.BookingId.HasValue && !p.RentalId.HasValue &&
                                !p.SkiSchoolEnrollmentId.HasValue &&
                                (p.Status == "Betald" || p.Status == "Delbetald"))
                    .GroupBy(p => p.BookingId!.Value)
                    .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
                var openBookings = bookings.Select(b => new
                {
                    Booking = b,
                    Balance = Math.Max(0m, b.TotalPrice -
                        (housingPaid.TryGetValue(b.BookingId, out decimal paid) ? paid : 0m))
                }).Where(x => x.Balance > 0m).ToList();
                foreach (var item in openBookings)
                {
                    all.Add(new EconomyPaymentRow
                    {
                        Id = 0,
                        IsBookingBalance = true,
                        BookingId = item.Booking.BookingId,
                        Source = "Boende",
                        Reference = item.Booking.BookingNumber,
                        Customer = item.Booking.Customer?.Name ?? item.Booking.CustomerName ?? "–",
                        Status = "Obetald",
                        Method = "Boendeskuld – ingen betalningspost",
                        Amount = item.Balance,
                        CreatedAt = item.Booking.CreatedAt
                    });
                }
                all = all.OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.IsBookingBalance).ToList();
                var sv = CultureInfo.GetCultureInfo("sv-SE");
                decimal sumPaid = all.Where(x => x.Status == "Betald" || x.Status == "Delbetald").Sum(x => x.Amount);
                decimal sumUnpaid = all.Where(x => x.IsBookingBalance ||
                    (x.Status == "Obetald" && x.Source != "Boende")).Sum(x => x.Amount);
                ((TextBlock)((StackPanel)cardCount.Child).Children[1]).Text = all.Count.ToString(sv);
                ((TextBlock)((StackPanel)cardPaid.Child).Children[1]).Text = sumPaid.ToString("N2", sv) + " kr";
                ((TextBlock)((StackPanel)cardUnpaid.Child).Children[1]).Text = sumUnpaid.ToString("N2", sv) + " kr";

                void ApplyFilter()
                {
                    string term = search.Text?.Trim() ?? "";
                    string scope = sourceFilter.SelectedItem?.ToString() ?? "Alla områden";
                    string status = statusFilter.SelectedItem?.ToString() ?? "Alla statusar";
                    var matches = all.Where(x =>
                        (scope == "Alla områden" || x.Source == scope) &&
                        (status == "Alla statusar" || (status == "Övriga"
                            ? x.Status != "Betald" && x.Status != "Delbetald" && x.Status != "Obetald" && x.Status != "Återbetald"
                            : x.Status == status)) &&
                        (term.Length == 0 || x.Customer.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || x.Reference.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || x.Source.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || x.Id.ToString().Contains(term)))
                        .ToList();
                    list.Items.Clear();
                    foreach (var item in matches)
                    {
                        var container = new ListBoxItem
                        {
                            Content = EconomyPaymentListCard(item),
                            Tag = item,
                            Padding = new Thickness(0),
                            Margin = new Thickness(0, 0, 0, 7),
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            BorderThickness = new Thickness(0),
                            Cursor = System.Windows.Input.Cursors.Hand
                        };
                        list.Items.Add(container);
                    }
                    countLabel.Text = matches.Count + " av " + all.Count + " poster";
                    if (matches.Count == 0)
                    {
                        list.Items.Add(new ListBoxItem
                        {
                            Content = PaymentText("Inga betalningar matchar sökningen.", 13, false, "#7187A0"),
                            Padding = new Thickness(18),
                            IsEnabled = false
                        });
                    }
                }
                search.TextChanged += (_, _) => ApplyFilter();
                sourceFilter.SelectionChanged += (_, _) => ApplyFilter();
                statusFilter.SelectionChanged += (_, _) => ApplyFilter();
                list.SelectionChanged += (_, _) =>
                {
                    if (list.SelectedItem is ListBoxItem item && item.Tag is EconomyPaymentRow data)
                        ShowEconomyPaymentDetails(data);
                };
                ApplyFilter();
            }
            catch (Exception ex)
            {
                if (ReferenceEquals(MainContent.Content, root))
                    MessageBox.Show("Betalningsposterna kunde inte hämtas.\n\n" + ex.Message,
                        "Databasfel", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static Border EconomyPaymentListCard(EconomyPaymentRow item)
        {
            var border = new Border
            {
                Background = PaymentBrush("#FFFFFF"),
                BorderBrush = PaymentBrush("#E0E9F4"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 11, 14, 11),
                MinHeight = 68
            };
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            var time = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            time.Children.Add(PaymentText(item.CreatedAt.ToString("yyyy-MM-dd"), 11, true, "#45617F"));
            time.Children.Add(PaymentText(item.CreatedAt.ToString("HH:mm"), 11, false, "#8293AA"));
            columns.Children.Add(time);
            var identity = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            identity.Children.Add(PaymentText(item.Reference, 13, true, "#164573"));
            identity.Children.Add(PaymentText(item.Customer + "   ·   " +
                (item.IsBookingBalance ? "Boende · kvar att betala" : item.Source), 12, false, "#71849A"));
            Grid.SetColumn(identity, 1); columns.Children.Add(identity);
            var status = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var label = PaymentText(item.Status, 11, true,
                item.Status == "Betald" ? "#227C57" : item.Status == "Obetald" ? "#93631F" : "#315F96");
            label.Padding = new Thickness(9, 4, 9, 4);
            label.Background = PaymentBrush(item.Status == "Betald" ? "#E9F8EF"
                : item.Status == "Obetald" ? "#FFF4E2" : "#EAF2FD");
            label.HorizontalAlignment = HorizontalAlignment.Left;
            status.Children.Add(label);
            status.Children.Add(PaymentText(item.Method, 10, false, "#8293AA"));
            Grid.SetColumn(status, 2); columns.Children.Add(status);
            var amount = PaymentText(item.Amount.ToString("N2", CultureInfo.GetCultureInfo("sv-SE")) + " kr",
                14, true, "#163F69");
            amount.TextAlignment = TextAlignment.Right;
            amount.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(amount, 3); columns.Children.Add(amount);
            var arrow = PaymentText("›", 24, false, "#8BA5C0");
            arrow.HorizontalAlignment = HorizontalAlignment.Right;
            arrow.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(arrow, 4); columns.Children.Add(arrow);
            border.Child = columns;
            return border;
        }

        // PB10: Egen helsidesdetalj utan nytt Windows-fönster.
        // Visar alltid aktuell information från databasen före betalning.
        private async void ShowEconomyPaymentDetails(EconomyPaymentRow selected)
        {
            if (currentUser.Role != UserRole.Ekonomi && currentUser.Role != UserRole.Administrator) return;
            SetActiveMenuButton(EconomyPaymentsButton);
            var root = new Grid { Margin = new Thickness(27, 16, 27, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var top = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var heading = new StackPanel();
            heading.Children.Add(PaymentText("Betalningsdetaljer", 22, true, "#143B63"));
            heading.Children.Add(PaymentText("Ekonomi  /  PB10  /  " + selected.Reference, 11, false, "#7185A0"));
            var back = new Button
            {
                Content = "← Tillbaka till betalningar",
                Padding = new Thickness(13, 7, 13, 7),
                Background = Brushes.White,
                Foreground = PaymentBrush("#164976"),
                BorderBrush = PaymentBrush("#DCE7F1"),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            back.Click += (_, _) => ShowEconomyPayments();
            Grid.SetColumn(back, 1); top.Children.Add(heading); top.Children.Add(back);
            root.Children.Add(top);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var detailGrid = new Grid();
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            scroll.Content = detailGrid;
            Grid.SetRow(scroll, 1); root.Children.Add(scroll);
            MainContent.Content = root;
            StackPanel actionPanel;
            try
            {
                
                // Boendeskulder utan betalningsrad visas med ett tillfälligt objekt i minnet.
                // Ingen betalning skapas förrän användaren bekräftar faktiskt mottagna pengar.
                var payment = selected.IsBookingBalance
                    ? new Payment
                    {
                        PaymentId = 0,
                        BookingId = selected.BookingId,
                        Amount = selected.Amount,
                        Status = "Obetald",
                        PaymentMethod = "Ej registrerad",
                        CreatedAt = selected.CreatedAt,
                        Comment = "Återstående boendeskuld. Ingen betalningspost har skapats."
                    }
                 
                    : await new EconomyPaymentService().GetPaymentByIdAsync(selected.Id);
                if (payment == null) throw new InvalidOperationException("Betalningsposten finns inte längre.");
                if (!ReferenceEquals(MainContent.Content, root)) return;

                var customerCard = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = PaymentBrush("#DEE8F1"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(16, 12, 16, 12),
                    Margin = new Thickness(0, 0, 0, 10)
                };
                var customerGrid = new Grid();
                customerGrid.ColumnDefinitions.Add(new ColumnDefinition());
                customerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var customerLeft = new StackPanel();
                customerLeft.Children.Add(PaymentText(selected.IsBookingBalance
                    ? "OBETALD BOENDEBOKNING" : "BETALNINGSPOST #" + payment.PaymentId,
                    10, true, "#70849C"));
                var name = PaymentText(selected.Customer, 16, true, "#163F69");
                name.Margin = new Thickness(0, 3, 0, 2); customerLeft.Children.Add(name);
                customerLeft.Children.Add(PaymentText(selected.Source + "  ·  " + selected.Reference, 11, false, "#657B93"));
                var statusPill = new Border
                {
                    Background = PaymentBrush(payment.Status == "Betald" ? "#E7F6EC" :
                    payment.Status == "Obetald" ? "#FFF4E2" : "#EAF2FD"),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 5, 10, 5),
                    VerticalAlignment = VerticalAlignment.Top
                };
                statusPill.Child = PaymentText(payment.Status, 11, true,
                    payment.Status == "Betald" ? "#16794F" : payment.Status == "Obetald" ? "#93631F" : "#315F96");
                Grid.SetColumn(statusPill, 1); customerGrid.Children.Add(customerLeft); customerGrid.Children.Add(statusPill);
                customerCard.Child = customerGrid; detailGrid.Children.Add(customerCard);
                // Återstående belopp räknas ut av servicen.
                decimal? balance = await new EconomyPaymentService().GetRemainingBalanceAsync(payment);

                if (!string.IsNullOrWhiteSpace(payment.Comment))
                {
                    var noteCard = new Border
                    {
                        Background = PaymentBrush("#F3F7FC"),
                        BorderBrush = PaymentBrush("#DEE8F1"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(12),
                        Padding = new Thickness(14, 10, 14, 10),
                        Margin = new Thickness(0, 0, 0, 10)
                    };
                    var noteStack = new StackPanel();
                    noteStack.Children.Add(PaymentText("KOMMENTAR", 10, true, "#70849C"));
                    var note = PaymentText(payment.Comment, 11, false, "#516A82");
                    note.TextWrapping = TextWrapping.Wrap;
                    note.Margin = new Thickness(0, 3, 0, 0);
                    noteStack.Children.Add(note); noteCard.Child = noteStack;
                    Grid.SetRow(noteCard, 2); detailGrid.Children.Add(noteCard);
                }
                string money(decimal value) => value.ToString("N2", CultureInfo.GetCultureInfo("sv-SE")) + " kr";
                var metrics = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                metrics.ColumnDefinitions.Add(new ColumnDefinition());
                metrics.ColumnDefinitions.Add(new ColumnDefinition());
                metrics.ColumnDefinitions.Add(new ColumnDefinition());
                var recorded = EconomyDetailMetric(selected.IsBookingBalance ? "BOENDETS RESTSKULD" : "POSTENS BELOPP",
                    money(payment.Amount), selected.IsBookingBalance ? "Inga pengar har registrerats för detta belopp" :
                    "Betalsätt: " + payment.PaymentMethod, "#FFFFFF");
                var status = EconomyDetailMetric("BETALNINGSSTATUS", payment.Status,
                    selected.IsBookingBalance ? "Bokningen skapad " + selected.CreatedAt.ToString("yyyy-MM-dd") :
                    "Registrerad " + payment.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    payment.Status == "Obetald" ? "#FFF9EF" : "#FFFFFF");
                // Samma orange statusfärg som betalningslistan och etiketten ovanför.
                if (payment.Status == "Obetald" && status.Child is StackPanel statusTexts &&
                    statusTexts.Children.Count > 1 && statusTexts.Children[1] is TextBlock statusValue)
                {
                    statusValue.Foreground = PaymentBrush("#93631F");
                }
                else if (payment.Status == "Betald" && status.Child is StackPanel paidTexts &&
                         paidTexts.Children.Count > 1 && paidTexts.Children[1] is TextBlock paidValue)
                {
                    paidValue.Foreground = PaymentBrush("#227C57");
                }
                var due = EconomyDetailMetric("ÅTERSTÅENDE ATT BETALA", balance.HasValue ? money(balance.Value) : "Ej tillgängligt",
                    "Beräknat för tillhörande " + selected.Source.ToLowerInvariant(), "#F6F9FD");
                recorded.Margin = new Thickness(0, 0, 7, 0);
                status.Margin = new Thickness(4, 0, 4, 0);
                due.Margin = new Thickness(7, 0, 0, 0);
                Grid.SetColumn(status, 1); Grid.SetColumn(due, 2);
                metrics.Children.Add(recorded); metrics.Children.Add(status); metrics.Children.Add(due);
                Grid.SetRow(metrics, 1); detailGrid.Children.Add(metrics);

                var actionContainer = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = PaymentBrush("#DEE8F1"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(16, 12, 16, 14)
                };
                actionPanel = new StackPanel();
                actionPanel.Children.Add(PaymentText("Registrera mottagen betalning", 14, true, "#1E4F8C"));
                var help = PaymentText("Endast redan mottagna betalningar registreras här. Ingen betalning genomförs i systemet.", 11, false, "#657B93");
                help.TextWrapping = TextWrapping.Wrap;
                help.Margin = new Thickness(0, 4, 0, 8);
                actionPanel.Children.Add(help);
                actionContainer.Child = actionPanel;
                Grid.SetRow(actionContainer, 3); detailGrid.Children.Add(actionContainer);
                if (balance.GetValueOrDefault() > 0 && selected.Source == "Boende" && payment.BookingId.HasValue && payment.Status != "Återbetald")
                {
                    var amountText = new TextBox
                    {
                        Text = balance.Value.ToString("0.00", CultureInfo.GetCultureInfo("sv-SE")),
                        MaxWidth = 230,
                        Height = 34,
                        FontSize = 12,
                        Padding = new Thickness(10, 7, 10, 6),
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    actionPanel.Children.Add(PaymentText("Mottaget belopp (kr)", 11, true, "#1E4F8C")); actionPanel.Children.Add(amountText);
                    var confirm = PaymentActionButton("Registrera mottagen boendebetalning");
                    actionPanel.Children.Add(confirm);
                    confirm.Click += async (_, _) =>
                    {
                        if (!decimal.TryParse(amountText.Text, NumberStyles.Number, CultureInfo.GetCultureInfo("sv-SE"), out decimal amount) || amount <= 0)
                        { MessageBox.Show("Ange ett giltigt belopp större än 0 kr."); return; }
                        if (MessageBox.Show("Har " + amount.ToString("N2") + " kr redan mottagits utanför systemet?", "Bekräfta betalning",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                        confirm.IsEnabled = false;
                        try
                        {
                            await new BookingService().RegisterPaymentAsync(payment.BookingId.Value, amount, "Registrerad av Ekonomi – mottagen extern betalning.");
                            MessageBox.Show("Betalningen registrerades."); ShowEconomyPayments();
                        }
                        catch (Exception ex) { MessageBox.Show(ex.Message, "Betalningen kunde inte sparas"); confirm.IsEnabled = true; }
                    };
                }
                else if (payment.Status == "Obetald" && balance.GetValueOrDefault() > 0 &&
                         (payment.RentalId.HasValue || payment.SkiSchoolEnrollmentId.HasValue))
                {
                    var methodTitle = PaymentText("BETALNINGSSÄTT", 10, true, "#7489A3");
                    methodTitle.Margin = new Thickness(0, 3, 0, 6);
                    actionPanel.Children.Add(methodTitle);
                    // Två tydliga knappar i stället för operativsystemets grå ComboBox.
                    // Endast det valda betalsättet används när betalningen bekräftas.
                    string choice = "Kort";
                    var methodChoices = new StackPanel { Orientation = Orientation.Horizontal };
                    Button kortButton = EconomyPaymentMethodButton("Kort", true);
                    Button kontantButton = EconomyPaymentMethodButton("Kontant", false);
                    kontantButton.Margin = new Thickness(9, 0, 0, 0);
                    kortButton.Click += (_, _) =>
                    {
                        choice = "Kort";
                        SetEconomyPaymentMethodSelected(kortButton, true);
                        SetEconomyPaymentMethodSelected(kontantButton, false);
                    };
                    kontantButton.Click += (_, _) =>
                    {
                        choice = "Kontant";
                        SetEconomyPaymentMethodSelected(kortButton, false);
                        SetEconomyPaymentMethodSelected(kontantButton, true);
                    };
                    methodChoices.Children.Add(kortButton);
                    methodChoices.Children.Add(kontantButton);
                    actionPanel.Children.Add(methodChoices);
                    var confirm = PaymentActionButton("Bekräfta mottagen betalning");
                    confirm.FontSize = 12;
                    confirm.Margin = new Thickness(0, 12, 0, 0);
                    actionPanel.Children.Add(confirm);
                    confirm.Click += async (_, _) =>
                    {
                        if (MessageBox.Show("Bekräfta att " + payment.Amount.ToString("N2") + " kr har tagits emot via " + choice + "?",
                            "Registrera mottagen betalning", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                        confirm.IsEnabled = false;
                        try
                        {
                            if (payment.SkiSchoolEnrollmentId.HasValue)
                                await new SkiSchoolPaymentService().MarkPaidAsync(payment.PaymentId, choice);
                            else await MarkEconomyRentalPaidAsync(payment.PaymentId, choice);
                            MessageBox.Show("Betalningen registrerades."); ShowEconomyPayments();
                        }
                        catch (Exception ex) { MessageBox.Show(ex.Message, "Betalningen kunde inte sparas"); confirm.IsEnabled = true; }
                    };
                }
                else
                {
                    var info = PaymentText("Ingen betalningsåtgärd är tillgänglig för den här posten.", 12, false, "#657B93");
                    info.Margin = new Thickness(0, 14, 0, 0); actionPanel.Children.Add(info);
                }
            }
            catch (Exception ex) { if (ReferenceEquals(MainContent.Content, root)) MessageBox.Show(ex.Message, "Kunde inte öppna betalning"); }
        }

        private static Border EconomyDetailMetric(string label, string value, string subtitle, string background)
        {
            var content = new StackPanel();
            content.Children.Add(PaymentText(label, 10, true, "#7489A3"));
            var amount = PaymentText(value, 15, true, "#163F69");
            amount.Margin = new Thickness(0, 4, 0, 3); content.Children.Add(amount);
            var note = PaymentText(subtitle, 10, false, "#657B93");
            note.TextWrapping = TextWrapping.Wrap; content.Children.Add(note);
            return new Border
            {
                Background = PaymentBrush(background),
                BorderBrush = PaymentBrush("#DEE8F1"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 11, 14, 11),
                Child = content
            };
        }

        private static Button EconomyPaymentMethodButton(string caption, bool selected)
        {
            var button = new Button
            {
                Content = caption,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                MinWidth = 110,
                Height = 36,
                Padding = new Thickness(17, 6, 17, 6),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            SetEconomyPaymentMethodSelected(button, selected);
            return button;
        }

        private static void SetEconomyPaymentMethodSelected(Button button, bool selected)
        {
            button.Background = PaymentBrush(selected ? "#EAF3FD" : "#FFFFFF");
            button.Foreground = PaymentBrush(selected ? "#164B80" : "#61768D");
            button.BorderBrush = PaymentBrush(selected ? "#4386C4" : "#CDDCEB");
            button.BorderThickness = new Thickness(selected ? 2 : 1);
            button.ToolTip = selected ? "Valt betalsätt: " + button.Content : "Välj betalsätt: " + button.Content;
        }

        private static Button PaymentActionButton(string caption) => new Button
        {
            Content = caption,
            Background = PaymentBrush("#1E4F8C"),
            Foreground = Brushes.White,
            Padding = new Thickness(17, 10, 17, 10),
            Margin = new Thickness(0, 15, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        // Skidshop har en obetald post skapad vid utlämning. Uppdatera den,
        // skapa aldrig en extra betalningspost för samma mottagna belopp.
        private static async Task MarkEconomyRentalPaidAsync(int paymentId, string method)
        {
            // Regeln och sparandet görs av servicen (vyn känner inte till databasen).
            await new EconomyPaymentService().MarkRentalPaidAsync(paymentId, method);
        }

        private static Brush PaymentBrush(string color) =>
            (Brush)new BrushConverter().ConvertFromString(color)!;

        private static TextBlock PaymentText(string text, double size, bool bold, string color) =>
            new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = PaymentBrush(color)
            };

        private static Border PaymentMetricCard(string title, string value, string note)
        {
            var contents = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
            contents.Children.Add(PaymentText(title, 10, true, "#7789A2"));
            var large = PaymentText(value, 22, true, "#123E67");
            large.Margin = new Thickness(0, 5, 0, 3);
            contents.Children.Add(large);
            contents.Children.Add(PaymentText(note, 10, false, "#70849C"));
            return new Border
            {
                Child = contents,
                Background = Brushes.White,
                BorderBrush = PaymentBrush("#DEE8F1"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13)
            };
        }
    }
}
