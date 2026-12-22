using System;
using System.Windows;
using System.Windows.Controls;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Koppling mellan Bokningsassistenten och formuläret Ny bokning.
    // Fyller i period, ankomstdatum och gäster och kör sedan den vanliga sökningen.
    public partial class BookingFormView
    {
        internal void ApplyAssistantSuggestion(BookingSuggestion suggestion, int? guests)
        {
            foreach (object item in BookingPeriodComboBox.Items)
            {
                if (item is ComboBoxItem option && (option.Content?.ToString() ?? "") == suggestion.BookingPeriod)
                {
                    BookingPeriodComboBox.SelectedItem = option;
                    break;
                }
            }

            CheckInDatePicker.SelectedDate = suggestion.CheckIn;

            if (guests.HasValue)
                NumberOfGuestsTextBox.Text = guests.Value.ToString();

            // Samma sökning som knappen "Sök lediga boenden".
            ShowAvailableAccommodationsButton_Click(ShowAvailableAccommodationsButton, new RoutedEventArgs());
        }
    }
}