using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    public partial class AccommodationDetailsView : UserControl
    {
        private readonly Accommodation currentAccommodation;
        private readonly AccommodationService accommodationService;
        private readonly User currentUser;


        public event EventHandler? BackRequested;

        public event EventHandler<Accommodation>? EditRequested;

        public event EventHandler? AccommodationChanged;


        // =========================================================
        // KONSTRUKTOR
        // =========================================================

        public AccommodationDetailsView(
            Accommodation accommodation,
            User loggedInUser)
        {
            InitializeComponent();

            currentAccommodation = accommodation;
            currentUser = loggedInUser;

            accommodationService =
                new AccommodationService();

            ConfigurePermissions();

            LoadAccommodation();
        }


        // =========================================================
        // BEHÖRIGHET
        // =========================================================

        private void ConfigurePermissions()
        {
            bool canManageAccommodation =
                currentUser.Role == UserRole.Administrator;

            EditButton.Visibility =
                canManageAccommodation
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            DeactivateButton.Visibility =
                canManageAccommodation
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }


        // =========================================================
        // LADDA BOENDE
        // =========================================================

        private void LoadAccommodation()
        {
            TitleTextBlock.Text =
                $"Boende {currentAccommodation.AccommodationNumber}";

            AccommodationNumberTextBlock.Text =
                currentAccommodation.AccommodationNumber;

            AccommodationTypeTextBlock.Text =
                currentAccommodation.AccommodationType?.Name
                ?? "-";

            CapacityTextBlock.Text =
                $"{currentAccommodation.Capacity} personer";

            DetailStatusTextBlock.Text =
                string.IsNullOrWhiteSpace(
                    currentAccommodation.Status)
                    ? "-"
                    : currentAccommodation.Status;

            ActiveTextBlock.Text =
                currentAccommodation.IsActive
                    ? "Ja"
                    : "Nej";

            DescriptionTextBlock.Text =
                string.IsNullOrWhiteSpace(
                    currentAccommodation.Description)
                    ? "-"
                    : currentAccommodation.Description;

            UpdateStatusAppearance();

            UpdateDeactivateButton();
        }


        // =========================================================
        // STATUSFÄRG
        // =========================================================

        private void UpdateStatusAppearance()
        {
            string status =
                currentAccommodation.Status?.Trim()
                ?? "";

            StatusTextBlock.Text =
                string.IsNullOrWhiteSpace(status)
                    ? "-"
                    : status;


            if (!currentAccommodation.IsActive ||
                status.Equals(
                    "Ur drift",
                    StringComparison.OrdinalIgnoreCase))
            {
                StatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            253,
                            236,
                            236));

                StatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            179,
                            58,
                            58));

                return;
            }


            if (status.Equals(
                "Upptagen",
                StringComparison.OrdinalIgnoreCase))
            {
                StatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            255,
                            247,
                            237));

                StatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            194,
                            110,
                            24));

                return;
            }


            if (status.Equals(
                "Behöver städas",
                StringComparison.OrdinalIgnoreCase))
            {
                StatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            255,
                            247,
                            237));

                StatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            180,
                            83,
                            9));

                return;
            }


            if (status.Equals(
                "Tillgänglig",
                StringComparison.OrdinalIgnoreCase))
            {
                StatusBorder.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            232,
                            247,
                            239));

                StatusTextBlock.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            22,
                            131,
                            91));

                return;
            }


            StatusBorder.Background =
                new SolidColorBrush(
                    Color.FromRgb(
                        241,
                        245,
                        249));

            StatusTextBlock.Foreground =
                new SolidColorBrush(
                    Color.FromRgb(
                        71,
                        85,
                        105));
        }


        // =========================================================
        // INAKTIVERA / AKTIVERA-KNAPP
        // =========================================================

        private void UpdateDeactivateButton()
        {
            if (!currentAccommodation.IsActive ||
                currentAccommodation.Status.Equals(
                    "Ur drift",
                    StringComparison.OrdinalIgnoreCase))
            {
                DeactivateButton.Content =
                    "Aktivera";

                DeactivateButton.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            22,
                            131,
                            91));

                DeactivateButton.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            232,
                            247,
                            239));
            }
            else
            {
                DeactivateButton.Content =
                    "Inaktivera";

                DeactivateButton.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(
                            179,
                            58,
                            58));

                DeactivateButton.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            253,
                            236,
                            236));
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
        // REDIGERA
        // =========================================================

        private void EditButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role !=
                UserRole.Administrator)
            {
                MessageBox.Show(
                    "Du har inte behörighet att redigera boenden.",
                    "Behörighet saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            EditRequested?.Invoke(
                this,
                currentAccommodation);
        }


        // =========================================================
        // INAKTIVERA / AKTIVERA
        // =========================================================

        private async void DeactivateButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role !=
                UserRole.Administrator)
            {
                MessageBox.Show(
                    "Du har inte behörighet att ändra boendets status.",
                    "Behörighet saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }


            bool currentlyActive =
                currentAccommodation.IsActive &&
                !currentAccommodation.Status.Equals(
                    "Ur drift",
                    StringComparison.OrdinalIgnoreCase);


            string actionText =
                currentlyActive
                    ? "inaktivera"
                    : "aktivera";


            MessageBoxResult result =
                MessageBox.Show(
                    $"Vill du {actionText} " +
                    $"{currentAccommodation.AccommodationNumber}?",
                    "Bekräfta",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);


            if (result != MessageBoxResult.Yes)
            {
                return;
            }


            try
            {
                if (currentlyActive)
                {
                    currentAccommodation.IsActive =
                        false;

                    currentAccommodation.Status =
                        "Ur drift";
                }
                else
                {
                    currentAccommodation.IsActive =
                        true;

                    currentAccommodation.Status =
                        "Tillgänglig";
                }


                await accommodationService
                    .UpdateAccommodationAsync(
                        currentAccommodation);


                LoadAccommodation();


                AccommodationChanged?.Invoke(
                    this,
                    EventArgs.Empty);


                MessageBox.Show(
                    currentlyActive
                        ? "Boendet har inaktiverats."
                        : "Boendet har aktiverats.",
                    "Boende uppdaterat",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Boendet kunde inte uppdateras.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}