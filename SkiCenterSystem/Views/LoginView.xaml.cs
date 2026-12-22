using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;
using SkiCenterSystem.ViewModels;

namespace SkiCenterSystem.Views
{
    public partial class LoginView : Window
    {
        private readonly LoginViewModel loginViewModel;

        public LoginView()
        {
            InitializeComponent();

            LoadBackgroundImage();

            // Vyn skapar bara sin ViewModel. Service och Repository skapas längre ner i lagren.
            loginViewModel =
                new LoginViewModel();

            LoadAccounts();
        }

        // Komplettering: inloggningsrutan visar aktiva konton från databasen.
        // Kontona hämtas via LoginViewModel → LoginService, inte direkt från datalagret.
        // Går databasen inte att läsa behålls de gamla valen från XAML.

        private void LoadAccounts()
        {
            List<User> accounts =
                loginViewModel.GetAccountsForLogin();

            if (accounts.Count == 0)
            {
                return;
            }

            UserComboBox.Items.Clear();

            foreach (User account in accounts)
            {
                string label =
                    $"{account.Username}  ·  {RoleLabel(account.Role)}";

                UserComboBox.Items.Add(new ComboBoxItem
                {
                    Content = label,
                    Tag = account.Username
                });
            }

            UserComboBox.SelectedIndex = 0;
        }

        private static string RoleLabel(UserRole role)
            => role == UserRole.Administrator ? "Administratör" : role.ToString();

        // =====================================================
        // LADDA BAKGRUNDSBILD
        // =====================================================

        private void LoadBackgroundImage()
        {
            try
            {
                string imagePath =
                    Path.Combine(
                        AppContext.BaseDirectory,
                        "Image",
                        "login-background.png");

                if (!File.Exists(imagePath))
                {
                    MessageBox.Show(
                        "Bakgrundsbilden kunde inte hittas.\n\n" +
                        $"Sökväg:\n{imagePath}",
                        "Bild saknas",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                BitmapImage bitmap =
                    new BitmapImage();

                bitmap.BeginInit();

                bitmap.CacheOption =
                    BitmapCacheOption.OnLoad;

                bitmap.UriSource =
                    new Uri(
                        imagePath,
                        UriKind.Absolute);

                bitmap.EndInit();

                bitmap.Freeze();

                BackgroundImage.Source =
                    bitmap;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Bakgrundsbilden kunde inte laddas.\n\n" +
                    ex.Message,
                    "Fel vid bildladdning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // =====================================================
        // LOGGA IN
        // =====================================================

        private void LoginButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            string username = "";

            if (UserComboBox.SelectedItem
                is ComboBoxItem { Tag: string taggedUsername } &&
                !string.IsNullOrWhiteSpace(taggedUsername))
            {
                // Konto från databasen (se LoadAccounts).
                username = taggedUsername;
            }
            else if (UserComboBox.SelectedItem
                is ComboBoxItem selectedItem)
            {
                string selectedUser =
                    selectedItem.Content?.ToString() ?? "";

                username =
                    selectedUser switch
                    {
                        "Reception" =>
                            "reception1",

                        "Skidshop" =>
                            "skishop1",

                        "Ekonomi" =>
                            "ekonomi1",

                        "Chef" =>
                            "chef1",

                        "Administrator" =>
                            "admin1",

                        _ =>
                            ""
                    };
            }

            string password =
                PasswordBox.Password;

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(password))
            {
                ErrorTextBlock.Text =
                    "Välj en användare och fyll i lösenord.";

                return;
            }

            User? user =
                loginViewModel.Login(
                    username,
                    password);

            if (user == null)
            {
                ErrorTextBlock.Text =
                    "Felaktigt lösenord, eller så är kontot inaktiverat.";

                return;
            }

            ErrorTextBlock.Text = "";

            // T023: spara vilket gemensamt konto som har loggat in.
            // Inga lösenord lagras i den aktuella användarsessionen.
            CurrentUserService.SetCurrentUser(user);

            DashboardView dashboard =
                new DashboardView(user);

            dashboard.Show();

            Close();
        }
    }
}