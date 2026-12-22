using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // En kompakt hanteringsvy inne i Skidshops befintliga huvudfönster.
    // Inga nya databastabeller krävs. Alla ändringar görs via RentalService.
    public sealed class RentalManagementView : UserControl
    {
        private readonly int rentalId;
        private readonly RentalService service = new RentalService();
        private readonly RentalDetailsService rentalDetailsService = new RentalDetailsService(); // hämtar uthyrningens detaljer
        private readonly TextBlock heading = new();
        private readonly TextBlock subtitle = new();
        private readonly TextBlock statusLabel = new();
        private readonly TextBlock customerValue = new();
        private readonly TextBlock periodValue = new();
        private readonly TextBlock amountValue = new();
        private readonly TextBlock progressValue = new();
        private readonly TextBlock paymentValue = new();
        private readonly TextBlock paymentDetails = new();
        private readonly TextBlock bookingTypeValue = new();
        private readonly TextBlock bookingTypeHelp = new();
        private readonly TextBlock message = new();
        private readonly TextBlock selectedValue = new();
        private readonly TextBlock instructions = new();
        private readonly TextBlock listCount = new();
        private readonly DataGrid itemsGrid = new();
        private int? lastSelectedItemId;
        private readonly Button handOutButton = new();
        private readonly Button returnButton = new();
        private readonly Button cancelItemButton = new();
        private readonly TextBlock cancellationSelectionHint = new();
        private readonly Button cancelRentalButton = new();
        private readonly Border cancellationPanel = new();
        private readonly CheckBox damagedBox = new();
        private readonly TextBox damageNotes = new();
        private readonly Border handoutPanel = new();
        private readonly Border returnPanel = new();
        private List<ItemRow> allItems = new();
        private bool started;
        private bool busy;
        private string rentalStatus = "";
        private string rentalNumber = "";
        private int? linkedBookingId;
        private DateTime rentalStartDate;
        private DateTime rentalEndDate;
        private readonly TextBlock handoutDateHint = new();

        private static readonly Brush Navy = BrushFrom("#1E4F8C");
        private static readonly Brush Dark = BrushFrom("#153C63");
        private static readonly Brush Ink = BrushFrom("#2A2F36");
        private static readonly Brush Muted = BrushFrom("#64748B");
        private static readonly Brush Pale = BrushFrom("#F8FAFC");
        private static readonly Brush Line = BrushFrom("#E2E8F0");

        public event EventHandler? CloseRequested;
        public event EventHandler? RentalChanged;
        public event EventHandler? HandOutCompleted;

        public RentalManagementView(int rentalId)
        {
            if (rentalId <= 0) throw new ArgumentOutOfRangeException(nameof(rentalId));
            this.rentalId = rentalId;
            Background = Pale;
            BuildUi();
            Loaded += async (s, e) =>
            {
                if (started) return;
                started = true;
                await RefreshAsync();
            };
        }

        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Content = root;

            // Kompakt sidhuvud med navigering.
            var header = new Border { Background = Dark, Padding = new Thickness(27, 12, 27, 13) };
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = "SKIDSHOP  /  UTHYRNINGSHANTERING",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFrom("#BEDCF3")
            });
            heading.Text = "Hantera uthyrning";
            heading.FontSize = 25;
            heading.FontWeight = FontWeights.Bold;
            heading.Foreground = Brushes.White;
            heading.Margin = new Thickness(0, 5, 0, 2);
            titleStack.Children.Add(heading);
            subtitle.Text = "Kontrollera utrustning och registrera utlämning eller återlämning";
            subtitle.FontSize = 12;
            subtitle.Foreground = BrushFrom("#D8E9F8");
            titleStack.Children.Add(subtitle);
            headerGrid.Children.Add(titleStack);
            var back = CreateButton("←  Tillbaka", false);
            back.Background = Brushes.White;
            back.Foreground = Dark;
            back.VerticalAlignment = VerticalAlignment.Center;
            back.Click += (s, e) => CloseRequested?.Invoke(this, EventArgs.Empty);
            Grid.SetColumn(back, 1);
            headerGrid.Children.Add(back);
            header.Child = headerGrid;
            root.Children.Add(header);

            // Hela vyn fyller den lediga höjden. INGEN yttre ScrollViewer.
            // Bara exemplartabellen rullar när antalet exemplar blir stort.
            var body = new Grid { Margin = new Thickness(25, 12, 25, 10), MinHeight = 0 };
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // Fem faktarutor där betalningsstatus är tydlig direkt i översikten.
            var stats = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 10) };
            stats.Children.Add(Stat("KUND", customerValue, new Thickness(0, 0, 5, 0)));
            periodValue.FontSize = 13;
            periodValue.TextWrapping = TextWrapping.Wrap;
            stats.Children.Add(Stat("HYRESPERIOD", periodValue, new Thickness(5, 0, 5, 0)));
            periodValue.TextTrimming = TextTrimming.None;
            periodValue.FontSize = 13;
            stats.Children.Add(Stat("TOTALT PRIS", amountValue, new Thickness(5, 0, 5, 0)));
            stats.Children.Add(Stat("UTHYRNINGENS STATUS", statusLabel, new Thickness(5, 0, 5, 0)));

            var paymentContent = new StackPanel();
            paymentContent.Children.Add(Label("BETALNINGSSTATUS"));
            paymentValue.FontSize = 16;
            paymentValue.FontWeight = FontWeights.Bold;
            paymentValue.TextTrimming = TextTrimming.CharacterEllipsis;
            paymentContent.Children.Add(paymentValue);
            paymentDetails.FontSize = 11;
            paymentDetails.Foreground = Muted;
            paymentDetails.TextWrapping = TextWrapping.Wrap;
            paymentDetails.Margin = new Thickness(0, 3, 0, 0);
            paymentContent.Children.Add(paymentDetails);
            stats.Children.Add(new Border
            {
                Child = paymentContent,
                Background = Brushes.White,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(13, 9, 13, 9),
                Margin = new Thickness(5, 0, 0, 0)
            });
            Grid.SetRow(stats, 0);
            body.Children.Add(stats);

            // Bokningstyp är synlig innan betalningsdialogen öppnas.
            var bookingBar = new Border
            {
                Background = BrushFrom("#EAF2FB"),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 9, 14, 9),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var bookingBarContent = new StackPanel { Orientation = Orientation.Horizontal };
            bookingTypeValue.FontWeight = FontWeights.Bold;
            bookingTypeValue.FontSize = 12;
            bookingTypeValue.Foreground = Dark;
            bookingTypeValue.Margin = new Thickness(0, 0, 15, 0);
            bookingTypeHelp.FontSize = 12;
            bookingTypeHelp.Foreground = Muted;
            bookingTypeHelp.TextWrapping = TextWrapping.Wrap;
            bookingBarContent.Children.Add(bookingTypeValue);
            bookingBarContent.Children.Add(bookingTypeHelp);
            bookingBar.Child = bookingBarContent;
            Grid.SetRow(bookingBar, 1);
            body.Children.Add(bookingBar);

            // Vänster: exemplar. Höger: åtgärder utan separat långt formulär.
            var workspace = new Grid();
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 360 });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            Grid.SetRow(workspace, 2);
            body.Children.Add(workspace);

            var listCard = Card();
            Grid.SetColumn(listCard, 0);
            workspace.Children.Add(listCard);
            // Grid med Star-rad: tabellen fyller höjden utan att driva utanför skärmen.
            var list = new Grid { MinHeight = 0 };
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            list.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listCard.Child = list;
            var listTitle = Title("Utrustning i uthyrningen");
            Grid.SetRow(listTitle, 0);
            list.Children.Add(listTitle);
            progressValue.Foreground = Muted;
            progressValue.FontSize = 12;
            progressValue.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(progressValue, 1);
            list.Children.Add(progressValue);

            // Gemensam kortdesign för ALL utrustning: inga kolumnrubriker,
            // ingen blå cellmarkering och inga sönderbrutna två-radiga celler.
            itemsGrid.AutoGenerateColumns = false;
            itemsGrid.IsReadOnly = true;
            itemsGrid.CanUserAddRows = false;
            itemsGrid.CanUserDeleteRows = false;
            itemsGrid.CanUserResizeColumns = false;
            itemsGrid.CanUserSortColumns = false;
            itemsGrid.SelectionMode = DataGridSelectionMode.Single;
            itemsGrid.SelectionUnit = DataGridSelectionUnit.FullRow;
            // Klick på markerat exemplar igen = avmarkera, även när klicket sker i en cell.
            itemsGrid.PreviewMouseLeftButtonDown += (sender, e) =>
            {
                DependencyObject? node = e.OriginalSource as DependencyObject;
                while (node != null && node is not DataGridRow && node != itemsGrid)
                    node = VisualTreeHelper.GetParent(node);
                if (node is DataGridRow clickedRow && clickedRow.IsSelected)
                {
                    itemsGrid.SelectedItem = null;
                    itemsGrid.UnselectAll();
                    itemsGrid.CurrentCell = new DataGridCellInfo();
                    e.Handled = true;
                    UpdateButtons();
                }
            };
            // Escape är ett alternativ för att ta bort markeringen via tangentbord.
            itemsGrid.PreviewKeyDown += (sender, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    itemsGrid.SelectedItem = null;
                    itemsGrid.UnselectAll();
                    itemsGrid.CurrentCell = new DataGridCellInfo();
                    e.Handled = true;
                    UpdateButtons();
                }
            };
            // Överskriv Windows blå systemmarkering utan att påverka andra tabeller.
            itemsGrid.Resources[SystemColors.HighlightBrushKey] = BrushFrom("#EAF3FA");
            itemsGrid.Resources[SystemColors.HighlightTextBrushKey] = Ink;
            itemsGrid.Resources[SystemColors.InactiveSelectionHighlightBrushKey] = BrushFrom("#EAF3FA");
            itemsGrid.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey] = Ink;
            itemsGrid.HeadersVisibility = DataGridHeadersVisibility.None;
            itemsGrid.GridLinesVisibility = DataGridGridLinesVisibility.None;
            itemsGrid.BorderThickness = new Thickness(0);
            itemsGrid.Background = Brushes.White;
            itemsGrid.RowBackground = Brushes.White;
            itemsGrid.AlternatingRowBackground = Brushes.White;
            itemsGrid.RowHeight = 95;
            itemsGrid.MinHeight = 0;
            itemsGrid.VerticalAlignment = VerticalAlignment.Top;
            itemsGrid.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            itemsGrid.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
            itemsGrid.SelectionChanged += (s, e) =>
            {
                int? currentId = (itemsGrid.SelectedItem as ItemRow)?.RentalItemId;
                if (currentId != lastSelectedItemId)
                {
                    lastSelectedItemId = currentId;
                    damagedBox.IsChecked = false;
                    damageNotes.Clear();
                }
                UpdateButtons();
            };

            // Vald rad markeras diskret; markerad cell får ingen skrikig blå färg.
            var rowStyle = new Style(typeof(DataGridRow));
            rowStyle.Setters.Add(new Setter(DataGridRow.BackgroundProperty, Brushes.White));
            rowStyle.Setters.Add(new Setter(DataGridRow.BorderThicknessProperty, new Thickness(0)));
            rowStyle.Setters.Add(new Setter(DataGridRow.FocusableProperty, false));
            var selectedRow = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
            selectedRow.Setters.Add(new Setter(DataGridRow.BackgroundProperty, BrushFrom("#EEF5FC")));
            selectedRow.Setters.Add(new Setter(DataGridRow.ForegroundProperty, Ink));
            rowStyle.Triggers.Add(selectedRow);
            itemsGrid.RowStyle = rowStyle;

            var cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(DataGridCell.BorderThicknessProperty, new Thickness(0)));
            cellStyle.Setters.Add(new Setter(DataGridCell.BackgroundProperty, Brushes.Transparent));
            cellStyle.Setters.Add(new Setter(DataGridCell.ForegroundProperty, Ink));
            cellStyle.Setters.Add(new Setter(DataGridCell.FocusableProperty, false));
            var selectedCell = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            selectedCell.Setters.Add(new Setter(DataGridCell.BackgroundProperty, Brushes.Transparent));
            selectedCell.Setters.Add(new Setter(DataGridCell.ForegroundProperty, Ink));
            cellStyle.Triggers.Add(selectedCell);
            itemsGrid.CellStyle = cellStyle;
            itemsGrid.Columns.Add(new DataGridTemplateColumn
            {
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                CellTemplate = EquipmentCardTemplate()
            });
            // Fäst tabellen högst upp i den flexibla ytan, utan att minska dess höjd.
            // En egen värd får Star-radens hela höjd. Tabellens rubriker ligger alltid högst upp.
            var tableHost = new Grid { ClipToBounds = true, MinHeight = 0 };
            Grid.SetRow(tableHost, 2);
            list.Children.Add(tableHost);
            tableHost.Children.Add(itemsGrid);
            tableHost.SizeChanged += (s, e) =>
            {
                if (tableHost.ActualHeight > 0)
                    itemsGrid.Height = tableHost.ActualHeight;
            };
            listCount.Foreground = Muted;
            listCount.FontSize = 11;
            listCount.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(listCount, 3);
            list.Children.Add(listCount);

            var side = new StackPanel();
            var sideScroll = new ScrollViewer
            {
                Content = side,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetColumn(sideScroll, 2);
            workspace.Children.Add(sideScroll);

            // Steg A: utlämning visas endast för reserverade uthyrningar.
            handoutPanel.Child = MakeHandOutCard();
            handoutPanel.Margin = new Thickness(0, 0, 0, 8);
            side.Children.Add(handoutPanel);

            // Avbokning av ännu inte utlämnad utrustning, separat från boendebokningen.
            cancellationPanel.Child = MakeCancellationCard();
            cancellationPanel.Margin = new Thickness(0, 0, 0, 8);
            side.Children.Add(cancellationPanel);

            // Steg B: åtgärder för markerat exemplar.
            returnPanel.Child = MakeReturnCard();
            side.Children.Add(returnPanel);

            message.Margin = new Thickness(2, 7, 0, 0);
            message.FontSize = 12;
            message.Foreground = Muted;
            message.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(message, 3);
            body.Children.Add(message);
            UpdateButtons();
        }

        // Kortet byggs via databindningar och fungerar för samtliga utrustningstyper.
        // Stora namn och storlek hålls ihop, tekniska uppgifter syns sekundärt.
        private static DataTemplate EquipmentCardTemplate()
        {
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.MarginProperty, new Thickness(0, 3, 0, 5));
            frame.SetValue(Border.PaddingProperty, new Thickness(15, 11, 15, 10));
            frame.SetValue(Border.BorderBrushProperty, Line);
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            // Markera SJÄLVA utrustningskortet, inte bara DataGrid-raden bakom.
            // En tydlig ljusblå bakgrund och blå ram syns även med vår kortmall.
            var equipmentCardStyle = new Style(typeof(Border));
            equipmentCardStyle.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.White));
            equipmentCardStyle.Setters.Add(new Setter(Border.BorderBrushProperty, Line));
            equipmentCardStyle.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1)));
            var activeCard = new DataTrigger
            {
                Binding = new Binding("IsSelected")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(DataGridRow), 1)
                },
                Value = true
            };
            activeCard.Setters.Add(new Setter(Border.BackgroundProperty, BrushFrom("#E6F2FF")));
            activeCard.Setters.Add(new Setter(Border.BorderBrushProperty, BrushFrom("#1E4F8C")));
            activeCard.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2)));
            equipmentCardStyle.Triggers.Add(activeCard);
            frame.SetValue(Border.StyleProperty, equipmentCardStyle);

            var columns = new FrameworkElementFactory(typeof(Grid));
            columns.SetValue(Grid.VerticalAlignmentProperty, VerticalAlignment.Center);
            var defs = new FrameworkElementFactory(typeof(StackPanel));
            defs.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
            defs.SetValue(Grid.ColumnProperty, 0);
            defs.AppendChild(BoundText(nameof(ItemRow.Category), 15, true, Ink));
            defs.AppendChild(BoundText(nameof(ItemRow.SizeLabel), 12, false, Muted));
            columns.AppendChild(defs);

            var number = new FrameworkElementFactory(typeof(StackPanel));
            number.SetValue(Grid.ColumnProperty, 1);
            number.AppendChild(PlainText("EXEMPLAR", 10, Muted));
            number.AppendChild(BoundText(nameof(ItemRow.ItemNumber), 13, true, Ink));
            columns.AppendChild(number);

            var state = new FrameworkElementFactory(typeof(StackPanel));
            state.SetValue(Grid.ColumnProperty, 2);
            state.AppendChild(PlainText("STATUS", 10, Muted));
            state.AppendChild(BoundText(nameof(ItemRow.DisplayStatus), 12, true, Navy));
            columns.AppendChild(state);

            var times = new FrameworkElementFactory(typeof(StackPanel));
            times.SetValue(Grid.ColumnProperty, 3);
            times.AppendChild(BoundText(nameof(ItemRow.HandedOutLabel), 11, false, Muted));
            times.AppendChild(BoundText(nameof(ItemRow.ReturnedLabel), 11, false, Muted));
            columns.AppendChild(times);

            // Tillgängligt utrymme anpassas proportionellt till panelens bredd.
            // FrameworkElementFactory kan inte sätta Grid.ColumnDefinitions direkt.
            // Fyra kolumner läggs därför till när Grid-elementet skapas.
            columns.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, args) =>
            {
                if (sender is Grid g && g.ColumnDefinitions.Count == 0)
                {
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) });
                }
            }));
            frame.AppendChild(columns);
            return new DataTemplate { VisualTree = frame };
        }

        private static FrameworkElementFactory BoundText(string property, double size, bool bold, Brush color)
        {
            var element = new FrameworkElementFactory(typeof(TextBlock));
            element.SetBinding(TextBlock.TextProperty, new Binding(property));
            element.SetValue(TextBlock.FontSizeProperty, size);
            element.SetValue(TextBlock.ForegroundProperty, color);
            element.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            if (bold) element.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            return element;
        }

        private static FrameworkElementFactory PlainText(string value, double size, Brush color)
        {
            var element = new FrameworkElementFactory(typeof(TextBlock));
            element.SetValue(TextBlock.TextProperty, value);
            element.SetValue(TextBlock.FontSizeProperty, size);
            element.SetValue(TextBlock.ForegroundProperty, color);
            element.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 0, 3));
            return element;
        }

        private Border MakeHandOutCard()
        {
            var card = Card();
            card.Padding = new Thickness(16, 12, 16, 12);
            var panel = (StackPanel)card.Child;
            panel.Children.Add(Title("Utlämning"));
            panel.Children.Add(Info("Samtliga reserverade exemplar lämnas ut tillsammans."));
            handoutDateHint.FontSize = 12;
            handoutDateHint.Foreground = Muted;
            handoutDateHint.TextWrapping = TextWrapping.Wrap;
            handoutDateHint.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(handoutDateHint);
            handOutButton.Content = "Lämna ut alla exemplar  →";
            StyleButton(handOutButton, true);
            handOutButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            handOutButton.Margin = new Thickness(0, 8, 0, 0);
            handOutButton.Click += async (s, e) => await HandOutAsync();
            panel.Children.Add(handOutButton);
            return card;
        }

        private Border MakeCancellationCard()
        {
            var card = Card();
            card.Padding = new Thickness(16, 12, 16, 12);
            var panel = (StackPanel)card.Child;
            panel.Children.Add(Title("Avbokning"));
            panel.Children.Add(Info("Välj ett reserverat exemplar i listan eller avboka hela reservationen. Boendebokningen påverkas inte."));

            cancellationSelectionHint.FontSize = 12;
            cancellationSelectionHint.FontWeight = FontWeights.SemiBold;
            cancellationSelectionHint.Foreground = Navy;
            cancellationSelectionHint.TextWrapping = TextWrapping.Wrap;
            cancellationSelectionHint.Margin = new Thickness(0, 10, 0, 0);
            panel.Children.Add(cancellationSelectionHint);

            cancelItemButton.Content = "Avboka markerat exemplar";
            StyleButton(cancelItemButton, false);
            cancelItemButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            cancelItemButton.Margin = new Thickness(0, 12, 0, 0);
            cancelItemButton.Click += async (s, e) => await CancelSelectedReservationItemAsync();
            panel.Children.Add(cancelItemButton);

            cancelRentalButton.Content = "Avboka hela reservationen";
            StyleButton(cancelRentalButton, false);
            cancelRentalButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            cancelRentalButton.Margin = new Thickness(0, 8, 0, 0);
            cancelRentalButton.Click += async (s, e) => await CancelEntireReservationAsync();
            panel.Children.Add(cancelRentalButton);
            return card;
        }

        private Border MakeReturnCard()
        {
            var card = Card();
            card.Padding = new Thickness(16, 12, 16, 12);
            var panel = (StackPanel)card.Child;
            panel.Children.Add(Title("Återlämning"));
            selectedValue.FontSize = 17;
            selectedValue.FontWeight = FontWeights.Bold;
            selectedValue.Foreground = Ink;
            selectedValue.Margin = new Thickness(0, 1, 0, 4);
            panel.Children.Add(selectedValue);
            instructions.Foreground = Muted;
            instructions.FontSize = 12;
            instructions.TextWrapping = TextWrapping.Wrap;
            instructions.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(instructions);

            damagedBox.Content = "Skada upptäckt vid återlämning";
            damagedBox.FontSize = 12;
            damagedBox.Foreground = Ink;
            damagedBox.Margin = new Thickness(0, 0, 0, 9);
            damagedBox.Checked += (s, e) => UpdateButtons();
            damagedBox.Unchecked += (s, e) => UpdateButtons();
            panel.Children.Add(damagedBox);
            panel.Children.Add(Label("SKADEANMÄRKNING"));
            SetupInput(damageNotes);
            damageNotes.Height = 56;
            damageNotes.AcceptsReturn = true;
            damageNotes.TextWrapping = TextWrapping.Wrap;
            damageNotes.ToolTip = "Beskriv skadan. Skadat exemplar spärras som Trasig.";
            damageNotes.TextChanged += (s, e) => UpdateButtons();
            panel.Children.Add(damageNotes);
            returnButton.Content = "Bekräfta återlämning  →";
            StyleButton(returnButton, true);
            returnButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            returnButton.Margin = new Thickness(0, 9, 0, 0);
            returnButton.Click += async (s, e) => await ReturnSelectedAsync();
            panel.Children.Add(returnButton);
            // Extra hjälprad borttagen för att åtgärdspanelen ska rymmas på skärmen.
            return card;
        }

        private async Task RefreshAsync()
        {
            if (busy) return;
            busy = true;
            UpdateButtons();
            message.Text = "Hämtar uthyrningen ...";
            var loadTimer = Stopwatch.StartNew();
            long connectionMs = 0, rentalMs = 0, paymentMs = 0, itemsMs = 0;
            try
            {
                // Hämtar uthyrningen, betalningar och exemplar via servicen (vyn känner inte till databasen).
                var rental = await rentalDetailsService.GetRentalDetailsAsync(rentalId);
                rentalMs = loadTimer.ElapsedMilliseconds;
                if (rental == null) throw new InvalidOperationException("Uthyrningen finns inte längre.");

                linkedBookingId = rental.BookingId;
                bookingTypeValue.Text = linkedBookingId.HasValue ? "MED BOENDE" : "FRISTÅENDE UTHYRNING";
                bookingTypeHelp.Text = linkedBookingId.HasValue
                    ? $"Kopplad till boendebokning #{linkedBookingId.Value}. Betalning På rummet kan väljas."
                    : "Ingen boendebokning är kopplad. Därför är På rummet inte tillgängligt; välj Direktbetalning.";
                rentalStatus = rental.Status;
                rentalNumber = rental.RentalNumber;
                rentalStartDate = rental.StartDate.Date;
                rentalEndDate = rental.EndDate.Date;
                heading.Text = "Uthyrning " + rentalNumber;
                customerValue.Text = rental.CustomerName;
                periodValue.Text = rental.StartDate.Year == rental.EndDate.Year
                    ? $"{rental.StartDate:dd MMM} – {rental.EndDate:dd MMM yyyy}"
                    : $"{rental.StartDate:dd MMM yyyy} – {rental.EndDate:dd MMM yyyy}";
                periodValue.ToolTip = $"{rental.StartDate:yyyy-MM-dd} – {rental.EndDate:yyyy-MM-dd}";
                amountValue.Text = $"{rental.TotalPrice:N2} kr";
                statusLabel.Text = rentalStatus;
                statusLabel.Foreground = rentalStatus == "Uthyrd" ? BrushFrom("#15803D") : Navy;

                // Visa betalningsstatus tydligt; skilj på registrerat och inte registrerat.
                var payments = rental.Payments; // betalningarna hämtades av servicen
                if (payments.Count == 0)
                {
                    paymentValue.Text = "Ej registrerad";
                    paymentValue.Foreground = Muted;
                    paymentDetails.Text = "Ingen betalningspost ännu";
                }
                else
                {
                    decimal paid = payments.Where(p => p.Status == "Betald")
                        .Sum(p => p.Amount);
                    bool allPaid = payments.All(p => p.Status == "Betald");
                    bool allUnpaid = payments.All(p => p.Status == "Obetald");
                    string paymentStatus = allPaid ? "Betald"
                        : allUnpaid ? "Obetald" : "Delbetald";
                    paymentValue.Text = paymentStatus;
                    paymentValue.Foreground = allPaid ? BrushFrom("#15803D")
                        : allUnpaid ? BrushFrom("#B45309") : Navy;
                    string methods = string.Join(", ", payments.Select(p => p.PaymentMethod)
                        .Where(m => !string.IsNullOrWhiteSpace(m)).Distinct());
                    paymentDetails.Text = $"{payments.Sum(p => p.Amount):N2} kr"
                        + (string.IsNullOrWhiteSpace(methods) ? "" : $" · {methods}");
                }
                paymentValue.ToolTip = paymentValue.Text;
                paymentDetails.ToolTip = paymentDetails.Text;

                // Exemplaren kommer färdiga från servicen och görs om till rader i listan.
                allItems = rental.Items.Select(i => new ItemRow
                {
                    RentalItemId = i.RentalItemId,
                    ItemNumber = i.ItemNumber,
                    Category = i.Category,
                    Size = i.Size,
                    Status = i.Status,
                    HandedOutAt = i.HandedOutAt,
                    ReturnedAt = i.ReturnedAt,
                    IsDamaged = i.IsDamaged,
                    Brand = i.Brand,
                    Model = i.Model
                }).ToList();

                FilterItems();
                itemsGrid.SelectedItem = null;
                damagedBox.IsChecked = false;
                damageNotes.Clear();
                int completed = allItems.Count(i => i.Status == "Återlämnad");
                foreach (var item in allItems) item.PickupDate = rentalStartDate;
                // Uppdatera datakällan eftersom statusbeskrivningen nu även beror på startdatum.
                itemsGrid.ItemsSource = null;
                itemsGrid.ItemsSource = allItems;
                int cancelled = allItems.Count(i => i.Status == "Avbokad");
                int remaining = allItems.Count(i => i.Status == "Reserverad" || i.Status == "Uthyrd");
                progressValue.Text = $"{allItems.Count} exemplar totalt  ·  {completed} återlämnade  ·  {remaining} kvar" +
                    (cancelled > 0 ? $"  ·  {cancelled} avbokade" : "");
                message.Text = "Ändringar sparas i SQL Server. Välj ett exemplar för att hantera dess återlämning.";
                Debug.WriteLine($"[Skidshop-Prestanda] Uthyrning {rentalId} TOTALT {loadTimer.ElapsedMilliseconds} ms | anslutning {connectionMs} ms | uthyrning {rentalMs} ms | betalningar {paymentMs} ms | exemplar {itemsMs} ms");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Skidshop-Prestanda] FEL efter {loadTimer.ElapsedMilliseconds} ms: {ex}");
                message.Text = "Kunde inte läsa uthyrningen: " + ex.Message;
                MessageBox.Show(ex.Message, "Skidshop", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                busy = false;
                UpdateButtons();
            }
        }

        private void FilterItems()
        {
            // En enskild uthyrning visar alltid samtliga exemplar.
            itemsGrid.ItemsSource = allItems;
            listCount.Text = $"Visar {allItems.Count} av {allItems.Count} exemplar";
        }

        // Visar ett avgränsat betalningsval precis före utlämning.
        // Dialogen förutsätter INTE att Ski-Center tar betalt: extern kassa används.
        private (string Method, bool DirectConfirmed, bool LicenceChecked)? ShowPaymentDialog(bool containsSnowmobile)
        {
            var dialog = new Window
            {
                Title = "Betalningssätt vid utlämning",
                Width = 490,
                Height = containsSnowmobile ? 475 : 395,
                MinWidth = 450,
                MaxHeight = containsSnowmobile ? 520 : 440,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brushes.White,
                ShowInTaskbar = false
            };
            var owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;

            var wrapper = new StackPanel { Margin = new Thickness(24, 18, 24, 18) };
            wrapper.Children.Add(new TextBlock
            {
                Text = "Välj betalningssätt",
                FontSize = 21,
                FontWeight = FontWeights.Bold,
                Foreground = Ink
            });
            wrapper.Children.Add(new TextBlock
            {
                Text = "Utlämning registreras först när du bekräftar här.",
                Margin = new Thickness(0, 4, 0, 15),
                FontSize = 12,
                Foreground = Muted
            });
            var bookingInfo = new Border
            {
                Background = BrushFrom("#F0F5FA"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 16)
            };
            bookingInfo.Child = new TextBlock
            {
                Text = linkedBookingId.HasValue
                    ? $"Med boende – bokning #{linkedBookingId.Value}. Kostnaden kan läggas På rummet."
                    : "Fristående uthyrning – ingen boendebokning. Endast Direktbetalning är möjlig.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Dark,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            wrapper.Children.Add(bookingInfo);
            var direct = new RadioButton
            {
                Content = "Direktbetalning – via externt kassasystem",
                GroupName = "PaymentMethod",
                IsChecked = true,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 12)
            };
            var room = new RadioButton
            {
                Content = "På rummet – koppla kostnaden till boendebokningen",
                GroupName = "PaymentMethod",
                FontSize = 13,
                IsEnabled = linkedBookingId.HasValue,
                Margin = new Thickness(0, 0, 0, 8)
            };
            wrapper.Children.Add(direct);
            wrapper.Children.Add(room);
            if (!linkedBookingId.HasValue)
                wrapper.Children.Add(new TextBlock
                {
                    Text = "På rummet är avaktiverat eftersom uthyrningen är fristående. För att debitera ett boende behöver uthyrningen kopplas till en giltig boendebokning.",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Muted,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 10)
                });

            var confirmed = new CheckBox
            {
                Content = "Jag bekräftar att betalningen är genomförd i kassasystemet",
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 15)
            };
            wrapper.Children.Add(confirmed);
            direct.Checked += (s, e) => { if (confirmed != null) confirmed.Visibility = Visibility.Visible; };
            room.Checked += (s, e) => confirmed.Visibility = Visibility.Collapsed;

            var licenceChecked = new CheckBox
            {
                Content = "Jag har kontrollerat att kunden har uppvisat giltigt körkort",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 3, 0, 15),
                Visibility = containsSnowmobile ? Visibility.Visible : Visibility.Collapsed
            };
            wrapper.Children.Add(licenceChecked);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var cancel = CreateButton("Avbryt", false);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += (s, e) => { dialog.DialogResult = false; dialog.Close(); };
            var save = CreateButton("Bekräfta utlämning", true);
            save.Click += (s, e) =>
            {
                if (direct.IsChecked == true && confirmed.IsChecked != true)
                {
                    MessageBox.Show(dialog,
                        "Bekräfta först att betalningen faktiskt genomförts i det externa kassasystemet.",
                        "Betalning saknas", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (containsSnowmobile && licenceChecked.IsChecked != true)
                {
                    MessageBox.Show(dialog,
                        "Kontrollera kundens körkort innan du kan lämna ut en skoter.",
                        "Körkort krävs", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                dialog.DialogResult = true;
                dialog.Close();
            };
            actions.Children.Add(cancel);
            actions.Children.Add(save);
            wrapper.Children.Add(actions);
            dialog.Content = wrapper;
            return dialog.ShowDialog() == true
                ? (direct.IsChecked == true ? RentalService.DirectPayment : RentalService.ChargeToRoom,
                    direct.IsChecked == true && confirmed.IsChecked == true,
                    containsSnowmobile && licenceChecked.IsChecked == true)
                : null;
        }

        private async Task HandOutAsync()
        {
            if (busy || rentalStatus != "Reserverad") return;
            DateTime today = DateTime.Today;
            if (today < rentalStartDate || today >= rentalEndDate)
            {
                MessageBox.Show(today < rentalStartDate
                    ? $"Uthyrningen börjar {rentalStartDate:yyyy-MM-dd}. Utlämning kan inte göras före startdatum."
                    : $"Hyresperioden slutade {rentalEndDate:yyyy-MM-dd}. Kontrollera reservationen innan utlämning.",
                    "Utlämning spärrad", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            // Liten fråga; samma funktion gäller oavsett om uthyrningen har 1 eller flera skotrar.
            bool containsSnowmobile;
            try
            {
                // Kontrollen görs av servicen (vyn känner inte till databasen).
                containsSnowmobile = await rentalDetailsService.ContainsSnowmobileAsync(rentalId);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kunde inte kontrollera utrustningstyp: " + ex.Message,
                    "Utlämning stoppad", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var paymentChoice = ShowPaymentDialog(containsSnowmobile);
            if (paymentChoice == null) return;
            string paymentMethod = paymentChoice.Value.Method;
            bool directConfirmed = paymentChoice.Value.DirectConfirmed;

            busy = true;
            UpdateButtons();
            bool succeeded = false;
            try
            {
                bool ok = await service.HandOutAsync(rentalId, paymentMethod, directConfirmed,
                    paymentChoice.Value.LicenceChecked);
                if (!ok) throw new InvalidOperationException("Kunde inte lämna ut. Kontrollera status.");
                succeeded = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Utlämning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                busy = false;
            }

            if (succeeded)
            {
                // Spara i SQL Server innan vi navigerar. Ingen navigering vid fel.
                RentalChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show($"Utrustningen är utlämnad. Betalningssätt: {paymentMethod}.\n" +
                    (paymentMethod == RentalService.DirectPayment ? "Betalning registrerad som betald." : "Kostnaden registrerad som obetald på boendebokningen.") +
                    "\nUthyrningen finns nu under Aktiva uthyrningar.",
                    "Utlämning registrerad", MessageBoxButton.OK, MessageBoxImage.Information);
                HandOutCompleted?.Invoke(this, EventArgs.Empty);
                return;
            }

            await RefreshAsync();
        }

        private async Task ReturnSelectedAsync()
        {
            if (busy || itemsGrid.SelectedItem is not ItemRow item || item.Status != "Uthyrd") return;
            bool damaged = damagedBox.IsChecked == true;
            string notes = damageNotes.Text.Trim();
            if (damaged && string.IsNullOrWhiteSpace(notes))
            {
                MessageBox.Show("Ange skadeanmärkning innan du fortsätter.", "Skidshop", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string prompt = $"Bekräfta återlämning av {item.ItemNumber}?" +
                            (damaged ? "\n\nExemplaret kommer att spärras som Trasig." : "");
            if (MessageBox.Show(prompt, "Bekräfta återlämning", MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            busy = true;
            UpdateButtons();
            try
            {
                bool ok = await service.ReturnItemAsync(rentalId, item.RentalItemId, damaged, notes);
                if (!ok) throw new InvalidOperationException("Exemplaret kunde inte återlämnas. Kontrollera status.");
                // Uppdatera innehållet efter sparning och visa ett verkligt kvitto för personalen.
                busy = false;
                await RefreshAsync();
                string resultText = damaged
                    ? $"Återlämningen av {item.ItemNumber} har registrerats.\n\nExemplaret är markerat som Trasig och kan inte hyras ut."
                    : $"Återlämningen av {item.ItemNumber} har registrerats.\n\nExemplaret är nu Tillgänglig.";
                bool fullyReturned = rentalStatus == "Återlämnad";
                if (fullyReturned)
                    resultText += "\n\nAlla exemplar är återlämnade. Uthyrningen är avslutad.";
                resultText += fullyReturned
                    ? "\n\nKlicka OK för att återgå till uthyrningslistan."
                    : "\n\nDu kan fortsätta återlämna övriga exemplar.";
                MessageBox.Show(resultText, "Återlämning registrerad", MessageBoxButton.OK, MessageBoxImage.Information);
                RentalChanged?.Invoke(this, EventArgs.Empty);
                if (fullyReturned)
                    CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Återlämning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { busy = false; UpdateButtons(); }
        }

        private async Task CancelSelectedReservationItemAsync()
        {
            if (busy || rentalStatus != "Reserverad" || itemsGrid.SelectedItem is not ItemRow item || item.Status != "Reserverad")
                return;

            var answer = MessageBox.Show(
                $"Avboka {item.ItemNumber} – {item.Category} från uthyrning {rentalNumber}?\n\n" +
                "Det kvarvarande uthyrningspriset räknas om.\n" +
                "Boendebokningen påverkas inte.\n\nVill du fortsätta?",
                "Avboka exemplar", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                busy = true;
                UpdateButtons();
                bool success = await service.CancelReservedItemAsync(rentalId, item.RentalItemId);
                if (!success) throw new InvalidOperationException("Exemplaret kunde inte avbokas. Kontrollera att reservationen fortfarande är aktiv.");
                busy = false;
                await RefreshAsync();
                RentalChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show($"{item.ItemNumber} är avbokat.\n\nBoendebokningen är oförändrad.",
                    "Avbokning registrerad", MessageBoxButton.OK, MessageBoxImage.Information);
                if (rentalStatus == "Avbokad") CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Avbokning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { busy = false; UpdateButtons(); }
        }

        private async Task CancelEntireReservationAsync()
        {
            if (busy || rentalStatus != "Reserverad") return;
            int count = allItems.Count(i => i.Status == "Reserverad");
            if (count == 0) return;

            var answer = MessageBox.Show(
                $"Avboka hela uthyrningen {rentalNumber}?\n\n" +
                $"{count} reserverade exemplar avbokas.\n" +
                "Boendebokningen påverkas inte.\n\nVill du fortsätta?",
                "Avboka reservation", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            try
            {
                busy = true;
                UpdateButtons();
                bool success = await service.CancelReservedRentalAsync(rentalId);
                if (!success) throw new InvalidOperationException("Reservationen kunde inte avbokas. Kontrollera status.");
                busy = false;
                await RefreshAsync();
                RentalChanged?.Invoke(this, EventArgs.Empty);
                MessageBox.Show("Uthyrningsreservationen är avbokad.\n\nBoendebokningen är oförändrad.",
                    "Avbokning registrerad", MessageBoxButton.OK, MessageBoxImage.Information);
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Avbokning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { busy = false; UpdateButtons(); }
        }

        private void UpdateButtons()
        {
            bool hasReservedItems = allItems.Any(i => i.Status == "Reserverad");
            handoutPanel.Visibility = rentalStatus == "Reserverad" && hasReservedItems ? Visibility.Visible : Visibility.Collapsed;
            cancellationPanel.Visibility = rentalStatus == "Reserverad" && hasReservedItems ? Visibility.Visible : Visibility.Collapsed;
            cancelItemButton.IsEnabled = !busy && rentalStatus == "Reserverad" &&
                itemsGrid.SelectedItem is ItemRow selected && selected.Status == "Reserverad";
            cancelRentalButton.IsEnabled = !busy && rentalStatus == "Reserverad" && hasReservedItems;
            if (itemsGrid.SelectedItem is ItemRow selectedForCancellation &&
                selectedForCancellation.Status == "Reserverad")
            {
                cancellationSelectionHint.Text = $"✓ Markerad: {selectedForCancellation.ItemNumber} – {selectedForCancellation.Category}";
                cancelItemButton.Content = $"Avboka {selectedForCancellation.ItemNumber}";
            }
            else
            {
                cancellationSelectionHint.Text = "Ingen artikel markerad";
                cancelItemButton.Content = "Avboka markerat exemplar";
            }
            DateTime today = DateTime.Today;
            bool withinRentalPeriod = rentalStartDate <= today && today < rentalEndDate;
            handOutButton.IsEnabled = !busy && rentalStatus == "Reserverad" && hasReservedItems && withinRentalPeriod;
            handoutDateHint.Text = rentalStartDate > today
                ? $"Reserverad för {rentalStartDate:dd MMMM yyyy}. Utlämning öppnas på startdagen."
                : today >= rentalEndDate
                    ? "Hyresperioden har passerat. Kontrollera datumen innan utlämning."
                    : "Hyresperioden har börjat. Utlämning är möjlig.";
            handoutDateHint.Visibility = rentalStatus == "Reserverad" ? Visibility.Visible : Visibility.Collapsed;
            var row = itemsGrid.SelectedItem as ItemRow;
            bool canReturn = !busy && rentalStatus == "Uthyrd" && row?.Status == "Uthyrd";
            returnButton.IsEnabled = canReturn && (damagedBox.IsChecked != true || !string.IsNullOrWhiteSpace(damageNotes.Text));
            damagedBox.IsEnabled = canReturn;
            damageNotes.IsEnabled = canReturn && damagedBox.IsChecked == true;
            selectedValue.Text = row == null ? "Välj ett exemplar" : $"{row.Category}  ·  {row.DisplayEquipmentDetail}  ({row.ItemNumber})";
            instructions.Text = row == null
                ? "Välj ett utlämnat exemplar i listan för att registrera återlämning."
                : row.Status == "Avbokad"
                    ? "Detta exemplar är avbokat."
                    : row.Status == "Återlämnad"
                    ? "Detta exemplar är redan återlämnat."
                    : row.Status == "Reserverad"
                        ? "Exemplaret är reserverat. Lämna först ut hela uthyrningen."
                        : "Kontrollera exemplaret och bekräfta återlämning.";
            // Återlämningsformuläret visas först när något faktiskt har lämnats ut.
            // Reserverad utrustning får en renare sida utan skadefält och inaktiv knapp.
            returnPanel.Visibility = rentalStatus == "Uthyrd" && allItems.Any(i => i.Status == "Uthyrd")
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private static Border Stat(string title, TextBlock value, Thickness margin)
        {
            var content = new StackPanel();
            content.Children.Add(Label(title));
            value.FontSize = 16;
            value.FontWeight = FontWeights.SemiBold;
            value.Foreground = Ink;
            value.TextTrimming = TextTrimming.CharacterEllipsis;
            value.ToolTip = value.Text;
            content.Children.Add(value);
            return new Border
            {
                Child = content,
                Background = Brushes.White,
                BorderBrush = Line,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(13, 9, 13, 9),
                Margin = margin
            };
        }

        private static Border Card() => new Border
        {
            Child = new StackPanel(),
            Background = Brushes.White,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(18, 17, 18, 18)
        };

        private static TextBlock Title(string value) => new TextBlock
        {
            Text = value,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = Ink,
            Margin = new Thickness(0, 0, 0, 7)
        };
        private static TextBlock Label(string value) => new TextBlock
        {
            Text = value,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            Margin = new Thickness(0, 0, 0, 6)
        };
        private static TextBlock Info(string text, double top = 0) => new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, top, 0, 0)
        };
        private static void SetupInput(TextBox box)
        {
            box.Height = 38;
            box.FontSize = 12;
            box.Padding = new Thickness(10, 9, 10, 7);
            box.BorderBrush = Line;
        }
        private static Button CreateButton(string title, bool primary)
        {
            var button = new Button { Content = title };
            StyleButton(button, primary);
            return button;
        }
        private static void StyleButton(Button button, bool primary)
        {
            button.Height = 39;
            button.Padding = new Thickness(14, 8, 14, 8);
            button.FontSize = 12;
            button.FontWeight = FontWeights.SemiBold;
            button.BorderBrush = Line;
            button.BorderThickness = new Thickness(primary ? 0 : 1);
            button.Background = primary ? Navy : Brushes.White;
            button.Foreground = primary ? Brushes.White : Navy;
            button.Cursor = Cursors.Hand;
        }
        private static Brush BrushFrom(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        private sealed class ItemRow
        {
            public int RentalItemId { get; set; }
            public string ItemNumber { get; set; } = "";
            public string Category { get; set; } = "";
            public string Size { get; set; } = "";
            public string Brand { get; set; } = "";
            public string Model { get; set; } = "";
            public string DisplaySize => string.IsNullOrWhiteSpace(Size) ? "Ej angiven" : Size;
            public string SizeLabel => Category.Equals("Skoter", StringComparison.OrdinalIgnoreCase)
                ? "Modell: " + (string.IsNullOrWhiteSpace((Brand + " " + Model).Trim()) ? "Ej angiven" : (Brand + " " + Model).Trim())
                : "Storlek: " + DisplaySize;
            public string DisplayEquipmentDetail => Category.Equals("Skoter", StringComparison.OrdinalIgnoreCase)
                ? (string.IsNullOrWhiteSpace((Brand + " " + Model).Trim()) ? "Skoter" : (Brand + " " + Model).Trim())
                : DisplaySize;
            public DateTime PickupDate { get; set; }
            public string Status { get; set; } = "";
            public DateTime? HandedOutAt { get; set; }
            public DateTime? ReturnedAt { get; set; }
            public bool IsDamaged { get; set; }
            public string DisplayStatus => IsDamaged ? "Återlämnad · skadad"
                : Status == "Avbokad" ? "Avbokad" :
                  Status == "Reserverad" && PickupDate.Date > DateTime.Today ? "Väntar på utlämning" : Status;
            public string HandedOut => HandedOutAt?.ToString("yyyy-MM-dd HH:mm") ?? "–";
            public string HandedOutLabel => HandedOutAt.HasValue ? "Utlämnad: " + HandedOutAt.Value.ToString("dd MMM HH:mm") : "Inte utlämnad";
            public string Returned => ReturnedAt?.ToString("yyyy-MM-dd HH:mm") ?? "–";
            public string ReturnedLabel => ReturnedAt.HasValue ? "Åter: " + ReturnedAt.Value.ToString("dd MMM HH:mm") : "Inte återlämnad";
        }
    }
}