using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;


namespace SkiCenterSystem.Views
{
    public partial class DashboardView : Window
    {
        private readonly User currentUser;

        // Behåll huvudlistorna i minnet under inloggad session.
        // Loaded-händelserna uppdaterar data från databasen vid återbesök.
        private CustomersView? cachedCustomersView;
        private BookingsView? cachedBookingsView;
        private AccommodationsView? cachedAccommodationsView;
        private SkiShopView? cachedSkiShopView;

        private DashboardSummary? cachedReceptionSummary;
        private Grid? displayedReceptionOverview;
        private bool receptionSummaryLoading;
        private int receptionSummaryRequestId;


        private readonly string notificationStateFilePath =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SkiCenterSystem",
                "dashboard-notifications.json");

        private DashboardNotificationState notificationState =
            new DashboardNotificationState();


        public DashboardView(User user)
        {
            InitializeComponent();

            currentUser = user;

            UsernameTextBlock.Text = currentUser.Username;
            RoleTextBlock.Text = currentUser.Role.ToString();

            ConfigureMenuForRole();
            LoadNotificationState();
            ShowOverview();

            // Förladda inte Boende samtidigt som Översikt hämtar sin statistik.
            // Boende hämtar uppgifterna först när användaren öppnar sidan.
        }


        // =========================================================
        // MENY OCH BEHÖRIGHET
        // =========================================================

        private void ConfigureMenuForRole()
        {
            string role = currentUser.Role.ToString();
            bool isSkiShop = currentUser.Role == UserRole.Skidshop;

            // Övriga roller får behålla sin befintliga meny.
            SkiShopButton.Visibility = role == "Administrator"
                ? Visibility.Visible : Visibility.Collapsed;
            AccommodationButton.Visibility = isSkiShop
                ? Visibility.Collapsed : Visibility.Visible;
            BookingsButton.Visibility = Visibility.Visible; // Skidshop får läsa boendebokningar.

            // Reception kan skapa reservationer, men får inte öppna Skidshops hanteringsvyer.
            NewRentalMenuButton.Visibility = currentUser.Role == UserRole.Reception
                ? Visibility.Visible : Visibility.Collapsed;
            RentalShortcutLabel.Text = currentUser.Role == UserRole.Reception
                ? "Boka skidutrustning" : "Ny uthyrning";
            ReservationsMenuButton.Visibility = Visibility.Collapsed;
            RentalsMenuButton.Visibility = isSkiShop ? Visibility.Visible : Visibility.Collapsed;
            EquipmentMenuButton.Visibility = isSkiShop ? Visibility.Visible : Visibility.Collapsed;

            SkiSchoolButton.Visibility = currentUser.Role == UserRole.Reception || currentUser.Role == UserRole.Skidshop || currentUser.Role == UserRole.Chef || currentUser.Role == UserRole.Administrator ? Visibility.Visible : Visibility.Collapsed;

            ReportsButton.Visibility =
                role == "Chef" || role == "Ekonomi" || role == "Administrator"
                    ? Visibility.Visible : Visibility.Collapsed;

            InvoiceBasisButton.Visibility =
                currentUser.Role == UserRole.Ekonomi || currentUser.Role == UserRole.Administrator
                    ? Visibility.Visible : Visibility.Collapsed;

            EconomyPaymentsButton.Visibility =
                currentUser.Role == UserRole.Ekonomi || currentUser.Role == UserRole.Administrator
                    ? Visibility.Visible : Visibility.Collapsed;

            AuditHistoryButton.Visibility =
                currentUser.Role == UserRole.Chef || currentUser.Role == UserRole.Administrator
                    ? Visibility.Visible : Visibility.Collapsed;
            // PB19 Grunduppgifter
            ConfigureAdministratorMenu();

            // Ekonomi ska ha en egen arbetsyta, inte Receptions boknings- och boendemenyer.
            if (currentUser.Role == UserRole.Ekonomi)
            {
                CustomersButton.Visibility = Visibility.Visible;
                BookingsButton.Visibility = Visibility.Visible;
                AccommodationButton.Visibility = Visibility.Collapsed;
                SkiShopButton.Visibility = Visibility.Collapsed;
                SkiSchoolButton.Visibility = Visibility.Collapsed;
                SetEconomyMenuCaption(OverviewButton, "Översikt");
                // Vektorikoner används bara för Ekonomi. Övriga roller påverkas inte.
                SetEconomyMenuIcon(OverviewButton, "overview");
                SetEconomyMenuIcon(ReportsButton, "reports");
                SetEconomyMenuIcon(InvoiceBasisButton, "invoice");
                SetEconomyMenuIcon(EconomyPaymentsButton, "payment");
                SetEconomyMenuCaption(ReportsButton, "Rapporter & statistik");
            }
        }


        // Enhetliga, skarpa linjeikoner i Ekonomis meny (utan emoji/externa paket).
        // Vi byter bara symbolen och bevarar knapp, klickhändelse och text.
        private static void SetEconomyMenuIcon(Button button, string kind)
        {
            if (button.Content is not StackPanel panel || panel.Children.Count < 2)
                return;

            var iconDrawing = new System.Windows.Controls.Canvas
            {
                Width = 34,
                Height = 22,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };

            // Standardiserad 24x24-koordinatyta; linjefärg är vit för sidomenyn.
            string[] paths = kind switch
            {
                "overview" => new[]
                {
                    "M 3,10 L 12,3 L 21,10",
                    "M 5,9.5 L 5,20 L 19,20 L 19,9.5"
                },
                "reports" => new[]
                {
                    "M 4,20 L 20,20",
                    "M 6,17 L 6,12 L 10,12 L 10,17 Z",
                    "M 12,17 L 12,8 L 16,8 L 16,17 Z",
                    "M 18,17 L 18,4 L 21,4 L 21,17 Z"
                },
                "invoice" => new[]
                {
                    "M 6,3 L 18,3 L 18,21 L 15,19 L 12,21 L 9,19 L 6,21 Z",
                    "M 9,8 L 15,8", "M 9,12 L 15,12", "M 9,16 L 14,16"
                },
                "payment" => new[]
                {
                    "M 3,6 L 21,6 L 21,18 L 3,18 Z",
                    "M 3,10 L 21,10",
                    "M 7,15 L 11,15"
                },
                _ => Array.Empty<string>()
            };

            foreach (string geometryText in paths)
            {
                var shape = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(geometryText),
                    Stroke = Brushes.White,
                    StrokeThickness = 1.65,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Fill = Brushes.Transparent
                };
                // Centerpositionera ikonens 24x24-visning i en 34 px bred menyplats.
                System.Windows.Controls.Canvas.SetLeft(shape, 5);
                System.Windows.Controls.Canvas.SetTop(shape, -1);
                iconDrawing.Children.Add(shape);
            }

