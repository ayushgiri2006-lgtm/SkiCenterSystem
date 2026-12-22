
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class CustomersView : UserControl
    {
        private readonly CustomerService customerService;

        // False = vanlig kundlista
        // True = endast företag som väntar på godkännande
        private readonly bool showPendingCompaniesOnly;
        private readonly bool readOnlyMode;

        // Hindrar äldre laddningar från att skriva över
        // resultatet från den senaste laddningen.
        private int searchVersion = 0;

        // Används för att vänta tills användaren slutat skriva.
        private CancellationTokenSource? searchDelayCancellation;

        // En enda kundfråga åt gången för denna vy.
        private readonly SemaphoreSlim customerQueryGate = new SemaphoreSlim(1, 1);

        public event EventHandler? NewCustomerRequested;

        public event EventHandler<Customer>?
            CustomerDetailsRequested;

        // =========================================================
        // VANLIG KUNDLISTA
        // =========================================================

        public CustomersView()
            : this(false)
        {
        }

        // =========================================================
        // KUNDLISTA MED VALFRITT FILTER
        // =========================================================

        public CustomersView(bool pendingCompaniesOnly) : this(pendingCompaniesOnly, false) { }

        public CustomersView(bool pendingCompaniesOnly, bool readOnly)
        {
            InitializeComponent();

            customerService = new CustomerService();

            showPendingCompaniesOnly = pendingCompaniesOnly;
            readOnlyMode = readOnly;

            Loaded += CustomersView_Loaded;
            Unloaded += CustomersView_Unloaded;
        }

        // =========================================================
        // NÄR SIDAN ÖPPNAS
        // =========================================================

        private async void CustomersView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            ConfigureView();

            await LoadCustomersAsync();
        }

        // =========================================================
        // NÄR SIDAN STÄNGS ELLER BYTS
        // =========================================================

        private void CustomersView_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            CancelPendingSearch();

            // Ogiltigförklara gamla databasresultat.
            searchVersion++;
        }

        // =========================================================
        // ANPASSA SIDAN
        // =========================================================

        private void ConfigureView()
        {
            if (!showPendingCompaniesOnly && !readOnlyMode)
            {
                return;
            }

            NewCustomerButton.Visibility =
                Visibility.Collapsed;
        }

        // =========================================================
        // AVBRYT VÄNTANDE SÖKNING
        // =========================================================

        private void CancelPendingSearch()
        {
            if (searchDelayCancellation == null)
            {
                return;
            }

            searchDelayCancellation.Cancel();
            searchDelayCancellation.Dispose();

            searchDelayCancellation = null;
        }

        // =========================================================
        // LADDA KUNDER
        // =========================================================

        private Task LoadCustomersAsync()
        {
            CancelPendingSearch();

            int currentSearchVersion = ++searchVersion;
            string searchText = SearchTextBox.Text.Trim();

            return FetchAndShowCustomersAsync(
                searchText,
                currentSearchVersion,
                "Kunderna kunde inte hämtas.");
        }

        // Samordna hämtningar så att samma vy inte kör flera
        // kundfrågor samtidigt. Bara senaste sökningen visas.
        private async Task FetchAndShowCustomersAsync(
            string searchText,
            int currentSearchVersion,
            string errorMessage)
        {
            await customerQueryGate.WaitAsync();

            try
            {
                if (!IsLoaded || currentSearchVersion != searchVersion)
                    return;

                List<Customer> customers;

                if (showPendingCompaniesOnly)
                {
                    customers = await customerService
                        .GetPendingCompanyCustomersAsync();

                    if (!string.IsNullOrWhiteSpace(searchText))
                        customers = FilterPendingCompanies(customers, searchText);
                }
                else if (string.IsNullOrWhiteSpace(searchText))
                {
                    customers = await customerService.GetAllCustomersAsync();
                }
                else
                {
                    customers = await customerService.SearchCustomersAsync(searchText);
                }

                if (IsLoaded && currentSearchVersion == searchVersion)
                    ShowCustomerResults(customers);
            }
            catch (Exception ex)
            {
                if (IsLoaded && currentSearchVersion == searchVersion)
                {
                    MessageBox.Show(
                        errorMessage + "\n\n" + ex.Message,
                        "Fel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
            finally
            {
                customerQueryGate.Release();
            }
        }

        // =========================================================
        // SÖK KUND
        // =========================================================

        private async void SearchTextBox_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            CancelPendingSearch();

            int currentSearchVersion = ++searchVersion;

            CancellationTokenSource cancellation =
                new CancellationTokenSource();

            searchDelayCancellation = cancellation;

            string searchText = SearchTextBox.Text.Trim();

            try
            {
                // Vänta lite så att en databassökning inte
                // startas för varje bokstav som skrivs.
                await Task.Delay(
                    300,
                    cancellation.Token);

                if (!IsLoaded ||
                    currentSearchVersion != searchVersion)
                {
                    return;
                }

                await FetchAndShowCustomersAsync(
                    searchText,
                    currentSearchVersion,
                    "Sökningen kunde inte genomföras.");
            }
            catch (OperationCanceledException)
            {
                // En ny sökning har startat.
                // Detta är normalt och inget fel.
            }
            catch (Exception ex)
            {
                if (!IsLoaded ||
                    currentSearchVersion != searchVersion)
                {
                    return;
                }

                NoCustomersFoundPanel.Visibility =
                    Visibility.Collapsed;

                MessageBox.Show(
                    "Sökningen kunde inte genomföras.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                if (ReferenceEquals(
                    searchDelayCancellation,
                    cancellation))
                {
                    searchDelayCancellation = null;
                    cancellation.Dispose();
                }
            }
        }

        // =========================================================
        // FILTRERA VÄNTANDE FÖRETAGSKUNDER
        // =========================================================

        private List<Customer> FilterPendingCompanies(
            List<Customer> customers,
            string searchText)
        {
            return customers
                .Where(customer =>
                    customer.CustomerId.ToString()
                        .Contains(
                            searchText,
                            StringComparison.OrdinalIgnoreCase) ||

                    (customer.Name ?? "")
                        .Contains(
                            searchText,
                            StringComparison.OrdinalIgnoreCase) ||

                    (customer.Phone ?? "")
                        .Contains(
                            searchText,
                            StringComparison.OrdinalIgnoreCase) ||

                    (customer.Email ?? "")
                        .Contains(
                            searchText,
                            StringComparison.OrdinalIgnoreCase) ||

                    (customer.OrganizationNumber ?? "")
                        .Contains(
                            searchText,
                            StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // =========================================================
        // VISA SÖKRESULTAT
        // =========================================================

        private void ShowCustomerResults(
            List<Customer> customers)
        {
            CustomersDataGrid.ItemsSource = customers;

            NoCustomersFoundPanel.Visibility =
                customers.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // =========================================================
        // NY KUND
        // =========================================================

        private void NewCustomerButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (readOnlyMode) return;
            NewCustomerRequested?.Invoke(
                this,
                EventArgs.Empty);
        }

        // =========================================================
        // ÖPPNA KUNDDETALJER
        // =========================================================

        private void CustomersDataGrid_MouseDoubleClick(
            object sender,
            MouseButtonEventArgs e)
        {
            if (CustomersDataGrid.SelectedItem
                is not Customer selectedCustomer)
            {
                return;
            }

            CustomerDetailsRequested?.Invoke(
                this,
                selectedCustomer);
        }

        // =========================================================
        // UPPDATERA LISTAN
        // =========================================================

        public async Task RefreshAsync()
        {
            await LoadCustomersAsync();
        }
    }
}
