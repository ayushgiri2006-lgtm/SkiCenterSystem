using SkiCenterSystem.Models;
using SkiCenterSystem.Services;
using System;
using System.Net.Mail;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static SkiCenterSystem.Services.CompanyApprovalBookingService;

namespace SkiCenterSystem.Views
{
    public partial class CustomerDetailsView : UserControl
    {
        private readonly CustomerService customerService;
        private readonly Customer customer;
        private readonly User currentUser;

        public event EventHandler? BackRequested;
        public event EventHandler? CustomerChanged;
        public event EventHandler? CustomerDeleted;

        public CustomerDetailsView(
            CustomerService service,
            Customer selectedCustomer,
            User loggedInUser)
        {
            InitializeComponent();

            customerService = service;
            customer = selectedCustomer;
            currentUser = loggedInUser;

            CustomerTypeComboBox.SelectionChanged +=
                CustomerTypeComboBox_SelectionChanged;

            LoadCustomer();

            if (currentUser.Role == UserRole.Ekonomi)
            {
                // Ekonomis kundregister är endast för läsning.
                CustomerTypeComboBox.IsEnabled = false;
                NameTextBox.IsReadOnly = true;
                PhoneTextBox.IsReadOnly = true;
                EmailTextBox.IsReadOnly = true;
                AddressTextBox.IsReadOnly = true;
                OrganizationNumberTextBox.IsReadOnly = true;
                DiscountTextBox.IsReadOnly = true;
                CreditLimitTextBox.IsReadOnly = true;
                CommentTextBox.IsReadOnly = true;
                SaveCustomerButton.Visibility = Visibility.Collapsed;
                DeleteCustomerButton.Visibility = Visibility.Collapsed;
                ApproveCompanyButton.Visibility = Visibility.Collapsed;
            }
        }

        // =========================================================
        // LADDA KUND
        // =========================================================

        private void LoadCustomer()
        {
            CustomerIdTextBox.Text =
                customer.CustomerId.ToString();

            CustomerTypeComboBox.SelectedIndex =
                customer.CustomerType == "Företagskund"
                    ? 1
                    : 0;

            NameTextBox.Text =
                customer.Name;

            PhoneTextBox.Text =
                customer.Phone;

            EmailTextBox.Text =
                customer.Email;

            AddressTextBox.Text =
                customer.Address;

            DiscountTextBox.Text =
                customer.Discount.ToString("0.##");

            CreditLimitTextBox.Text =
                customer.CreditLimit.ToString("0.##");

            CommentTextBox.Text =
                customer.Comment;

            OrganizationNumberTextBox.Text =
                customer.OrganizationNumber ?? "";

            CustomerSummaryTextBlock.Text =
                $"{customer.Name} • Kundnummer {customer.CustomerId}";

            UpdateCustomerTypeFields();
            UpdateCompanyPermissions();
            UpdateApprovalStatus();
        }

        // =========================================================
        // KUNDTYP
        // =========================================================

        private void CustomerTypeComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateCustomerTypeFields();
            UpdateCompanyPermissions();
            UpdateApprovalStatus();
        }

