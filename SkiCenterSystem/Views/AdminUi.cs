using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace SkiCenterSystem.Views
{
    /// <summary>
    /// Gemensamma färger, knappar, kort och tabeller för Administratörens sidor.
    /// </summary>
    internal static class AdminUi
    {
        public static readonly Brush Navy = Hex("#1E4F8C");
        public static readonly Brush Text = Hex("#2A2F36");
        public static readonly Brush Muted = Hex("#64748B");
        public static readonly Brush Line = Hex("#DEE7F0");
        public static readonly Brush Surface = Hex("#FFFFFF");
        public static readonly Brush Background = Hex("#F8FAFC");
        public static readonly Brush SoftBlue = Hex("#DCEAF7"); // Isblå
        public static readonly Brush HeaderBg = Hex("#EFF4FA");
        public static readonly Brush Success = Hex("#2D8864");
        public static readonly Brush SuccessBg = Hex("#E6F7EE");
        public static readonly Brush Danger = Hex("#B42318");
        public static readonly Brush DangerBg = Hex("#FDECEA");
        public static readonly Brush Warning = Hex("#AC672B");
        public static readonly Brush WarningBg = Hex("#FFF4E5");

        public static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        public static Brush Hex(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            brush.Freeze();
            return brush;
        }

        public static TextBlock Label(string text, double size = 13, bool bold = false, Brush? color = null)
            => new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = color ?? Text,
                TextWrapping = TextWrapping.Wrap
            };

        public static Border Card(UIElement child, Thickness? margin = null, Thickness? padding = null)
            => new Border
            {
                Background = Surface,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = padding ?? new Thickness(18, 14, 18, 16),
                Margin = margin ?? new Thickness(0, 0, 0, 16),
                Child = child
            };

        public static Border Badge(string text, Brush background, Brush foreground)
            => new Border
            {
                Background = background,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 6, 12, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = foreground
                }
            };

        public static Grid PageHeader(string title, string subtitle, string badge)
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            left.Children.Add(Label(title, 27, true));
            var sub = Label(subtitle, 12, false, Muted);
            sub.Margin = new Thickness(0, 5, 0, 0);
            left.Children.Add(sub);
            header.Children.Add(left);
            var b = Badge(badge, SoftBlue, Navy);
            Grid.SetColumn(b, 1);
            header.Children.Add(b);
            return header;
        }

        public static Border Note(string text, Brush? bg = null, Brush? fg = null)
            => new Border
            {
                Background = bg ?? SoftBlue,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 14),
                Child = Label(text, 11, false, fg ?? Hex("#48698C"))
            };

        // ===== KNAPPAR =====

        public static Button PrimaryButton(string text, RoutedEventHandler click)
            => MakeButton(text, Navy, Brushes.White, Navy, click);

        public static Button SecondaryButton(string text, RoutedEventHandler click)
            => MakeButton(text, Surface, Navy, Line, click);

        public static Button DangerButton(string text, RoutedEventHandler click)
            => MakeButton(text, Surface, Danger, Hex("#F3C4BF"), click);

        private static Button MakeButton(string text, Brush bg, Brush fg, Brush border, RoutedEventHandler click)
        {
            var button = new Button
            {
                Content = text,
                Background = bg,
                Foreground = fg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 0, 16, 0),
                Height = 38,
                MinWidth = 90,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 0),
                Template = RoundedTemplate()
            };
            button.Click += click;
            return button;
        }

        private static ControlTemplate? roundedTemplate;

        // Rundade hörn på knapparna.
        private static ControlTemplate RoundedTemplate()
        {
            if (roundedTemplate != null) return roundedTemplate;

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
            template.Triggers.Add(hover);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
            template.Triggers.Add(disabled);

            roundedTemplate = template;
            return template;
        }

        // ===== SÖK OCH LISTOR =====

        public static TextBox SearchBox(string tooltip)
            => new TextBox
            {
                Height = 38,
                FontSize = 13,
                Padding = new Thickness(10, 6, 10, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = Line,
                Background = Hex("#FCFDFE"),
                ToolTip = tooltip
            };

        public static ComboBox Combo(IEnumerable<string> items, int selectedIndex = 0)
        {
            var combo = new ComboBox
            {
                Height = 38,
                FontSize = 12.5,
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = Line
            };
            foreach (string item in items) combo.Items.Add(item);
            if (combo.Items.Count > 0) combo.SelectedIndex = Math.Min(selectedIndex, combo.Items.Count - 1);
            return combo;
        }

        // Läser ett belopp, t.ex. "1250", "1 250,50" eller "1250.50 kr".
        public static bool TryParseDecimal(string? text, out decimal value)
        {
            string cleaned = (text ?? "")
                .Replace("kr", "", StringComparison.OrdinalIgnoreCase)
                .Replace("%", "")
                .Replace(" ", "")
                .Replace("\u00A0", "")
                .Replace('.', ',')
                .Trim();
            return decimal.TryParse(cleaned, NumberStyles.Number, Sv, out value);
        }

        // ===== TABELL =====

        public static DataGrid Table()
        {
            var table = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserReorderColumns = false,
                CanUserResizeRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                RowHeight = 42,
                ColumnHeaderHeight = 40,
                Background = Surface,
                Foreground = Text,
                RowBackground = Surface,
                AlternatingRowBackground = Hex("#F7FAFD"),
                HorizontalGridLinesBrush = Hex("#EDF1F6"),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            var headerStyle = new Style(typeof(DataGridColumnHeader));
            headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, HeaderBg));
            headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Navy));
            headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            headerStyle.Setters.Add(new Setter(Control.FontSizeProperty, 11.0));
            headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 0, 7, 0)));
            headerStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            table.ColumnHeaderStyle = headerStyle;

            var cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            var selected = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(Control.BackgroundProperty, Hex("#DCEAF8")));
            selected.Setters.Add(new Setter(Control.ForegroundProperty, Text));
            cellStyle.Triggers.Add(selected);
            table.CellStyle = cellStyle;

            return table;
        }

        public static void AddColumn(DataGrid table, string header, string property, double width, bool star = false)
        {
            var textStyle = new Style(typeof(TextBlock));
            textStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(12, 0, 6, 0)));
            textStyle.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            textStyle.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            textStyle.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding(property)));

            table.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(property),
                ElementStyle = textStyle,
                Width = star
                    ? new DataGridLength(width, DataGridLengthUnitType.Star)
                    : new DataGridLength(width)
            });
        }

        // Kort med rubrik, antal, verktygsrad och tabell.
        public static Border TableCard(string title, TextBlock countLabel, UIElement? toolbar, DataGrid table, double? height = null)
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = height.HasValue ? new GridLength(height.Value) : new GridLength(1, GridUnitType.Star) });

            var heading = new Grid { Margin = new Thickness(18, 14, 18, 10) };
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heading.Children.Add(Label(title, 15, true));
            countLabel.FontSize = 12;
            countLabel.Foreground = Muted;
            countLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(countLabel, 1);
            heading.Children.Add(countLabel);
            grid.Children.Add(heading);

            if (toolbar is FrameworkElement fe)
            {
                fe.Margin = new Thickness(18, 0, 18, 12);
                Grid.SetRow(fe, 1);
                grid.Children.Add(fe);
            }

            Grid.SetRow(table, 2);
            grid.Children.Add(table);

            return new Border
            {
                Background = Surface,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 16),
                Child = grid
            };
        }
    }

    /// <summary>
    /// Dialogfönster för att ändra en post: fält, bekräftelse och felmeddelande.
    /// </summary>
    internal sealed class AdminFormDialog : Window
    {
        private readonly StackPanel fields = new StackPanel();
        private readonly TextBlock error = new TextBlock
        {
            Foreground = AdminUi.Danger,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
            Visibility = Visibility.Collapsed
        };
        private readonly Button saveButton;
        private readonly Button cancelButton;

        public Func<Task>? SaveAsync { get; set; }
        public Func<string?>? Validate { get; set; }
        public Func<string?>? ConfirmText { get; set; }

        public AdminFormDialog(Window? owner, string title, string subtitle, string saveText = "Spara", double width = 470)
        {
            Title = title;
            Owner = owner;
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            Width = width;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 760;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = AdminUi.Background;

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            root.Children.Add(AdminUi.Label(title, 19, true));
            var sub = AdminUi.Label(subtitle, 12, false, AdminUi.Muted);
            sub.Margin = new Thickness(0, 4, 0, 12);
            root.Children.Add(sub);
            root.Children.Add(AdminUi.Card(fields, new Thickness(0, 4, 0, 10)));
            root.Children.Add(error);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            cancelButton = AdminUi.SecondaryButton("Avbryt", (s, e) => { DialogResult = false; });
            saveButton = AdminUi.PrimaryButton(saveText, async (s, e) => await OnSaveAsync());
            saveButton.IsDefault = true;
            cancelButton.IsCancel = true;
            saveButton.Margin = new Thickness(0);
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(saveButton);
            root.Children.Add(buttons);

            Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = root
            };
        }

        // Kontrollera → fråga om bekräftelse → spara → stäng.
        private async Task OnSaveAsync()
        {
            error.Visibility = Visibility.Collapsed;

            string? validation = Validate?.Invoke();
            if (!string.IsNullOrEmpty(validation))
            {
                ShowError(validation);
                return;
            }

            string? confirm = ConfirmText?.Invoke();
            if (!string.IsNullOrEmpty(confirm))
            {
                var answer = MessageBox.Show(this, confirm, "Bekräfta ändring",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes) return;
            }

            saveButton.IsEnabled = false;
            cancelButton.IsEnabled = false;
            Cursor = Cursors.Wait;
            try
            {
                if (SaveAsync != null) await SaveAsync();
                DialogResult = true;
            }
            catch (InvalidOperationException ex)
            {
                ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                ShowError("Ändringen kunde inte sparas. Kontrollera databasanslutningen.\n\n" + ex.Message);
            }
            finally
            {
                Cursor = null;
                saveButton.IsEnabled = true;
                cancelButton.IsEnabled = true;
            }
        }

        private void ShowError(string message)
        {
            error.Text = message;
            error.Visibility = Visibility.Visible;
        }

        private void AddRow(string label, UIElement control, string? hint = null)
        {
            var title = AdminUi.Label(label, 12, true);
            title.Margin = new Thickness(0, fields.Children.Count == 0 ? 0 : 12, 0, 5);
            fields.Children.Add(title);
            fields.Children.Add(control);
            if (!string.IsNullOrWhiteSpace(hint))
            {
                var h = AdminUi.Label(hint, 10.5, false, AdminUi.Muted);
                h.Margin = new Thickness(0, 4, 0, 0);
                fields.Children.Add(h);
            }
        }

        public TextBox AddText(string label, string value = "", bool readOnly = false, string? hint = null)
        {
            var box = new TextBox
            {
                Text = value,
                IsReadOnly = readOnly,
                Height = 36,
                FontSize = 13,
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = AdminUi.Line,
                Background = readOnly ? AdminUi.HeaderBg : Brushes.White,
                Foreground = readOnly ? AdminUi.Muted : AdminUi.Text
            };
            AddRow(label, box, hint);
            return box;
        }

        // Lösenordsfält (visar prickar).
        public PasswordBox AddPassword(string label, string? hint = null)
        {
            var box = new PasswordBox
            {
                Height = 36,
                FontSize = 13,
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = AdminUi.Line
            };
            AddRow(label, box, hint);
            return box;
        }
        public TextBox AddMultiline(string label, string value = "", string? hint = null)
        {
            var box = new TextBox
            {
                Text = value,
                Height = 70,
                FontSize = 13,
                Padding = new Thickness(8, 6, 8, 6),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderBrush = AdminUi.Line
            };
            AddRow(label, box, hint);
            return box;
        }

        public ComboBox AddCombo(string label, IEnumerable<string> items, int selectedIndex = 0, string? hint = null)
        {
            var combo = AdminUi.Combo(items, selectedIndex);
            combo.Height = 36;
            AddRow(label, combo, hint);
            return combo;
        }

        public CheckBox AddCheck(string label, bool value, string? hint = null)
        {
            var check = new CheckBox
            {
                Content = label,
                IsChecked = value,
                FontSize = 12.5,
                Foreground = AdminUi.Text,
                Margin = new Thickness(0, 12, 0, 0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            fields.Children.Add(check);
            if (!string.IsNullOrWhiteSpace(hint))
            {
                var h = AdminUi.Label(hint, 10.5, false, AdminUi.Muted);
                h.Margin = new Thickness(20, 2, 0, 0);
                fields.Children.Add(h);
            }
            return check;
        }

        public DatePicker AddDate(string label, DateTime value, string? hint = null)
        {
            var picker = new DatePicker
            {
                SelectedDate = value,
                Height = 36,
                FontSize = 13,
                BorderBrush = AdminUi.Line,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            AddRow(label, picker, hint);
            return picker;
        }

        // Fritt innehåll i dialogen, t.ex. en tabell.
        public void AddContent(UIElement element)
        {
            if (element is FrameworkElement fe && fields.Children.Count > 0)
                fe.Margin = new Thickness(0, 12, 0, 0);
            fields.Children.Add(element);
        }

        // Infotext i dialogen.
        public void AddNote(string text, Brush? bg = null, Brush? fg = null)
        {
            var note = AdminUi.Note(text, bg, fg);
            note.Margin = new Thickness(0, fields.Children.Count == 0 ? 0 : 12, 0, 0);
            fields.Children.Add(note);
        }

        // Endast visning: bara knappen "Stäng", ingen Avbryt.
        public void UseAsInfo()
        {
            cancelButton.Visibility = Visibility.Collapsed;
        }
    }
}