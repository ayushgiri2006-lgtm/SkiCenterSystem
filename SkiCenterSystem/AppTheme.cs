using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace SkiCenterSystem
{
    // Grafisk profil – Ski-Center: gemensamma inställningar för hela programmet.
    // Anropas en gång från App.xaml.cs innan första fönstret öppnas.
    internal static class AppTheme
    {
        public static void Apply()
        {
            UseInterFont();
            UseSwedishDatePickers();
        }

        // ===== TYPSNITT: Inter (inbäddat i mappen Fonts) =====
        // Finns inte filen används Segoe UI, så programmet fungerar ändå.
        private static void UseInterFont()
        {
            var inter = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Inter, Segoe UI");

            TextElement.FontFamilyProperty.OverrideMetadata(
                typeof(TextElement), new FrameworkPropertyMetadata(inter));
            TextBlock.FontFamilyProperty.OverrideMetadata(
                typeof(TextBlock), new FrameworkPropertyMetadata(inter));
            Control.FontFamilyProperty.OverrideMetadata(
                typeof(Window), new FrameworkPropertyMetadata(inter));
        }

        // ===== DATUMFÄLT: "Välj datum" i stället för "Select a date" =====
        private static void UseSwedishDatePickers()
        {
            EventManager.RegisterClassHandler(typeof(DatePicker),
                FrameworkElement.LoadedEvent, new RoutedEventHandler(OnDatePickerLoaded));
        }

        private static void OnDatePickerLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not DatePicker picker) return;

            picker.ApplyTemplate();
            if (picker.Template?.FindName("PART_TextBox", picker) is DatePickerTextBox box)
            {
                box.ApplyTemplate();
                if (box.Template?.FindName("PART_Watermark", box) is ContentControl watermark)
                    watermark.Content = "Välj datum";
            }
        }
    }
}