        private void UpdateCustomerTypeFields()
        {
            if (OrganizationNumberPanel == null ||
                CompanySectionBorder == null ||
                CustomerTypeComboBox == null)
            {
                return;
            }

            bool isCompany =
                GetSelectedCustomerType() == "Företagskund";

            OrganizationNumberPanel.Visibility =
                isCompany
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            CompanySectionBorder.Visibility =
                isCompany
                    ? Visibility.Visible
                    : Visibility.Collapsed;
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
        // BEHÖRIGHET FÖR FÖRETAGSVILLKOR
        // =========================================================

        private bool CanManageCompanyTerms()
        {
            return currentUser.Role == UserRole.Chef ||
                   currentUser.Role == UserRole.Administrator;
        }

        private void UpdateCompanyPermissions()
        {
            if (DiscountTextBox == null ||
                CreditLimitTextBox == null ||
                ApproveCompanyButton == null ||
                CompanyPermissionTextBlock == null)
            {
                return;
            }

            bool isCompany =
                GetSelectedCustomerType() == "Företagskund";

            bool canManage =
                isCompany && CanManageCompanyTerms();

            DiscountTextBox.IsReadOnly =
                !canManage;

            CreditLimitTextBox.IsReadOnly =
                !canManage;

            DiscountTextBox.Background =
                canManage
                    ? Brushes.White
                    : new SolidColorBrush(
                        Color.FromRgb(248, 250, 252));

            CreditLimitTextBox.Background =
                canManage
                    ? Brushes.White
                    : new SolidColorBrush(
                        Color.FromRgb(248, 250, 252));

            if (!isCompany)
            {
                ApproveCompanyButton.Visibility =
                    Visibility.Collapsed;

                CompanyPermissionTextBlock.Visibility =
                    Visibility.Collapsed;

                return;
            }

            if (CanManageCompanyTerms())
            {
                ApproveCompanyButton.Visibility =
                    customer.IsApproved
                        ? Visibility.Collapsed
                        : Visibility.Visible;

                CompanyPermissionTextBlock.Text =
                    customer.IsApproved
                        ? "Företagskunden är redan godkänd."
                        : "Ange rabatt och kreditgräns och godkänn sedan företagskunden.";

                CompanyPermissionTextBlock.Visibility =
                    Visibility.Visible;
            }
            else
            {
                ApproveCompanyButton.Visibility =
                    Visibility.Collapsed;

                CompanyPermissionTextBlock.Text =
                    "Rabatt, kreditgräns och godkännande hanteras av behörig chef.";

                CompanyPermissionTextBlock.Visibility =
                    Visibility.Visible;
            }
        }

        // =========================================================
        // GODKÄNNANDESTATUS
        // =========================================================

        private void UpdateApprovalStatus()
        {
            if (ApprovalStatusBorder == null ||
                ApprovalStatusTextBlock == null)
            {
                return;
            }

            if (customer.IsApproved)
            {
                ApprovalStatusTextBlock.Text =
                    "Godkänd";

                ApprovalStatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(22, 101, 52));

                ApprovalStatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(220, 252, 231));
            }
            else
            {
                ApprovalStatusTextBlock.Text =
                    "Ej godkänd";

                ApprovalStatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(180, 83, 9));

                ApprovalStatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(254, 243, 199));
            }
        }

        // =========================================================
        // SPARA ÄNDRINGAR
        // =========================================================

        private async void SaveButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role == UserRole.Ekonomi) return;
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

            if (string.IsNullOrWhiteSpace(customerType))
            {
                ShowWarning(
                    "Välj kundtyp.",
                    "Kundtyp saknas");

                CustomerTypeComboBox.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                string message =
                    customerType == "Företagskund"
                        ? "Fyll i företagets namn."
                        : "Fyll i kundens namn.";

                ShowWarning(
                    message,
                    "Namn saknas");

                NameTextBox.Focus();
                return;
            }

            if (customerType == "Företagskund" &&
                string.IsNullOrWhiteSpace(organizationNumber))
            {
                ShowWarning(
                    "Fyll i företagets organisationsnummer.",
                    "Organisationsnummer saknas");

                OrganizationNumberTextBox.Focus();
                return;
            }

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

            if (string.IsNullOrWhiteSpace(address))
            {
                ShowWarning(
                    "Fyll i kundens adress.",
                    "Adress saknas");

                AddressTextBox.Focus();
                return;
            }

            decimal discount =
                customer.Discount;

            decimal creditLimit =
                customer.CreditLimit;

            // Bara Chef/Administrator får ändra dessa värden.
            if (customerType == "Företagskund" &&
                CanManageCompanyTerms())
            {
                if (!decimal.TryParse(
                        DiscountTextBox.Text.Trim(),
                        out discount))
                {
                    ShowWarning(
                        "Rabatt måste anges som ett nummer.",
                        "Felaktig rabatt");

                    DiscountTextBox.Focus();
                    return;
                }

                if (discount < 0 || discount > 100)
                {
                    ShowWarning(
                        "Rabatten måste vara mellan 0 och 100 procent.",
                        "Felaktig rabatt");

                    DiscountTextBox.Focus();
                    return;
                }

                if (!decimal.TryParse(
                        CreditLimitTextBox.Text.Trim(),
                        out creditLimit))
                {
                    ShowWarning(
                        "Kreditgräns måste anges som ett nummer.",
                        "Felaktig kreditgräns");

                    CreditLimitTextBox.Focus();
                    return;
                }

                if (creditLimit < 0)
                {
                    ShowWarning(
                        "Kreditgränsen kan inte vara negativ.",
                        "Felaktig kreditgräns");

                    CreditLimitTextBox.Focus();
                    return;
                }
            }

            // Privatkund använder inte företagsvillkoren.
            if (customerType != "Företagskund")
            {
                discount = 0;
                creditLimit = 0;
            }

            Customer updatedCustomer =
                new Customer
                {
                    CustomerId =
                        customer.CustomerId,

                    CustomerType =
                        customerType,

                    Name =
                        name,

                    OrganizationNumber =
                        customerType == "Företagskund"
                            ? organizationNumber
                            : null,

                    Phone =
                        phone,

                    Email =
                        email,

                    Address =
                        address,

                    Discount =
                        discount,

                    CreditLimit =
                        creditLimit,

                    // Viktigt:
                    // vanlig "Spara ändringar" ska INTE
                    // automatiskt godkänna företaget.
                    IsApproved =
                        customerType == "Företagskund"
                            ? customer.IsApproved
                            : true,

                    Comment =
                        comment
                };

            try
            {
                await customerService
                    .UpdateCustomerAsync(updatedCustomer);

                CopyUpdatedCustomer(updatedCustomer);

                MessageBox.Show(
                    "Kunduppgifterna har uppdaterats.",
                    "Ändringar sparade",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                CustomerChanged?.Invoke(
                    this,
                    EventArgs.Empty);

                BackRequested?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Kunduppgifterna kunde inte sparas.\n\n" +
                    ex.Message,
                    "Kunde inte spara",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================================================
        // GODKÄNN FÖRETAGSKUND
        // =========================================================

        private async void ApproveCompanyButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (GetSelectedCustomerType() != "Företagskund")
            {
                return;
            }

            if (!CanManageCompanyTerms())
            {
                ShowWarning(
                    "Du har inte behörighet att godkänna företagskunder.",
                    "Behörighet saknas");

                return;
            }

            if (!decimal.TryParse(
                    DiscountTextBox.Text.Trim(),
                    out decimal discount))
            {
                ShowWarning(
                    "Rabatt måste anges som ett nummer.",
                    "Felaktig rabatt");

                DiscountTextBox.Focus();
                return;
            }

            if (discount < 0 || discount > 100)
            {
                ShowWarning(
                    "Rabatten måste vara mellan 0 och 100 procent.",
                    "Felaktig rabatt");

                DiscountTextBox.Focus();
                return;
            }

            if (!decimal.TryParse(
                    CreditLimitTextBox.Text.Trim(),
                    out decimal creditLimit))
            {
                ShowWarning(
                    "Kreditgräns måste anges som ett nummer.",
                    "Felaktig kreditgräns");

                CreditLimitTextBox.Focus();
                return;
            }

            if (creditLimit < 0)
            {
                ShowWarning(
                    "Kreditgränsen kan inte vara negativ.",
                    "Felaktig kreditgräns");

                CreditLimitTextBox.Focus();
                return;
            }

            MessageBoxResult result =
                MessageBox.Show(
                    $"Vill du godkänna företagskunden \"{customer.Name}\"?\n\n" +
                    $"Rabatt: {discount:0.##} %\n" +
                    $"Kreditgräns: {creditLimit:N0} kr",
                    "Godkänn företagskund",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            Customer updatedCustomer =
                new Customer
                {
                    CustomerId =
                        customer.CustomerId,

                    CustomerType =
                        "Företagskund",

                    Name =
                        NameTextBox.Text.Trim(),

                    OrganizationNumber =
                        OrganizationNumberTextBox.Text.Trim(),

                    Phone =
                        PhoneTextBox.Text.Trim(),

                    Email =
                        EmailTextBox.Text.Trim(),

                    Address =
                        AddressTextBox.Text.Trim(),

                    Discount =
                        discount,

                    CreditLimit =
                        creditLimit,

                    IsApproved =
                        true,

                    Comment =
                        CommentTextBox.Text.Trim()
                };

            try
            {
                var approvalResult = await new CompanyApprovalBookingService()
                    .ApproveAndConfirmAsync(updatedCustomer);

                CopyUpdatedCustomer(updatedCustomer);

                UpdateApprovalStatus();
                UpdateCompanyPermissions();

                // TF-4-13: nytt utskicksförsök för bokningar som blivit definitiva.
                string emailSummary = await new CompanyApprovalBookingService()
                    .SendConfirmationEmailsAsync(approvalResult.ConfirmedBookingIds);

                string approvalMessage =
                    $"Företagskunden är nu godkänd.\n\n" +
                    $"Bokningar som blivit definitiva: {approvalResult.Confirmed}\n" +
                    $"Bokningar kvar som preliminära: {approvalResult.Skipped.Count}";

                if (approvalResult.Skipped.Count > 0)
                    approvalMessage += "\n\nBehöver granskas:\n" +
                        string.Join("\n", approvalResult.Skipped);

                if (emailSummary.Length > 0)
                    approvalMessage += "\n\n" + emailSummary;

                MessageBox.Show(
                    approvalMessage,
                    "Företagskund godkänd",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                CustomerChanged?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Företagskunden kunde inte godkännas.\n\n" +
                    ex.Message,
                    "Kunde inte godkänna",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================================================
        // KOPIERA UPPDATERADE VÄRDEN
        // =========================================================

        private void CopyUpdatedCustomer(
            Customer updatedCustomer)
        {
            customer.CustomerType =
                updatedCustomer.CustomerType;

            customer.Name =
                updatedCustomer.Name;

            customer.OrganizationNumber =
                updatedCustomer.OrganizationNumber;

            customer.Phone =
                updatedCustomer.Phone;

            customer.Email =
                updatedCustomer.Email;

            customer.Address =
                updatedCustomer.Address;

            customer.Discount =
                updatedCustomer.Discount;

            customer.CreditLimit =
                updatedCustomer.CreditLimit;

            customer.IsApproved =
                updatedCustomer.IsApproved;

            customer.Comment =
                updatedCustomer.Comment;
        }

        // =========================================================
        // TA BORT KUND
        // =========================================================

        private async void DeleteButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role == UserRole.Ekonomi) return;
            MessageBoxResult result =
                MessageBox.Show(
                    $"Vill du verkligen ta bort kunden " +
                    $"\"{customer.Name}\"?\n\n" +
                    "Kunden kommer att tas bort från kundregistret.",
                    "Ta bort kund",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await customerService
                    .DeleteCustomerAsync(
                        customer.CustomerId);

                MessageBox.Show(
                    "Kunden har tagits bort.",
                    "Kund borttagen",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                CustomerDeleted?.Invoke(
                    this,
                    EventArgs.Empty);

                BackRequested?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Kunden kan inte tas bort",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ett oväntat fel uppstod när kunden skulle tas bort.\n\n" +
                    ex.Message,
                    "Kunde inte ta bort kunden",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // =========================================================
        // TELEFONVALIDERING
        // =========================================================

        private bool IsValidPhoneNumber(string phone)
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

            return digitCount >= 7;
        }

        // =========================================================
        // E-POSTVALIDERING
        // =========================================================

        private bool IsValidEmail(string email)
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
        // MEDDELANDE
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
        // TILLBAKA
        // =========================================================

        private void CloseButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            BackRequested?.Invoke(
                this,
                EventArgs.Empty);
        }
    }
}