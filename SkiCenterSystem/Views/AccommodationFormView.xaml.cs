using System;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class AccommodationFormView : UserControl
    {
        private readonly AccommodationService accommodationService;

        private readonly Accommodation? accommodationToEdit;

        private bool isEditMode;

        public event EventHandler? AccommodationSaved;
        public event EventHandler? CancelRequested;

        public AccommodationFormView(
            AccommodationService accommodationService,
            Accommodation? accommodationToEdit = null)
        {
            InitializeComponent();

            this.accommodationService =
                accommodationService;

            this.accommodationToEdit =
                accommodationToEdit;

            isEditMode =
                accommodationToEdit != null;

            Loaded += AccommodationFormView_Loaded;

            StatusComboBox.SelectedIndex = 0;
            IsActiveCheckBox.IsChecked = true;
        }

        private async void AccommodationFormView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                AccommodationTypeComboBox.ItemsSource =
                    await accommodationService
                        .GetAllAccommodationTypesAsync();

                if (isEditMode &&
                    accommodationToEdit != null)
                {
                    LoadAccommodationForEditing();
                }
                else
                {
                    if (AccommodationTypeComboBox.Items.Count > 0)
                    {
                        AccommodationTypeComboBox.SelectedIndex = 0;

                        SetCapacityFromAccommodationType();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Boendetyperna kunde inte hämtas från databasen.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void LoadAccommodationForEditing()
        {
            if (accommodationToEdit == null)
            {
                return;
            }

            AccommodationNumberTextBox.Text =
                accommodationToEdit.AccommodationNumber;

            DescriptionTextBox.Text =
                accommodationToEdit.Description;

            IsActiveCheckBox.IsChecked =
                accommodationToEdit.IsActive;

            foreach (AccommodationType type
                     in AccommodationTypeComboBox.Items)
            {
                if (type.AccommodationTypeId ==
                    accommodationToEdit.AccommodationTypeId)
                {
                    AccommodationTypeComboBox.SelectedItem =
                        type;

                    break;
                }
            }

            foreach (ComboBoxItem item
                     in StatusComboBox.Items)
            {
                if (item.Content?.ToString() ==
                    accommodationToEdit.Status)
                {
                    StatusComboBox.SelectedItem =
                        item;

                    break;
                }
            }

            CapacityTextBox.Text =
                accommodationToEdit.Capacity.ToString();
        }

        private void AccommodationTypeComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            SetCapacityFromAccommodationType();
        }

        private void SetCapacityFromAccommodationType()
        {
            if (AccommodationTypeComboBox.SelectedItem
                is not AccommodationType selectedType)
            {
                return;
            }

            if (selectedType.Name.Equals(
                    "Lägenhet I",
                    StringComparison.OrdinalIgnoreCase))
            {
                CapacityTextBox.Text = "4";
            }
            else if (selectedType.Name.Equals(
                         "Lägenhet II",
                         StringComparison.OrdinalIgnoreCase))
            {
                CapacityTextBox.Text = "6";
            }
            else
            {
                CapacityTextBox.Text = "";
            }
        }

        private async void SaveButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            string accommodationNumber =
                AccommodationNumberTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(
                    accommodationNumber))
            {
                MessageBox.Show(
                    "Fyll i ett boendenummer.",
                    "Boendenummer saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                AccommodationNumberTextBox.Focus();

                return;
            }

            if (AccommodationTypeComboBox.SelectedItem
                is not AccommodationType selectedType)
            {
                MessageBox.Show(
                    "Välj en boendetyp.",
                    "Boendetyp saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            int capacity;

            if (selectedType.Name.Equals(
                    "Lägenhet I",
                    StringComparison.OrdinalIgnoreCase))
            {
                capacity = 4;
            }
            else if (selectedType.Name.Equals(
                         "Lägenhet II",
                         StringComparison.OrdinalIgnoreCase))
            {
                capacity = 6;
            }
            else
            {
                if (!int.TryParse(
                        CapacityTextBox.Text,
                        out capacity) ||
                    capacity <= 0)
                {
                    MessageBox.Show(
                        "Kapaciteten måste vara ett positivt heltal.",
                        "Felaktig kapacitet",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }
            }

            string status =
                "Tillgänglig";

            if (StatusComboBox.SelectedItem
                is ComboBoxItem statusItem)
            {
                status =
                    statusItem.Content?.ToString()
                    ?? "Tillgänglig";
            }

            try
            {
                if (isEditMode &&
                    accommodationToEdit != null)
                {
                    accommodationToEdit.AccommodationNumber =
                        accommodationNumber;

                    accommodationToEdit.AccommodationTypeId =
                        selectedType.AccommodationTypeId;

                    accommodationToEdit.AccommodationType =
                        selectedType;

                    accommodationToEdit.Capacity =
                        capacity;

                    accommodationToEdit.Status =
                        status;

                    accommodationToEdit.Description =
                        DescriptionTextBox.Text.Trim();

                    accommodationToEdit.IsActive =
                        IsActiveCheckBox.IsChecked == true;

                    await accommodationService
                        .UpdateAccommodationAsync(
                            accommodationToEdit);

                    MessageBox.Show(
                        $"Boende {accommodationToEdit.AccommodationNumber} " +
                        "har uppdaterats.",
                        "Ändringar sparade",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    Accommodation accommodation =
                        new Accommodation
                        {
                            AccommodationNumber =
                                accommodationNumber,

                            AccommodationTypeId =
                                selectedType.AccommodationTypeId,

                            Capacity =
                                capacity,

                            Status =
                                status,

                            Description =
                                DescriptionTextBox.Text.Trim(),

                            IsActive =
                                IsActiveCheckBox.IsChecked == true
                        };

                    await accommodationService
                        .AddAccommodationAsync(
                            accommodation);

                    MessageBox.Show(
                        $"Boende {accommodation.AccommodationNumber} " +
                        "har registrerats.",
                        "Boende sparat",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                AccommodationSaved?.Invoke(
                    this,
                    EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Boendet kunde inte sparas.\n\n" +
                    ex.Message,
                    "Fel vid sparning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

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