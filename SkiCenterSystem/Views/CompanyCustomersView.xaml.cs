using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class CompanyCustomersView : UserControl
    {
        private readonly CustomerService customerService;

        private List<Customer> companyCustomers =
            new List<Customer>();

        private CompanyFilter currentFilter =
            CompanyFilter.All;

        public event EventHandler? BackRequested;

        private enum CompanyFilter
        {
            All,
            Approved,
            NotApproved
        }

        public CompanyCustomersView()
        {
            InitializeComponent();

            customerService =
                new CustomerService();

            Loaded +=
                CompanyCustomersView_Loaded;
        }


        // =========================================================
        // LADDA SIDAN
        // =========================================================

        private async void CompanyCustomersView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await LoadCompanyCustomersAsync();
        }


        private async Task LoadCompanyCustomersAsync()
        {
            try
            {
                // Hämtas från databasen genom CustomerService.
                List<Customer> customers =
                    await customerService
                        .GetAllCustomersAsync();

                // Endast företagskunder visas här.
                companyCustomers =
                    customers
                        .Where(customer =>
                            customer.CustomerType ==
                            "Företagskund")
                        .OrderBy(customer =>
                            customer.Name)
                        .ToList();

                UpdateCounters();

                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Företagskunderna kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // RÄKNARE
        // =========================================================

        private void UpdateCounters()
        {
            int approvedCount =
                companyCustomers.Count(customer =>
                    customer.IsApproved);

            int notApprovedCount =
                companyCustomers.Count(customer =>
                    !customer.IsApproved);

            ApprovedCountTextBlock.Text =
                $"✓ {approvedCount} godkända";

            PendingCountTextBlock.Text =
                $"{notApprovedCount} ej godkända";
        }


        // =========================================================
        // FILTER
        // =========================================================

        private void ApplyFilter()
        {
            List<Customer> filteredCustomers;

            switch (currentFilter)
            {
                // -------------------------------------------------
                // GODKÄNDA
                // -------------------------------------------------

                case CompanyFilter.Approved:

                    filteredCustomers =
                        companyCustomers
                            .Where(customer =>
                                customer.IsApproved)
                            .ToList();

                    NoCompaniesDescriptionTextBlock.Text =
                        "Det finns inga godkända företagskunder.";

                    break;


                // -------------------------------------------------
                // EJ GODKÄNDA
                // -------------------------------------------------

                case CompanyFilter.NotApproved:

                    filteredCustomers =
                        companyCustomers
                            .Where(customer =>
                                !customer.IsApproved)
                            .ToList();

                    NoCompaniesDescriptionTextBlock.Text =
                        "Det finns inga företagskunder som väntar på godkännande.";

                    break;


                // -------------------------------------------------
                // ALLA
                // -------------------------------------------------

                default:

                    filteredCustomers =
                        companyCustomers
                            .ToList();

                    NoCompaniesDescriptionTextBlock.Text =
                        "Det finns inga registrerade företagskunder.";

                    break;
            }


            CompanyCustomersDataGrid.ItemsSource =
                filteredCustomers;


            NoCompaniesPanel.Visibility =
                filteredCustomers.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;


            UpdateFilterButtons();
        }


        // =========================================================
        // ALLA
        // =========================================================

        private void AllButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentFilter =
                CompanyFilter.All;

            ApplyFilter();
        }


        // =========================================================
        // GODKÄNDA
        // =========================================================

        private void ApprovedButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentFilter =
                CompanyFilter.Approved;

            ApplyFilter();
        }


        // =========================================================
        // EJ GODKÄNDA
        // =========================================================

        private void PendingButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            currentFilter =
                CompanyFilter.NotApproved;

            ApplyFilter();
        }


        // =========================================================
        // UPPDATERA FILTERKNAPPAR
        // =========================================================

        private void UpdateFilterButtons()
        {
            AllButton.Style =
                (Style)FindResource(
                    currentFilter ==
                    CompanyFilter.All
                        ? "ActiveFilterButtonStyle"
                        : "FilterButtonStyle");


            ApprovedButton.Style =
                (Style)FindResource(
                    currentFilter ==
                    CompanyFilter.Approved
                        ? "ActiveFilterButtonStyle"
                        : "FilterButtonStyle");


            PendingButton.Style =
                (Style)FindResource(
                    currentFilter ==
                    CompanyFilter.NotApproved
                        ? "ActiveFilterButtonStyle"
                        : "FilterButtonStyle");
        }


        // =========================================================
        // TILLBAKA TILL ÖVERSIKT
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
        // UPPDATERA SIDAN
        // =========================================================

        public async Task RefreshAsync()
        {
            await LoadCompanyCustomersAsync();
        }
    }
}