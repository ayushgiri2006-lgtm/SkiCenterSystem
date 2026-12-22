using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.SqlClient;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // PB19 Prislistor + PB08 Prishistorik: visa, ändra och spara priser, ny säsong.
    public sealed class PrislistorView : UserControl
    {
        private readonly AdminPriceService priceService = new AdminPriceService();
        private readonly ContentControl body = new ContentControl();
        private readonly Border banner;
        private readonly TextBlock bannerText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
        private readonly DispatcherTimer bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        private static readonly decimal[] VatRates = AdminPriceService.AllowedVatRates.ToArray();

        public PrislistorView(UserRole role)
        {
            Background = AdminUi.Background;

            // Meddelanderuta överst (grön = sparat, röd = fel).
            banner = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 14),
                Visibility = Visibility.Collapsed,
                Child = bannerText
            };
            bannerTimer.Tick += (s, e) => { bannerTimer.Stop(); banner.Visibility = Visibility.Collapsed; };

            var root = new Grid { Margin = new Thickness(28, 20, 28, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.Children.Add(banner);
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            Content = root;
            Unloaded += (s, e) => bannerTimer.Stop();

            if (role != UserRole.Administrator)
            {
                body.Content = AdminUi.Note("Endast Administratör har behörighet till Prislistor.",
                    AdminUi.DangerBg, AdminUi.Danger);
                return;
            }

            ShowPrices();
        }

        private Window? OwnerWindow => Window.GetWindow(this);

        // ===== MEDDELANDEN =====

        private void ShowSuccess(string message)
        {
            banner.Background = AdminUi.SuccessBg;
            bannerText.Foreground = AdminUi.Success;
            bannerText.Text = "✓  " + message;
            banner.Visibility = Visibility.Visible;
            bannerTimer.Stop();
            bannerTimer.Start();
        }

        private void ShowError(string message)
        {
            bannerTimer.Stop();
            banner.Background = AdminUi.DangerBg;
            bannerText.Foreground = AdminUi.Danger;
            bannerText.Text = "!  " + message;
            banner.Visibility = Visibility.Visible;
        }

        private void ShowLoadError(string what, Exception ex)
        {
            if (ex is SqlException sql && sql.Number == 208)
            {
                ShowError($"{what} kunde inte läsas: en tabell saknas i databasen. " +
                          "Kör Update-Database i Package Manager Console och starta om programmet.");
                return;
            }
            ShowError($"{what} kunde inte läsas. Kontrollera databasanslutningen. ({ex.Message})");
        }

        // ===== SIDAN =====

        private void ShowPrices()
        {
            var page = new StackPanel();
            page.Children.Add(AdminUi.PageHeader("Prislistor",
                "Visa och ändra priser, skapa nästa säsong och följ prishistoriken",
                "PB19 · PB08"));

            page.Children.Add(AdminUi.Note(
                "Bokningar, uthyrningar och kursanmälningar sparar sitt pris när de skapas. " +
                "Ändringar här gäller bara nya bokningar – befintliga bokningar behåller sitt ursprungliga pris."));

            List<AdminPriceService.PriceListRow> lists = new();
            List<AdminPriceService.PriceRow> loadedPrices = new();
            bool suppressFilterReload = false;
            var listsCount = new TextBlock { Text = "Laddar…" };
            var pricesCount = new TextBlock { Text = "Laddar…" };
            Button? changeButton = null, historyButton = null, togglePriceButton = null;

            // ---- Prislistor ----
            var listsTable = AdminUi.Table();
            AdminUi.AddColumn(listsTable, "PRISLISTA", nameof(AdminPriceService.PriceListRow.Name), 1.4, true);
            AdminUi.AddColumn(listsTable, "PERIOD", nameof(AdminPriceService.PriceListRow.PeriodText), 190);
            AdminUi.AddColumn(listsTable, "PRISPOSTER", nameof(AdminPriceService.PriceListRow.PriceCount), 95);
            AdminUi.AddColumn(listsTable, "STATUS", nameof(AdminPriceService.PriceListRow.StatusText), 80);
            AdminUi.AddColumn(listsTable, "BESKRIVNING", nameof(AdminPriceService.PriceListRow.Description), 1.6, true);

            // ---- Priser ----
            var listFilter = AdminUi.Combo(new[] { "Alla prislistor" });
            var serviceFilter = AdminUi.Combo(new[] { AdminPriceService.AllServices });
            var search = AdminUi.SearchBox("Sök på artikel, produktkod, period eller vecka");
            var onlyCurrent = new CheckBox
            {
                Content = "Endast gällande och kommande",
                IsChecked = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                Foreground = AdminUi.Text
            };

            var filters = new Grid();
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filters.Children.Add(listFilter);
            Grid.SetColumn(serviceFilter, 2); filters.Children.Add(serviceFilter);
            Grid.SetColumn(search, 4); filters.Children.Add(search);
            Grid.SetColumn(onlyCurrent, 5); filters.Children.Add(onlyCurrent);

            var priceTable = AdminUi.Table();
            AdminUi.AddColumn(priceTable, "TJÄNST", nameof(AdminPriceService.PriceRow.ServiceText), 90);
            AdminUi.AddColumn(priceTable, "ARTIKEL", nameof(AdminPriceService.PriceRow.Article), 1.3, true);
            AdminUi.AddColumn(priceTable, "PERIOD", nameof(AdminPriceService.PriceRow.PeriodDetail), 130);
            AdminUi.AddColumn(priceTable, "PRIS", nameof(AdminPriceService.PriceRow.AmountText), 105);
            AdminUi.AddColumn(priceTable, "MOMS", nameof(AdminPriceService.PriceRow.VatText), 60);
            AdminUi.AddColumn(priceTable, "GILTIG", nameof(AdminPriceService.PriceRow.ValidText), 180);
            AdminUi.AddColumn(priceTable, "STATUS", nameof(AdminPriceService.PriceRow.StatusText), 90);
            AdminUi.AddColumn(priceTable, "PRISLISTA", nameof(AdminPriceService.PriceRow.PriceListName), 1, true);

            Button? editListButton = null;
            var listActions = new WrapPanel();
            listActions.Children.Add(AdminUi.PrimaryButton("+ Ny säsong", async (s, e) =>
            {
                if (await OpenNewSeasonDialogAsync(listsTable.SelectedItem as AdminPriceService.PriceListRow))
                    await ReloadListsAsync();
            }));
            editListButton = AdminUi.SecondaryButton("Ändra prislista", async (s, e) =>
            {
                if (listsTable.SelectedItem is AdminPriceService.PriceListRow row && await OpenEditPriceListDialogAsync(row))
                    await ReloadListsAsync();
            });
            listActions.Children.Add(editListButton);

            page.Children.Add(AdminUi.TableCard("Prislistor", listsCount, listActions, listsTable, 250));

            var priceActions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            changeButton = AdminUi.PrimaryButton("Ändra pris", async (s, e) => await ChangeSelectedAsync());
            historyButton = AdminUi.SecondaryButton("Prishistorik", async (s, e) =>
            {
                if (priceTable.SelectedItem is AdminPriceService.PriceRow row) await OpenPriceHistoryAsync(row);
            });
            var addButton = AdminUi.SecondaryButton("+ Ny prispost", async (s, e) =>
            {
                if (await OpenNewPriceDialogAsync(lists)) await ReloadPricesAsync();
            });
            togglePriceButton = AdminUi.DangerButton("Inaktivera", async (s, e) =>
            {
                if (priceTable.SelectedItem is AdminPriceService.PriceRow row && await TogglePriceAsync(row))
                    await ReloadPricesAsync();
            });
            priceActions.Children.Add(changeButton);
            priceActions.Children.Add(historyButton);
            priceActions.Children.Add(addButton);
            priceActions.Children.Add(togglePriceButton);

            var priceToolbar = new StackPanel();
            priceToolbar.Children.Add(filters);
            priceToolbar.Children.Add(priceActions);

            page.Children.Add(AdminUi.TableCard("Priser", pricesCount, priceToolbar, priceTable, 430));

            body.Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = page
            };

            void UpdateButtons()
            {
                var row = priceTable.SelectedItem as AdminPriceService.PriceRow;
                changeButton!.IsEnabled = row != null && row.IsActive;
                historyButton!.IsEnabled = row != null;
                togglePriceButton!.IsEnabled = row != null;
                togglePriceButton.Content = row != null && !row.IsActive ? "Aktivera" : "Inaktivera";
                editListButton!.IsEnabled = listsTable.SelectedItem != null;
            }

            void ApplySearch()
            {
                string term = search.Text.Trim();
                var rows = term.Length == 0
                    ? loadedPrices
                    : loadedPrices.Where(r =>
                        (r.Article + " " + r.ProductCode + " " + r.PeriodDetail + " " + r.ServiceText + " " +
                         r.PriceListName + " " + r.AmountText).Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
                priceTable.ItemsSource = rows;
                pricesCount.Text = $"{rows.Count} prisposter" + (term.Length > 0 ? $" av {loadedPrices.Count}" : "");
                UpdateButtons();
            }

            async Task ReloadListsAsync()
            {
                try
                {
                    int? selectedFilterId = listFilter.SelectedIndex > 0 && listFilter.SelectedIndex - 1 < lists.Count
                        ? lists[listFilter.SelectedIndex - 1].PriceListId
                        : null;

                    lists = await priceService.GetPriceListsAsync();
                    listsTable.ItemsSource = lists;
                    listsCount.Text = $"{lists.Count} prislistor · {lists.Count(l => l.IsActive)} aktiva";

                    suppressFilterReload = true;
                    listFilter.Items.Clear();
                    listFilter.Items.Add("Alla prislistor");
                    foreach (var l in lists) listFilter.Items.Add(l.Display);
                    int idx = selectedFilterId.HasValue ? lists.FindIndex(l => l.PriceListId == selectedFilterId.Value) : -1;
                    listFilter.SelectedIndex = idx >= 0 ? idx + 1 : 0;

                    string? selectedService = serviceFilter.SelectedItem as string;
                    var services = await priceService.GetServiceTypesAsync();
                    serviceFilter.Items.Clear();
                    serviceFilter.Items.Add(AdminPriceService.AllServices);
                    foreach (string sType in services) serviceFilter.Items.Add(AdminPriceService.ServiceDisplayName(sType));
                    serviceFilter.Tag = services;
                    int sIdx = selectedService == null ? -1 : serviceFilter.Items.IndexOf(selectedService);
                    serviceFilter.SelectedIndex = sIdx >= 0 ? sIdx : 0;
                    suppressFilterReload = false;

                    await ReloadPricesAsync();
                }
                catch (Exception ex)
                {
                    suppressFilterReload = false;
                    listsCount.Text = "";
                    ShowLoadError("Prislistorna", ex);
                }
            }

            async Task ReloadPricesAsync()
            {
                int? selectedPriceId = (priceTable.SelectedItem as AdminPriceService.PriceRow)?.PriceId;
                pricesCount.Text = "Laddar…";
                try
                {
                    int? listId = listFilter.SelectedIndex > 0 && listFilter.SelectedIndex - 1 < lists.Count
                        ? lists[listFilter.SelectedIndex - 1].PriceListId
                        : null;
                    string? service = null;
                    if (serviceFilter.SelectedIndex > 0 && serviceFilter.Tag is List<string> codes &&
                        serviceFilter.SelectedIndex - 1 < codes.Count)
                        service = codes[serviceFilter.SelectedIndex - 1];

                    loadedPrices = await priceService.GetPricesAsync(listId, service, null, onlyCurrent.IsChecked == true);
                    ApplySearch();

                    if (selectedPriceId.HasValue)
                        priceTable.SelectedItem = (priceTable.ItemsSource as List<AdminPriceService.PriceRow>)?
                            .FirstOrDefault(r => r.PriceId == selectedPriceId.Value);
                }
                catch (Exception ex)
                {
                    pricesCount.Text = "";
                    ShowLoadError("Priserna", ex);
                }
            }

            async Task ChangeSelectedAsync()
            {
                if (priceTable.SelectedItem is not AdminPriceService.PriceRow row) return;
                if (!row.IsActive)
                {
                    ShowError("Prisposten är inaktiv. Välj en aktiv prispost för att ändra priset.");
                    return;
                }
                if (await OpenChangePriceDialogAsync(row)) await ReloadPricesAsync();
            }

            listFilter.SelectionChanged += async (s, e) => { if (!suppressFilterReload) await ReloadPricesAsync(); };
            serviceFilter.SelectionChanged += async (s, e) => { if (!suppressFilterReload) await ReloadPricesAsync(); };
            onlyCurrent.Checked += async (s, e) => await ReloadPricesAsync();
            onlyCurrent.Unchecked += async (s, e) => await ReloadPricesAsync();
            search.TextChanged += (s, e) => ApplySearch();
            priceTable.SelectionChanged += (s, e) => UpdateButtons();
            listsTable.SelectionChanged += (s, e) => UpdateButtons();
            priceTable.MouseDoubleClick += async (s, e) => await ChangeSelectedAsync();
            UpdateButtons();
            _ = ReloadListsAsync();
        }

        private async Task<bool> OpenChangePriceDialogAsync(AdminPriceService.PriceRow row)
        {
            int frozen = 0;
            try { frozen = await priceService.CountFrozenBookingLinesAsync(row.PriceId); }
            catch { /* endast information */ }

            DateTime defaultDate = DateTime.Today < row.ValidFrom.Date ? row.ValidFrom.Date
                : DateTime.Today > row.ValidTo.Date ? row.ValidTo.Date
                : DateTime.Today;

            var d = new AdminFormDialog(OwnerWindow, "Ändra pris",
                $"{row.ServiceText} · {row.Article}" + (row.PeriodDetail.Length > 0 ? $" · {row.PeriodDetail}" : ""),
                "Spara pris");
            d.AddText("Nuvarande pris", $"{row.AmountText} (moms {row.VatText})", readOnly: true);
            d.AddText("Prispostens giltighet", row.ValidText, readOnly: true);
            var amount = d.AddText("Nytt pris (kr inkl. moms)", row.Amount.ToString("0.##", AdminUi.Sv));
            int vatIndex = Array.IndexOf(VatRates, row.VatRate);
            var vat = d.AddCombo("Momssats", VatRates.Select(v => v.ToString("0.##", AdminUi.Sv) + " %"),
                vatIndex >= 0 ? vatIndex : 0);
            var from = d.AddDate("Gäller från", defaultDate,
                "Väljer du ett datum efter startdatumet sparas det gamla priset som historik och ett nytt pris skapas från datumet.");

            d.AddNote(frozen > 0
                ? $"{frozen} befintliga bokningsrader i perioden har redan ett sparat pris och påverkas inte."
                : "Inga befintliga bokningar påverkas. Priser sparas på varje bokning när den skapas.");
            if (row.ServiceType == "Equipment")
                d.AddNote("Tips: välj ett datum mellan säsonger. En uthyrning som sträcker sig över datumet för en prisändring kan inte prissättas automatiskt.",
                    AdminUi.WarningBg, AdminUi.Warning);

            decimal newAmount = 0m;
            d.Validate = () =>
            {
                if (!AdminUi.TryParseDecimal(amount.Text, out newAmount))
                    return "Ange priset som ett tal, t.ex. 1250 eller 1250,50.";
                if (from.SelectedDate == null)
                    return "Välj från vilket datum priset ska gälla.";
                if (from.SelectedDate.Value.Date > row.ValidTo.Date)
                    return $"Datumet måste vara senast {row.ValidTo:yyyy-MM-dd}. Använd Ny säsong för senare perioder.";
                return null;
            };
            d.ConfirmText = () =>
            {
                DateTime date = from.SelectedDate!.Value.Date;
                string newText = newAmount.ToString("N2", AdminUi.Sv) + " kr";
                string vatText = VatRates[Math.Max(0, vat.SelectedIndex)].ToString("0.##", AdminUi.Sv) + " %";
                return date > row.ValidFrom.Date
                    ? $"Nytt pris: {newText} (moms {vatText}) från {date:yyyy-MM-dd}.\n\n" +
                      $"Nuvarande pris {row.AmountText} gäller t.o.m. {date.AddDays(-1):yyyy-MM-dd} och sparas i prishistoriken.\n\nSpara ändringen?"
                    : $"Priset rättas till {newText} (moms {vatText}) för hela perioden {row.ValidText}.\n\n" +
                      "Befintliga bokningar påverkas inte. Spara ändringen?";
            };

            string resultMessage = "";
            d.SaveAsync = async () =>
            {
                var result = await priceService.ChangePriceAsync(row.PriceId, newAmount,
                    VatRates[Math.Max(0, vat.SelectedIndex)], from.SelectedDate!.Value);
                resultMessage = result.Message;
            };

            if (d.ShowDialog() == true)
            {
                ShowSuccess(resultMessage);
                return true;
            }
            return false;
        }

        private async Task OpenPriceHistoryAsync(AdminPriceService.PriceRow row)
        {
            List<AdminPriceService.PriceRow> history;
            int frozen;
            try
            {
                history = await priceService.GetPriceHistoryAsync(row.PriceId);
                frozen = await priceService.CountFrozenBookingLinesAsync(row.PriceId);
            }
            catch (Exception ex)
            {
                ShowLoadError("Prishistoriken", ex);
                return;
            }

            var d = new AdminFormDialog(OwnerWindow, "Prishistorik",
                $"{row.ServiceText} · {row.Article}" + (row.PeriodDetail.Length > 0 ? $" · {row.PeriodDetail}" : ""),
                "Stäng", 720);
            d.UseAsInfo();

            var table = AdminUi.Table();
            table.Height = Math.Min(60 + history.Count * 42, 340);
            AdminUi.AddColumn(table, "GILTIG", nameof(AdminPriceService.PriceRow.ValidText), 180);
            AdminUi.AddColumn(table, "PRIS", nameof(AdminPriceService.PriceRow.AmountText), 110);
            AdminUi.AddColumn(table, "MOMS", nameof(AdminPriceService.PriceRow.VatText), 60);
            AdminUi.AddColumn(table, "STATUS", nameof(AdminPriceService.PriceRow.StatusText), 90);
            AdminUi.AddColumn(table, "PRISLISTA", nameof(AdminPriceService.PriceRow.PriceListName), 1, true);
            table.ItemsSource = history;
            d.AddContent(table);
            d.AddNote($"{history.Count} versioner. Bokningar sparar priset vid bokningstillfället, så gamla bokningar " +
                      $"behåller sitt ursprungliga pris (PB08). {frozen} bokningsrader finns inom den valda versionens period.");

            d.ShowDialog();
        }

        private async Task<bool> TogglePriceAsync(AdminPriceService.PriceRow row)
        {
            bool activate = !row.IsActive;
            string question = activate
                ? $"Aktivera prisposten {row.Article} ({row.ValidText})?"
                : $"Inaktivera prisposten {row.Article} ({row.ValidText})?\n\n" +
                  "Nya bokningar kan inte använda priset. Befintliga bokningar påverkas inte.";

            if (MessageBox.Show(OwnerWindow!, question, "Bekräfta ändring",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return false;

            try
            {
                await priceService.SetPriceActiveAsync(row.PriceId, activate);
                ShowSuccess($"Prisposten {(activate ? "aktiverades" : "inaktiverades")}.");
                return true;
            }
            catch (InvalidOperationException ex) { ShowError(ex.Message); }
            catch (Exception ex) { ShowError("Ändringen kunde inte sparas: " + ex.Message); }
            return false;
        }

        private async Task<bool> OpenNewSeasonDialogAsync(AdminPriceService.PriceListRow? preselected)
        {
            List<AdminPriceService.PriceListRow> lists;
            try { lists = await priceService.GetPriceListsAsync(); }
            catch (Exception ex) { ShowLoadError("Prislistorna", ex); return false; }

            if (lists.Count == 0)
            {
                ShowError("Det finns ingen prislista att utgå från.");
                return false;
            }

            int startIndex = preselected != null ? Math.Max(0, lists.FindIndex(l => l.PriceListId == preselected.PriceListId)) : 0;

            var d = new AdminFormDialog(OwnerWindow, "Ny säsong",
                "Kopierar de gällande priserna från en prislista till en ny prislista för nästa period.",
                "Skapa prislista", 500);
            var source = d.AddCombo("Utgå från prislista", lists.Select(l => l.Display), startIndex);
            var name = d.AddText("Namn på ny prislista");
            var fromDate = d.AddDate("Gäller från", DateTime.Today);
            var toDate = d.AddDate("Gäller till", DateTime.Today);
            var percent = d.AddText("Prisjustering (%)", "0", hint: "T.ex. 3 för +3 % eller -5 för −5 %. Nya priser avrundas till hela kronor.");
            var description = d.AddMultiline("Beskrivning (valfritt)");
            d.AddNote("Den gamla prislistan och alla bokningar lämnas oförändrade.");

            void Suggest()
            {
                if (source.SelectedIndex < 0) return;
                var src = lists[source.SelectedIndex];
                int years = Math.Max(1, src.ValidTo.Year - src.ValidFrom.Year + 1);
                DateTime f = src.ValidTo.Date.AddDays(1);
                DateTime t = src.ValidFrom.Date.AddYears(years).AddDays(-1);
                if (t < f) t = f.AddYears(1).AddDays(-1);
                fromDate.SelectedDate = f;
                toDate.SelectedDate = t;
                string from = src.ValidFrom.Year.ToString();
                name.Text = src.Name.Contains(from)
                    ? src.Name.Replace(from, f.Year.ToString())
                    : $"{src.Name} {f.Year}";
            }
            source.SelectionChanged += (s, e) => Suggest();
            Suggest();

            decimal pct = 0m;
            d.Validate = () =>
            {
                if (!AdminUi.TryParseDecimal(percent.Text, out pct)) return "Ange prisjusteringen som ett tal, t.ex. 0, 3 eller -5.";
                if (fromDate.SelectedDate == null || toDate.SelectedDate == null) return "Välj start- och slutdatum.";
                if (name.Text.Trim().Length < 3) return "Ange ett namn på den nya prislistan.";
                return null;
            };
            d.ConfirmText = () =>
            {
                var src = lists[source.SelectedIndex];
                return $"Skapa prislistan \"{name.Text.Trim()}\" ({fromDate.SelectedDate:yyyy-MM-dd} – {toDate.SelectedDate:yyyy-MM-dd})?\n\n" +
                       $"Gällande priser kopieras från \"{src.Name}\" med justering {pct.ToString("0.##", AdminUi.Sv)} %.";
            };

            int copied = 0;
            d.SaveAsync = async () =>
            {
                var result = await priceService.CreateSeasonFromAsync(lists[source.SelectedIndex].PriceListId,
                    name.Text, fromDate.SelectedDate!.Value, toDate.SelectedDate!.Value, pct, description.Text);
                copied = result.CopiedPrices;
            };

            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Prislistan \"{name.Text.Trim()}\" skapades med {copied} priser.");
                return true;
            }
            return false;
        }

        private async Task<bool> OpenEditPriceListDialogAsync(AdminPriceService.PriceListRow row)
        {
            await Task.Yield();
            var d = new AdminFormDialog(OwnerWindow, "Ändra prislista", row.Name);
            d.AddText("Namn", row.Name, readOnly: true, hint: "Namnet är låst eftersom systemets startdata hittar prislistorna på namn.");
            d.AddText("Period", row.PeriodText, readOnly: true);
            var description = d.AddMultiline("Beskrivning", row.Description);
            var active = d.AddCheck("Prislistan är aktiv", row.IsActive,
                "En inaktiv prislista används inte när Skidshop och Skidskola hämtar priser.");

            d.ConfirmText = () => active.IsChecked != true && row.IsActive
                ? $"Inaktivera \"{row.Name}\"?\n\nSkidshop och Skidskola kan då inte hämta priser från listan för nya bokningar."
                : $"Spara ändringarna för \"{row.Name}\"?";
            d.SaveAsync = () => priceService.UpdatePriceListAsync(row.PriceListId, description.Text, active.IsChecked == true);

            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Prislistan \"{row.Name}\" sparades.");
                return true;
            }
            return false;
        }

        private async Task<bool> OpenNewPriceDialogAsync(List<AdminPriceService.PriceListRow> lists)
        {
            if (lists.Count == 0)
            {
                ShowError("Skapa eller ladda en prislista först.");
                return false;
            }

            List<string> services;
            try { services = await priceService.GetServiceTypesAsync(); }
            catch (Exception ex) { ShowLoadError("Tjänsterna", ex); return false; }

            var d = new AdminFormDialog(OwnerWindow, "Ny prispost",
                "För nya tjänster eller artiklar. Bokningsfunktioner hämtar priset via tjänstetyp och produktkod.",
                "Spara prispost", 500);
            var list = d.AddCombo("Prislista", lists.Select(l => l.Display), 0);
            var service = d.AddCombo("Tjänstetyp", services, 0,
                "Välj en befintlig typ eller skriv en ny, t.ex. GuidedTour. Accommodation = Boende, Equipment = Skidshop, SkiSchool = Skidskola.");
            service.IsEditable = true;
            var code = d.AddText("Produktkod", "", hint: "Unik kod för artikeln, t.ex. GUIDED_TOUR_HALFDAY.");
            var period = d.AddText("Bokningsperiod (valfritt)", "", hint: "T.ex. Vecka, MonFri eller 3 dagar.");
            var unit = d.AddText("Prisenhet", "Styck", hint: "T.ex. Styck, PersonPerCourse eller RentalPeriod.");
            var days = d.AddText("Antal dagar (valfritt)", "");
            var amount = d.AddText("Pris (kr inkl. moms)", "");
            var vat = d.AddCombo("Momssats", VatRates.Select(v => v.ToString("0.##", AdminUi.Sv) + " %"), 0);
            var from = d.AddDate("Gäller från", lists[0].ValidFrom);
            var to = d.AddDate("Gäller till", lists[0].ValidTo);
            list.SelectionChanged += (s, e) =>
            {
                if (list.SelectedIndex < 0) return;
                from.SelectedDate = lists[list.SelectedIndex].ValidFrom;
                to.SelectedDate = lists[list.SelectedIndex].ValidTo;
            };

            decimal price = 0m;
            int? rentalDays = null;
            d.Validate = () =>
            {
                if ((service.Text ?? "").Trim().Length == 0) return "Ange tjänstetyp.";
                if (code.Text.Trim().Length == 0) return "Ange produktkod.";
                if (!AdminUi.TryParseDecimal(amount.Text, out price)) return "Ange priset som ett tal.";
                rentalDays = null;
                if (days.Text.Trim().Length > 0)
                {
                    if (!int.TryParse(days.Text.Trim(), out int dd) || dd <= 0) return "Antal dagar måste vara ett heltal större än 0.";
                    rentalDays = dd;
                }
                if (from.SelectedDate == null || to.SelectedDate == null) return "Välj start- och slutdatum.";
                return null;
            };
            d.ConfirmText = () =>
                $"Lägg till prisposten {code.Text.Trim().ToUpperInvariant()} ({service.Text.Trim()}) " +
                $"för {price.ToString("N2", AdminUi.Sv)} kr i \"{lists[list.SelectedIndex].Name}\"?";
            d.SaveAsync = () => priceService.AddPriceAsync(new AdminPriceService.NewPriceInput
            {
                PriceListId = lists[list.SelectedIndex].PriceListId,
                ServiceType = service.Text.Trim(),
                ProductCode = code.Text,
                BookingPeriod = period.Text,
                PriceUnit = unit.Text,
                RentalDays = rentalDays,
                Amount = price,
                VatRate = VatRates[Math.Max(0, vat.SelectedIndex)],
                ValidFrom = from.SelectedDate!.Value,
                ValidTo = to.SelectedDate!.Value
            });

            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Prisposten {code.Text.Trim().ToUpperInvariant()} sparades.");
                return true;
            }
            return false;
        }
    }
}