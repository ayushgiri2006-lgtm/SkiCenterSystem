using System;
using System.Windows;
using SkiCenterSystem.Database;

namespace SkiCenterSystem
{
    public partial class App : Application
    {
        protected override async void OnStartup(
            StartupEventArgs e)
        {
            AppTheme.Apply(); // Grafisk profil: Inter och "Välj datum"
            base.OnStartup(e);

            try
            {
                await DatabaseSeeder.SeedAsync();
                await SkiCenterSystem.Services.OutOfScopeData.HideCampingAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Databasens startdata kunde inte laddas.\n\n" +
                    ex.Message,
                    "Databasfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}