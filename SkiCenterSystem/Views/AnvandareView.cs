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
    // Komplettering: Användarhantering och Behörigheter (roller).
    public sealed class AnvandareView : UserControl
    {
        private readonly AdminUserService userService = new AdminUserService();
        private readonly ContentControl body = new ContentControl();
        private readonly Border banner;
        private readonly TextBlock bannerText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
        private readonly DispatcherTimer bannerTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
        private static readonly UserRole[] Roles = Enum.GetValues<UserRole>();

        public AnvandareView(UserRole role)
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
                body.Content = AdminUi.Note("Endast Administratör har behörighet till Användare.",
                    AdminUi.DangerBg, AdminUi.Danger);
                return;
            }

            ShowUsersPage();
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
                ShowError($"{what} kunde inte läsas: tabellen Users saknas i databasen. " +
                          "Kör Update-Database i Package Manager Console och starta om programmet.");
                return;
            }
            ShowError($"{what} kunde inte läsas. Kontrollera databasanslutningen. ({ex.Message})");
        }

        // ===== SIDAN =====

        private void ShowUsersPage()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });

            var header = AdminUi.PageHeader("Användare och behörigheter",
                "Skapa, ändra och inaktivera konton. Rollen styr vilka sidor kontot får öppna.",
                "ENDAST ADMINISTRATÖR");
            Grid.SetColumnSpan(header, 3);
            root.Children.Add(header);

            var countLabel = new TextBlock { Text = "Laddar…" };
            List<AdminUserService.UserRow> all = new();

            // Verktygsrad
            var search = AdminUi.SearchBox("Sök på användarnamn, namn eller e-post");
            var roleFilter = AdminUi.Combo(new[] { "Alla roller" }.Concat(Roles.Select(AdminUserService.RoleDisplayName)));
            var showInactive = new CheckBox
            {
                Content = "Visa inaktiva",
                IsChecked = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                Foreground = AdminUi.Text
            };

            var filterRow = new Grid();
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filterRow.Children.Add(search);
            Grid.SetColumn(roleFilter, 2); filterRow.Children.Add(roleFilter);
            Grid.SetColumn(showInactive, 3); filterRow.Children.Add(showInactive);

            var table = AdminUi.Table();
            AdminUi.AddColumn(table, "ANVÄNDARNAMN", nameof(AdminUserService.UserRow.Username), 130);
            AdminUi.AddColumn(table, "NAMN", nameof(AdminUserService.UserRow.FullName), 1.4, true);
            AdminUi.AddColumn(table, "ROLL", nameof(AdminUserService.UserRow.RoleText), 110);
            AdminUi.AddColumn(table, "E-POST", nameof(AdminUserService.UserRow.Email), 1, true);
            AdminUi.AddColumn(table, "STATUS", nameof(AdminUserService.UserRow.StatusText), 80);
            AdminUi.AddColumn(table, "SENAST INLOGGAD", nameof(AdminUserService.UserRow.LastLoginText), 130);

            Button? editButton = null, resetButton = null, toggleButton = null;
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            actions.Children.Add(AdminUi.PrimaryButton("+ Ny användare", async (s, e) =>
            {
                if (await OpenCreateUserDialogAsync()) await ReloadAsync();
            }));
            editButton = AdminUi.SecondaryButton("Ändra", async (s, e) => await EditSelectedAsync());
            resetButton = AdminUi.SecondaryButton("Återställ lösenord", async (s, e) =>
            {
                if (table.SelectedItem is AdminUserService.UserRow row && await OpenResetPasswordDialogAsync(row))
                    await ReloadAsync();
            });
            toggleButton = AdminUi.DangerButton("Inaktivera", async (s, e) =>
            {
                if (table.SelectedItem is AdminUserService.UserRow row && await ToggleUserAsync(row))
                    await ReloadAsync();
            });
            actions.Children.Add(editButton);
            actions.Children.Add(resetButton);
            actions.Children.Add(toggleButton);

            var toolbar = new StackPanel();
            toolbar.Children.Add(filterRow);
            toolbar.Children.Add(actions);

            var tableCard = AdminUi.TableCard("Användarkonton", countLabel, toolbar, table);
            tableCard.Margin = new Thickness(0);
            Grid.SetRow(tableCard, 1);
            root.Children.Add(tableCard);

            // Roller och behörigheter
            var rolesInfo = new StackPanel();
            rolesInfo.Children.Add(AdminUi.Label("Roller och behörigheter", 15, true));
            var rolesNote = AdminUi.Label("Varje konto har en roll. Rollen avgör vilka menyval som visas efter inloggning.", 11, false, AdminUi.Muted);
            rolesNote.Margin = new Thickness(0, 4, 0, 10);
            rolesInfo.Children.Add(rolesNote);
            foreach (UserRole r in Roles)
            {
                var item = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
                item.Children.Add(AdminUi.Label(AdminUserService.RoleDisplayName(r), 12.5, true, AdminUi.Navy));
                item.Children.Add(AdminUi.Label(AdminUserService.RoleDescription(r), 11.5, false, AdminUi.Muted));
                rolesInfo.Children.Add(item);
            }
            rolesInfo.Children.Add(AdminUi.Note(
                "Konton raderas aldrig. Inaktivera i stället, så att ändringshistoriken behåller vem som gjorde vad.",
                AdminUi.WarningBg, AdminUi.Warning));
            var rolesCard = AdminUi.Card(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = rolesInfo
            }, new Thickness(0));
            Grid.SetRow(rolesCard, 1);
            Grid.SetColumn(rolesCard, 2);
            root.Children.Add(rolesCard);

            body.Content = root;

            void UpdateButtons()
            {
                var row = table.SelectedItem as AdminUserService.UserRow;
                editButton!.IsEnabled = row != null;
                resetButton!.IsEnabled = row != null && row.IsActive;
                toggleButton!.IsEnabled = row != null;
                toggleButton.Content = row != null && !row.IsActive ? "Aktivera" : "Inaktivera";
            }

            void ApplyFilter()
            {
                string term = search.Text.Trim();
                int roleIndex = roleFilter.SelectedIndex;
                bool inactive = showInactive.IsChecked == true;
                var rows = all.Where(u =>
                        (inactive || u.IsActive) &&
                        (roleIndex <= 0 || u.Role == Roles[roleIndex - 1]) &&
                        (term.Length == 0 ||
                         (u.Username + " " + u.FullName + " " + u.Email).Contains(term, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                table.ItemsSource = rows;
                countLabel.Text = $"{rows.Count} av {all.Count} konton · {all.Count(u => u.IsActive)} aktiva";
                UpdateButtons();
            }

            async Task ReloadAsync()
            {
                int? selectedId = (table.SelectedItem as AdminUserService.UserRow)?.UserId;
                try
                {
                    all = await userService.GetUsersAsync();
                    ApplyFilter();
                    if (selectedId.HasValue)
                        table.SelectedItem = (table.ItemsSource as List<AdminUserService.UserRow>)?
                            .FirstOrDefault(u => u.UserId == selectedId.Value);
                }
                catch (Exception ex)
                {
                    countLabel.Text = "";
                    ShowLoadError("Användarna", ex);
                }
            }

            async Task EditSelectedAsync()
            {
                if (table.SelectedItem is AdminUserService.UserRow row && await OpenEditUserDialogAsync(row))
                    await ReloadAsync();
            }

            search.TextChanged += (s, e) => ApplyFilter();
            roleFilter.SelectionChanged += (s, e) => ApplyFilter();
            showInactive.Checked += (s, e) => ApplyFilter();
            showInactive.Unchecked += (s, e) => ApplyFilter();
            table.SelectionChanged += (s, e) => UpdateButtons();
            table.MouseDoubleClick += async (s, e) => await EditSelectedAsync();
            UpdateButtons();
            _ = ReloadAsync();
        }

        private static string[] RoleNames => Roles.Select(AdminUserService.RoleDisplayName).ToArray();

        private TextBlock RoleHint(ComboBox combo)
        {
            var hint = AdminUi.Label("", 11, false, AdminUi.Muted);
            void Update()
            {
                int i = combo.SelectedIndex;
                hint.Text = i >= 0 && i < Roles.Length ? "Behörighet: " + AdminUserService.RoleDescription(Roles[i]) : "";
            }
            combo.SelectionChanged += (s, e) => Update();
            Update();
            return hint;
        }

        private async Task<bool> OpenCreateUserDialogAsync()
        {
            var d = new AdminFormDialog(OwnerWindow, "Ny användare",
                "Kontot kan logga in direkt efter att det har sparats.", "Skapa konto");
            var username = d.AddText("Användarnamn", "", hint: "3–50 tecken: bokstäver a–z, siffror, punkt, bindestreck eller understreck.");
            var fullName = d.AddText("Namn");
            var email = d.AddText("E-post (valfritt)");
            var roleCombo = d.AddCombo("Roll", RoleNames, 0);
            d.AddContent(RoleHint(roleCombo));
            var pw = d.AddPassword("Lösenord", $"Minst {PasswordHasher.MinimumPasswordLength} tecken.");
            var pw2 = d.AddPassword("Upprepa lösenord");

            d.Validate = () =>
            {
                if (username.Text.Trim().Length == 0) return "Ange ett användarnamn.";
                if (pw.Password != pw2.Password) return "Lösenorden matchar inte.";
                return PasswordHasher.ValidateNewPassword(pw.Password);
            };
            d.ConfirmText = () =>
                $"Skapa kontot \"{username.Text.Trim()}\" med rollen {RoleNames[roleCombo.SelectedIndex]}?";
            d.SaveAsync = () => userService.CreateUserAsync(
                username.Text, fullName.Text, email.Text, Roles[roleCombo.SelectedIndex], pw.Password);

            await Task.Yield();
            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Kontot {username.Text.Trim()} skapades och sparades i databasen.");
                return true;
            }
            return false;
        }

        private async Task<bool> OpenEditUserDialogAsync(AdminUserService.UserRow row)
        {
            var d = new AdminFormDialog(OwnerWindow, "Ändra användare", $"Konto: {row.Username}");
            d.AddText("Användarnamn", row.Username, readOnly: true, hint: "Användarnamnet kan inte ändras eftersom det används i ändringshistoriken.");
            var fullName = d.AddText("Namn", row.FullName);
            var email = d.AddText("E-post (valfritt)", row.Email);
            var roleCombo = d.AddCombo("Roll", RoleNames, Array.IndexOf(Roles, row.Role));
            d.AddContent(RoleHint(roleCombo));
            if (!row.IsActive)
                d.AddNote("Kontot är inaktivt och kan inte logga in.", AdminUi.WarningBg, AdminUi.Warning);

            d.ConfirmText = () =>
            {
                UserRole newRole = Roles[roleCombo.SelectedIndex];
                return newRole != row.Role
                    ? $"Ändra rollen för {row.Username} från {row.RoleText} till {AdminUserService.RoleDisplayName(newRole)}?\n\n" +
                      "Kontot får behörigheterna för den nya rollen nästa gång det loggar in."
                    : $"Spara ändringarna för {row.Username}?";
            };
            d.SaveAsync = () => userService.UpdateUserAsync(row.UserId, fullName.Text, email.Text, Roles[roleCombo.SelectedIndex]);

            await Task.Yield();
            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Ändringarna för {row.Username} sparades.");
                return true;
            }
            return false;
        }

        private async Task<bool> OpenResetPasswordDialogAsync(AdminUserService.UserRow row)
        {
            var d = new AdminFormDialog(OwnerWindow, "Återställ lösenord", $"Konto: {row.Username}", "Spara lösenord");
            var pw = d.AddPassword("Nytt lösenord", $"Minst {PasswordHasher.MinimumPasswordLength} tecken.");
            var pw2 = d.AddPassword("Upprepa nytt lösenord");
            d.AddNote("Lösenordet sparas krypterat (hash). Meddela användaren det nya lösenordet på ett säkert sätt.");

            d.Validate = () => pw.Password != pw2.Password ? "Lösenorden matchar inte." : PasswordHasher.ValidateNewPassword(pw.Password);
            d.ConfirmText = () => $"Byta lösenord för {row.Username}? Det gamla lösenordet slutar fungera direkt.";
            d.SaveAsync = () => userService.ResetPasswordAsync(row.UserId, pw.Password);

            await Task.Yield();
            if (d.ShowDialog() == true)
            {
                ShowSuccess($"Lösenordet för {row.Username} har bytts.");
                return true;
            }
            return false;
        }

        private async Task<bool> ToggleUserAsync(AdminUserService.UserRow row)
        {
            bool activate = !row.IsActive;
            string question = activate
                ? $"Aktivera kontot {row.Username}? Kontot kan då logga in igen."
                : $"Inaktivera kontot {row.Username}?\n\nKontot kan inte logga in, men finns kvar i ändringshistoriken.";

            if (MessageBox.Show(OwnerWindow!, question, activate ? "Aktivera konto" : "Inaktivera konto",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return false;

            try
            {
                await userService.SetActiveAsync(row.UserId, activate);
                ShowSuccess($"Kontot {row.Username} {(activate ? "aktiverades" : "inaktiverades")}.");
                return true;
            }
            catch (InvalidOperationException ex)
            {
                ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                ShowError("Ändringen kunde inte sparas: " + ex.Message);
            }
            return false;
        }
    }
}