using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    /// <summary>
    /// PB19 – Grunduppgifter: Administratören ändrar och sparar
    /// boendetyper, utrustningskategorier, konferenslokaler och instruktörer.
    /// </summary>
    public sealed class GrunduppgifterView : UserControl
    {
        private static readonly string[] Registers =
        {
           "Boendetyper", "Utrustningskategorier", "Instruktörer"
        };

        private readonly AdminMasterDataService registerService = new AdminMasterDataService();
        private readonly ContentControl body = new ContentControl();
        private readonly Border banner;
        private readonly TextBlock bannerText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
        private readonly DispatcherTimer bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };

        public GrunduppgifterView(UserRole role)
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
                body.Content = AdminUi.Note("Endast Administratör har behörighet till Grundregister.",
                    AdminUi.DangerBg, AdminUi.Danger);
                return;
            }

            ShowRegisters();
        }

        private Window? OwnerWindow => Window.GetWindow(this);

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

        // ===== SIDAN =====

        private void ShowRegisters()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            root.Children.Add(AdminUi.PageHeader("Grundregister",
                "Systemets grunduppgifter som används av Reception, Skidshop och Skidskola",
                "PB19"));

            var note = AdminUi.Note(
                "Namn och nummer är låsta eftersom bokningar och priser söker på dem. " +
                "Beskrivningar, kapacitet, status och kontaktuppgifter kan ändras.");
            Grid.SetRow(note, 1);
            root.Children.Add(note);

            // Variabler som knapparna använder (måste skapas först).
            var countLabel = new TextBlock { Text = "Laddar…" };
            var titleText = new TextBlock();
            List<AdminMasterDataService.RegisterRow> all = new();

            var registerCombo = AdminUi.Combo(Registers);
            registerCombo.Width = 240;
            var search = AdminUi.SearchBox("Sök i registret");

            var filterRow = new Grid();
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition());
            filterRow.Children.Add(registerCombo);
            Grid.SetColumn(search, 2);
            filterRow.Children.Add(search);

            var table = AdminUi.Table();
            AdminUi.AddColumn(table, "NAMN", nameof(AdminMasterDataService.RegisterRow.Name), 1.1, true);
            AdminUi.AddColumn(table, "DETALJER", nameof(AdminMasterDataService.RegisterRow.Detail), 1.1, true);
            AdminUi.AddColumn(table, "BESKRIVNING / KOMMENTAR", nameof(AdminMasterDataService.RegisterRow.Description), 1.8, true);
            AdminUi.AddColumn(table, "STATUS", nameof(AdminMasterDataService.RegisterRow.StatusText), 80);

            Button? editButton = null, addInstructorButton = null;
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            editButton = AdminUi.PrimaryButton("Ändra", async (s, e) => await EditSelectedAsync());
            addInstructorButton = AdminUi.SecondaryButton("+ Ny instruktör", async (s, e) =>
            {
                if (await OpenInstructorDialogAsync(null)) await ReloadAsync();
            });
            actions.Children.Add(editButton);
            actions.Children.Add(addInstructorButton);

            var toolbar = new StackPanel();
            toolbar.Children.Add(filterRow);
            toolbar.Children.Add(actions);

            var card = AdminUi.TableCard("Grundregister", countLabel, toolbar, table);
            Grid.SetRow(card, 2);
            root.Children.Add(card);
            body.Content = root;

            void UpdateButtons()
            {
                editButton!.IsEnabled = table.SelectedItem != null;
                addInstructorButton!.Visibility = registerCombo.SelectedIndex == 2
                    ? Visibility.Visible : Visibility.Collapsed;
            }

            void ApplySearch()
            {
                string term = search.Text.Trim();
                var rows = term.Length == 0 ? all : all.Where(r =>
                    (r.Name + " " + r.Detail + " " + r.Description)
                        .Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
                table.ItemsSource = rows;
                countLabel.Text = $"{rows.Count} poster · {all.Count(r => r.IsActive)} aktiva";
                UpdateButtons();
            }

            // Hämtar valt register från databasen.
            async Task ReloadAsync()
            {
                countLabel.Text = "Laddar…";
                try
                {
                    all = registerCombo.SelectedIndex switch
                    {
                        1 => await registerService.GetEquipmentTypesAsync(),
                       
                        2 => await registerService.GetInstructorsAsync(),
                        _ => await registerService.GetAccommodationTypesAsync()
                    };
                    ApplySearch();
                }
                catch (Exception ex)
                {
                    countLabel.Text = "";
                    ShowError("Registret kunde inte läsas. Kontrollera databasanslutningen. (" + ex.Message + ")");
                }
            }

            // Öppnar rätt dialog beroende på register.
            async Task EditSelectedAsync()
            {
                if (table.SelectedItem is not AdminMasterDataService.RegisterRow row) return;
                bool saved = row.Register switch
                {
                    "AccommodationType" => await OpenAccommodationTypeDialogAsync(row),
                    "EquipmentType" => await OpenEquipmentTypeDialogAsync(row),
                    "ConferenceRoom" => await OpenConferenceRoomDialogAsync(row),
                    "Instructor" => await OpenInstructorDialogAsync(row),
                    _ => false
                };
                if (saved) await ReloadAsync();
            }

            registerCombo.SelectionChanged += async (s, e) => { search.Text = ""; await ReloadAsync(); };
            search.TextChanged += (s, e) => ApplySearch();
            table.SelectionChanged += (s, e) => UpdateButtons();
            table.MouseDoubleClick += async (s, e) => await EditSelectedAsync();
            UpdateButtons();
            _ = ReloadAsync();
        }

        // ===== DIALOGER =====

        private async Task<bool> OpenAccommodationTypeDialogAsync(AdminMasterDataService.RegisterRow row)
        {
            await Task.Yield();
            var d = new AdminFormDialog(OwnerWindow, "Ändra boendetyp", row.Name);
            d.AddText("Namn", row.Name, readOnly: true, hint: "Namnet används av prislistan och kan inte ändras.");
            d.AddText("Boenden", row.Detail, readOnly: true);
            var description = d.AddMultiline("Beskrivning", row.Description);
            d.ConfirmText = () => $"Spara ändringarna för boendetypen {row.Name}?";
            d.SaveAsync = () => registerService.UpdateAccommodationTypeAsync(row.Id, description.Text);

            if (d.ShowDialog() == true) { ShowSuccess($"Boendetypen {row.Name} sparades."); return true; }
            return false;
        }

        private async Task<bool> OpenEquipmentTypeDialogAsync(AdminMasterDataService.RegisterRow row)
        {
            await Task.Yield();
            var d = new AdminFormDialog(OwnerWindow, "Ändra utrustningskategori", row.Name);
            d.AddText("Namn", row.Name, readOnly: true, hint: "Namnet används av Skidshop och kan inte ändras.");
            d.AddText("Artiklar", row.Detail, readOnly: true);
            var description = d.AddMultiline("Beskrivning", row.Description);
            var active = d.AddCheck("Kategorin är aktiv", row.IsActive,
                "En inaktiv kategori visas inte som valbar i Skidshop.");
            d.ConfirmText = () => active.IsChecked != true && row.IsActive
                ? $"Inaktivera kategorin {row.Name}?"
                : $"Spara ändringarna för {row.Name}?";
            d.SaveAsync = () => registerService.UpdateEquipmentTypeAsync(row.Id, description.Text, active.IsChecked == true);

            if (d.ShowDialog() == true) { ShowSuccess($"Kategorin {row.Name} sparades."); return true; }
            return false;
        }

        private async Task<bool> OpenConferenceRoomDialogAsync(AdminMasterDataService.RegisterRow row)
        {
            await Task.Yield();
            var statuses = AdminMasterDataService.ConferenceStatuses.ToList();
            if (row.Status.Length > 0 && !statuses.Contains(row.Status)) statuses.Insert(0, row.Status);

            var d = new AdminFormDialog(OwnerWindow, "Ändra konferenslokal", row.Name);
            d.AddText("Lokal", row.Name, readOnly: true);
            var capacity = d.AddText("Kapacitet (platser)", row.Capacity.ToString());
            var status = d.AddCombo("Status", statuses, Math.Max(0, statuses.IndexOf(row.Status)));
            var comment = d.AddMultiline("Kommentar", row.Description);
            var active = d.AddCheck("Lokalen är aktiv", row.IsActive);

            int cap = 0;
            d.Validate = () => int.TryParse(capacity.Text.Trim(), out cap) ? null : "Ange kapaciteten som ett heltal.";
            d.ConfirmText = () => $"Spara ändringarna för konferenslokal {row.Name}?";
            d.SaveAsync = () => registerService.UpdateConferenceRoomAsync(row.Id, cap,
                status.SelectedItem as string ?? "", comment.Text, active.IsChecked == true);

            if (d.ShowDialog() == true) { ShowSuccess($"Konferenslokal {row.Name} sparades."); return true; }
            return false;
        }

        private async Task<bool> OpenInstructorDialogAsync(AdminMasterDataService.RegisterRow? row)
        {
            await Task.Yield();
            bool isNew = row == null;
            var d = new AdminFormDialog(OwnerWindow,
                isNew ? "Ny instruktör" : "Ändra instruktör",
                isNew ? "Instruktören kan sedan väljas i Skidskolan." : row!.Name);
            var first = d.AddText("Förnamn", row?.FirstName ?? "");
            var last = d.AddText("Efternamn", row?.LastName ?? "");
            var phone = d.AddText("Telefon", row?.Phone ?? "");
            var email = d.AddText("E-post", row?.Email ?? "");
            var spec = d.AddText("Inriktning", row?.Specialization ?? "", hint: "T.ex. Alpint – alla nivåer.");
            var comment = d.AddMultiline("Kommentar", row?.Description ?? "");
            CheckBox? active = isNew ? null : d.AddCheck("Instruktören är aktiv", row!.IsActive);

            d.ConfirmText = () => isNew
                ? $"Lägga till instruktören {first.Text.Trim()} {last.Text.Trim()}?"
                : $"Spara ändringarna för {row!.Name}?";
            d.SaveAsync = async () => await registerService.SaveInstructorAsync(row?.Id, first.Text, last.Text,
                phone.Text, email.Text, spec.Text, comment.Text, active?.IsChecked ?? true);

            if (d.ShowDialog() == true)
            {
                ShowSuccess(isNew ? "Instruktören lades till." : "Instruktören sparades.");
                return true;
            }
            return false;
        }
    }
}