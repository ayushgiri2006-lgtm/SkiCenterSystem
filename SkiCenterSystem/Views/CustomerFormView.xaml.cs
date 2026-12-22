using System;
using System.Net.Mail;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class CustomerFormView : UserControl
    {
        private readonly CustomerService customerService;

        public event EventHandler? CustomerSaved;
        public event EventHandler? CancelRequested;

        public CustomerFormView(CustomerService service)
        {
            InitializeComponent();

            customerService = service;

            CustomerTypeComboBox.SelectedIndex = 0;

            CustomerTypeComboBox.SelectionChanged +=
                CustomerTypeComboBox_SelectionChanged;

            UpdateCustomerTypeFields();
        }

        // =========================================================
        // KUNDTYP
        // =========================================================

        private void CustomerTypeComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateCustomerTypeFields();
        }

        private void UpdateCustomerTypeFields()
        {
            if (OrganizationNumberPanel == null ||
                CustomerTypeComboBox == null)
            {
                return;
            }

            string customerType = GetSelectedCustomerType();

            bool isCompany =
                customerType == "Företagskund";

            // Organisationsnummer visas bara för företagskund.
            OrganizationNumberPanel.Visibility =
                isCompany
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            // Informationsrutan visas bara för företagskund.
            if (CompanyInformationBorder != null)
            {
                CompanyInformationBorder.Visibility =
                    isCompany
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }

            // Om användaren byter tillbaka till privatkund
            // töms organisationsnumret.
            if (!isCompany &&
                OrganizationNumberTextBox != null)
            {
                OrganizationNumberTextBox.Text = "";
            }
        }

        private string GetSelectedCustomerType()
        {
            if (CustomerTypeComboBox.SelectedItem
                is ComboBoxItem selectedItem)
            {
                return selectedItem.Content?.ToString() ?? "";
            }

            return "";
        }

        // =========================================================
        // SPARA KUND
        // =========================================================

        private async void SaveButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            string customerType =
                GetSelectedCustomerType();

            string name =
                NameTextBox.Text.Trim();

            string organizationNumber =
                OrganizationNumberTextBox.Text.Trim();

            string phone =
                PhoneTextBox.Text.Trim();

            string email =
                EmailTextBox.Text.Trim();

            string address =
                AddressTextBox.Text.Trim();

            string comment =
                CommentTextBox.Text.Trim();

            // =====================================================
            // KUNDTYP
            // =====================================================

            if (string.IsNullOrWhiteSpace(customerType))
            {
                ShowWarning(
                    "Välj kundtyp.",
                    "Kundtyp saknas");

                CustomerTypeComboBox.Focus();
                return;
            }

            bool isCompany =
                customerType == "Företagskund";

            // =====================================================
            // NAMN
            // =====================================================

            if (string.IsNullOrWhiteSpace(name))
            {
                string message =
                    isCompany
                        ? "Fyll i företagets namn."
                        : "Fyll i kundens namn.";

                ShowWarning(
                    message,
                    "Namn saknas");

                NameTextBox.Focus();
                return;
            }

            // =====================================================
            // ORGANISATIONSNUMMER
            // Endast obligatoriskt för företagskund
            // =====================================================

            if (isCompany &&
                string.IsNullOrWhiteSpace(organizationNumber))
            {
                ShowWarning(
                    "Fyll i företagets organisationsnummer.",
                    "Organisationsnummer saknas");

                OrganizationNumberTextBox.Focus();
                return;
            }

            // =====================================================
            // TELEFON
            // =====================================================

            if (string.IsNullOrWhiteSpace(phone))
            {
                ShowWarning(
                    "Fyll i kundens telefonnummer.",
                    "Telefonnummer saknas");

                PhoneTextBox.Focus();
                return;
            }

            if (!IsValidPhoneNumber(phone))
            {
                ShowWarning(
                    "Ange ett giltigt telefonnummer.",
                    "Felaktigt telefonnummer");

                PhoneTextBox.Focus();
                return;
            }

            // =====================================================
            // E-POST
            // =====================================================

            if (string.IsNullOrWhiteSpace(email))
            {
                ShowWarning(
                    "Fyll i kundens e-postadress.",
                    "E-post saknas");

                EmailTextBox.Focus();
                return;
            }

            if (!IsValidEmail(email))
            {
                ShowWarning(
                    "Ange en giltig e-postadress, till exempel namn@foretag.se.",
                    "Felaktig e-postadress");

                EmailTextBox.Focus();
                return;
            }

            // =====================================================
            // ADRESS
            // =====================================================

            if (string.IsNullOrWhiteSpace(address))
            {
                ShowWarning(
                    "Fyll i kundens adress.",
                    "Adress saknas");

                AddressTextBox.Focus();
                return;
            }

            // =====================================================
            // SKAPA KUND
            // =====================================================

            Customer customer =
                new Customer
                {
                    CustomerType = customerType,

                    Name = name,

                    OrganizationNumber =
                        isCompany
                            ? organizationNumber
                            : null,

                    Phone = phone,

                    Email = email,

                    Address = address,

                    // Rabatt för privatkund ska senare
                    // beräknas automatiskt utifrån bokningshistorik.
                    //
                    // För företagskund fastställs rabatten
                    // senare av marknadschef.
                    Discount = 0,

                    // Kreditgräns används för företagskund
                    // och fastställs senare av marknadschef.
                    CreditLimit = 0,

                    // Privatkund behöver inget särskilt
                    // företagsgodkännande.
                    //
                    // En NY företagskund är däremot inte
                    // godkänd förrän marknadschef har
                    // fastställt villkoren.
                    IsApproved =
                        !isCompany,

                    Comment = comment,

                    CreatedAt = DateTime.Now
                };

            // =====================================================
            // SPARA I DATABAS
            // =====================================================

            try
            {
                await customerService
                    .AddCustomerAsync(customer);

                if (isCompany)
                {
                    MessageBox.Show(
                        "Företagskunden har registrerats.\n\n" +
                        "Företaget är ännu inte godkänt.\n" +
                        "Rabatt och kreditgräns ska fastställas " +
                        "av marknadschef innan en definitiv " +
                        "bokning kan göras.",
                        "Företagskund registrerad",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show(
                        "Privatkunden har registrerats.",
                        "Kund sparad",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                CustomerSaved?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Kunden kunde inte sparas.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================================================
        // TELEFONVALIDERING
        // =========================================================

        private bool IsValidPhoneNumber(
            string phone)
        {
            int digitCount = 0;

            foreach (char character in phone)
            {
                if (char.IsDigit(character))
                {
                    digitCount++;
                    continue;
                }

                if (character != '+' &&
                    character != '-' &&
                    character != ' ' &&
                    character != '(' &&
                    character != ')')
                {
                    return false;
                }
            }

            // Minst 7 siffror.
            // Tillåter både svenska och utländska nummer.
            return digitCount >= 7;
        }

        // =========================================================
        // E-POSTVALIDERING
        // =========================================================

        private bool IsValidEmail(
            string email)
        {
            try
            {
                MailAddress mailAddress =
                    new MailAddress(email);

                return
                    mailAddress.Address.Equals(
                        email,
                        StringComparison.OrdinalIgnoreCase) &&
                    email.Contains('.') &&
                    !email.EndsWith(".");
            }
            catch
            {
                return false;
            }
        }

        // =========================================================
        // FELMEDDELANDE
        // =========================================================

        private void ShowWarning(
            string message,
            string title)
        {
            MessageBox.Show(
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        // =========================================================
        // AVBRYT
        // =========================================================

        private void CancelButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            CancelRequested?.Invoke(
                this,
                EventArgs.Empty);
        }
    }
}