            panel.Children.RemoveAt(0);
            panel.Children.Insert(0, iconDrawing);
        }

        private void SetActiveMenuButton(Button activeButton)
        {
            OverviewButton.Style =
                (Style)FindResource("MenuButtonStyle");

            CustomersButton.Style =
                (Style)FindResource("MenuButtonStyle");

            BookingsButton.Style =
                (Style)FindResource("MenuButtonStyle");

            AccommodationButton.Style =
                (Style)FindResource("MenuButtonStyle");

            SkiShopButton.Style =
                (Style)FindResource("MenuButtonStyle");

            SkiSchoolButton.Style = (Style)FindResource("MenuButtonStyle");

            ReportsButton.Style =
                (Style)FindResource("MenuButtonStyle");

            InvoiceBasisButton.Style =
                (Style)FindResource("MenuButtonStyle");

             EconomyPaymentsButton.Style =
                (Style)FindResource("MenuButtonStyle");

            AuditHistoryButton.Style =
                (Style)FindResource("MenuButtonStyle");

            NewRentalMenuButton.Style = (Style)FindResource("MenuButtonStyle");
            ReservationsMenuButton.Style = (Style)FindResource("MenuButtonStyle");
            RentalsMenuButton.Style = (Style)FindResource("MenuButtonStyle");
            EquipmentMenuButton.Style = (Style)FindResource("MenuButtonStyle");
            ResetAdministratorMenuStyles(); ResetAdministratorMenuStyles();

            activeButton.Style =
                (Style)FindResource("ActiveMenuButtonStyle");
        }


        // =========================================================
        // ÖVERSIKT
        // =========================================================

        private async void ShowOverview(bool refreshSummary = true)
        {
            SetActiveMenuButton(OverviewButton);

            if (currentUser.Role == UserRole.Ekonomi)
            {
                await ShowEconomyOverviewAsync();
                return;
            }

            // Skidshop får en egen arbetsöversikt. Receptionens och chefens vyer påverkas inte.
            if (currentUser.Role == UserRole.Skidshop)
            {
                await ShowSkidshopOverviewAsync();
                return;
            }

            // Chefens befintliga översikt lämnas oförändrad.
            if (currentUser.Role == UserRole.Chef)
            {
                await ShowChefOverviewAsync();
                return;
            }

            // Bygg sidan omedelbart med senast kända värden.
            // Databashämtningen får inte hålla hela innehållsytan tom.
            DashboardSummary? summary = cachedReceptionSummary;
            int arrivalsToday = summary?.ArrivalsToday ?? 0;
            int departuresToday = summary?.DeparturesToday ?? 0;
            int availableToday = summary?.AvailableToday ?? 0;
            int occupiedToday = summary?.OccupiedToday ?? 0;
            int activeBookings = summary?.ActiveBookings ?? 0;
            int totalUsableAccommodations = summary?.TotalUsableAccommodations ?? 0;
            int pendingCompanyCustomers = summary?.PendingCompanyCustomers ?? 0;
            int approvedCompanyCustomers = summary?.ApprovedCompanyCustomers ?? 0;
            int accommodationsNeedingCleaning = summary?.AccommodationsNeedingCleaning ?? 0;
            int arrivalAttentionCount = summary?.ArrivalAttentionCount ?? 0;
            int departureAttentionCount = summary?.DepartureAttentionCount ?? 0;

            Grid mainGrid = new Grid
            {
                Margin = new Thickness(28, 18, 28, 18)
            };

            for (int i = 0; i < 8; i++)
            {
                mainGrid.RowDefinitions.Add(new RowDefinition
                {
                    Height = GridLength.Auto
                });
            }

            mainGrid.RowDefinitions[1].Height = new GridLength(165);

            // =====================================================
            // RUBRIK
            // =====================================================

            Grid headingGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 12)
            };

            headingGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headingGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            StackPanel headingLeft = new StackPanel();

            headingLeft.Children.Add(new TextBlock
            {
                Text = "Översikt",
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
            });

            headingLeft.Children.Add(new TextBlock
            {
                Text = $"Välkommen {currentUser.Username}!",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 2, 0, 0)
            });

            headingGrid.Children.Add(headingLeft);

            StackPanel datePanel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            datePanel.Children.Add(new TextBlock
            {
                Text = DateTime.Now.ToString("dddd d MMMM yyyy"),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                HorizontalAlignment = HorizontalAlignment.Right
            });

            datePanel.Children.Add(new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm"),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                HorizontalAlignment = HorizontalAlignment.Right
            });

            Grid.SetColumn(datePanel, 1);
            headingGrid.Children.Add(datePanel);
            Grid.SetRow(headingGrid, 0);
            mainGrid.Children.Add(headingGrid);

            // =====================================================
            // VINTERBILD
            // =====================================================

            Border heroBorder = new Border
            {
                CornerRadius = new CornerRadius(15),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 12)
            };

            Grid heroGrid = new Grid();

            try
            {
                BitmapImage heroImage = new BitmapImage();
                heroImage.BeginInit();
                heroImage.UriSource = new Uri(
                    "pack://application:,,,/Image/ski-dashboard.png",
                    UriKind.Absolute);
                heroImage.CacheOption = BitmapCacheOption.OnLoad;
                heroImage.EndInit();
                heroImage.Freeze();

                heroGrid.Background = new ImageBrush(heroImage)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            catch
            {
                heroGrid.Background =
                    new SolidColorBrush(Color.FromRgb(30, 79, 140));
            }

            heroGrid.Children.Add(new Border
            {
                Background = new SolidColorBrush(
                    Color.FromArgb(95, 8, 35, 70))
            });

            StackPanel heroText = new StackPanel
            {
                Margin = new Thickness(30, 0, 30, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            heroText.Children.Add(new TextBlock
            {
                Text = "Välkommen till Ski-Center",
                FontSize = 29,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            });

            heroText.Children.Add(new TextBlock
            {
                Text = "Dagens verksamhet samlad på ett ställe.",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(240, 246, 255)),
                Margin = new Thickness(0, 7, 0, 0)
            });

            Border roleBadge = new Border
            {
                Background = new SolidColorBrush(
                    Color.FromArgb(65, 255, 255, 255)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0)
            };

            roleBadge.Child = new TextBlock
            {
                Text = $"Roll: {currentUser.Role}",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };

            heroText.Children.Add(roleBadge);
            heroGrid.Children.Add(heroText);
            heroBorder.Child = heroGrid;
            Grid.SetRow(heroBorder, 1);
            mainGrid.Children.Add(heroBorder);

            // =====================================================
            // DAGENS ÖVERBLICK
            // =====================================================

            TextBlock statisticsTitle = new TextBlock
            {
                Text = "Dagens överblick",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                Margin = new Thickness(0, 2, 0, 8)
            };

            Grid.SetRow(statisticsTitle, 2);
            mainGrid.Children.Add(statisticsTitle);

            Grid statisticsGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 12)
            };

            for (int i = 0; i < 5; i++)
            {
                statisticsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            Border arrivalBaseCard = CreateDashboardStatisticCard(
                "→", "Ankommer idag", arrivalsToday.ToString(),
                "Bokningar", "#E8F2FF", "#1E4F8C");

            Border arrivalCard = CreateDashboardNotificationCard(
                arrivalBaseCard,
                "arrivals",
                arrivalAttentionCount);

            arrivalCard.Margin = new Thickness(0, 0, 4, 0);
            arrivalCard.Cursor = Cursors.Hand;
            arrivalCard.MouseLeftButtonUp += (sender, e) =>
            {
                MarkNotificationAsSeen("arrivals", arrivalAttentionCount);
                ShowTodayArrivals();
            };
            Grid.SetColumn(arrivalCard, 0);
            statisticsGrid.Children.Add(arrivalCard);

            Border departureBaseCard = CreateDashboardStatisticCard(
                "←", "Avreser idag", departuresToday.ToString(),
                "Bokningar", "#FFF4E8", "#C56A20");

            Border departureCard = CreateDashboardNotificationCard(
                departureBaseCard,
                "departures",
                departureAttentionCount);

            departureCard.Margin = new Thickness(2, 0, 2, 0);
            departureCard.Cursor = Cursors.Hand;
            departureCard.MouseLeftButtonUp += (sender, e) =>
            {
                MarkNotificationAsSeen("departures", departureAttentionCount);
                ShowTodayDepartures();
            };
            Grid.SetColumn(departureCard, 1);
            statisticsGrid.Children.Add(departureCard);

            Border availableCard = CreateDashboardStatisticCard(
                "⌂", "Lediga boenden", availableToday.ToString(),
                "Idag", "#E9F8EF", "#2F855A");
            availableCard.Margin = new Thickness(2, 0, 2, 0);
            availableCard.Cursor = Cursors.Hand;
            availableCard.MouseLeftButtonUp +=
                (sender, e) => ShowAvailableAccommodationsToday();
            Grid.SetColumn(availableCard, 2);
            statisticsGrid.Children.Add(availableCard);

            Border activeBookingsCard = CreateDashboardStatisticCard(
                "✓", "Pågående vistelser", activeBookings.ToString(),
                "Gäster som bor här idag", "#DCEAF7", "#1E4F8C");
            activeBookingsCard.Margin = new Thickness(2, 0, 2, 0);
            activeBookingsCard.Cursor = Cursors.Hand;
            activeBookingsCard.MouseLeftButtonUp +=
                (sender, e) => ShowActiveBookingsToday();
            Grid.SetColumn(activeBookingsCard, 3);
            statisticsGrid.Children.Add(activeBookingsCard);

            Border cleaningBaseCard = CreateDashboardStatisticCard(
                "✦", "Behöver städas", accommodationsNeedingCleaning.ToString(),
                "Boenden", "#FFF4E8", "#C56A20");

            Border cleaningStatisticCard = CreateDashboardNotificationCard(
                cleaningBaseCard,
                "cleaning",
                accommodationsNeedingCleaning);

            cleaningStatisticCard.Margin = new Thickness(4, 0, 0, 0);
            cleaningStatisticCard.Cursor = Cursors.Hand;
            cleaningStatisticCard.MouseLeftButtonUp +=
                (sender, e) =>
                {
                    MarkNotificationAsSeen(
                        "cleaning",
                        accommodationsNeedingCleaning);

                    ShowAccommodationsNeedingCleaning();
                };
            Grid.SetColumn(cleaningStatisticCard, 4);
            statisticsGrid.Children.Add(cleaningStatisticCard);

            Grid.SetRow(statisticsGrid, 3);
            mainGrid.Children.Add(statisticsGrid);

            // =====================================================
            // FÖRETAGSKUNDER - RECEPTION
            // =====================================================

            if (currentUser.Role == UserRole.Reception)
            {
                TextBlock companyTitle = new TextBlock
                {
                    Text = "Företagskunder",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                Grid.SetRow(companyTitle, 4);
                mainGrid.Children.Add(companyTitle);

                Border companyCard = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(219, 228, 240)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(18, 14, 18, 14),
                    Margin = new Thickness(0, 0, 0, 12),
                    Cursor = Cursors.Hand
                };

                Grid companyGrid = new Grid();
                companyGrid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = GridLength.Auto
                });
                companyGrid.ColumnDefinitions.Add(new ColumnDefinition());
                companyGrid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

                Border companyIcon = new Border
                {
                    Width = 46,
                    Height = 46,
                    CornerRadius = new CornerRadius(12),
                    Background = new SolidColorBrush(Color.FromRgb(232, 242, 255)),
                    VerticalAlignment = VerticalAlignment.Center
                };

                companyIcon.Child = new TextBlock
                {
                    Text = "⌂",
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                companyGrid.Children.Add(companyIcon);

                StackPanel companyText = new StackPanel
                {
                    Margin = new Thickness(14, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                companyText.Children.Add(new TextBlock
                {
                    Text = "Status för företagskunder",
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
                });

                companyText.Children.Add(new TextBlock
                {
                    Text = "Godkända företag och företag som väntar.",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                    Margin = new Thickness(0, 3, 0, 0)
                });

                Grid.SetColumn(companyText, 1);
                companyGrid.Children.Add(companyText);

                StackPanel companyStatusPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                Border approvedBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(220, 252, 231)),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(10, 0, 6, 0)
                };

                approvedBadge.Child = new TextBlock
                {
                    Text = $"✓ {approvedCompanyCustomers} godkända",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(22, 101, 52))
                };

                companyStatusPanel.Children.Add(approvedBadge);

                Border pendingBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(0, 0, 12, 0)
                };

                pendingBadge.Child = new TextBlock
                {
                    Text = $"{pendingCompanyCustomers} väntar",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9))
                };

                companyStatusPanel.Children.Add(pendingBadge);

                companyStatusPanel.Children.Add(new TextBlock
                {
                    Text = "Visa kunder  →",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                    VerticalAlignment = VerticalAlignment.Center
                });

                Grid.SetColumn(companyStatusPanel, 2);
                companyGrid.Children.Add(companyStatusPanel);

                Grid companyCardContent = new Grid();
                companyCardContent.Children.Add(companyGrid);

                Border companyNotificationBadge =
                    CreateNotificationBadge(
                        "companies",
                        pendingCompanyCustomers);

                if (companyNotificationBadge.Visibility == Visibility.Visible)
                {
                    companyCardContent.Children.Add(companyNotificationBadge);
                }

                companyCard.Child = companyCardContent;
                companyCard.MouseLeftButtonUp +=
                    (sender, e) =>
                    {
                        MarkNotificationAsSeen(
                            "companies",
                            pendingCompanyCustomers);

                        ShowCompanyCustomers();
                    };

                Grid.SetRow(companyCard, 5);
                mainGrid.Children.Add(companyCard);
            }

            // =====================================================
            // KRÄVER ÅTGÄRD - CHEF / ADMINISTRATOR
            // =====================================================

            if ((currentUser.Role == UserRole.Chef ||
                 currentUser.Role == UserRole.Administrator) &&
                pendingCompanyCustomers > 0)
            {
                TextBlock actionTitle = new TextBlock
                {
                    Text = "Kräver åtgärd",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                Grid.SetRow(actionTitle, 4);
                mainGrid.Children.Add(actionTitle);

                Border actionCard = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(219, 228, 240)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(18, 14, 18, 14),
                    Margin = new Thickness(0, 0, 0, 12)
                };

                Grid actionGrid = new Grid();
                actionGrid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = GridLength.Auto
                });
                actionGrid.ColumnDefinitions.Add(new ColumnDefinition());
                actionGrid.ColumnDefinitions.Add(new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

                Border actionIcon = new Border
                {
                    Width = 46,
                    Height = 46,
                    CornerRadius = new CornerRadius(12),
                    Background = new SolidColorBrush(Color.FromRgb(255, 247, 237)),
                    VerticalAlignment = VerticalAlignment.Center
                };

                actionIcon.Child = new TextBlock
                {
                    Text = "!",
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(194, 65, 12)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                actionGrid.Children.Add(actionIcon);

                StackPanel actionText = new StackPanel
                {
                    Margin = new Thickness(14, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                actionText.Children.Add(new TextBlock
                {
                    Text = "Företagskunder väntar på godkännande",
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
                });

                actionText.Children.Add(new TextBlock
                {
                    Text = "Granska rabatt och kreditgräns.",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                    Margin = new Thickness(0, 3, 0, 0)
                });

                Grid.SetColumn(actionText, 1);
                actionGrid.Children.Add(actionText);

                StackPanel actionRight = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                Border countBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(255, 237, 213)),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(10, 5, 10, 5),
                    Margin = new Thickness(10, 0, 12, 0)
                };

                countBadge.Child = new TextBlock
                {
                    Text = pendingCompanyCustomers.ToString(),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(194, 65, 12))
                };

                actionRight.Children.Add(countBadge);
                actionRight.Children.Add(new TextBlock
                {
                    Text = "Granska  →",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                    VerticalAlignment = VerticalAlignment.Center
                });

                Grid.SetColumn(actionRight, 2);
                actionGrid.Children.Add(actionRight);
                actionCard.Child = actionGrid;
                actionCard.Cursor = Cursors.Hand;
                actionCard.MouseLeftButtonUp +=
                    (sender, e) => ShowPendingCompanyCustomers();

                Grid.SetRow(actionCard, 5);
                mainGrid.Children.Add(actionCard);
            }

            // =====================================================
            // SNABBÅTGÄRDER
            // =====================================================

            TextBlock quickTitle = new TextBlock
            {
                Text = "Snabbåtgärder",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                Margin = new Thickness(0, 0, 0, 8)
            };

            Grid.SetRow(quickTitle, 6);
            mainGrid.Children.Add(quickTitle);

            Grid quickGrid = new Grid();
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition());
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition());
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition());

            Button newBookingButton = CreateDashboardQuickButton(
                "+", "Ny bokning", "Registrera bokning");
            newBookingButton.Margin = new Thickness(0, 0, 8, 0);
            newBookingButton.Click += (sender, e) => ShowNewBookingForm();
            Grid.SetColumn(newBookingButton, 0);
            quickGrid.Children.Add(newBookingButton);

            Button customerButton = CreateDashboardQuickButton(
                "♙", "Sök kund", "Öppna kundregistret");
            customerButton.Margin = new Thickness(4, 0, 4, 0);
            customerButton.Click += (sender, e) => ShowCustomers();
            Grid.SetColumn(customerButton, 1);
            quickGrid.Children.Add(customerButton);

            Button accommodationButton = CreateDashboardQuickButton(
                "⌂", "Sök ledigt boende", "Kontrollera tillgänglighet");
            accommodationButton.Margin = new Thickness(8, 0, 0, 0);
            accommodationButton.Click += (sender, e) => ShowAccommodations();
            Grid.SetColumn(accommodationButton, 2);
            quickGrid.Children.Add(accommodationButton);

            Grid.SetRow(quickGrid, 7);
            mainGrid.Children.Add(quickGrid);

            MainContent.Content = mainGrid;
            displayedReceptionOverview = mainGrid;

            if (refreshSummary && !receptionSummaryLoading)
            {
                _ = RefreshReceptionSummaryAsync();
            }
        }

        // =========================================================
        // SKIDSHOP – EGEN ÖVERSIKT
        // =========================================================

        private async System.Threading.Tasks.Task ShowSkidshopOverviewAsync()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            Grid root = new Grid { Margin = new Thickness(28, 18, 28, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // heading
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(165) }); // hero
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // statistikrubrik
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // statistik
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // snabbknappar
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // hitta och hantera uthyrning

            // Samma rubrik, datum och klocka som Reception.
            Grid headingGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            headingGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headingGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel headingLeft = new StackPanel();
            headingLeft.Children.Add(new TextBlock
            {
                Text = "Skidshop – Översikt",
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
            });
            headingLeft.Children.Add(new TextBlock
            {
                Text = $"Välkommen {currentUser.Username}!",
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            headingGrid.Children.Add(headingLeft);
            StackPanel datePanel = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            datePanel.Children.Add(new TextBlock
            {
                Text = DateTime.Now.ToString("dddd d MMMM yyyy"),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                HorizontalAlignment = HorizontalAlignment.Right
            });
            datePanel.Children.Add(new TextBlock
            {
                Text = DateTime.Now.ToString("HH:mm"),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                HorizontalAlignment = HorizontalAlignment.Right
            });
            Grid.SetColumn(datePanel, 1);
            headingGrid.Children.Add(datePanel);
            Grid.SetRow(headingGrid, 0);
            root.Children.Add(headingGrid);

            // Samma fjällbild och övertoning som Reception.
            Border heroBorder = new Border
            {
                CornerRadius = new CornerRadius(15),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 0, 12)
            };
            Grid heroGrid = new Grid();
            try
            {
                BitmapImage heroImage = new BitmapImage();
                heroImage.BeginInit();
                heroImage.UriSource = new Uri(
                    "pack://application:,,,/Image/ski-dashboard.png", UriKind.Absolute);
                heroImage.CacheOption = BitmapCacheOption.OnLoad;
                heroImage.EndInit();
                heroImage.Freeze();
                heroGrid.Background = new ImageBrush(heroImage)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            catch
            {
                heroGrid.Background = new SolidColorBrush(Color.FromRgb(30, 79, 140));
            }
            heroGrid.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(95, 8, 35, 70))
            });
            StackPanel heroText = new StackPanel
            {
                Margin = new Thickness(30, 0, 30, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            heroText.Children.Add(new TextBlock
            {
                Text = "Välkommen till Ski-Center",
                FontSize = 29,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            });
            heroText.Children.Add(new TextBlock
            {
                Text = "Dagens reservationer, utlämningar och återlämningar.",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(240, 246, 255)),
                Margin = new Thickness(0, 7, 0, 0)
            });
            Border roleBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0)
            };
            roleBadge.Child = new TextBlock
            {
                Text = "Roll: Skidshop",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            heroText.Children.Add(roleBadge);
            heroGrid.Children.Add(heroText);
            heroBorder.Child = heroGrid;
            Grid.SetRow(heroBorder, 1);
            root.Children.Add(heroBorder);

            TextBlock statisticsTitle = new TextBlock
            {
                Text = "Dagens överblick",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                Margin = new Thickness(0, 2, 0, 8)
            };
            Grid.SetRow(statisticsTitle, 2);
            root.Children.Add(statisticsTitle);

            // Exakt samma femkortslayout som Reception.
            Grid stats = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            for (int c = 0; c < 5; c++) stats.ColumnDefinitions.Add(new ColumnDefinition());
            TextBlock[] values = new TextBlock[5];
            string[] labels = { "Reservationer idag", "Att lämna ut", "Återlämnas idag",
                "Försenade returer", "Trasig utrustning" };
            string[] icons = { "◇", "→", "←", "!", "✦" };
            string[] colors = { "#E8F2FF", "#E9F8EF", "#FFF4E8", "#FDECEC", "#DCEAF7" };
            string[] accentColors = { "#1E4F8C", "#2F855A", "#C56A20", "#B33A3A", "#1E4F8C" };
            string[] targets = { "Reservations", "Reservations", "DueToday", "Late", "Broken" };
            for (int i = 0; i < 5; i++)
            {
                Border card = CreateDashboardStatisticCard(
                    icons[i], labels[i], "…", i == 4 ? "Exemplar" : "Uthyrningar",
                    colors[i], accentColors[i]);
                if (card.Child is Grid cardGrid &&
                    cardGrid.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel valuePanel &&
                    valuePanel.Children.OfType<TextBlock>().Skip(1).FirstOrDefault() is TextBlock valueText)
                    values[i] = valueText;
                int index = i;
                card.Cursor = Cursors.Hand;
                card.ToolTip = "Öppna " + labels[i];
                card.MouseLeftButtonUp += (sender, e) => OpenSkiShopDashboardTarget(targets[index]);
                card.Margin = new Thickness(i == 0 ? 0 : 3, 0, i == 4 ? 0 : 3, 0);
                Grid.SetColumn(card, i);
                stats.Children.Add(card);
            }
            Grid.SetRow(stats, 3);
            root.Children.Add(stats);

            // Endast en åtgärd på startsidan – övriga funktioner finns i arbetsmodulerna.
            Button createRentalButton = CreateDashboardQuickButton(
                "+", "Ny uthyrning", "Registrera en reservation eller uthyrning");
            createRentalButton.Margin = new Thickness(0, 0, 0, 12);
            createRentalButton.MaxWidth = 390;
            createRentalButton.HorizontalAlignment = HorizontalAlignment.Left;
            createRentalButton.Click += (sender, e) => OpenSkiShopDashboardTarget("NewRental");
            Grid.SetRow(createRentalButton, 4);
            root.Children.Add(createRentalButton);

            Grid searchArea = new Grid();
            searchArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            searchArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            searchArea.Children.Add(new TextBlock
            {
                Text = "Hitta och hantera uthyrning",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                Margin = new Thickness(0, 0, 0, 8)
            });

            Border searchBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(219, 228, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18)
            };

            StackPanel searchStack = new StackPanel();
            searchStack.Children.Add(new TextBlock
            {
                Text = "Sök efter kund, uthyrningsnummer eller utrustningsnummer för att snabbt öppna rätt uthyrning.",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 0, 0, 12)
            });

            Grid searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition());
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

            TextBox rentalSearchBox = new TextBox
            {
                Height = 44,
                FontSize = 14,
                Padding = new Thickness(12, 10, 12, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Sök t.ex. Salam Farhat, R-74DE7BA7D671 eller AP1"
            };

            Action runSearch = () =>
            {
                string text = (rentalSearchBox.Text ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    MessageBox.Show("Skriv kundnamn, uthyrningsnummer eller utrustningsnummer först.",
                        "Sök uthyrning", MessageBoxButton.OK, MessageBoxImage.Information);
                    rentalSearchBox.Focus();
                    return;
                }
                OpenSkiShopDashboardSearch(text);
            };

            rentalSearchBox.KeyDown += (sender, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    runSearch();
                    e.Handled = true;
                }
            };

            Grid.SetColumn(rentalSearchBox, 0);
            searchGrid.Children.Add(rentalSearchBox);

            Button searchButton = new Button
            {
                Content = "Sök",
                Height = 44,
                Margin = new Thickness(10, 0, 0, 0),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                Foreground = Brushes.White,
                BorderBrush = Brushes.Transparent,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(18, 10, 18, 10)
            };
            searchButton.Click += (sender, e) => runSearch();
            Grid.SetColumn(searchButton, 1);
            searchGrid.Children.Add(searchButton);

            searchStack.Children.Add(searchGrid);

            Border hintBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 12, 0, 0)
            };
            hintBorder.Child = new TextBlock
            {
                Text = "Tips: sök på kundnamn för att hitta alla kundens uthyrningar, på R-nummer för en specifik uthyrning eller på utrustningsnummer för att se var ett exemplar finns.",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105))
            };
            searchStack.Children.Add(hintBorder);

            searchBorder.Child = searchStack;
            Grid.SetRow(searchBorder, 1);
            searchArea.Children.Add(searchBorder);

            Grid.SetRow(searchArea, 5);
            root.Children.Add(searchArea);

            MainContent.Content = root;
            displayedReceptionOverview = null;

            try
            {
                // Siffrorna hämtas och räknas av servicen (vyn känner inte till databasen).
                var overview = await new DashboardDataService().GetSkiShopOverviewCountsAsync(today);
                int reservationsToday = overview.ReservationsToday;
                int toHandOut = overview.ToHandOut;
                int returningToday = overview.ReturningToday;
                int overdue = overview.Overdue;
                int broken = overview.Broken;

                // Visa inte sena databasresultat om användaren redan lämnat sidan.
                if (!ReferenceEquals(MainContent.Content, root)) return;
                int[] counts = { reservationsToday, toHandOut, returningToday, overdue, broken };
                for (int i = 0; i < counts.Length; i++) values[i].Text = counts[i].ToString();

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Skidshopsöversikt: " + ex);
                if (!ReferenceEquals(MainContent.Content, root)) return;
                for (int i = 0; i < values.Length; i++) values[i].Text = "–";
            }
        }

        private void OpenSkiShopDashboardTarget(string target, int? rentalId = null)
        {
            if (currentUser.Role != UserRole.Skidshop && currentUser.Role != UserRole.Administrator)
                return;
            SetActiveMenuButton(
                currentUser.Role == UserRole.Skidshop
                    ? (target == "Equipment" || target == "Broken"
                        ? EquipmentMenuButton : RentalsMenuButton)
                    : SkiShopButton);
            cachedSkiShopView ??= new SkiShopView();
            cachedSkiShopView.DashboardReturnRequested -= SkiShopView_DashboardReturnRequested;
            cachedSkiShopView.DashboardReturnRequested += SkiShopView_DashboardReturnRequested;
            MainContent.Content = cachedSkiShopView;
            cachedSkiShopView.OnNavigatedTo();
            cachedSkiShopView.OpenFromDashboard(target, rentalId);
        }

        private void NewRentalMenuButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role == UserRole.Reception)
            {
                // Endast reservationsformuläret: ingen utlämning, återlämning,
                // lagerredigering eller betalningsregistrering exponeras för Reception.
                SetActiveMenuButton(NewRentalMenuButton);
                var reservationForm = new NewRentalView();
                reservationForm.CancelRequested += (s, args) => ShowOverview();
                reservationForm.RentalSaved += (s, args) => ShowOverview();
                MainContent.Content = reservationForm;
                return;
            }

            if (currentUser.Role == UserRole.Skidshop ||
                currentUser.Role == UserRole.Administrator)
            {
                OpenSkiShopDashboardTarget("NewRental");
            }
        }

        private void ReservationsMenuButton_Click(object sender, RoutedEventArgs e)
            => OpenSkiShopDashboardTarget("Reservations");

        private void RentalsMenuButton_Click(object sender, RoutedEventArgs e)
            => OpenSkiShopDashboardTarget("Reservations");

        private void EquipmentMenuButton_Click(object sender, RoutedEventArgs e)
            => OpenSkiShopDashboardTarget("Equipment");

        private void SkiShopView_DashboardReturnRequested(object? sender, EventArgs e)
        {
            ShowOverview();
        }

        private void OpenSkiShopDashboardSearch(string searchText)
        {
            if (currentUser.Role != UserRole.Skidshop &&
                currentUser.Role != UserRole.Administrator)
                return;

            SetActiveMenuButton(currentUser.Role == UserRole.Skidshop
                ? RentalsMenuButton : SkiShopButton);
            cachedSkiShopView ??= new SkiShopView();
            cachedSkiShopView.DashboardReturnRequested -= SkiShopView_DashboardReturnRequested;
            cachedSkiShopView.DashboardReturnRequested += SkiShopView_DashboardReturnRequested;
            MainContent.Content = cachedSkiShopView;
            cachedSkiShopView.OnNavigatedTo();
            cachedSkiShopView.OpenSearchFromDashboard(searchText);
        }

        private async System.Threading.Tasks.Task RefreshReceptionSummaryAsync()
        {
            receptionSummaryLoading = true;
            int requestId = ++receptionSummaryRequestId;

            try
            {
                DashboardSummaryService service = new DashboardSummaryService();
                DashboardSummary summary = await service.GetReceptionSummaryAsync();
                cachedReceptionSummary = summary;

                // Skriv inte över Kunder/Bokningar/Boende om användaren
                // har gått vidare medan databasen arbetar.
                if (requestId == receptionSummaryRequestId &&
                    displayedReceptionOverview != null &&
                    ReferenceEquals(MainContent.Content, displayedReceptionOverview))
                {
                    ShowOverview(refreshSummary: false);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Översiktsstatistik kunde inte laddas: " + ex.Message);
            }
            finally
            {
                receptionSummaryLoading = false;
            }
        }


        // =========================================================
        // CHEFENS ÖVERSIKT
        // =========================================================

        private async System.Threading.Tasks.Task ShowChefOverviewAsync()
        {
            int pendingCompanyCustomers = 0;
            int overdueBookingsCount = 0;
            decimal overdueAmount = 0;
            int activeBookings = 0;
            int occupiedToday = 0;
            int totalUsableAccommodations = 0;

            DateTime today = DateTime.Today;

            try
            {
                BookingService bookingService =
                    new BookingService();

                AccommodationService accommodationService =
                    new AccommodationService();

                CustomerService customerService =
                    new CustomerService();

                var bookingsTask =
                    bookingService.GetAllBookingsAsync();

                var accommodationsTask =
                    accommodationService.GetAllAccommodationsAsync();

                var customersTask =
                    customerService.GetAllCustomersAsync();

                await System.Threading.Tasks.Task.WhenAll(
                    bookingsTask,
                    accommodationsTask,
                    customersTask);

                var bookings =
                    await bookingsTask;

                var accommodations =
                    await accommodationsTask;

                var customers =
                    await customersTask;

                pendingCompanyCustomers =
                    customers.Count(customer =>
                        customer.CustomerType == "Företagskund" &&
                        !customer.IsApproved);

                totalUsableAccommodations =
                    accommodations.Count(a =>
                        a.IsActive &&
                        a.Status != "Ur drift");

                occupiedToday =
                    bookings
                        .Where(b =>
                            b.CheckInDate.Date <= today &&
                            b.CheckOutDate.Date > today &&
                            b.Status != "Avbokad" &&
                            !b.CheckedOutAt.HasValue &&
                            !string.IsNullOrWhiteSpace(
                                b.AccommodationNumber))
                        .Select(b =>
                            b.AccommodationNumber)
                        .Distinct()
                        .Count();

                activeBookings =
                    bookings.Count(b =>
                        b.Status == "Definitiv" &&
                        b.CheckInDate.Date <= today &&
                        b.CheckOutDate.Date > today &&
                        !b.CheckedOutAt.HasValue);

                var overdueBookings =
                    bookings
                        .Where(b =>
                            b.Status == "Definitiv")
                        .Select(b =>
                            new
                            {
                                Booking = b,
                                PaymentInfo =
                                    CalculatePaymentFollowUp(
                                        b,
                                        today)
                            })
                        .Where(x =>
                            x.PaymentInfo.IsOverdue)
                        .ToList();

                overdueBookingsCount =
                    overdueBookings.Count;

                overdueAmount =
                    overdueBookings.Sum(x =>
                        x.PaymentInfo.OverdueAmount);
            }
            catch
            {
                // Översikten ska fortfarande visas även om
                // någon del av databasen tillfälligt inte kan läsas.
            }

            double occupancyPercentage =
                totalUsableAccommodations == 0
                    ? 0
                    : (double)occupiedToday /
                      totalUsableAccommodations * 100;

            Grid mainGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            28, 18, 28, 22)
                };

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = new GridLength(150)
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = new GridLength(
                        1,
                        GridUnitType.Star)
                });

            // ---------------------------------------------------------
            // RUBRIK
            // ---------------------------------------------------------

            Grid headingGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            0, 0, 0, 12)
                };

            headingGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            headingGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

            StackPanel headingLeft =
                new StackPanel();

            headingLeft.Children.Add(
                new TextBlock
                {
                    Text = "Översikt",
                    FontSize = 28,
                    FontWeight = FontWeights.Bold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55))
                });

            headingLeft.Children.Add(
                new TextBlock
                {
                    Text =
                        $"Välkommen {currentUser.Username}! Här ser du verksamhetens viktigaste läge.",
                    FontSize = 13,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),
                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            headingGrid.Children.Add(
                headingLeft);

            StackPanel datePanel =
                new StackPanel
                {
                    HorizontalAlignment =
                        HorizontalAlignment.Right,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            datePanel.Children.Add(
                new TextBlock
                {
                    Text =
                        DateTime.Now.ToString(
                            "dddd d MMMM yyyy"),

                    FontSize = 12,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    HorizontalAlignment =
                        HorizontalAlignment.Right
                });

            datePanel.Children.Add(
                new TextBlock
                {
                    Text =
                        DateTime.Now.ToString(
                            "HH:mm"),

                    FontSize = 20,

                    FontWeight =
                        FontWeights.Bold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    HorizontalAlignment =
                        HorizontalAlignment.Right
                });

            Grid.SetColumn(
                datePanel, 1);

            headingGrid.Children.Add(
                datePanel);

            Grid.SetRow(
                headingGrid, 0);

            mainGrid.Children.Add(
                headingGrid);

            // ---------------------------------------------------------
            // ENKEL HERO
            // ---------------------------------------------------------

            Border heroBorder =
                new Border
                {
                    CornerRadius =
                        new CornerRadius(15),

                    ClipToBounds = true,

                    Margin =
                        new Thickness(
                            0, 0, 0, 14)
                };

            Grid heroGrid =
                new Grid();

            try
            {
                BitmapImage heroImage =
                    new BitmapImage();

                heroImage.BeginInit();

                heroImage.UriSource =
                    new Uri(
                        "pack://application:,,,/Image/ski-dashboard.png",
                        UriKind.Absolute);

                heroImage.CacheOption =
                    BitmapCacheOption.OnLoad;

                heroImage.EndInit();
                heroImage.Freeze();

                heroGrid.Background =
                    new ImageBrush(heroImage)
                    {
                        Stretch =
                            Stretch.UniformToFill,

                        AlignmentX =
                            AlignmentX.Center,

                        AlignmentY =
                            AlignmentY.Center
                    };
            }
            catch
            {
                heroGrid.Background =
                    new SolidColorBrush(
                        Color.FromRgb(
                            30, 79, 140));
            }

            heroGrid.Children.Add(
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromArgb(
                                105, 8, 35, 70))
                });

            StackPanel heroText =
                new StackPanel
                {
                    Margin =
                        new Thickness(
                            30, 0, 30, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            heroText.Children.Add(
                new TextBlock
                {
                    Text = "Chefens översikt",
                    FontSize = 28,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White
                });

            heroText.Children.Add(
                new TextBlock
                {
                    Text =
                        "Företagskunder, betalningar, bokningar och beläggning.",
                    FontSize = 13,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                240, 246, 255)),
                    Margin =
                        new Thickness(
                            0, 6, 0, 0)
                });

            heroGrid.Children.Add(
                heroText);

            heroBorder.Child =
                heroGrid;

            Grid.SetRow(
                heroBorder, 1);

            mainGrid.Children.Add(
                heroBorder);

            // ---------------------------------------------------------
            // NYCKELTAL
            // ---------------------------------------------------------

            TextBlock statisticsTitle =
                new TextBlock
                {
                    Text = "Verksamhetsläge",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55)),
                    Margin =
                        new Thickness(
                            0, 0, 0, 8)
                };

            Grid.SetRow(
                statisticsTitle, 2);

            mainGrid.Children.Add(
                statisticsTitle);

            Grid statisticsGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            0, 0, 0, 16)
                };

            for (int i = 0; i < 4; i++)
            {
                statisticsGrid.ColumnDefinitions.Add(
                    new ColumnDefinition());
            }

            Border companyCard =
                CreateDashboardStatisticCard(
                    "!",
                    "Väntar på godkännande",
                    pendingCompanyCustomers.ToString(),
                    "Företagskunder",
                    "#FFF4E8",
                    "#C56A20");

            companyCard.Margin =
                new Thickness(
                    0, 0, 6, 0);

            companyCard.Cursor =
                Cursors.Hand;

            companyCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowPendingCompanyCustomers();

            Grid.SetColumn(
                companyCard, 0);

            statisticsGrid.Children.Add(
                companyCard);

            Border paymentCard =
                CreateDashboardStatisticCard(
                    "!",
                    "Försenade betalningar",
                    overdueBookingsCount.ToString(),
                    overdueAmount > 0
                        ? $"{overdueAmount:N0} kr förfallet"
                        : "Inget förfallet belopp",
                    "#FDECEC",
                    "#B33A3A");

            paymentCard.Margin =
                new Thickness(
                    2, 0, 4, 0);

            paymentCard.Cursor =
                Cursors.Hand;

            paymentCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowOverduePayments();

            Grid.SetColumn(
                paymentCard, 1);

            statisticsGrid.Children.Add(
                paymentCard);

            Border bookingsCard =
                CreateDashboardStatisticCard(
                    "✓",
                    "Pågående bokningar",
                    activeBookings.ToString(),
                    "Vistelser idag",
                    "#DCEAF7",
                    "#1E4F8C");

            bookingsCard.Margin =
                new Thickness(
                    4, 0, 2, 0);

            bookingsCard.Cursor =
                Cursors.Hand;

            bookingsCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowActiveBookingsToday();

            Grid.SetColumn(
                bookingsCard, 2);

            statisticsGrid.Children.Add(
                bookingsCard);

            Border occupancyCard =
                CreateDashboardStatisticCard(
                    "⌂",
                    "Beläggning",
                    $"{occupancyPercentage:0} %",
                    $"{occupiedToday} av {totalUsableAccommodations} boenden",
                    "#E8F2FF",
                    "#1E4F8C");

            occupancyCard.Margin =
                new Thickness(
                    6, 0, 0, 0);

            occupancyCard.Cursor =
                Cursors.Hand;

            occupancyCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowActiveBookingsToday();

            Grid.SetColumn(
                occupancyCard, 3);

            statisticsGrid.Children.Add(
                occupancyCard);

            Grid.SetRow(
                statisticsGrid, 3);

            mainGrid.Children.Add(
                statisticsGrid);

            // ---------------------------------------------------------
            // KRÄVER ÅTGÄRD
            // ---------------------------------------------------------

            TextBlock actionTitle =
                new TextBlock
                {
                    Text = "Kräver åtgärd",
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55)),
                    Margin =
                        new Thickness(
                            0, 0, 0, 8)
                };

            Grid.SetRow(
                actionTitle, 4);

            mainGrid.Children.Add(
                actionTitle);

            Grid actionGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            0, 0, 0, 12)
                };

            actionGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            actionGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(14)
                });

            actionGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            Border companyActionCard =
                CreateChefActionCard(
                    "Företagskunder",
                    pendingCompanyCustomers == 0
                        ? "Inga företagskunder väntar på godkännande."
                        : $"{pendingCompanyCustomers} företagskunder väntar på rabatt, kreditgräns och godkännande.",
                    pendingCompanyCustomers == 0
                        ? "Visa kunder"
                        : "Granska",
                    pendingCompanyCustomers > 0);

            companyActionCard.Cursor =
                Cursors.Hand;

            companyActionCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowPendingCompanyCustomers();

            Grid.SetColumn(
                companyActionCard, 0);

            actionGrid.Children.Add(
                companyActionCard);

            Border paymentActionCard =
                CreateChefActionCard(
                    "Försenade betalningar",
                    overdueBookingsCount == 0
                        ? "Det finns inga registrerade försenade betalningar."
                        : $"{overdueBookingsCount} bokningar har betalningar som passerat förfallodatum.",
                    "Följ upp",
                    overdueBookingsCount > 0);

            paymentActionCard.Cursor =
                Cursors.Hand;

            paymentActionCard.MouseLeftButtonUp +=
                (sender, e) =>
                    ShowOverduePayments();

            Grid.SetColumn(
                paymentActionCard, 2);

            actionGrid.Children.Add(
                paymentActionCard);

            Grid.SetRow(
                actionGrid, 5);

            mainGrid.Children.Add(
                actionGrid);

            MainContent.Content =
                mainGrid;
        }


        private Border CreateChefActionCard(
            string title,
            string description,
            string actionText,
            bool requiresAttention)
        {
            Border card =
                new Border
                {
                    Background =
                        Brushes.White,

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                219, 228, 240)),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(14),

                    Padding =
                        new Thickness(
                            18, 16, 18, 16)
                };

            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition());

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            Border iconBorder =
                new Border
                {
                    Width = 42,
                    Height = 42,
                    CornerRadius =
                        new CornerRadius(11),
                    Background =
                        new SolidColorBrush(
                            requiresAttention
                                ? Color.FromRgb(
                                    255, 244, 229)
                                : Color.FromRgb(
                                    232, 247, 239)),
                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            iconBorder.Child =
                new TextBlock
                {
                    Text =
                        requiresAttention
                            ? "!"
                            : "✓",

                    FontSize = 18,

                    FontWeight =
                        FontWeights.Bold,

                    Foreground =
                        new SolidColorBrush(
                            requiresAttention
                                ? Color.FromRgb(
                                    196, 106, 32)
                                : Color.FromRgb(
                                    22, 131, 91)),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            grid.Children.Add(
                iconBorder);

            StackPanel textPanel =
                new StackPanel
                {
                    Margin =
                        new Thickness(
                            14, 0, 14, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            textPanel.Children.Add(
                new TextBlock
                {
                    Text = title,
                    FontSize = 14,
                    FontWeight =
                        FontWeights.SemiBold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55))
                });

            textPanel.Children.Add(
                new TextBlock
                {
                    Text = description,
                    FontSize = 11,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),
                    TextWrapping =
                        TextWrapping.Wrap,
                    Margin =
                        new Thickness(
                            0, 4, 0, 0)
                });

            Grid.SetColumn(
                textPanel, 1);

            grid.Children.Add(
                textPanel);

            TextBlock action =
                new TextBlock
                {
                    Text =
                        $"{actionText}  →",

                    FontSize = 12,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            Grid.SetColumn(
                action, 2);

            grid.Children.Add(
                action);

            card.Child =
                grid;

            return card;
        }


        private async void ShowOverduePayments()
        {
            SetActiveMenuButton(
                OverviewButton);

            try
            {
                BookingService bookingService =
                    new BookingService();

                var bookings =
                    await bookingService.GetAllBookingsAsync();

                DateTime today =
                    DateTime.Today;

                var overdueBookings =
                    bookings
                        .Where(b =>
                            b.Status == "Definitiv")
                        .Select(b =>
                            new
                            {
                                Booking = b,
                                PaymentInfo =
                                    CalculatePaymentFollowUp(
                                        b,
                                        today)
                            })
                        .Where(x =>
                            x.PaymentInfo.IsOverdue)
                        .OrderBy(x =>
                            x.PaymentInfo.DueDate)
                        .ThenBy(x =>
                            x.Booking.CustomerName)
                        .ToList();

                Grid mainGrid =
                    CreateOperationsPageBase();

                Button backButton =
                    CreateOverviewBackButton();

                Grid.SetRow(
                    backButton, 0);

                mainGrid.Children.Add(
                    backButton);

                Grid headingGrid =
                    CreateFilteredPageHeading(
                        "Försenade betalningar",
                        "Definitiva bokningar där betalning saknas efter förfallodatum",
                        $"{overdueBookings.Count} försenade");

                Grid.SetRow(
                    headingGrid, 1);

                mainGrid.Children.Add(
                    headingGrid);

                Border contentBorder =
                    new Border
                    {
                        Background =
                            Brushes.White,

                        BorderBrush =
                            new SolidColorBrush(
                                Color.FromRgb(
                                    226, 232, 240)),

                        BorderThickness =
                            new Thickness(1),

                        CornerRadius =
                            new CornerRadius(16),

                        Padding =
                            new Thickness(
                                18, 16, 18, 18)
                    };

                ScrollViewer scrollViewer =
                    new ScrollViewer
                    {
                        VerticalScrollBarVisibility =
                            ScrollBarVisibility.Auto,

                        HorizontalScrollBarVisibility =
                            ScrollBarVisibility.Disabled
                    };

                StackPanel listPanel =
                    new StackPanel();

                if (overdueBookings.Count == 0)
                {
                    listPanel.Children.Add(
                        CreateEmptyState(
                            "Inga försenade betalningar",
                            "Det finns inga definitiva bokningar med obetalda belopp efter förfallodatum."));
                }
                else
                {
                    foreach (var item
                             in overdueBookings)
                    {
                        listPanel.Children.Add(
                            CreateOverduePaymentCard(
                                item.Booking,
                                item.PaymentInfo));
                    }
                }

                scrollViewer.Content =
                    listPanel;

                contentBorder.Child =
                    scrollViewer;

                Grid.SetRow(
                    contentBorder, 2);

                mainGrid.Children.Add(
                    contentBorder);

                MainContent.Content =
                    mainGrid;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Försenade betalningar kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private Border CreateOverduePaymentCard(
            Booking booking,
            PaymentFollowUpInfo paymentInfo)
        {
            Border card =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                226, 232, 240)),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(13),

                    Padding =
                        new Thickness(
                            18, 15, 18, 15),

                    Margin =
                        new Thickness(
                            0, 0, 0, 10)
                };

            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            2,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.15,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.15,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            StackPanel customerPanel =
                new StackPanel
                {
                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            customerPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        string.IsNullOrWhiteSpace(
                            booking.CustomerName)
                            ? "Okänd kund"
                            : booking.CustomerName,

                    FontSize = 14,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 41, 59))
                });

            customerPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        booking.BookingNumber,

                    FontSize = 10,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            Grid.SetColumn(
                customerPanel, 0);

            grid.Children.Add(
                customerPanel);

            StackPanel dueDatePanel =
                CreateOperationInfoPanel(
                    "FÖRFALLODATUM",
                    paymentInfo.DueDate.HasValue
                        ? paymentInfo.DueDate.Value.ToString(
                            "yyyy-MM-dd")
                        : "–");

            Grid.SetColumn(
                dueDatePanel, 1);

            grid.Children.Add(
                dueDatePanel);

            StackPanel amountPanel =
                CreateOperationInfoPanel(
                    "FÖRFALLET BELOPP",
                    $"{paymentInfo.OverdueAmount:N0} kr");

            Grid.SetColumn(
                amountPanel, 2);

            grid.Children.Add(
                amountPanel);

            Border statusBadge =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                254, 226, 226)),

                    CornerRadius =
                        new CornerRadius(12),

                    Padding =
                        new Thickness(
                            10, 5, 10, 5),

                    Margin =
                        new Thickness(
                            8, 0, 12, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            statusBadge.Child =
                new TextBlock
                {
                    Text = "Försenad",

                    FontSize = 10,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                185, 28, 28))
                };

            Grid.SetColumn(
                statusBadge, 3);

            grid.Children.Add(
                statusBadge);

            Button detailsButton =
                new Button
                {
                    Content =
                        "Visa bokning  →",

                    FontSize = 11,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    Background =
                        Brushes.Transparent,

                    BorderThickness =
                        new Thickness(0),

                    Cursor =
                        Cursors.Hand,

                    Padding =
                        new Thickness(
                            8, 5, 0, 5),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            detailsButton.Click +=
                (sender, e) =>
                    BookingsView_BookingDetailsRequested(
                        null,
                        booking);

            Grid.SetColumn(
                detailsButton, 4);

            grid.Children.Add(
                detailsButton);

            card.Child =
                grid;

            return card;
        }


        // =========================================================
        // GEMENSAM BETALNINGSLOGIK FÖR UPPFÖLJNING
        // =========================================================

        private PaymentFollowUpInfo CalculatePaymentFollowUp(
            Booking booking,
            DateTime today)
        {
            decimal totalAmount =
                Math.Max(
                    0m,
                    booking.TotalPrice);

            decimal paidAmount =
                booking.Payments == null
                    ? 0m
                    : booking.Payments
                        .Where(p =>
                            p.Status == "Betald" ||
                            p.Status == "Delbetald")
                        .Sum(p =>
                            p.Amount);

            if (paidAmount < 0)
            {
                paidAmount = 0;
            }

            if (paidAmount > totalAmount)
            {
                paidAmount = totalAmount;
            }

            decimal remainingAmount =
                totalAmount - paidAmount;

            PaymentFollowUpInfo result =
                new PaymentFollowUpInfo
                {
                    PaidAmount =
                        paidAmount,

                    RemainingAmount =
                        remainingAmount,

                    Status =
                        paidAmount > 0
                            ? "Delbetald"
                            : "Obetald"
                };

            // Preliminära och avbokade bokningar ska inte
            // behandlas som försenade betalningar.
            if (booking.Status != "Definitiv")
            {
                result.Status =
                    booking.Status;

                return result;
            }

            if (totalAmount <= 0 ||
                remainingAmount <= 0)
            {
                result.Status =
                    "Betald";

                return result;
            }

            decimal firstPaymentAmount =
                Math.Round(
                    totalAmount * 0.20m,
                    2,
                    MidpointRounding.AwayFromZero);

            DateTime firstDueDate =
                booking.CreatedAt.Date;

            bool hasCancellationProtection =
                booking.BookingItems != null &&
                booking.BookingItems.Any(item =>
                    item.ServiceType == "CancellationProtection" &&
                    item.Status != "Avbokad");

            DateTime finalDueDate =
                hasCancellationProtection
                    ? booking.CheckInDate.Date.AddDays(-5)
                    : booking.CheckInDate.Date.AddDays(-30);

            bool immediatePayment =
                booking.CreatedAt.Date >=
                booking.CheckInDate.Date.AddDays(-30);

            DateTime currentDueDate;
            decimal overdueAmount;

            if (immediatePayment)
            {
                currentDueDate =
                    booking.CreatedAt.Date;

                overdueAmount =
                    remainingAmount;
            }
            else if (paidAmount <
                     firstPaymentAmount)
            {
                currentDueDate =
                    firstDueDate;

                overdueAmount =
                    firstPaymentAmount -
                    paidAmount;

                if (overdueAmount >
                    remainingAmount)
                {
                    overdueAmount =
                        remainingAmount;
                }
            }
            else
            {
                currentDueDate =
                    finalDueDate;

                overdueAmount =
                    remainingAmount;
            }

            if (overdueAmount < 0)
            {
                overdueAmount = 0;
            }

            result.DueDate =
                currentDueDate;

            result.OverdueAmount =
                overdueAmount;

            result.IsOverdue =
                overdueAmount > 0 &&
                currentDueDate.Date <
                today.Date;

            if (result.IsOverdue)
            {
                result.Status =
                    "Försenad";
            }

            return result;
        }


        private sealed class PaymentFollowUpInfo
        {
            public bool IsOverdue { get; set; }

            public DateTime? DueDate { get; set; }

            public decimal OverdueAmount { get; set; }

            public decimal PaidAmount { get; set; }

            public decimal RemainingAmount { get; set; }

            public string Status { get; set; } = "";
        }


        // =========================================================
        // BOENDEN SOM BEHÖVER STÄDAS
        // =========================================================

        private async void ShowAccommodationsNeedingCleaning()
        {
            SetActiveMenuButton(OverviewButton);

            try
            {
                AccommodationService accommodationService =
                    new AccommodationService();

                var accommodations =
                    await accommodationService.GetAllAccommodationsAsync();

                var accommodationsNeedingCleaning = accommodations
                    .Where(a =>
                        a.IsActive &&
                        a.Status == "Behöver städas")
                    .OrderBy(a => a.AccommodationNumber)
                    .ToList();

                Grid mainGrid = CreateOperationsPageBase();

                Button backButton = CreateOverviewBackButton();
                Grid.SetRow(backButton, 0);
                mainGrid.Children.Add(backButton);

                Grid headingGrid = CreateFilteredPageHeading(
                    "Boenden som behöver städas",
                    "Utcheckade boenden som väntar på städning",
                    $"{accommodationsNeedingCleaning.Count} väntar");

                Grid.SetRow(headingGrid, 1);
                mainGrid.Children.Add(headingGrid);

                Border contentBorder = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(18, 16, 18, 18)
                };

                ScrollViewer scrollViewer = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                };

                StackPanel listPanel = new StackPanel();

                if (accommodationsNeedingCleaning.Count == 0)
                {
                    listPanel.Children.Add(CreateEmptyState(
                        "Inga boenden väntar på städning",
                        "Alla utcheckade boenden är markerade som städade."));
                }
                else
                {
                    foreach (Accommodation accommodation
                             in accommodationsNeedingCleaning)
                    {
                        Border card = CreateCleaningAccommodationCard(accommodation);
                        listPanel.Children.Add(card);
                    }
                }

                scrollViewer.Content = listPanel;
                contentBorder.Child = scrollViewer;
                Grid.SetRow(contentBorder, 2);
                mainGrid.Children.Add(contentBorder);

                MainContent.Content = mainGrid;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Boenden som behöver städas kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private Border CreateCleaningAccommodationCard(
            Accommodation accommodation)
        {
            Border card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(18, 15, 18, 15),
                Margin = new Thickness(0, 0, 0, 10)
            };

            Grid grid = new Grid();

            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1.3, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(2, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1.4, GridUnitType.Star)
            });
            grid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            StackPanel numberPanel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };

            numberPanel.Children.Add(new TextBlock
            {
                Text = accommodation.AccommodationNumber,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
            });

            numberPanel.Children.Add(new TextBlock
            {
                Text = "Boendenummer",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 3, 0, 0)
            });

            Grid.SetColumn(numberPanel, 0);
            grid.Children.Add(numberPanel);

            string typeName =
                accommodation.AccommodationType?.Name ?? "Boende";

            StackPanel typePanel = CreateOperationInfoPanel(
                "TYP",
                typeName);

            Grid.SetColumn(typePanel, 1);
            grid.Children.Add(typePanel);

            Border statusBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 237, 213)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };

            statusBadge.Child = new TextBlock
            {
                Text = "Behöver städas",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 83, 9))
            };

            Grid.SetColumn(statusBadge, 2);
            grid.Children.Add(statusBadge);

            Button cleanedButton = new Button
            {
                Content = "Markera som städad",
                Height = 36,
                Padding = new Thickness(14, 5, 14, 5),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(47, 133, 90)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(47, 133, 90)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Margin = new Thickness(14, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            cleanedButton.Click += async (sender, e) =>
            {
                MessageBoxResult result = MessageBox.Show(
                    $"Markera {accommodation.AccommodationNumber} som städad och tillgänglig?",
                    "Bekräfta städning",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                {
                    return;
                }

                try
                {
                    AccommodationService service = new AccommodationService();
                    accommodation.Status = "Tillgänglig";
                    await service.UpdateAccommodationAsync(accommodation);
                    ShowAccommodationsNeedingCleaning();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Boendets städstatus kunde inte uppdateras.\n\n" +
                        ex.Message,
                        "Fel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            };

            Grid.SetColumn(cleanedButton, 3);
            grid.Children.Add(cleanedButton);

            card.Child = grid;
            return card;
        }


        // =========================================================
        // DASHBOARD-NOTISER
        // =========================================================

        private Border CreateDashboardNotificationCard(
            Border baseCard,
            string notificationKey,
            int currentCount)
        {
            Border wrapper = new Border
            {
                Background = Brushes.Transparent,
                Height = baseCard.Height
            };

            Grid wrapperGrid = new Grid();
            wrapperGrid.Children.Add(baseCard);

            Border notificationBadge =
                CreateNotificationBadge(
                    notificationKey,
                    currentCount);

            if (notificationBadge.Visibility == Visibility.Visible)
            {
                wrapperGrid.Children.Add(notificationBadge);
            }

            wrapper.Child = wrapperGrid;
            return wrapper;
        }


        private Border CreateNotificationBadge(
            string notificationKey,
            int currentCount)
        {
            int unseenCount =
                GetUnseenNotificationCount(
                    notificationKey,
                    currentCount);

            Border badge = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(
                    Color.FromRgb(220, 38, 38)),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -9, -9, 0),
                Visibility = unseenCount > 0
                    ? Visibility.Visible
                    : Visibility.Collapsed
            };

            Panel.SetZIndex(badge, 10);

            badge.Child = new TextBlock
            {
                Text = unseenCount > 99
                    ? "99+"
                    : unseenCount.ToString(),
                FontSize = unseenCount > 99 ? 8 : 10,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            return badge;
        }


        private int GetUnseenNotificationCount(
            string notificationKey,
            int currentCount)
        {
            if (currentCount <= 0)
            {
                ResetSeenNotificationCount(notificationKey);
                return 0;
            }

            int seenCount =
                GetSeenNotificationCount(notificationKey);

            if (seenCount > currentCount)
            {
                SetSeenNotificationCount(
                    notificationKey,
                    currentCount);

                seenCount = currentCount;
            }

            return Math.Max(
                0,
                currentCount - seenCount);
        }


        private int GetSeenNotificationCount(
            string notificationKey)
        {
            return notificationKey switch
            {
                "arrivals" =>
                    notificationState.ArrivalsSeenCount,

                "departures" =>
                    notificationState.DeparturesSeenCount,

                "cleaning" =>
                    notificationState.CleaningSeenCount,

                "companies" =>
                    notificationState.CompaniesSeenCount,

                _ => 0
            };
        }


        private void MarkNotificationAsSeen(
            string notificationKey,
            int currentCount)
        {
            SetSeenNotificationCount(
                notificationKey,
                Math.Max(0, currentCount));

            SaveNotificationState();
        }


        private void ResetSeenNotificationCount(
            string notificationKey)
        {
            if (GetSeenNotificationCount(notificationKey) == 0)
            {
                return;
            }

            SetSeenNotificationCount(
                notificationKey,
                0);

            SaveNotificationState();
        }


        private void SetSeenNotificationCount(
            string notificationKey,
            int count)
        {
            switch (notificationKey)
            {
                case "arrivals":
                    notificationState.ArrivalsSeenCount = count;
                    break;

                case "departures":
                    notificationState.DeparturesSeenCount = count;
                    break;

                case "cleaning":
                    notificationState.CleaningSeenCount = count;
                    break;

                case "companies":
                    notificationState.CompaniesSeenCount = count;
                    break;
            }
        }


        private void LoadNotificationState()
        {
            try
            {
                if (!File.Exists(notificationStateFilePath))
                {
                    notificationState =
                        new DashboardNotificationState();

                    return;
                }

                string json =
                    File.ReadAllText(
                        notificationStateFilePath);

                DashboardNotificationState? loadedState =
                    JsonSerializer.Deserialize<DashboardNotificationState>(
                        json);

                notificationState =
                    loadedState ??
                    new DashboardNotificationState();
            }
            catch
            {
                notificationState =
                    new DashboardNotificationState();
            }
        }


        private void SaveNotificationState()
        {
            try
            {
                string? directory =
                    Path.GetDirectoryName(
                        notificationStateFilePath);

                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json =
                    JsonSerializer.Serialize(
                        notificationState,
                        new JsonSerializerOptions
                        {
                            WriteIndented = true
                        });

                File.WriteAllText(
                    notificationStateFilePath,
                    json);
            }
            catch
            {
                // Notiser får aldrig stoppa resten av systemet.
            }
        }


        private sealed class DashboardNotificationState
        {
            public int ArrivalsSeenCount { get; set; }
            public int DeparturesSeenCount { get; set; }
            public int CleaningSeenCount { get; set; }
            public int CompaniesSeenCount { get; set; }
        }


        // =========================================================
        // STATISTIKKORT
        // =========================================================

        private Border CreateDashboardStatisticCard(
            string icon,
            string title,
            string value,
            string description,
            string backgroundColor,
            string accentColor)
        {
            Brush backgroundBrush =
                (Brush)new BrushConverter()
                    .ConvertFromString(
                        backgroundColor)!;

            Brush accentBrush =
                (Brush)new BrushConverter()
                    .ConvertFromString(
                        accentColor)!;


            Border card =
                new Border
                {
                    Background =
                        backgroundBrush,

                    CornerRadius =
                        new CornerRadius(14),

                    Padding =
                        new Thickness(
                            14, 12, 14, 12),

                    Height = 92
                };


            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition());


            Border iconBorder =
                new Border
                {
                    Width = 38,
                    Height = 38,

                    CornerRadius =
                        new CornerRadius(19),

                    Background =
                        new SolidColorBrush(
                            Color.FromArgb(
                                28,
                                30,
                                79,
                                140)),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            iconBorder.Child =
                new TextBlock
                {
                    Text =
                        icon,

                    FontSize = 17,

                    Foreground =
                        accentBrush,

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            grid.Children.Add(
                iconBorder);


            StackPanel textPanel =
                new StackPanel
                {
                    Margin =
                        new Thickness(
                            11, 0, 0, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            textPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        title,

                    FontSize = 11,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                71, 85, 105))
                });

            textPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        value,

                    FontSize = 22,

                    FontWeight =
                        FontWeights.Bold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                15, 23, 42))
                });

            textPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        description,

                    FontSize = 9,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139))
                });

            Grid.SetColumn(
                textPanel, 1);

            grid.Children.Add(
                textPanel);

            card.Child =
                grid;

            return card;
        }


        // =========================================================
        // SNABBÅTGÄRDER
        // =========================================================

        private Button CreateDashboardQuickButton(
            string icon,
            string title,
            string description)
        {
            Button button =
                new Button
                {
                    Height = 70,

                    Background =
                        Brushes.White,

                    BorderThickness =
                        new Thickness(1),

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                220, 228, 238)),

                    Cursor =
                        Cursors.Hand,

                    HorizontalContentAlignment =
                        HorizontalAlignment.Stretch,

                    Padding =
                        new Thickness(
                            14, 8, 14, 8)
                };


            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition());

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });


            Border iconBorder =
                new Border
                {
                    Width = 36,
                    Height = 36,

                    CornerRadius =
                        new CornerRadius(10),

                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                232, 242, 255)),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            iconBorder.Child =
                new TextBlock
                {
                    Text =
                        icon,

                    FontSize = 16,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            grid.Children.Add(
                iconBorder);


            StackPanel textPanel =
                new StackPanel
                {
                    Margin =
                        new Thickness(
                            11, 0, 0, 0),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            textPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        title,

                    FontSize = 13,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55))
                });

            textPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        description,

                    FontSize = 9,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    Margin =
                        new Thickness(
                            0, 2, 0, 0)
                });

            Grid.SetColumn(
                textPanel, 1);

            grid.Children.Add(
                textPanel);


            TextBlock arrow =
                new TextBlock
                {
                    Text = "›",

                    FontSize = 22,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    VerticalAlignment =
                        VerticalAlignment.Center,

                    Margin =
                        new Thickness(
                            10, 0, 2, 0)
                };

            Grid.SetColumn(
                arrow, 2);

            grid.Children.Add(
                arrow);

            button.Content =
                grid;

            return button;
        }


        // =========================================================
        // KUNDER
        // =========================================================

        private void ShowCompanyCustomers()
        {
            SetActiveMenuButton(
                OverviewButton);

            CompanyCustomersView companyCustomersView =
                new CompanyCustomersView();

            companyCustomersView.BackRequested +=
                CompanyCustomersView_BackRequested;

            MainContent.Content =
                companyCustomersView;
        }


        private void CompanyCustomersView_BackRequested(
            object? sender,
            EventArgs e)
        {
            ShowOverview();
        }


        private void ShowPendingCompanyCustomers()
        {
            SetActiveMenuButton(
                CustomersButton);

            CustomersView customersView =
                new CustomersView(true);

            customersView.CustomerDetailsRequested +=
                CustomersView_CustomerDetailsRequested;

            MainContent.Content =
                customersView;
        }


        private void ShowCustomers()
        {
            SetActiveMenuButton(
                CustomersButton);

            if (cachedCustomersView == null)
            {
                cachedCustomersView = new CustomersView(false, currentUser.Role == UserRole.Ekonomi);
                cachedCustomersView.NewCustomerRequested +=
                    CustomersView_NewCustomerRequested;
                cachedCustomersView.CustomerDetailsRequested +=
                    CustomersView_CustomerDetailsRequested;
            }

            MainContent.Content = cachedCustomersView;
        }


        private void ShowNewCustomerForm()
        {
            if (currentUser.Role == UserRole.Ekonomi) return;
            SetActiveMenuButton(
                CustomersButton);

            CustomerService customerService =
                new CustomerService();

            CustomerFormView customerFormView =
                new CustomerFormView(
                    customerService);

            customerFormView.CustomerSaved +=
                CustomerFormView_CustomerSaved;

            customerFormView.CancelRequested +=
                CustomerFormView_CancelRequested;

            MainContent.Content =
                customerFormView;
        }


        private void ShowCustomerDetails(
            Customer customer)
        {
            SetActiveMenuButton(
                CustomersButton);

            CustomerService customerService =
                new CustomerService();

            CustomerDetailsView customerDetailsView =
                new CustomerDetailsView(
                    customerService,
                    customer,
                    currentUser);

            customerDetailsView.BackRequested +=
                CustomerDetailsView_BackRequested;

            customerDetailsView.CustomerChanged +=
                CustomerDetailsView_CustomerChanged;

            customerDetailsView.CustomerDeleted +=
                CustomerDetailsView_CustomerDeleted;

            MainContent.Content =
                customerDetailsView;
        }


        private void CustomersView_NewCustomerRequested(
            object? sender,
            EventArgs e)
        {
            ShowNewCustomerForm();
        }


        private void CustomersView_CustomerDetailsRequested(
            object? sender,
            Customer customer)
        {
            ShowCustomerDetails(
                customer);
        }


        private void CustomerFormView_CustomerSaved(
            object? sender,
            EventArgs e)
        {
            ShowCustomers();
        }


        private void CustomerFormView_CancelRequested(
            object? sender,
            EventArgs e)
        {
            ShowCustomers();
        }


        private void CustomerDetailsView_BackRequested(
            object? sender,
            EventArgs e)
        {
            ShowCustomers();
        }


        private void CustomerDetailsView_CustomerChanged(
            object? sender,
            EventArgs e)
        {
            // Kunden är redan uppdaterad.
        }


        private void CustomerDetailsView_CustomerDeleted(
            object? sender,
            EventArgs e)
        {
            // Kunden är redan borttagen.
        }


        // =========================================================
        // DAGENS ANKOMSTER
        // =========================================================

        private async void ShowTodayArrivals()
        {
            SetActiveMenuButton(OverviewButton);

            try
            {
                BookingService bookingService =
                    new BookingService();

                var allBookings =
                    await bookingService.GetAllBookingsAsync();

                DateTime today =
                    DateTime.Today;

                var arrivals =
                    allBookings
                        .Where(b =>
                            b.CheckInDate.Date == today &&
                            b.Status != "Avbokad")
                        .OrderBy(b => b.CheckedInAt.HasValue)
                        .ThenBy(b => b.CustomerName)
                        .ToList();

                ShowBookingOperationsPage(
                    "Dagens ankomster",
                    $"{arrivals.Count} bokningar med ankomst idag",
                    $"{arrivals.Count} ankomster",
                    arrivals,
                    "arrival");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Dagens ankomster kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // DAGENS AVGÅNGAR
        // =========================================================

        private async void ShowTodayDepartures()
        {
            SetActiveMenuButton(OverviewButton);

            try
            {
                BookingService bookingService =
                    new BookingService();

                var allBookings =
                    await bookingService.GetAllBookingsAsync();

                DateTime today =
                    DateTime.Today;

                var departures =
                    allBookings
                        .Where(b =>
                            b.CheckOutDate.Date == today &&
                            b.Status != "Avbokad")
                        .OrderBy(b => b.CheckedOutAt.HasValue)
                        .ThenBy(b => b.CustomerName)
                        .ToList();

                int remainingToCheckOut =
                    departures.Count(b =>
                        b.CheckedInAt.HasValue &&
                        !b.CheckedOutAt.HasValue &&
                        b.Status == "Definitiv");

                ShowBookingOperationsPage(
                    "Dagens avgångar",
                    $"{departures.Count} avgångar idag • {remainingToCheckOut} kvar att checka ut",
                    $"{remainingToCheckOut} kvar",
                    departures,
                    "departure");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Dagens avgångar kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // PÅGÅENDE VISTELSER IDAG
        // =========================================================

        private async void ShowActiveBookingsToday()
        {
            SetActiveMenuButton(OverviewButton);

            try
            {
                // Hämtar pågående vistelser via servicen (vyn känner inte till databasen).
                List<Booking> activeBookings =
                    await new DashboardDataService().GetActiveBookingsTodayAsync();

                ShowBookingOperationsPage(
                    "Pågående vistelser",
                    $"{activeBookings.Count} gäster/bokningar som bor här idag",
                    $"{activeBookings.Count} pågående",
                    activeBookings,
                    "active");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Pågående vistelser kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // LEDIGA BOENDEN IDAG
        // =========================================================

        private async void ShowAvailableAccommodationsToday()
        {
            SetActiveMenuButton(OverviewButton);

            try
            {
                // Hämtar dagens lediga boenden via servicen (vyn känner inte till databasen).
                List<Accommodation> available =
                    await new DashboardDataService().GetAvailableAccommodationsTodayAsync();

                Grid mainGrid =
                    CreateOperationsPageBase();

                Button backButton =
                    CreateOverviewBackButton();

                Grid.SetRow(
                    backButton, 0);

                mainGrid.Children.Add(
                    backButton);

                Grid headingGrid =
                    CreateFilteredPageHeading(
                        "Lediga boenden",
                        $"{available.Count} boenden är lediga idag",
                        $"{available.Count} lediga");

                Grid.SetRow(
                    headingGrid, 1);

                mainGrid.Children.Add(
                    headingGrid);

                Border contentBorder =
                    new Border
                    {
                        Background =
                            Brushes.White,

                        BorderBrush =
                            new SolidColorBrush(
                                Color.FromRgb(
                                    226, 232, 240)),

                        BorderThickness =
                            new Thickness(1),

                        CornerRadius =
                            new CornerRadius(16),

                        Padding =
                            new Thickness(
                                18, 16, 18, 18)
                    };

                ScrollViewer scrollViewer =
                    new ScrollViewer
                    {
                        VerticalScrollBarVisibility =
                            ScrollBarVisibility.Auto,

                        HorizontalScrollBarVisibility =
                            ScrollBarVisibility.Disabled
                    };

                StackPanel listPanel =
                    new StackPanel();

                if (available.Count == 0)
                {
                    listPanel.Children.Add(
                        CreateEmptyState(
                            "Inga lediga boenden",
                            "Alla tillgängliga boenden är upptagna idag."));
                }
                else
                {
                    foreach (Accommodation accommodation
                             in available)
                    {
                        Border card =
                            CreateAccommodationOperationCard(
                                accommodation);

                        listPanel.Children.Add(
                            card);
                    }
                }

                scrollViewer.Content =
                    listPanel;

                contentBorder.Child =
                    scrollViewer;

                Grid.SetRow(
                    contentBorder, 2);

                mainGrid.Children.Add(
                    contentBorder);

                MainContent.Content =
                    mainGrid;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Lediga boenden kunde inte hämtas.\n\n" +
                    ex.Message,
                    "Fel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =========================================================
        // GEMENSAM SIDA FÖR RECEPTIONENS BOKNINGSLISTOR
        // =========================================================

        private void ShowBookingOperationsPage(
            string title,
            string subtitle,
            string badgeText,
            List<Booking> bookings,
            string pageType)
        {
            SetActiveMenuButton(
                OverviewButton);

            Grid mainGrid =
                CreateOperationsPageBase();

            Button backButton =
                CreateOverviewBackButton();

            Grid.SetRow(
                backButton, 0);

            mainGrid.Children.Add(
                backButton);

            Grid headingGrid =
                CreateFilteredPageHeading(
                    title,
                    subtitle,
                    badgeText);

            Grid.SetRow(
                headingGrid, 1);

            mainGrid.Children.Add(
                headingGrid);

            Border contentBorder =
                new Border
                {
                    Background =
                        Brushes.White,

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                226, 232, 240)),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(16),

                    Padding =
                        new Thickness(
                            18, 16, 18, 18)
                };

            ScrollViewer scrollViewer =
                new ScrollViewer
                {
                    VerticalScrollBarVisibility =
                        ScrollBarVisibility.Auto,

                    HorizontalScrollBarVisibility =
                        ScrollBarVisibility.Disabled
                };

            StackPanel listPanel =
                new StackPanel();

            if (bookings.Count == 0)
            {
                string emptyTitle =
                    pageType == "arrival"
                        ? "Inga ankomster idag"
                        : pageType == "departure"
                            ? "Inga avgångar idag"
                            : "Inga pågående vistelser";

                string emptyDescription =
                    pageType == "arrival"
                        ? "Det finns inga bokningar med ankomst idag."
                        : pageType == "departure"
                            ? "Det finns inga bokningar med avgång idag."
                            : "Det finns inga gäster med pågående vistelse idag.";

                listPanel.Children.Add(
                    CreateEmptyState(
                        emptyTitle,
                        emptyDescription));
            }
            else
            {
                foreach (Booking booking
                         in bookings)
                {
                    Border card =
                        CreateBookingOperationCard(
                            booking,
                            pageType);

                    listPanel.Children.Add(
                        card);
                }
            }

            scrollViewer.Content =
                listPanel;

            contentBorder.Child =
                scrollViewer;

            Grid.SetRow(
                contentBorder, 2);

            mainGrid.Children.Add(
                contentBorder);

            MainContent.Content =
                mainGrid;
        }


        // =========================================================
        // GEMENSAM GRUNDLAYOUT
        // =========================================================

        private Grid CreateOperationsPageBase()
        {
            Grid mainGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            30, 22, 30, 24)
                };

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height =
                        GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height =
                        GridLength.Auto
                });

            mainGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height =
                        new GridLength(
                            1,
                            GridUnitType.Star)
                });

            return mainGrid;
        }


        // =========================================================
        // BOKNINGSKORT
        // =========================================================

        private Border CreateBookingOperationCard(
            Booking booking,
            string pageType)
        {
            Border card =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                226, 232, 240)),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(13),

                    Padding =
                        new Thickness(
                            18, 15, 18, 15),

                    Margin =
                        new Thickness(
                            0, 0, 0, 10)
                };

            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            2.2,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.15,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.35,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.2,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });


            // ---------------------------------------------------------
            // KUND OCH BOKNINGSNUMMER
            // ---------------------------------------------------------

            StackPanel customerPanel =
                new StackPanel
                {
                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            customerPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        string.IsNullOrWhiteSpace(
                            booking.CustomerName)
                            ? "Okänd kund"
                            : booking.CustomerName,

                    FontSize = 15,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 41, 59))
                });

            customerPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        booking.BookingNumber,

                    FontSize = 11,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            Grid.SetColumn(
                customerPanel, 0);

            grid.Children.Add(
                customerPanel);


            // ---------------------------------------------------------
            // BOENDE
            // ---------------------------------------------------------

            StackPanel accommodationPanel =
                CreateOperationInfoPanel(
                    "BOENDE",
                    string.IsNullOrWhiteSpace(
                        booking.AccommodationNumber)
                        ? "–"
                        : booking.AccommodationNumber);

            Grid.SetColumn(
                accommodationPanel, 1);

            grid.Children.Add(
                accommodationPanel);


            // ---------------------------------------------------------
            // DATUM
            // ---------------------------------------------------------

            string dateText =
                $"{booking.CheckInDate:dd MMM} – " +
                $"{booking.CheckOutDate:dd MMM}";

            StackPanel datePanel =
                CreateOperationInfoPanel(
                    "VISTELSE",
                    dateText);

            Grid.SetColumn(
                datePanel, 2);

            grid.Children.Add(
                datePanel);


            // ---------------------------------------------------------
            // GÄSTER
            // ---------------------------------------------------------

            string guestText =
                booking.NumberOfGuests == 1
                    ? "1 gäst"
                    : $"{booking.NumberOfGuests} gäster";

            StackPanel guestPanel =
                CreateOperationInfoPanel(
                    "GÄSTER",
                    guestText);

            Grid.SetColumn(
                guestPanel, 3);

            grid.Children.Add(
                guestPanel);


            // ---------------------------------------------------------
            // STATUS OCH ÅTGÄRD
            // ---------------------------------------------------------

            StackPanel actionPanel =
                new StackPanel
                {
                    MinWidth = 150,

                    HorizontalAlignment =
                        HorizontalAlignment.Right,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            Border statusBadge =
                CreateCheckStatusBadge(
                    booking,
                    pageType);

            actionPanel.Children.Add(
                statusBadge);

            if (pageType == "arrival")
            {
                Button checkInButton =
                    CreateCheckActionButton(
                        booking.CheckedInAt.HasValue
                            ? "✓ Incheckad"
                            : "Checka in",
                        "#1E4F8C");

                checkInButton.IsEnabled =
                    !booking.CheckedInAt.HasValue &&
                    !booking.CheckedOutAt.HasValue &&
                    booking.Status == "Definitiv";

                checkInButton.Opacity =
                    checkInButton.IsEnabled
                        ? 1
                        : 0.58;

                checkInButton.Margin =
                    new Thickness(
                        0, 8, 0, 0);

                checkInButton.Click +=
                    async (sender, e) =>
                    {
                        MessageBoxResult result =
                            MessageBox.Show(
                                $"Checka in {booking.CustomerName}?\n\n" +
                                $"Bokning: {booking.BookingNumber}\n" +
                                $"Boende: {booking.AccommodationNumber}",
                                "Bekräfta incheckning",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);

                        if (result !=
                            MessageBoxResult.Yes)
                        {
                            return;
                        }

                        try
                        {
                            BookingService service =
                                new BookingService();

                            await service.CheckInBookingAsync(
                                booking.BookingId);

                            MessageBox.Show(
                                $"{booking.CustomerName} är nu incheckad.",
                                "Incheckning klar",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);

                            ShowTodayArrivals();
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(
                                "Incheckningen kunde inte genomföras.\n\n" +
                                ex.Message,
                                "Incheckning misslyckades",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error);
                        }
                    };

                actionPanel.Children.Add(
                    checkInButton);
            }
            else if (pageType == "departure")
            {
                if (booking.CheckedOutAt.HasValue)
                {
                    TextBlock checkedOutTimeText =
                        new TextBlock
                        {
                            Text = $"Utcheckad {booking.CheckedOutAt.Value:HH:mm}",
                            FontSize = 10,
                            Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Margin = new Thickness(0, 6, 0, 0)
                        };

                    actionPanel.Children.Add(checkedOutTimeText);
                }
                else if (booking.CheckedInAt.HasValue &&
                         booking.Status == "Definitiv")
                {
                    Button checkOutButton =
                        CreateCheckActionButton(
                            "Checka ut",
                            "#C56A20");

                    checkOutButton.Margin =
                        new Thickness(0, 8, 0, 0);

                    checkOutButton.Click +=
                        async (sender, e) =>
                        {
                            MessageBoxResult result =
                                MessageBox.Show(
                                    $"Checka ut {booking.CustomerName}?\n\n" +
                                    $"Bokning: {booking.BookingNumber}\n" +
                                    $"Boende: {booking.AccommodationNumber}",
                                    "Bekräfta utcheckning",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Question);

                            if (result != MessageBoxResult.Yes)
                            {
                                return;
                            }

                            try
                            {
                                BookingService service = new BookingService();
                                await service.CheckOutBookingAsync(booking.BookingId);

                                MessageBox.Show(
                                    $"{booking.CustomerName} är nu utcheckad.",
                                    "Utcheckning klar",
                                    MessageBoxButton.OK,
                                    MessageBoxImage.Information);

                                ShowTodayDepartures();
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show(
                                    "Utcheckningen kunde inte genomföras.\n\n" + ex.Message,
                                    "Utcheckning misslyckades",
                                    MessageBoxButton.OK,
                                    MessageBoxImage.Error);
                            }
                        };

                    actionPanel.Children.Add(checkOutButton);
                }
                else
                {
                    TextBlock notCheckedInText =
                        new TextBlock
                        {
                            Text = "Måste checkas in först",
                            FontSize = 10,
                            Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Margin = new Thickness(0, 6, 0, 0)
                        };

                    actionPanel.Children.Add(notCheckedInText);
                }
            }

            Button detailsButton =
                new Button
                {
                    Content =
                        "Visa bokning",

                    FontSize = 11,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    Background =
                        Brushes.Transparent,

                    BorderThickness =
                        new Thickness(0),

                    Cursor =
                        Cursors.Hand,

                    HorizontalAlignment =
                        HorizontalAlignment.Right,

                    Padding =
                        new Thickness(
                            2, 4, 2, 4),

                    Margin =
                        new Thickness(
                            0, 5, 0, 0)
                };

            detailsButton.Click +=
                (sender, e) =>
                {
                    BookingsView_BookingDetailsRequested(
                        null,
                        booking);
                };

            actionPanel.Children.Add(
                detailsButton);

            Grid.SetColumn(
                actionPanel, 4);

            grid.Children.Add(
                actionPanel);

            card.Child =
                grid;

            return card;
        }


        // =========================================================
        // BOENDEKORT
        // =========================================================

        private Border CreateAccommodationOperationCard(
            Accommodation accommodation)
        {
            Border card =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),

                    BorderBrush =
                        new SolidColorBrush(
                            Color.FromRgb(
                                226, 232, 240)),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(13),

                    Padding =
                        new Thickness(
                            18, 15, 18, 15),

                    Margin =
                        new Thickness(
                            0, 0, 0, 10)
                };

            Grid grid =
                new Grid();

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1.5,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            2,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1,
                            GridUnitType.Star)
                });

            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });


            StackPanel numberPanel =
                new StackPanel
                {
                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            numberPanel.Children.Add(
                new TextBlock
                {
                    Text =
                        accommodation.AccommodationNumber,

                    FontSize = 16,

                    FontWeight =
                        FontWeights.Bold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 41, 59))
                });

            numberPanel.Children.Add(
                new TextBlock
                {
                    Text = "Boendenummer",

                    FontSize = 10,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            Grid.SetColumn(
                numberPanel, 0);

            grid.Children.Add(
                numberPanel);


            string typeName =
                accommodation.AccommodationType?.Name
                ?? "Boende";

            StackPanel typePanel =
                CreateOperationInfoPanel(
                    "TYP",
                    typeName);

            Grid.SetColumn(
                typePanel, 1);

            grid.Children.Add(
                typePanel);


            Border availableBadge =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                220, 252, 231)),

                    CornerRadius =
                        new CornerRadius(12),

                    Padding =
                        new Thickness(
                            10, 5, 10, 5),

                    HorizontalAlignment =
                        HorizontalAlignment.Left,

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            availableBadge.Child =
                new TextBlock
                {
                    Text = "✓ Ledig",

                    FontSize = 11,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                22, 101, 52))
                };

            Grid.SetColumn(
                availableBadge, 2);

            grid.Children.Add(
                availableBadge);


            Button detailsButton =
                new Button
                {
                    Content =
                        "Visa boende  →",

                    FontSize = 12,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    Background =
                        Brushes.Transparent,

                    BorderThickness =
                        new Thickness(0),

                    Cursor =
                        Cursors.Hand,

                    VerticalAlignment =
                        VerticalAlignment.Center,

                    Padding =
                        new Thickness(
                            8, 5, 0, 5)
                };

            detailsButton.Click +=
                (sender, e) =>
                    ShowAccommodationDetails(
                        accommodation);

            Grid.SetColumn(
                detailsButton, 3);

            grid.Children.Add(
                detailsButton);

            card.Child =
                grid;

            return card;
        }


        // =========================================================
        // INFORMATION I KORT
        // =========================================================

        private StackPanel CreateOperationInfoPanel(
            string label,
            string value)
        {
            StackPanel panel =
                new StackPanel
                {
                    VerticalAlignment =
                        VerticalAlignment.Center,

                    Margin =
                        new Thickness(
                            12, 0, 12, 0)
                };

            panel.Children.Add(
                new TextBlock
                {
                    Text = label,

                    FontSize = 9,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                148, 163, 184))
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = value,

                    FontSize = 12,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                51, 65, 85)),

                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            return panel;
        }


        // =========================================================
        // CHECK-IN / CHECK-OUT STATUS
        // =========================================================

        private Border CreateCheckStatusBadge(
            Booking booking,
            string pageType)
        {
            string text;
            Color backgroundColor;
            Color foregroundColor;

            if (booking.CheckedOutAt.HasValue)
            {
                text =
                    "✓ Utcheckad";

                backgroundColor =
                    Color.FromRgb(
                        241, 245, 249);

                foregroundColor =
                    Color.FromRgb(
                        71, 85, 105);
            }
            else if (booking.CheckedInAt.HasValue)
            {
                text =
                    "✓ Incheckad";

                backgroundColor =
                    Color.FromRgb(
                        220, 252, 231);

                foregroundColor =
                    Color.FromRgb(
                        22, 101, 52);
            }
            else if (booking.Status != "Definitiv")
            {
                text =
                    booking.Status;

                backgroundColor =
                    Color.FromRgb(
                        254, 243, 199);

                foregroundColor =
                    Color.FromRgb(
                        180, 83, 9);
            }
            else
            {
                text =
                    pageType == "departure"
                        ? "Ej incheckad"
                        : "Väntar";

                backgroundColor =
                    Color.FromRgb(
                        232, 242, 255);

                foregroundColor =
                    Color.FromRgb(
                        30, 79, 140);
            }

            Border badge =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            backgroundColor),

                    CornerRadius =
                        new CornerRadius(12),

                    Padding =
                        new Thickness(
                            10, 5, 10, 5),

                    HorizontalAlignment =
                        HorizontalAlignment.Right
                };

            badge.Child =
                new TextBlock
                {
                    Text = text,

                    FontSize = 10,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            foregroundColor)
                };

            return badge;
        }


        private Button CreateCheckActionButton(
            string text,
            string colorHex)
        {
            Brush accentBrush =
                (Brush)new BrushConverter()
                    .ConvertFromString(
                        colorHex)!;

            Button button =
                new Button
                {
                    Content = text,

                    MinWidth = 112,

                    Height = 34,

                    Padding =
                        new Thickness(
                            13, 5, 13, 5),

                    FontSize = 11,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        Brushes.White,

                    Background =
                        accentBrush,

                    BorderBrush =
                        accentBrush,

                    BorderThickness =
                        new Thickness(1),

                    Cursor =
                        Cursors.Hand,

                    HorizontalAlignment =
                        HorizontalAlignment.Right
                };

            return button;
        }


        // =========================================================
        // TOMT LÄGE
        // =========================================================

        private Border CreateEmptyState(
            string title,
            string description)
        {
            Border emptyBorder =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),

                    CornerRadius =
                        new CornerRadius(13),

                    Padding =
                        new Thickness(
                            30, 42, 30, 42)
                };

            StackPanel panel =
                new StackPanel
                {
                    HorizontalAlignment =
                        HorizontalAlignment.Center
                };

            panel.Children.Add(
                new TextBlock
                {
                    Text = "✓",

                    FontSize = 28,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    HorizontalAlignment =
                        HorizontalAlignment.Center
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = title,

                    FontSize = 16,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55)),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    Margin =
                        new Thickness(
                            0, 10, 0, 0)
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = description,

                    FontSize = 12,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    HorizontalAlignment =
                        HorizontalAlignment.Center,

                    Margin =
                        new Thickness(
                            0, 5, 0, 0)
                });

            emptyBorder.Child =
                panel;

            return emptyBorder;
        }


        // =========================================================
        // TILLBAKA TILL ÖVERSIKT
        // =========================================================

        private Button CreateOverviewBackButton()
        {
            Button backButton =
                new Button
                {
                    Content =
                        "←  Tillbaka till översikt",

                    FontSize = 13,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),

                    Background =
                        Brushes.Transparent,

                    BorderThickness =
                        new Thickness(0),

                    HorizontalAlignment =
                        HorizontalAlignment.Left,

                    Cursor =
                        Cursors.Hand,

                    Padding =
                        new Thickness(
                            0, 4, 0, 4),

                    Margin =
                        new Thickness(
                            0, 0, 0, 14)
                };

            backButton.Click +=
                (sender, e) =>
                    ShowOverview();

            return backButton;
        }


        // =========================================================
        // RUBRIK FÖR UNDERSIDOR
        // =========================================================

        private Grid CreateFilteredPageHeading(
            string title,
            string subtitle,
            string badgeText)
        {
            Grid headingGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            0, 0, 0, 18)
                };

            headingGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            headingGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            StackPanel headingPanel =
                new StackPanel();

            headingPanel.Children.Add(
                new TextBlock
                {
                    Text = title,

                    FontSize = 28,

                    FontWeight =
                        FontWeights.Bold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55))
                });

            headingPanel.Children.Add(
                new TextBlock
                {
                    Text = subtitle,

                    FontSize = 13,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),

                    Margin =
                        new Thickness(
                            0, 4, 0, 0)
                });

            headingGrid.Children.Add(
                headingPanel);

            Border countBadge =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                232, 242, 255)),

                    CornerRadius =
                        new CornerRadius(15),

                    Padding =
                        new Thickness(
                            14, 7, 14, 7),

                    VerticalAlignment =
                        VerticalAlignment.Center
                };

            countBadge.Child =
                new TextBlock
                {
                    Text =
                        badgeText,

                    FontSize = 12,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140))
                };

            Grid.SetColumn(
                countBadge, 1);

            headingGrid.Children.Add(
                countBadge);

            return headingGrid;
        }


        // =========================================================
        // BOKNINGAR
        // =========================================================

        private void ShowBookings()
        {
            SetActiveMenuButton(
                BookingsButton);

            if (cachedBookingsView == null)
            {
                cachedBookingsView = new BookingsView(currentUser.Role == UserRole.Ekonomi || currentUser.Role == UserRole.Skidshop);
                cachedBookingsView.NewBookingRequested +=
                    BookingsView_NewBookingRequested;
                cachedBookingsView.BookingDetailsRequested +=
                    BookingsView_BookingDetailsRequested;
            }

            MainContent.Content = cachedBookingsView;
        }


        private void ShowNewBookingForm()
        {
            // Skidshop och Ekonomi får bara läsa boendebokningar.
            if (currentUser.Role == UserRole.Skidshop || currentUser.Role == UserRole.Ekonomi)
                return;

            SetActiveMenuButton(
                BookingsButton);

            BookingService bookingService =
                new BookingService();

            CustomerService customerService =
                new CustomerService();

            BookingFormView bookingFormView =
                new BookingFormView(
                    bookingService,
                    customerService);

            bookingFormView.BookingSaved +=
                BookingFormView_BookingSaved;

            bookingFormView.CancelRequested +=
                BookingFormView_CancelRequested;

            bookingFormView.NewCustomerRequested +=
                BookingFormView_NewCustomerRequested;

            MainContent.Content =
                bookingFormView;
        }


        private void BookingsView_NewBookingRequested(
            object? sender,
            EventArgs e)
        {
            if (currentUser.Role == UserRole.Ekonomi || currentUser.Role == UserRole.Skidshop) return;
            ShowNewBookingForm();
        }


        private void BookingFormView_BookingSaved(
            object? sender,
            EventArgs e)
        {
            ShowBookings();
        }


        private void BookingFormView_CancelRequested(
            object? sender,
            EventArgs e)
        {
            ShowBookings();
        }


        // =========================================================
        // NY KUND FRÅN BOKNING
        // =========================================================

        private void BookingFormView_NewCustomerRequested(
            object? sender,
            EventArgs e)
        {
            ShowNewCustomerFormFromBooking();
        }


        private void ShowNewCustomerFormFromBooking()
        {
            SetActiveMenuButton(
                BookingsButton);

            CustomerService customerService =
                new CustomerService();

            CustomerFormView customerFormView =
                new CustomerFormView(
                    customerService);

            customerFormView.CustomerSaved +=
                CustomerFormViewFromBooking_CustomerSaved;

            customerFormView.CancelRequested +=
                CustomerFormViewFromBooking_CancelRequested;

            MainContent.Content =
                customerFormView;
        }


        private void CustomerFormViewFromBooking_CustomerSaved(
            object? sender,
            EventArgs e)
        {
            ShowNewBookingForm();
        }


        private void CustomerFormViewFromBooking_CancelRequested(
            object? sender,
            EventArgs e)
        {
            ShowNewBookingForm();
        }


        // =========================================================
        // BOKNINGSDETALJER
        // =========================================================

        private void BookingsView_BookingDetailsRequested(
            object? sender,
            Booking booking)
        {
            SetActiveMenuButton(
                BookingsButton);

            BookingService bookingService =
                new BookingService();

            CustomerService customerService =
                new CustomerService();

            BookingDetailsView detailsView =
                new BookingDetailsView(
                    bookingService,
                    customerService,
                    booking,
                    currentUser.Role == UserRole.Ekonomi || currentUser.Role == UserRole.Skidshop);

            detailsView.BackRequested +=
                BookingDetailsView_BackRequested;

            detailsView.BookingChanged +=
                BookingDetailsView_BookingChanged;

            detailsView.BookingDeleted +=
                BookingDetailsView_BookingDeleted;

            MainContent.Content =
                detailsView;
        }


        private void BookingDetailsView_BackRequested(
            object? sender,
            EventArgs e)
        {
            ShowBookings();
        }


        private void BookingDetailsView_BookingChanged(
            object? sender,
            EventArgs e)
        {
            // Bokningen har redan sparats.
        }


        private void BookingDetailsView_BookingDeleted(
            object? sender,
            EventArgs e)
        {
            // Bokningen har redan tagits bort.
        }


        // =========================================================
        // BOENDE
        // =========================================================

        private void ShowAccommodations()
        {
            SetActiveMenuButton(
                AccommodationButton);

            if (cachedAccommodationsView == null)
            {
                cachedAccommodationsView = new AccommodationsView(currentUser);
                cachedAccommodationsView.NewAccommodationRequested +=
                    AccommodationsView_NewAccommodationRequested;
                cachedAccommodationsView.AccommodationDetailsRequested +=
                    AccommodationsView_AccommodationDetailsRequested;
            }

            MainContent.Content = cachedAccommodationsView;
        }


        private void ShowNewAccommodationForm()
        {
            SetActiveMenuButton(
                AccommodationButton);

            AccommodationService accommodationService =
                new AccommodationService();

            AccommodationFormView formView =
                new AccommodationFormView(
                    accommodationService);

            formView.AccommodationSaved +=
                AccommodationFormView_AccommodationSaved;

            formView.CancelRequested +=
                AccommodationFormView_CancelRequested;

            MainContent.Content =
                formView;
        }


        private void ShowAccommodationDetails(
            Accommodation accommodation)
        {
            SetActiveMenuButton(
                AccommodationButton);

            AccommodationDetailsView detailsView =
                new AccommodationDetailsView(
                    accommodation,
                    currentUser);

            detailsView.BackRequested +=
                AccommodationDetailsView_BackRequested;

            detailsView.EditRequested +=
                AccommodationDetailsView_EditRequested;

            detailsView.AccommodationChanged +=
                AccommodationDetailsView_AccommodationChanged;

            MainContent.Content =
                detailsView;
        }


        private void ShowEditAccommodationForm(
            Accommodation accommodation)
        {
            SetActiveMenuButton(
                AccommodationButton);

            AccommodationService accommodationService =
                new AccommodationService();

            AccommodationFormView formView =
                new AccommodationFormView(
                    accommodationService,
                    accommodation);

            formView.AccommodationSaved +=
                AccommodationFormView_AccommodationSaved;

            formView.CancelRequested +=
                (sender, e) =>
                    ShowAccommodationDetails(
                        accommodation);

            MainContent.Content =
                formView;
        }


        private void AccommodationsView_NewAccommodationRequested(
            object? sender,
            EventArgs e)
        {
            ShowNewAccommodationForm();
        }


        private void AccommodationsView_AccommodationDetailsRequested(
            object? sender,
            Accommodation accommodation)
        {
            ShowAccommodationDetails(
                accommodation);
        }


        private void AccommodationFormView_AccommodationSaved(
            object? sender,
            EventArgs e)
        {
            ShowAccommodations();
        }


        private void AccommodationFormView_CancelRequested(
            object? sender,
            EventArgs e)
        {
            ShowAccommodations();
        }


        private void AccommodationDetailsView_BackRequested(
            object? sender,
            EventArgs e)
        {
            ShowAccommodations();
        }


        private void AccommodationDetailsView_EditRequested(
            object? sender,
            Accommodation accommodation)
        {
            ShowEditAccommodationForm(
                accommodation);
        }


        private void AccommodationDetailsView_AccommodationChanged(
            object? sender,
            EventArgs e)
        {
            ShowAccommodations();
        }


        // =========================================================
        // MENYKNAPPAR
        // =========================================================

        private void OverviewButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowOverview();
        }


        private void CustomersButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowCustomers();
        }


        private void BookingsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowBookings();
        }


        private void AccommodationButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentUser.Role == UserRole.Ekonomi) return;
            ShowAccommodations();
        }


        private void SkiShopButton_Click(object sender, RoutedEventArgs e)
        {
            // Behörighet kontrolleras även när sidan öppnas.
            if (currentUser.Role != UserRole.Skidshop &&
                currentUser.Role != UserRole.Administrator)
            {
                MessageBox.Show("Du saknar behörighet att öppna Skidshop.",
                    "Behörighet", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetActiveMenuButton(SkiShopButton);
            cachedSkiShopView ??= new SkiShopView();
            MainContent.Content = cachedSkiShopView;
            cachedSkiShopView.OnNavigatedTo();
        }


        private SkiSchoolView? cachedSkiSchoolView;
        private void SkiSchoolButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentUser.Role == UserRole.Ekonomi) { MessageBox.Show("Du saknar behörighet till skidskolan."); return; }
            SetActiveMenuButton(SkiSchoolButton);
            cachedSkiSchoolView ??= new SkiSchoolView(currentUser.Role);
            MainContent.Content = cachedSkiSchoolView;
        }

        private void ReportsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowReports();
        }


        // =========================================================
        // RAPPORTER OCH STATISTIK
        // =========================================================

        private void ShowReports()
        {
            if (currentUser.Role == UserRole.Ekonomi)
            {
                ShowEconomyReports();
                return;
            }
            SetActiveMenuButton(ReportsButton);

            DateTime today = DateTime.Today;
            DateTime defaultFrom = new DateTime(today.Year, today.Month, 1);
            DateTime defaultTo = defaultFrom.AddMonths(1).AddDays(-1);

            Grid pageGrid = new Grid
            {
                Margin = new Thickness(28, 18, 28, 22)
            };

            pageGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto
            });

            pageGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = GridLength.Auto
            });

            pageGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(1, GridUnitType.Star)
            });

            // -----------------------------------------------------
            // RUBRIK
            // -----------------------------------------------------

            Grid headingGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 14)
            };

            headingGrid.ColumnDefinitions.Add(new ColumnDefinition());
            headingGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            StackPanel headingText = new StackPanel();

            headingText.Children.Add(new TextBlock
            {
                Text = "Rapporter & statistik",
                FontSize = 28,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(31, 41, 55))
            });

            headingText.Children.Add(new TextBlock
            {
                Text = "Följ beläggning, bokningar och bokningsvärde över tid.",
                FontSize = 13,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 3, 0, 0)
            });

            headingGrid.Children.Add(headingText);

            Border screenReportBadge = new Border
            {
                Background = new SolidColorBrush(
                    Color.FromRgb(232, 242, 255)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 6, 12, 6),
                VerticalAlignment = VerticalAlignment.Center
            };

            screenReportBadge.Child = new TextBlock
            {
                Text = "SKÄRMRAPPORT",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(30, 79, 140))
            };

            Grid.SetColumn(screenReportBadge, 1);
            headingGrid.Children.Add(screenReportBadge);

            Grid.SetRow(headingGrid, 0);
            pageGrid.Children.Add(headingGrid);

            // -----------------------------------------------------
            // FILTERPANEL
            // -----------------------------------------------------

            Border filterBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(
                    Color.FromRgb(219, 228, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 14, 18, 14),
                Margin = new Thickness(0, 0, 0, 14)
            };

            Grid filterGrid = new Grid();

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1.25, GridUnitType.Star)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(16)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(12)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(16)
            });

            filterGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = GridLength.Auto
            });

            StackPanel typePanel = new StackPanel();

            typePanel.Children.Add(CreateReportFilterLabel(
                "RAPPORTTYP"));

            ComboBox reportTypeComboBox = new ComboBox
            {
                Height = 36,
                Padding = new Thickness(10, 5, 10, 5),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(
                    Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(1),
                FontSize = 12
            };

            reportTypeComboBox.Items.Add("Översikt");
            reportTypeComboBox.Items.Add("Beläggning");
            reportTypeComboBox.Items.Add("Bokningar & försäljning");
            reportTypeComboBox.Items.Add("Utrustningsuthyrning");
            reportTypeComboBox.SelectedIndex = 0;

            typePanel.Children.Add(reportTypeComboBox);
            Grid.SetColumn(typePanel, 0);
            filterGrid.Children.Add(typePanel);

            StackPanel fromPanel = new StackPanel();

            fromPanel.Children.Add(CreateReportFilterLabel(
                "FRÅN"));

            DatePicker fromDatePicker = new DatePicker
            {
                Height = 36,
                SelectedDate = defaultFrom,
                FontSize = 12
            };

            fromPanel.Children.Add(fromDatePicker);
            Grid.SetColumn(fromPanel, 2);
            filterGrid.Children.Add(fromPanel);

            StackPanel toPanel = new StackPanel();

            toPanel.Children.Add(CreateReportFilterLabel(
                "TILL"));

            DatePicker toDatePicker = new DatePicker
            {
                Height = 36,
                SelectedDate = defaultTo,
                FontSize = 12
            };

            toPanel.Children.Add(toDatePicker);
            Grid.SetColumn(toPanel, 4);
            filterGrid.Children.Add(toPanel);

            Button showReportButton = new Button
            {
                Content = "Visa rapport",
                Height = 36,
                MinWidth = 118,
                Padding = new Thickness(16, 0, 16, 0),
                Style = (Style)Application.Current.FindResource("CtaButtonStyle"),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            Grid.SetColumn(showReportButton, 6);
            filterGrid.Children.Add(showReportButton);

            filterBorder.Child = filterGrid;
            Grid.SetRow(filterBorder, 1);
            pageGrid.Children.Add(filterBorder);

            // -----------------------------------------------------
            // RAPPORTINNEHÅLL
            // -----------------------------------------------------

            ScrollViewer reportScrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            StackPanel reportContent = new StackPanel();
            reportScrollViewer.Content = reportContent;

            Grid.SetRow(reportScrollViewer, 2);
            pageGrid.Children.Add(reportScrollViewer);

            MainContent.Content = pageGrid;

            async void LoadSelectedReport()
            {
                if (!fromDatePicker.SelectedDate.HasValue ||
                    !toDatePicker.SelectedDate.HasValue)
                {
                    MessageBox.Show(
                        "Välj både från- och tilldatum.",
                        "Rapporter",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    return;
                }

                DateTime fromDate =
                    fromDatePicker.SelectedDate.Value.Date;

                DateTime toDate =
                    toDatePicker.SelectedDate.Value.Date;

                if (toDate < fromDate)
                {
                    MessageBox.Show(
                        "Tilldatum måste vara samma dag eller senare än fråndatum.",
                        "Rapporter",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                string reportType =
                    reportTypeComboBox.SelectedItem?.ToString()
                    ?? "Översikt";

                showReportButton.IsEnabled = false;
                showReportButton.Content = "Hämtar...";

                try
                {
                    await LoadReportContentAsync(
                        reportContent,
                        reportType,
                        fromDate,
                        toDate);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Rapporten kunde inte hämtas.\n\n" +
                        ex.Message,
                        "Fel",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    showReportButton.IsEnabled = true;
                    showReportButton.Content = "Visa rapport";
                }
            }

            showReportButton.Click +=
                (sender, e) => LoadSelectedReport();

            reportTypeComboBox.SelectionChanged +=
                (sender, e) =>
                {
                    if (MainContent.Content == pageGrid)
                    {
                        LoadSelectedReport();
                    }
                };

            LoadSelectedReport();
        }


        private TextBlock CreateReportFilterLabel(
            string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 0, 0, 5)
            };
        }


        private async System.Threading.Tasks.Task LoadReportContentAsync(
            StackPanel reportContent,
            string reportType,
            DateTime fromDate,
            DateTime toDate)
        {
            reportContent.Children.Clear();

            if (reportType == "Utrustningsuthyrning")
            {
                await LoadEquipmentRentalReportAsync(reportContent, fromDate, toDate);
                return;
            }

            BookingService bookingService =
                new BookingService();

            AccommodationService accommodationService =
                new AccommodationService();

            var bookingsTask =
                bookingService.GetAllBookingsAsync();

            var accommodationsTask =
                accommodationService.GetAllAccommodationsAsync();

            await System.Threading.Tasks.Task.WhenAll(
                bookingsTask,
                accommodationsTask);

            var allBookings =
                await bookingsTask;

            var accommodations =
                await accommodationsTask;

            var usableAccommodations =
                accommodations
                    .Where(a =>
                        a.IsActive &&
                        a.Status != "Ur drift")
                    .ToList();

            int periodDays =
                Math.Max(
                    1,
                    (toDate - fromDate).Days + 1);

            DateTime previousTo =
                fromDate.AddDays(-1);

            DateTime previousFrom =
                previousTo.AddDays(-(periodDays - 1));

            var currentBookings =
                allBookings
                    .Where(b =>
                        b.Status != "Avbokad" &&
                        b.CheckInDate.Date <= toDate &&
                        b.CheckOutDate.Date > fromDate)
                    .ToList();

            var previousBookings =
                allBookings
                    .Where(b =>
                        b.Status != "Avbokad" &&
                        b.CheckInDate.Date <= previousTo &&
                        b.CheckOutDate.Date > previousFrom)
                    .ToList();

            int currentBookedNights =
                CalculateBookedNights(
                    currentBookings,
                    fromDate,
                    toDate);

            int previousBookedNights =
                CalculateBookedNights(
                    previousBookings,
                    previousFrom,
                    previousTo);

            int availableRoomNights =
                usableAccommodations.Count *
                periodDays;

            int previousAvailableRoomNights =
                usableAccommodations.Count *
                periodDays;

            double occupancy =
                availableRoomNights == 0
                    ? 0
                    : (double)currentBookedNights /
                      availableRoomNights * 100;

            double previousOccupancy =
                previousAvailableRoomNights == 0
                    ? 0
                    : (double)previousBookedNights /
                      previousAvailableRoomNights * 100;

            int currentBookingCount =
                currentBookings.Count;

            int previousBookingCount =
                previousBookings.Count;

            decimal definitiveBookingValue =
                currentBookings
                    .Where(b => b.Status == "Definitiv")
                    .Sum(b => b.TotalPrice);

            decimal preliminaryBookingValue =
                currentBookings
                    .Where(b => b.Status == "Preliminär")
                    .Sum(b => b.TotalPrice);

            decimal currentBookingValue =
                definitiveBookingValue +
                preliminaryBookingValue;

            decimal previousDefinitiveBookingValue =
                previousBookings
                    .Where(b => b.Status == "Definitiv")
                    .Sum(b => b.TotalPrice);

            decimal previousPreliminaryBookingValue =
                previousBookings
                    .Where(b => b.Status == "Preliminär")
                    .Sum(b => b.TotalPrice);

            decimal previousBookingValue =
                previousDefinitiveBookingValue +
                previousPreliminaryBookingValue;

            int definitiveBookings =
                currentBookings.Count(b =>
                    b.Status == "Definitiv");

            int preliminaryBookings =
                currentBookings.Count(b =>
                    b.Status == "Preliminär");

            // -----------------------------------------------------
            // PERIODRAD
            // -----------------------------------------------------

            Border periodBorder = new Border
            {
                Background = new SolidColorBrush(
                    Color.FromRgb(238, 244, 250)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 9, 14, 9),
                Margin = new Thickness(0, 0, 0, 12)
            };

            Grid periodGrid = new Grid();

            periodGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            periodGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                });

            periodGrid.Children.Add(new TextBlock
            {
                Text =
                    $"{fromDate:yyyy-MM-dd} – {toDate:yyyy-MM-dd}",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(30, 79, 140))
            });

            TextBlock compareText = new TextBlock
            {
                Text =
                    $"Jämförs med {previousFrom:yyyy-MM-dd} – {previousTo:yyyy-MM-dd}",
                FontSize = 11,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139))
            };

            Grid.SetColumn(compareText, 1);
            periodGrid.Children.Add(compareText);

            periodBorder.Child = periodGrid;
            reportContent.Children.Add(periodBorder);

            // AI 2: Trendsammanfattning (DashboardView.TrendSummary.cs)
            reportContent.Children.Add(CreateBookingTrendCard(reportType,
                $"{fromDate:yyyy-MM-dd} – {toDate:yyyy-MM-dd}",
                $"{previousFrom:yyyy-MM-dd} – {previousTo:yyyy-MM-dd}",
                occupancy, previousOccupancy,
                currentBookingCount, previousBookingCount,
                currentBookingValue, previousBookingValue));

            // -----------------------------------------------------
            // NYCKELTAL
            // -----------------------------------------------------

            Grid keyFiguresGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 14)
            };

            for (int i = 0; i < 4; i++)
            {
                keyFiguresGrid.ColumnDefinitions.Add(
                    new ColumnDefinition());
            }

            Border occupancyCard =
                CreateReportMetricCard(
                    "Beläggning",
                    $"{occupancy:0.0} %",
                    CreateComparisonText(
                        occupancy,
                        previousOccupancy,
                        "procentenheter"),
                    "#E8F2FF",
                    "#1E4F8C");

            occupancyCard.Margin =
                new Thickness(0, 0, 5, 0);

            Grid.SetColumn(
                occupancyCard, 0);

            keyFiguresGrid.Children.Add(
                occupancyCard);

            Border bookingCard =
                CreateReportMetricCard(
                    "Bokningar",
                    currentBookingCount.ToString(),
                    CreateComparisonPercentText(
                        currentBookingCount,
                        previousBookingCount),
                    "#DCEAF7",
                    "#1E4F8C");

            bookingCard.Margin =
                new Thickness(2, 0, 3, 0);

            Grid.SetColumn(
                bookingCard, 1);

            keyFiguresGrid.Children.Add(
                bookingCard);

            Border valueCard =
                CreateReportMetricCard(
                    "Bokningsvärde",
                    $"{currentBookingValue:N0} kr",
                    CreateComparisonPercentText(
                        currentBookingValue,
                        previousBookingValue),
                    "#E9F8EF",
                    "#2F855A");

            valueCard.Margin =
                new Thickness(3, 0, 2, 0);

            Grid.SetColumn(
                valueCard, 2);

            keyFiguresGrid.Children.Add(
                valueCard);

            Border nightsCard =
                CreateReportMetricCard(
                    "Bokade nätter",
                    currentBookedNights.ToString(),
                    CreateComparisonPercentText(
                        currentBookedNights,
                        previousBookedNights),
                    "#FFF4E8",
                    "#C56A20");

            nightsCard.Margin =
                new Thickness(5, 0, 0, 0);

            Grid.SetColumn(
                nightsCard, 3);

            keyFiguresGrid.Children.Add(
                nightsCard);

            reportContent.Children.Add(
                keyFiguresGrid);

            // -----------------------------------------------------
            // RAPPORTTYPENS HUVUDINNEHÅLL
            // -----------------------------------------------------

            if (reportType == "Beläggning")
            {
                reportContent.Children.Add(
                    CreateOccupancyReportSection(
                        currentBookings,
                        usableAccommodations,
                        fromDate,
                        toDate));
            }
            else if (reportType ==
                     "Bokningar & försäljning")
            {
                reportContent.Children.Add(
                    CreateBookingSalesReportSection(
                        currentBookings,
                        definitiveBookings,
                        preliminaryBookings,
                        definitiveBookingValue,
                        preliminaryBookingValue,
                        currentBookingValue));
            }
            else
            {
                Grid overviewGrid = new Grid();

                overviewGrid.ColumnDefinitions.Add(
                    new ColumnDefinition());

                overviewGrid.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            new GridLength(14)
                    });

                overviewGrid.ColumnDefinitions.Add(
                    new ColumnDefinition());

                Border occupancySection =
                    CreateOccupancyReportSection(
                        currentBookings,
                        usableAccommodations,
                        fromDate,
                        toDate);

                Grid.SetColumn(
                    occupancySection, 0);

                overviewGrid.Children.Add(
                    occupancySection);

                Border bookingSection =
                    CreateBookingSalesReportSection(
                        currentBookings,
                        definitiveBookings,
                        preliminaryBookings,
                        definitiveBookingValue,
                        preliminaryBookingValue,
                        currentBookingValue);

                Grid.SetColumn(
                    bookingSection, 2);

                overviewGrid.Children.Add(
                    bookingSection);

                reportContent.Children.Add(
                    overviewGrid);
            }
        }


        // Skärmrapport för Skidshop. Perioden avser uthyrningens STARTDATUM,
        // inte bokningens registreringsdatum eller faktiska betalningsdatum.
        // Avbokade exemplar ingår aldrig i värden eller kategoristatistik.
        private async System.Threading.Tasks.Task LoadEquipmentRentalReportAsync(
            StackPanel reportContent, DateTime fromDate, DateTime toDate)
        {
            int days = (toDate - fromDate).Days + 1;
            DateTime previousTo = fromDate.AddDays(-1);
            DateTime previousFrom = fromDate.AddDays(-days);
            DateTime exclusiveTo = toDate.AddDays(1);

            // Hämtar uthyrningarna via servicen (vyn känner inte till databasen).
            var rentals = await new DashboardDataService()
                .GetRentalsWithItemsStartingBetweenAsync(previousFrom, exclusiveTo);

            var current = rentals.Where(r => r.StartDate.Date >= fromDate &&
                r.StartDate.Date <= toDate && r.Status != "Avbokad").ToList();
            var previous = rentals.Where(r => r.StartDate.Date >= previousFrom &&
                r.StartDate.Date <= previousTo && r.Status != "Avbokad").ToList();

            // Värdet är ett boknings-/uthyrningsvärde, inte en mottagen betalning.
            decimal ReservedValue(IEnumerable<Rental> source) => source
                .Where(r => r.Status == "Reserverad")
                .SelectMany(r => r.RentalItems)
                .Where(i => i.Status == "Reserverad")
                .Sum(i => i.TotalAmount);

            decimal IssuedValue(IEnumerable<Rental> source) => source
                .SelectMany(r => r.RentalItems)
                .Where(i => i.Status == "Uthyrd" || i.Status == "Återlämnad")
                .Sum(i => i.TotalAmount);

            int IssuedCount(IEnumerable<Rental> source) => source
                .SelectMany(r => r.RentalItems)
                .Count(i => i.Status == "Uthyrd" || i.Status == "Återlämnad");

            int reservedCount = current.Count(r => r.Status == "Reserverad");
            int handedOutCount = current.Count(r => r.Status == "Uthyrd" || r.Status == "Återlämnad");
            int issuedItems = IssuedCount(current);
            decimal issuedValue = IssuedValue(current);
            decimal reservedValue = ReservedValue(current);

            var periodRow = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(238, 244, 250)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 12),
                Child = new TextBlock
                {
                    Text = $"Hyresstart {fromDate:yyyy-MM-dd} – {toDate:yyyy-MM-dd}  ·  " +
                           $"Jämförs med {previousFrom:yyyy-MM-dd} – {previousTo:yyyy-MM-dd}",
                    Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            reportContent.Children.Add(periodRow);

            var metrics = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            for (int i = 0; i < 4; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
            var metricCards = new[]
            {
                CreateReportMetricCard("Utlämnade uthyrningar", handedOutCount.ToString(),
                    CreateComparisonPercentText(handedOutCount,
                        previous.Count(r => r.Status == "Uthyrd" || r.Status == "Återlämnad")),
                    "#E8F2FF", "#1E4F8C"),
                CreateReportMetricCard("Utlämnade exemplar", issuedItems.ToString(),
                    CreateComparisonPercentText(issuedItems, IssuedCount(previous)),
                    "#DCEAF7", "#1E4F8C"),
                CreateReportMetricCard("Utlämnat värde", $"{issuedValue:N0} kr",
                    CreateComparisonPercentText(issuedValue, IssuedValue(previous)),
                    "#E9F8EF", "#2F855A"),
                CreateReportMetricCard("Reserverat värde", $"{reservedValue:N0} kr",
                    CreateComparisonPercentText(reservedValue, ReservedValue(previous)),
                    "#FFF4E8", "#C56A20")
            };
            for (int i = 0; i < metricCards.Length; i++)
            {
                metricCards[i].Margin = new Thickness(i == 0 ? 0 : 4, 0,
                    i == 3 ? 0 : 4, 0);
                Grid.SetColumn(metricCards[i], i);
                metrics.Children.Add(metricCards[i]);
            }
            reportContent.Children.Add(metrics);

            var categories = current.SelectMany(r => r.RentalItems)
                .Where(i => i.Status == "Uthyrd" || i.Status == "Återlämnad")
                .GroupBy(i => i.EquipmentItem?.EquipmentType?.Name ?? "Okänd kategori")
                .Select(g => new { Name = g.Key, Count = g.Count(), Value = g.Sum(i => i.TotalAmount) })
                .OrderByDescending(x => x.Count).ThenBy(x => x.Name).ToList();

            var categoryCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(219, 228, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 17, 20, 20)
            };
            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = "Mest uthyrd utrustning",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
            });
            content.Children.Add(new TextBlock
            {
                Text = "Utlämnade och återlämnade exemplar per kategori under vald startperiod.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 5, 0, 16)
            });
            if (categories.Count == 0)
            {
                content.Children.Add(new TextBlock
                {
                    Text = "Inga utlämnade exemplar med hyresstart under den valda perioden.",
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                    FontSize = 13
                });
            }
            else
            {
                int maxCount = categories.Max(c => c.Count);
                foreach (var category in categories)
                {
                    var header = new Grid { Margin = new Thickness(0, 0, 0, 5) };
                    header.ColumnDefinitions.Add(new ColumnDefinition());
                    header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    header.Children.Add(new TextBlock
                    {
                        Text = category.Name,
                        FontSize = 13,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55))
                    });
                    var countLabel = new TextBlock
                    {
                        Text = $"{category.Count} exemplar  ·  {category.Value:N0} kr",
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.FromRgb(30, 79, 140))
                    };
                    Grid.SetColumn(countLabel, 1);
                    header.Children.Add(countLabel);
                    content.Children.Add(header);

                    var track = new Grid
                    {
                        Height = 9,
                        Background = new SolidColorBrush(Color.FromRgb(229, 236, 244)),
                        Margin = new Thickness(0, 0, 0, 16)
                    };
                    track.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(30, 79, 140)),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Width = 1,
                        CornerRadius = new CornerRadius(4)
                    });
                    var fill = (Border)track.Children[0];
                    int count = category.Count;
                    track.SizeChanged += (sender, args) =>
                        fill.Width = Math.Max(1, track.ActualWidth * count / maxCount);
                    content.Children.Add(track);
                }
            }
            content.Children.Add(new TextBlock
            {
                Text = $"Reservationer som ännu inte lämnats ut: {reservedCount}  ·  " +
                       $"Reserverat värde: {reservedValue:N2} kr. " +
                       "Avbokade exemplar räknas inte med. Värdena är inte samma sak som inbetalda pengar.",
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 8, 0, 0)
            });
            categoryCard.Child = content;
            reportContent.Children.Add(categoryCard);
        }

        private Border CreateReportMetricCard(
            string title,
            string value,
            string comparison,
            string backgroundHex,
            string accentHex)
        {
            Color background =
                (Color)ColorConverter.ConvertFromString(
                    backgroundHex);

            Color accent =
                (Color)ColorConverter.ConvertFromString(
                    accentHex);

            Border card = new Border
            {
                Background =
                    new SolidColorBrush(background),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(16, 14, 16, 14),
                MinHeight = 92
            };

            StackPanel panel = new StackPanel();

            panel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139))
            });

            panel.Children.Add(new TextBlock
            {
                Text = value,
                FontSize = 23,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(accent),
                Margin = new Thickness(0, 4, 0, 3)
            });

            panel.Children.Add(new TextBlock
            {
                Text = comparison,
                FontSize = 9,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139))
            });

            card.Child = panel;
            return card;
        }


        private Border CreateOccupancyReportSection(
            List<Booking> bookings,
            List<Accommodation> accommodations,
            DateTime fromDate,
            DateTime toDate)
        {
            Border section =
                CreateReportSectionBorder();

            StackPanel panel =
                new StackPanel();

            panel.Children.Add(
                CreateReportSectionHeading(
                    "Beläggning per boendetyp",
                    "Andel bokade boendenätter under vald period"));

            var accommodationTypes =
                accommodations
                      .Where(a =>
                        a.IsActive &&
                        a.AccommodationType != null)
                    .GroupBy(a =>
                        a.AccommodationType!.Name)
                    .OrderBy(g =>
                        g.Key)
                    .ToList();

            int periodDays =
                Math.Max(
                    1,
                    (toDate - fromDate).Days + 1);

            if (accommodationTypes.Count == 0)
            {
                panel.Children.Add(
                    CreateReportEmptyText(
                        "Ingen boendedata finns för perioden."));
            }
            else
            {
                foreach (var typeGroup
                         in accommodationTypes)
                {
                    string typeName =
                        typeGroup.Key;

                    int accommodationCount =
                        typeGroup.Count();

                    var typeBookings =
                        bookings
                            .Where(b =>
                                b.AccommodationType ==
                                typeName)
                            .ToList();

                    int bookedNights =
                        CalculateBookedNights(
                            typeBookings,
                            fromDate,
                            toDate);

                    int capacity =
                        accommodationCount *
                        periodDays;

                    double typeOccupancy =
                        capacity == 0
                            ? 0
                            : (double)bookedNights /
                              capacity * 100;

                    panel.Children.Add(
                        CreateReportProgressRow(
                            typeName,
                            typeOccupancy,
                            $"{bookedNights} av {capacity} boendenätter"));
                }
            }

            section.Child = panel;
            return section;
        }


        private Border CreateBookingSalesReportSection(
            List<Booking> bookings,
            int definitiveBookings,
            int preliminaryBookings,
            decimal definitiveBookingValue,
            decimal preliminaryBookingValue,
            decimal totalReservedValue)
        {
            Border section =
                CreateReportSectionBorder();

            StackPanel panel =
                new StackPanel();

            panel.Children.Add(
                CreateReportSectionHeading(
                    "Bokningar & försäljning",
                    "Status och bokningsvärde för vald period"));

            Grid statusGrid =
                new Grid
                {
                    Margin =
                        new Thickness(
                            0, 8, 0, 12)
                };

            statusGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            statusGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            statusGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            Border total =
                CreateReportSmallValue(
                    "Totalt",
                    bookings.Count.ToString());

            Grid.SetColumn(total, 0);
            statusGrid.Children.Add(total);

            Border definitive =
                CreateReportSmallValue(
                    "Definitiva",
                    definitiveBookings.ToString());

            definitive.Margin =
                new Thickness(6, 0, 6, 0);

            Grid.SetColumn(definitive, 1);
            statusGrid.Children.Add(definitive);

            Border preliminary =
                CreateReportSmallValue(
                    "Preliminära",
                    preliminaryBookings.ToString());

            Grid.SetColumn(preliminary, 2);
            statusGrid.Children.Add(preliminary);

            panel.Children.Add(statusGrid);

            TextBlock valueHeading =
                new TextBlock
                {
                    Text = "Bokningsvärde",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(51, 65, 85)),
                    Margin =
                        new Thickness(0, 2, 0, 8)
                };

            panel.Children.Add(valueHeading);

            Grid valueGrid =
                new Grid();

            valueGrid.ColumnDefinitions.Add(new ColumnDefinition());
            valueGrid.ColumnDefinitions.Add(new ColumnDefinition());
            valueGrid.ColumnDefinitions.Add(new ColumnDefinition());

            Border definitiveValueCard =
                CreateReportValueCard(
                    "Definitivt bokningsvärde",
                    $"{definitiveBookingValue:N0} kr",
                    "#E9F8EF",
                    "#2F855A");

            definitiveValueCard.Margin =
                new Thickness(0, 0, 5, 0);

            Grid.SetColumn(definitiveValueCard, 0);
            valueGrid.Children.Add(definitiveValueCard);

            Border preliminaryValueCard =
                CreateReportValueCard(
                    "Preliminärt bokningsvärde",
                    $"{preliminaryBookingValue:N0} kr",
                    "#FFF4E8",
                    "#C56A20");

            preliminaryValueCard.Margin =
                new Thickness(2, 0, 3, 0);

            Grid.SetColumn(preliminaryValueCard, 1);
            valueGrid.Children.Add(preliminaryValueCard);

            Border totalValueCard =
                CreateReportValueCard(
                    "Totalt reserverat värde",
                    $"{totalReservedValue:N0} kr",
                    "#E8F2FF",
                    "#1E4F8C");

            totalValueCard.Margin =
                new Thickness(5, 0, 0, 0);

            Grid.SetColumn(totalValueCard, 2);
            valueGrid.Children.Add(totalValueCard);

            panel.Children.Add(valueGrid);

            panel.Children.Add(
                new TextBlock
                {
                    Text =
                        "Definitivt och preliminärt bokningsvärde redovisas separat. Totalt reserverat värde är summan av båda och ska inte tolkas som mottagen betalning.",
                    FontSize = 9,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(100, 116, 139)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0)
                });

            section.Child =
                panel;

            return section;
        }


        private Border CreateReportValueCard(
            string label,
            string value,
            string backgroundHex,
            string accentHex)
        {
            Color background =
                (Color)ColorConverter.ConvertFromString(backgroundHex);

            Color accent =
                (Color)ColorConverter.ConvertFromString(accentHex);

            Border card =
                new Border
                {
                    Background = new SolidColorBrush(background),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 10, 12, 10)
                };

            StackPanel panel = new StackPanel();

            panel.Children.Add(
                new TextBlock
                {
                    Text = label,
                    FontSize = 9,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(100, 116, 139)),
                    TextWrapping = TextWrapping.Wrap
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = value,
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(accent),
                    Margin = new Thickness(0, 4, 0, 0)
                });

            card.Child = panel;
            return card;
        }


        private Border CreateReportSectionBorder()
        {
            return new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(
                    Color.FromRgb(219, 228, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 16, 18, 18),
                MinHeight = 205
            };
        }


        private StackPanel CreateReportSectionHeading(
            string title,
            string subtitle)
        {
            StackPanel panel =
                new StackPanel
                {
                    Margin =
                        new Thickness(
                            0, 0, 0, 8)
                };

            panel.Children.Add(
                new TextBlock
                {
                    Text = title,
                    FontSize = 15,
                    FontWeight =
                        FontWeights.SemiBold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55))
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = subtitle,
                    FontSize = 10,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139)),
                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            return panel;
        }


        private Border CreateReportProgressRow(
            string title,
            double percentage,
            string detail)
        {
            Border row =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),
                    CornerRadius =
                        new CornerRadius(10),
                    Padding =
                        new Thickness(
                            12, 10, 12, 10),
                    Margin =
                        new Thickness(
                            0, 0, 0, 8)
                };

            StackPanel panel =
                new StackPanel();

            Grid textGrid =
                new Grid();

            textGrid.ColumnDefinitions.Add(
                new ColumnDefinition());

            textGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            textGrid.Children.Add(
                new TextBlock
                {
                    Text = title,
                    FontSize = 11,
                    FontWeight =
                        FontWeights.SemiBold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                51, 65, 85))
                });

            TextBlock percentageText =
                new TextBlock
                {
                    Text =
                        $"{percentage:0.0} %",
                    FontSize = 11,
                    FontWeight =
                        FontWeights.Bold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140))
                };

            Grid.SetColumn(
                percentageText, 1);

            textGrid.Children.Add(
                percentageText);

            panel.Children.Add(
                textGrid);

            ProgressBar progress =
                new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value =
                        Math.Max(
                            0,
                            Math.Min(
                                100,
                                percentage)),
                    Height = 7,
                    Margin =
                        new Thickness(
                            0, 7, 0, 5),
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                30, 79, 140)),
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                226, 232, 240))
                };

            panel.Children.Add(
                progress);

            panel.Children.Add(
                new TextBlock
                {
                    Text = detail,
                    FontSize = 9,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139))
                });

            row.Child =
                panel;

            return row;
        }


        private Border CreateReportSmallValue(
            string label,
            string value)
        {
            Border border =
                new Border
                {
                    Background =
                        new SolidColorBrush(
                            Color.FromRgb(
                                248, 250, 252)),
                    CornerRadius =
                        new CornerRadius(10),
                    Padding =
                        new Thickness(
                            12, 10, 12, 10)
                };

            StackPanel panel =
                new StackPanel();

            panel.Children.Add(
                new TextBlock
                {
                    Text = label,
                    FontSize = 9,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                100, 116, 139))
                });

            panel.Children.Add(
                new TextBlock
                {
                    Text = value,
                    FontSize = 18,
                    FontWeight =
                        FontWeights.Bold,
                    Foreground =
                        new SolidColorBrush(
                            Color.FromRgb(
                                31, 41, 55)),
                    Margin =
                        new Thickness(
                            0, 3, 0, 0)
                });

            border.Child =
                panel;

            return border;
        }


        private TextBlock CreateReportEmptyText(
            string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 10, 0, 0)
            };
        }


        private int CalculateBookedNights(
            List<Booking> bookings,
            DateTime fromDate,
            DateTime toDate)
        {
            DateTime reportEndExclusive =
                toDate.Date.AddDays(1);

            int totalNights = 0;

            foreach (Booking booking
                     in bookings)
            {
                DateTime start =
                    booking.CheckInDate.Date >
                    fromDate.Date
                        ? booking.CheckInDate.Date
                        : fromDate.Date;

                DateTime end =
                    booking.CheckOutDate.Date <
                    reportEndExclusive
                        ? booking.CheckOutDate.Date
                        : reportEndExclusive;

                int nights =
                    (end - start).Days;

                if (nights > 0)
                {
                    totalNights += nights;
                }
            }

            return totalNights;
        }


        private string CreateComparisonText(
            double currentValue,
            double previousValue,
            string unit)
        {
            double difference =
                currentValue - previousValue;

            if (Math.Abs(difference) < 0.05)
            {
                return "Oförändrat mot föregående period";
            }

            string direction =
                difference > 0
                    ? "▲"
                    : "▼";

            return
                $"{direction} {Math.Abs(difference):0.0} {unit} mot föregående period";
        }


        private string CreateComparisonPercentText(
            decimal currentValue,
            decimal previousValue)
        {
            if (previousValue == 0)
            {
                if (currentValue == 0)
                {
                    return "Oförändrat mot föregående period";
                }

                return "Ingen jämförbar nivå i föregående period";
            }

            decimal differencePercent =
                (currentValue - previousValue) /
                previousValue * 100;

            if (Math.Abs(differencePercent) < 0.05m)
            {
                return "Oförändrat mot föregående period";
            }

            string direction =
                differencePercent > 0
                    ? "▲"
                    : "▼";

            return
                $"{direction} {Math.Abs(differencePercent):0.0} % mot föregående period";
        }


        // =========================================================
        // LOGGA UT
        // =========================================================

        private void LogoutButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            MessageBoxResult result =
                MessageBox.Show(
                    "Vill du logga ut?",
                    "Logga ut",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

            if (result !=
                MessageBoxResult.Yes)
            {
                return;
            }

            CurrentUserService.Clear();

            LoginView loginView =
                new LoginView();

            loginView.Show();

            Close();
        }
    }
}