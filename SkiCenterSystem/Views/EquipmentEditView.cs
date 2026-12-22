using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SkiCenterSystem.Services;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Views
{
    // Inbyggd detaljvy – öppnas i Skidshops huvudfönster, inte i nytt Window.
    public sealed class EquipmentEditView : UserControl
    {
        private readonly int equipmentId;
        private readonly EquipmentService equipmentService = new(); // vyn använder servicen, inte repositoryt
        private EquipmentItem? loadedItem;
        private readonly TextBlock headline = new();
        private readonly TextBlock subtitle = new();
        private readonly TextBox size = new();
        private readonly TextBox brand = new();
        private readonly TextBox model = new();
        private readonly TextBox comment = new();
        private readonly ComboBox status = new();
        private readonly Button save = new();
        private readonly TextBlock message = new();
        public event EventHandler? CloseRequested;
        public event EventHandler? EquipmentSaved;
        private static readonly Brush Navy = new SolidColorBrush(Color.FromRgb(30, 79, 140));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(100, 116, 139));

        public EquipmentEditView(int equipmentItemId)
        {
            equipmentId = equipmentItemId;
            Background = new SolidColorBrush(Color.FromRgb(244, 247, 250));
            BuildUi();
            Loaded += async (s, e) => await LoadItemAsync();
        }

        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;

            var header = new Border { Background = new SolidColorBrush(Color.FromRgb(18, 62, 103)), Padding = new Thickness(26, 18, 26, 18) };
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titles = new StackPanel();
            headline.Text = "Utrustningsdetaljer";
            headline.FontSize = 24;
            headline.FontWeight = FontWeights.Bold;
            headline.Foreground = Brushes.White;
            subtitle.Text = "Registrera rätt storlek, märke och modell";
            subtitle.FontSize = 12;
            subtitle.Foreground = new SolidColorBrush(Color.FromRgb(210, 226, 242));
            subtitle.Margin = new Thickness(0, 5, 0, 0);
            titles.Children.Add(headline);
            titles.Children.Add(subtitle);
            top.Children.Add(titles);
            var back = new Button { Content = "← Tillbaka", Padding = new Thickness(15, 9, 15, 9), Background = Brushes.White, Foreground = Navy, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand };
            back.Click += (s, e) => CloseRequested?.Invoke(this, EventArgs.Empty);
            Grid.SetColumn(back, 1);
            top.Children.Add(back);
            header.Child = top;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var content = new StackPanel { Margin = new Thickness(26, 22, 26, 25), MaxWidth = 940 };
            scroll.Content = content;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var card = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(222, 232, 241)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(24) };
            var fields = new StackPanel();
            fields.Children.Add(Heading("Information om exemplaret"));
            fields.Children.Add(Description("Ändringar sparas på det valda exemplaret i SQL Server. Exemplarnumret ändras inte."));
            var row1 = TwoColumns(Field("Storlek / längd", size, "Exempel: 160 cm eller 42"), Field("Märke", brand, "Exempel: Atomic"));
            fields.Children.Add(row1);
            fields.Children.Add(TwoColumns(Field("Modell", model, "Exempel: Redster"), StatusField()));
            fields.Children.Add(Field("Kommentar", comment, "Anteckning om utrustningen"));
            comment.AcceptsReturn = true;
            comment.TextWrapping = TextWrapping.Wrap;
            comment.Height = 90;
            fields.Children.Add(new TextBlock { Text = "Status ändras bara om exemplaret inte har en aktiv eller kommande uthyrning. Bokningsstatus hanteras separat.", Foreground = Muted, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 13, 0, 0) });
            card.Child = fields;
            content.Children.Add(card);

            message.Foreground = Muted;
            message.Margin = new Thickness(0, 14, 0, 0);
            message.FontSize = 12;
            message.TextWrapping = TextWrapping.Wrap;
            content.Children.Add(message);

            var bottom = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(222, 232, 241)), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 14, 26, 14) };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Avbryt", Padding = new Thickness(17, 10, 17, 10), Background = Brushes.White, Foreground = Navy, BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)), Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 10, 0) };
            cancel.Click += (s, e) => CloseRequested?.Invoke(this, EventArgs.Empty);
            save.Content = "Spara ändringar";
            save.Padding = new Thickness(21, 10, 21, 10);
            save.Background = Navy;
            save.Foreground = Brushes.White;
            save.BorderThickness = new Thickness(0);
            save.Cursor = System.Windows.Input.Cursors.Hand;
            save.IsEnabled = false;
            save.Click += async (s, e) => await SaveAsync();
            actions.Children.Add(cancel);
            actions.Children.Add(save);
            bottom.Child = actions;
            Grid.SetRow(bottom, 2);
            root.Children.Add(bottom);
        }

        private async System.Threading.Tasks.Task LoadItemAsync()
        {
            try
            {
                message.Text = "Hämtar utrustningsinformation ...";
                loadedItem = await equipmentService.GetEquipmentByIdAsync(equipmentId);
                if (loadedItem == null) { message.Text = "Exemplaret kunde inte hittas eller är ur drift."; return; }
                headline.Text = "Exemplar " + loadedItem.ItemNumber;
                subtitle.Text = (loadedItem.EquipmentType?.Name ?? "Utrustning") + " · ID " + loadedItem.EquipmentItemId;
                size.Text = loadedItem.Size;
                brand.Text = loadedItem.Brand;
                model.Text = loadedItem.Model;
                comment.Text = loadedItem.Comment;
                status.SelectedItem = loadedItem.Status;
                if (status.SelectedIndex < 0) status.Items.Add(loadedItem.Status);
                status.SelectedItem = loadedItem.Status;
                save.IsEnabled = true;
                message.Text = "Ange verkliga uppgifter för exemplaret. Lämna okända värden tomma.";
            }
            catch (Exception ex) { message.Text = "Kunde inte hämta information: " + ex.Message; }
        }

        private async System.Threading.Tasks.Task SaveAsync()
        {
            if (loadedItem == null) return;
            try
            {
                save.IsEnabled = false;
                message.Text = "Sparar ändringar ...";
                loadedItem.Size = size.Text;
                loadedItem.Brand = brand.Text;
                loadedItem.Model = model.Text;
                loadedItem.Comment = comment.Text;
                loadedItem.Status = status.SelectedItem as string ?? loadedItem.Status;
                bool updated = await equipmentService.UpdateEquipmentAsync(loadedItem);
                if (!updated) throw new InvalidOperationException("Exemplaret kunde inte uppdateras.");
                EquipmentSaved?.Invoke(this, EventArgs.Empty);
                message.Text = "Ändringarna är sparade.";
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                message.Text = "Kunde inte spara: " + ex.Message;
                MessageBox.Show(ex.Message, "Spara utrustning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { save.IsEnabled = true; }
        }

        private static TextBlock Heading(string text) => new() { Text = text, FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), Margin = new Thickness(0, 0, 0, 5) };
        private static TextBlock Description(string text) => new() { Text = text, Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 20), TextWrapping = TextWrapping.Wrap };
        private static StackPanel Field(string label, TextBox input, string tooltip)
        {
            input.Height = 39;
            input.FontSize = 13;
            input.Padding = new Thickness(10, 8, 10, 8);
            input.BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
            input.ToolTip = tooltip;
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 17) };
            panel.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(0, 0, 0, 7) });
            panel.Children.Add(input);
            return panel;
        }
        private StackPanel StatusField()
        {
            status.Items.Add("Tillgänglig");
            status.Items.Add("Service");
            status.Items.Add("Trasig");
            status.Items.Add("Ur drift");
            status.Height = 39;
            status.FontSize = 13;
            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 17) };
            panel.Children.Add(new TextBlock { Text = "Fysisk status", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(0, 0, 0, 7) });
            panel.Children.Add(status);
            return panel;
        }
        private static Grid TwoColumns(UIElement left, UIElement right)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            if (left is FrameworkElement l) l.Margin = new Thickness(0, 0, 10, 0);
            if (right is FrameworkElement r) r.Margin = new Thickness(10, 0, 0, 0);
            grid.Children.Add(left);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
            return grid;
        }
    }
}
