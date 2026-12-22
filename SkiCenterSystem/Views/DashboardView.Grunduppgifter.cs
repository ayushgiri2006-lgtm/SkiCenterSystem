using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using SkiCenterSystem.Models;

using System.Windows;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Views
{
    // Administratörens menyval: Användare, Grundregister och Prislistor.
    public partial class DashboardView
    {
        // Visa menyvalen bara för Administratör.
        private void ConfigureAdministratorMenu()
        {
            Visibility admin = currentUser.Role == UserRole.Administrator
                ? Visibility.Visible
                : Visibility.Collapsed;

            AdminMenuHeader.Visibility = admin;
            AdminUsersButton.Visibility = admin;
            AdminRegistersButton.Visibility = admin;
            AdminPricesButton.Visibility = admin;
        }

        // Återställ knappfärgerna när ett annat menyval blir aktivt.
        private void ResetAdministratorMenuStyles()
        {
            var normal = (Style)FindResource("MenuButtonStyle");
            AdminUsersButton.Style = normal;
            AdminRegistersButton.Style = normal;
            AdminPricesButton.Style = normal;
        }

        // Komplettering: Användarhantering och Behörigheter
        private void AdminUsersButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role != UserRole.Administrator) return;
            SetActiveMenuButton(AdminUsersButton);
            MainContent.Content = new AnvandareView(currentUser.Role);
        }

        // PB19 Grunduppgifter
        private void AdminRegistersButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role != UserRole.Administrator) return;
            SetActiveMenuButton(AdminRegistersButton);
            MainContent.Content = new GrunduppgifterView(currentUser.Role);
        }

        // PB19 Prislistor + PB08 Prishistorik
        private void AdminPricesButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role != UserRole.Administrator) return;
            SetActiveMenuButton(AdminPricesButton);
            MainContent.Content = new PrislistorView(currentUser.Role);
        }
    }
}