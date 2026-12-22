using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Views
{
    // Samma skidskoledata för Reception, Skidshop, Chef och Administratör.
    // Koden använder projektets BEFINTLIGA EF Core-modeller/tabeller.
    public sealed class SkiSchoolView : UserControl
    {
        private readonly UserRole role;
        private readonly StackPanel content = new StackPanel();
        private readonly TextBlock notice = new TextBlock { Foreground = Brushes.Firebrick, Margin = new Thickness(0, 8, 0, 8), TextWrapping = TextWrapping.Wrap };
        private readonly Brush navy = new SolidColorBrush(Color.FromRgb(25, 65, 110));
        private int? selectedSessionId;

        public SkiSchoolView(UserRole role)
        {
            this.role = role;
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            content.Margin = new Thickness(28, 18, 28, 30);
            scroll.Content = content;
            Background = new SolidColorBrush(Color.FromRgb(244, 247, 250));
            Content = scroll;
            Loaded += async (_, __) => await ShowSessionsAsync();
        }

        private bool CanPlan => role == UserRole.Skidshop || role == UserRole.Chef || role == UserRole.Administrator;
        private readonly Brush muted = new SolidColorBrush(Color.FromRgb(98, 116, 140));
        private readonly Brush blue = new SolidColorBrush(Color.FromRgb(35, 87, 150));
        private readonly Brush softBlue = new SolidColorBrush(Color.FromRgb(231, 240, 251));
        private string activeSection = "Kurser & bokning";
        private DateTime? dateFilter;
        private string levelFilter = "Alla nivåer";
        private string typeFilter = "Alla typer";
        private string timeFilter = "Alla tider";

        private static TextBlock Text(string value, int size = 13, bool bold = false, Brush? color = null)
            => new TextBlock
            {
                Text = value,
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = color ?? Brushes.Black,
                TextWrapping = TextWrapping.Wrap
            };

        // UI-stilar för samma rubrik, flikar och filter som referensbilden.
        private static readonly Brush veryPale = new SolidColorBrush(Color.FromRgb(234, 243, 250));
        private static readonly Brush stroke = new SolidColorBrush(Color.FromRgb(214, 228, 241));
        private static ControlTemplate RoundedButtonTemplate(double radius)
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;
            return template;
        }

        private static ControlTemplate FilterComboTemplate()
        {
            const string templateXaml = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ComboBox}'>
  <Grid Background='White'>
    <ToggleButton x:Name='Toggle' Focusable='False' ClickMode='Press'
      Background='Transparent' BorderThickness='0' HorizontalAlignment='Stretch'
      IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
      <ToggleButton.Template>
        <ControlTemplate TargetType='{x:Type ToggleButton}'>
          <Grid Background='Transparent'>
            <Path Data='M 0 0 L 4 4 L 8 0' Stroke='#214E7C' StrokeThickness='1.5'
              HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0'/>
          </Grid>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter IsHitTestVisible='False' Margin='4,0,29,0'
      VerticalAlignment='Center' HorizontalAlignment='Left'
      Content='{TemplateBinding SelectionBoxItem}'
      ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
      ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'/>
    <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' VerticalOffset='7'
      IsOpen='{TemplateBinding IsDropDownOpen}' Focusable='False' PopupAnimation='Fade'>
      <Grid MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'
        MaxHeight='260' Background='Transparent'>
        <Border Background='White' BorderBrush='#D6E4F1' BorderThickness='1' CornerRadius='7' Padding='3'>
          <Border.Effect><DropShadowEffect Color='#244668' BlurRadius='12' ShadowDepth='3' Opacity='0.16'/></Border.Effect>
          <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto'>
            <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/>
          </ScrollViewer>
        </Border>
      </Grid>
    </Popup>
  </Grid>
</ControlTemplate>";
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(templateXaml);
        }

        private static Style FilterOptionStyle()
        {
            const string itemStyle = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ComboBoxItem}'>
              <Setter Property='Foreground' Value='#173D64'/>
              <Setter Property='FontSize' Value='12'/>
              <Setter Property='Padding' Value='10,9'/>
              <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
              <Setter Property='Template'>
                <Setter.Value>
                  <ControlTemplate TargetType='{x:Type ComboBoxItem}'>
                    <Border x:Name='ItemBorder' Background='White' CornerRadius='4' Margin='1'>
                      <ContentPresenter ContentSource='Content' Margin='{TemplateBinding Padding}'
                        VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsHighlighted' Value='True'>
                        <Setter TargetName='ItemBorder' Property='Background' Value='#EAF3FF'/>
                      </Trigger>
                      <Trigger Property='IsSelected' Value='True'>
                        <Setter TargetName='ItemBorder' Property='Background' Value='#D8EAFB'/>
                        <Setter Property='Foreground' Value='#174E84'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Setter.Value>
              </Setter>
            </Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(itemStyle);
        }

        private static TextBlock Glyph(string value, double size = 20, Brush? foreground = null)
            => new TextBlock
            {
                Text = value,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = size,
                Foreground = foreground ?? Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };

        private void Clear(string title, string subtitle)
        {
            content.Children.Clear();
            var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 25) };
            var headerRow = new StackPanel { Orientation = Orientation.Horizontal };
            headerRow.Children.Add(new TextBlock { Text = "❄", FontSize = 35, Foreground = new SolidColorBrush(Color.FromRgb(25, 118, 196)), Margin = new Thickness(0, 0, 13, 0) });
            headerRow.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 30,
                FontWeight = FontWeights.Bold,
                Foreground = navy,
                VerticalAlignment = VerticalAlignment.Center
            });
            heading.Children.Add(headerRow);
            heading.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = muted, Margin = new Thickness(46, 0, 0, 0) });
            content.Children.Add(heading);
            var nav = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            AddNav(nav, "Kurser & bokning", async () => await ShowSessionsAsync());
            AddNav(nav, "Deltagare", async () => await ShowParticipantsAsync());
            if (CanPlan) AddNav(nav, "Planering", async () => await ShowPlanAsync());
            content.Children.Add(nav);
            notice.Text = "";
            notice.Margin = new Thickness(0, 0, 0, 1);
            content.Children.Add(notice);
        }
        private void AddNav(Panel nav, string label, Func<Task> click)
        {
            bool selected = label == activeSection;
            string icon = label == "Kurser & bokning" ? "\uE787" : label == "Deltagare" ? "\uE716" : "\uE823";
            var inner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            inner.Children.Add(Glyph(icon, 17, selected ? Brushes.White : navy));
            inner.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = selected ? Brushes.White : navy,
                Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            var button = new Button
            {
                Content = inner,
                MinWidth = label == "Kurser & bokning" ? 195 : 145,
                Height = 44,
                Padding = new Thickness(13, 7, 13, 7),
                Margin = new Thickness(0, 0, 3, 0),
                Background = selected ? new SolidColorBrush(Color.FromRgb(19, 88, 146)) : veryPale,
                BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(19, 88, 146)) : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(9)
            };
            button.Click += async (_, __) => { try { activeSection = label; await click(); } catch (Exception ex) { Error(ex); } };
            nav.Children.Add(button);
        }
        // Gemensamt SaaS-designsystem för alla formulär i Skidskolan.
        // Kontrollerna behålls som vanliga WPF-kontroller med fungerande bindning och events.
        private static readonly Brush inputBorder = new SolidColorBrush(Color.FromRgb(215, 227, 239));
        private static readonly Brush inputText = new SolidColorBrush(Color.FromRgb(23, 52, 84));

        private static Border FieldFrame(Control control, double width = 440)
        {
            control.Height = 42;
            control.HorizontalAlignment = HorizontalAlignment.Stretch;
            control.BorderThickness = new Thickness(0);
            control.Background = Brushes.Transparent;
            control.Foreground = inputText;
            control.FontSize = 13;
            return new Border
            {
                Width = width,
                Height = 44,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(9),
                Background = Brushes.White,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                Child = control
            };
        }

        private void AddButton(Panel p, string label, Func<Task> click)
        {
            var b = new Button
            {
                Content = label,
                Height = 43,
                MinWidth = 155,
                Padding = new Thickness(18, 8, 18, 8),
                Margin = new Thickness(0, 14, 9, 7),
                Background = navy,
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(9)
            };
            b.Click += async (_, __) => { try { await click(); } catch (Exception ex) { Error(ex); } };
            p.Children.Add(b);
        }
        private void Error(Exception ex) { notice.Text = "Kunde inte slutföra: " + ex.Message; }
        private static TextBlock Label(string t) => new TextBlock
        {
            Text = t,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = inputText,
            Margin = new Thickness(0, 13, 0, 6)
        };
        private StackPanel Card()
        {
            var c = new StackPanel { Background = Brushes.White };
            var border = new Border
            {
                Background = Brushes.White,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(22),
                Margin = new Thickness(0, 0, 0, 18),
                Child = c
            };
            content.Children.Add(border);
            return c;
        }
        private static TextBox Input(Panel p, string title, string value = "")
        {
            p.Children.Add(Label(title));
            var t = new TextBox
            {
                Text = value,
                Padding = new Thickness(13, 10, 13, 8),
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = inputText
            };
            // PART_ContentHost krävs för att TextBox ska fungera med egen rundad kontrollmall.
            const string textTemplate = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'>
                <Border Background='Transparent' Padding='0'><ScrollViewer x:Name='PART_ContentHost' /></Border>
              </ControlTemplate>";
            t.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(textTemplate);
            p.Children.Add(FieldFrame(t));
            return t;
        }
        private static ComboBox Choice(Panel p, string title)
        {
            p.Children.Add(Label(title));
            var c = new ComboBox
            {
                Padding = new Thickness(12, 0, 10, 0),
                Template = FilterComboTemplate(),
                ItemContainerStyle = FilterOptionStyle(),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            p.Children.Add(FieldFrame(c));
            return c;
        }
        private static DatePicker Date(Panel p, string title)
        {
            p.Children.Add(Label(title));
            var d = new DatePicker
            {
                SelectedDate = DateTime.Today.AddDays(1),
                Padding = new Thickness(10, 4, 10, 4),
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("sv-SE"),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            p.Children.Add(FieldFrame(d));
            return d;
        }
        private static string SessionName(SkiLessonSession s) => $"#{s.SkiLessonSessionId} • {s.SkiLesson?.Name ?? "Lektion"} • {s.StartDateTime:yyyy-MM-dd HH:mm} • {s.Instructor?.FirstName} {s.Instructor?.LastName}";
        private async Task ShowSessionsAsync()
        {
            await ShowCoursesAsync();
        }

        private void AddMetric(Panel panel, string label, string value, Brush background)
        {
            var stack = new StackPanel();
            stack.Children.Add(Text(label, 12, false, muted));
            stack.Children.Add(new TextBlock { Text = value, FontSize = 26, FontWeight = FontWeights.Bold, Foreground = navy, Margin = new Thickness(0, 7, 0, 0) });
            panel.Children.Add(new Border { Background = background, CornerRadius = new CornerRadius(12), Padding = new Thickness(17), Margin = new Thickness(0, 0, 10, 0), Child = stack, MinHeight = 90 });
        }
        private static ComboBox AddFilter(Panel parent, string label, string[] options, string selected)
        {
            var stack = new StackPanel { Margin = new Thickness(0, 0, 20, 0) };
            stack.Children.Add(Label(label));
            var combo = new ComboBox { Width = 265, Height = 43, Padding = new Thickness(10, 8, 10, 8) };
            foreach (var option in options) combo.Items.Add(option);
            combo.SelectedItem = selected;
            stack.Children.Add(combo); parent.Children.Add(stack);
            return combo;
        }
        private void AddSessionCard(SkiLessonSession session)
        {
            int taken = session.Participants.Count(p => p.Status != "Avbokad");
            int capacity = Math.Min(session.MaxParticipants, session.SkiLesson?.Level == "Privat" ? 2 : 10);
            int left = Math.Max(0, capacity - taken);
            var card = Card();
            var heading = new DockPanel { LastChildFill = true };
            var price = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(14, 0, 0, 0) };
            price.Children.Add(Text("PRIS / DELTAGARE", 10, false, muted));
            price.Children.Add(Text($"{session.SkiLesson?.PricePerPerson ?? 0:N0} kr", 19, true, navy));
            DockPanel.SetDock(price, Dock.Right); heading.Children.Add(price);
            var details = new StackPanel();
            details.Children.Add(Text(session.SkiLesson?.Name ?? "Skidlektion", 19, true, navy));
            details.Children.Add(new TextBlock { Text = $"{session.SkiLesson?.Level ?? "Nivå ej angiven"} · {(session.SkiLesson?.Level == "Privat" ? "Privatlektion" : "Grupplektion")}", Foreground = blue, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 6) });
            details.Children.Add(Text($"{session.StartDateTime:dddd d MMMM yyyy}  ·  {session.StartDateTime:HH:mm}–{session.EndDateTime:HH:mm}  ·  4 timmar", 12, false, muted));
            details.Children.Add(Text($"Skidlärare: {session.Instructor?.FirstName} {session.Instructor?.LastName}  ·  Samling: {session.MeetingPoint}", 12, false, muted));
            heading.Children.Add(details); card.Children.Add(heading);
            card.Children.Add(new TextBlock { Text = $"{left} av {capacity} platser kvar", FontWeight = FontWeights.SemiBold, Foreground = left == 0 ? Brushes.Firebrick : blue, Margin = new Thickness(0, 13, 0, 6) });
            var progress = new ProgressBar { Height = 7, Minimum = 0, Maximum = Math.Max(1, capacity), Value = taken, Foreground = blue, Background = softBlue };
            card.Children.Add(progress);
            var buttons = new WrapPanel { Margin = new Thickness(0, 15, 0, 0) };
            if (left > 0) AddButton(buttons, "Boka deltagare →", async () => { selectedSessionId = session.SkiLessonSessionId; await ShowBookingAsync(); });
            AddButton(buttons, "Visa deltagare", async () => { selectedSessionId = session.SkiLessonSessionId; activeSection = "Deltagare"; await ShowParticipantsAsync(); });
            card.Children.Add(buttons);
        }
        private async Task ShowBookingAsync()
        {
            activeSection = "Kurser & bokning";
            Clear("Boka skidskola", "Välj kund, tillfälle och deltagare. En kund kan boka åt exempelvis sitt barn.");
            var panel = Card();
            // Kunder och kommande tillfällen hämtas via servicen.
            var customers = await new SkiSchoolDataService().GetCustomersAsync();
            var sessions = await new SkiSchoolDataService().GetUpcomingSessionsAsync();
            var customer = Choice(panel, "Kund");
            foreach (var c in customers) customer.Items.Add(new ComboBoxItem { Content = $"{c.Name} (#{c.CustomerId})", Tag = c.CustomerId });
            var session = Choice(panel, "Lektionstillfälle");
            foreach (var s in sessions)
            {
                int booked = s.Participants.Count(p => p.Status != "Avbokad");
                if (booked < (s.SkiLesson?.Level == "Privat" ? Math.Min(s.MaxParticipants, 2) : Math.Min(s.MaxParticipants, 10)))
                    session.Items.Add(new ComboBoxItem { Content = $"{SessionName(s)} · {s.MaxParticipants - booked} kvar · {s.SkiLesson?.PricePerPerson:N0} kr", Tag = s.SkiLessonSessionId });
            }
            if (selectedSessionId.HasValue)
                foreach (ComboBoxItem it in session.Items) if ((int)it.Tag == selectedSessionId.Value) { session.SelectedItem = it; break; }
            var participant = Input(panel, "Deltagarens namn");
            var age = Input(panel, "Ålder (valfritt)");
            var booking = Choice(panel, "Koppla till boendebokning (valfritt)");
            booking.Items.Add(new ComboBoxItem { Content = "Fristående skidskolebokning", Tag = null });
            booking.SelectedIndex = 0;
            customer.SelectionChanged += async (_, __) =>
            {
                int? cid = (customer.SelectedItem as ComboBoxItem)?.Tag as int?;
                booking.Items.Clear(); booking.Items.Add(new ComboBoxItem { Content = "Fristående skidskolebokning", Tag = null }); booking.SelectedIndex = 0;
                if (cid.HasValue)
                {
                    // Kundens boendebokningar hämtas via servicen.
                    foreach (var b in await new SkiSchoolDataService().GetCustomerBookingsAsync(cid.Value))
                        booking.Items.Add(new ComboBoxItem { Content = $"{b.BookingNumber} · {b.CheckInDate:yyyy-MM-dd}–{b.CheckOutDate:yyyy-MM-dd}", Tag = b.BookingId });
                }
            };
            AddButton(panel, "Bekräfta bokning", async () =>
            {
                if (customer.SelectedItem is not ComboBoxItem c || session.SelectedItem is not ComboBoxItem s || string.IsNullOrWhiteSpace(participant.Text))
                { notice.Text = "Välj kund, tillfälle och ange deltagarens namn."; return; }
                int? parsedAge = null;
                if (!string.IsNullOrWhiteSpace(age.Text)) { if (!int.TryParse(age.Text, out int a) || a < 0 || a > 120) { notice.Text = "Ange giltig ålder."; return; } parsedAge = a; }
                // Kontroller och sparande görs av servicen (vyn känner inte till databasen).
                int sid = (int)s.Tag;
                int? bid = (booking.SelectedItem as ComboBoxItem)?.Tag as int?;
                var p = await new SkiSchoolDataService().BookSessionParticipantAsync(sid, (int)c.Tag, bid, participant.Text, parsedAge);
                MessageBox.Show($"Bokningen är sparad!\nDeltagare: {p.ParticipantName}\nPris: {p.Price:N0} kr", "Skidskola", MessageBoxButton.OK, MessageBoxImage.Information);
                selectedSessionId = sid; await ShowParticipantsAsync();
            });
        }
        private async Task ShowParticipantsAsync()
        {
            await ShowCourseEnrollmentsAsync();
        }
        private async Task ShowPlanAsync()
        {
            await ShowCoursePlanAsync();
        }
        private async Task ShowSetupAsync()
        {
            if (!CanPlan) return;
            activeSection = "Planering";
            Clear("Skidlärare och kurstyper", "Registrera lärare och kursutbud. Kurspriser hämtas automatiskt från Bilaga 1.");
            var subNav = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            AddButton(subNav, "Planera kurs", async () => await ShowPlanAsync());
            content.Children.Add(subNav);
            var panel = Card();
            var fn = Input(panel, "Skidlärarens förnamn"); var ln = Input(panel, "Efternamn");
            var phone = Input(panel, "Telefon (valfritt)");
            AddButton(panel, "Lägg till skidlärare", async () =>
            {
                if (string.IsNullOrWhiteSpace(fn.Text) || string.IsNullOrWhiteSpace(ln.Text)) { notice.Text = "Ange för- och efternamn."; return; }
                // Skidläraren sparas via servicen.
                await new SkiSchoolDataService().AddInstructorAsync(fn.Text.Trim(), ln.Text.Trim(), phone.Text.Trim());
                await ShowSetupAsync();
            });
            var course = Card();
            var title = Input(course, "Kursnamn (t.ex. Grön, Blå, Röd, Svart, Privatlektion)");
            var level = Choice(course, "Nivå"); foreach (var n in new[] { "Grön", "Blå", "Röd", "Svart", "Privat" }) level.Items.Add(n);
            AddButton(course, "Skapa kurs", async () =>
            {
                if (string.IsNullOrWhiteSpace(title.Text) || level.SelectedItem is not string lv)
                { notice.Text = "Ange kursnamn och nivå."; return; }
                // Kursnivån sparas via servicen.
                await new SkiSchoolDataService().AddSkiLessonAsync(title.Text.Trim(), lv);
                await ShowSetupAsync();
            });
            // Registrerat utbud hämtas via servicen.
            var existing = Card(); existing.Children.Add(new TextBlock { Text = "Registrerat utbud", FontWeight = FontWeights.Bold, FontSize = 18 });
            foreach (var l in await new SkiSchoolDataService().GetSkiLessonsAsync(onlyActive: false)) existing.Children.Add(new TextBlock { Text = $"{l.Name} · {l.Level} · {(l.IsActive ? "Aktiv" : "Inaktiv")}", Margin = new Thickness(0, 6, 0, 0) });
            existing.Children.Add(Label("Skidlärare"));
            foreach (var i in await new SkiSchoolDataService().GetInstructorsAsync(onlyActive: false)) existing.Children.Add(new TextBlock { Text = $"{i.FirstName} {i.LastName}", Margin = new Thickness(0, 5, 0, 0) });
        }
        // NY KURSMODELL: en kurs = en prispost per deltagare, flera fyratimmarstillfällen.
        private static readonly Dictionary<string, string> LevelImages = new()
        {
            ["Grön"] = "gron.png",
            ["Blå"] = "bla.png",
            ["Röd"] = "rod.png",
            ["Svart"] = "svart.png"
        };
        private static Brush LevelColor(string level) => level switch
        {
            "Grön" => new SolidColorBrush(Color.FromRgb(0, 147, 65)),
            "Blå" => new SolidColorBrush(Color.FromRgb(5, 115, 213)),
            "Röd" => new SolidColorBrush(Color.FromRgb(218, 46, 53)),
            "Svart" => new SolidColorBrush(Color.FromRgb(30, 35, 44)),
            _ => new SolidColorBrush(Color.FromRgb(36, 89, 143))
        };
        private static System.Windows.Controls.Image? SchoolImage(string fileName, double width, double height)
        {
            // Försök först läsa bilden som WPF Resource och därefter som fil.
            // På så sätt fungerar både Build Action=Resource och Content-filer.
            var uris = new List<Uri>
            {
                new Uri($"pack://application:,,,/Images/Skidshop/{fileName}", UriKind.Absolute),
                new Uri($"pack://application:,,,/SkiCenterSystem;component/Images/Skidshop/{fileName}", UriKind.Absolute)
            };
            try
            {
                string folder = AppDomain.CurrentDomain.BaseDirectory;
                for (int i = 0; i < 6; i++)
                {
                    string candidate = System.IO.Path.Combine(folder, "Images", "Skidshop", fileName);
                    if (System.IO.File.Exists(candidate))
                        uris.Add(new Uri(System.IO.Path.GetFullPath(candidate), UriKind.Absolute));
                    var parent = System.IO.Directory.GetParent(folder);
                    if (parent == null) break;
                    folder = parent.FullName;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[Skidskola] Kunde inte söka filvägar: " + ex.Message);
            }

            foreach (var uri in uris)
            {
                try
                {
                    var source = new System.Windows.Media.Imaging.BitmapImage();
                    source.BeginInit();
                    source.UriSource = uri;
                    source.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    source.EndInit();
                    source.Freeze();
                    if (source.PixelWidth > 0)
                        return new System.Windows.Controls.Image
                        {
                            Source = source,
                            Width = width,
                            Height = height,
                            Stretch = Stretch.UniformToFill
                        };
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Skidskola] Hittade inte {fileName} på {uri}: {ex.Message}");
                }
            }
            System.Diagnostics.Debug.WriteLine($"[Skidskola] BILD SAKNAS: {fileName}. Kontrollera Images/Skidshop och Build Action=Resource.");
            return null;
        }
        private static Border Shell(UIElement child, double radius = 12, Thickness? padding = null)
            => new Border
            {
                Child = child,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(219, 231, 243)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = padding ?? new Thickness(0)
            };
        // Kursnivåerna har samma kortproportioner och bildhöjd som designreferensen.
        private void AddLevelGuides()
        {
            var grid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 17) };
            var levels = new (string name, string subtitle, string desc, string image)[]
            {
                ("Grön", "Nybörjare", "För den som aldrig har åkt skidor tidigare. Vi lär oss bromsa, svänga och åka i enkla backar.", "gron.png"),
                ("Blå", "Grundnivå", "För den som kan bromsa och göra enkla svängar. Vi tränar på balans och trygghet i blå backar.", "bla.png"),
                ("Röd", "Medelgod", "För den som åker säkert i blå backar. Vi förbättrar tekniken och tränar i brantare backar.", "rod.png"),
                ("Svart", "Avancerad", "För den som har god skidvana. Vi utvecklar avancerade svängar och teknik i svårare terräng.", "svart.png")
            };
            foreach (var level in levels)
            {
                var body = new StackPanel { Margin = new Thickness(14, 10, 12, 12) };
                var header = new StackPanel { Orientation = Orientation.Horizontal };
                header.Children.Add(new TextBlock { Text = "●", FontSize = 17, Foreground = LevelColor(level.name), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
                header.Children.Add(new TextBlock
                {
                    Text = $"{level.name} – {level.subtitle}",
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = navy,
                    VerticalAlignment = VerticalAlignment.Center
                });
                body.Children.Add(header);
                body.Children.Add(new TextBlock
                {
                    Text = level.desc,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11,
                    LineHeight = 17,
                    Foreground = navy,
                    Margin = new Thickness(0, 6, 0, 0),
                    MinHeight = 52
                });

                var picture = SchoolImage(level.image, 500, 108);
                var frame = new Border
                {
                    Height = 108,
                    ClipToBounds = true,
                    Background = softBlue,
                    Child = picture,
                    CornerRadius = new CornerRadius(11, 11, 0, 0)
                };
                if (picture != null) { picture.Width = double.NaN; picture.Height = 108; picture.HorizontalAlignment = HorizontalAlignment.Stretch; picture.Stretch = Stretch.UniformToFill; }
                var stack = new StackPanel(); stack.Children.Add(frame); stack.Children.Add(body);
                grid.Children.Add(new Border
                {
                    Child = stack,
                    Background = Brushes.White,
                    BorderBrush = LevelColor(level.name),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(11),
                    Margin = new Thickness(0, 0, 10, 0),
                    ClipToBounds = true
                });
            }
            content.Children.Add(grid);
        }
        // Riktiga kursuppgifter från databasen - samma horisontella layout som referensbilden.
        private void AddCourseDisplayCard(SkiSchoolCourse c, decimal? price, int capacity, int booked)
        {
            var row = new Grid { MinHeight = 116 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(185) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(244) });
            string level = c.SkiLesson?.Level ?? "";
            string photo = LevelImages.GetValueOrDefault(level, "gron.png");
            var picture = SchoolImage(photo, 500, 116);
            if (picture != null)
            {
                picture.Width = double.NaN; picture.Height = 116; picture.HorizontalAlignment = HorizontalAlignment.Stretch;
                picture.Stretch = Stretch.UniformToFill;
                var frame = new Border { Child = picture, Height = 116, CornerRadius = new CornerRadius(10), ClipToBounds = true };
                Grid.SetColumn(frame, 0); row.Children.Add(frame);
            }
            var details = new StackPanel { Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var nameLine = new WrapPanel();
            nameLine.Children.Add(Text(c.SkiLesson?.Name ?? "Skidskolekurs", 17, true, navy));
            nameLine.Children.Add(new Border
            {
                Background = softBlue,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(12, 0, 0, 0),
                Child = Text(level.ToUpperInvariant(), 11, true, LevelColor(level))
            });
            details.Children.Add(nameLine);
            details.Children.Add(new TextBlock
            {
                Text = $"▦  {c.StartDate:dd MMM yyyy} – {c.EndDate:dd MMM yyyy}  ({PeriodName(c.BookingPeriod)}, {c.Sessions.Count} tillfällen)",
                FontSize = 12,
                Foreground = muted,
                Margin = new Thickness(0, 6, 0, 4),
                TextWrapping = TextWrapping.Wrap
            });
            var first = c.Sessions.OrderBy(x => x.StartDateTime).FirstOrDefault();
            if (first != null)
            {
                details.Children.Add(Text($"◷  {first.StartDateTime:HH:mm}–{first.EndDateTime:HH:mm}", 12, false, muted));
                details.Children.Add(Text($"♟  {first.Instructor?.FirstName} {first.Instructor?.LastName}", 12, false, muted));
            }
            Grid.SetColumn(details, 1); row.Children.Add(details);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var facts = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 7) };
            var cost = new StackPanel(); cost.Children.Add(Text(price.HasValue ? $"{price.Value:N0} kr" : "Pris saknas", 15, true, navy));
            cost.Children.Add(Text("per person", 10, false, muted));
            facts.Children.Add(new Border { Child = cost, Background = new SolidColorBrush(Color.FromRgb(241, 246, 252)), Padding = new Thickness(9, 7, 9, 7), CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, 3, 0) });
            var seats = new StackPanel(); seats.Children.Add(Text($"{Math.Max(0, capacity - booked)} av {capacity}", 15, true, navy));
            seats.Children.Add(Text("platser kvar", 10, false, new SolidColorBrush(Color.FromRgb(36, 137, 76))));
            facts.Children.Add(new Border { Child = seats, Background = new SolidColorBrush(Color.FromRgb(235, 248, 240)), Padding = new Thickness(9, 7, 9, 7), CornerRadius = new CornerRadius(9), Margin = new Thickness(3, 0, 0, 0) });
            right.Children.Add(facts);
            var actions = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 0) };
            void Action(string caption, Func<Task> handler, bool primary)
            {
                var button = new Button
                {
                    Content = caption,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Background = primary ? navy : Brushes.White,
                    Foreground = primary ? Brushes.White : navy,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(147, 181, 218)),
                    BorderThickness = new Thickness(1),
                    Height = 33,
                    Margin = primary ? new Thickness(5, 0, 0, 0) : new Thickness(0, 0, 5, 0),
                    Cursor = Cursors.Hand,
                    Template = RoundedButtonTemplate(8)
                };
                button.Click += async (_, __) => { try { await handler(); } catch (Exception ex) { Error(ex); } };
                actions.Children.Add(button);
            }
            Action("♧ Deltagare", async () => await ShowCourseEnrollmentsAsync(c.SkiSchoolCourseId), false);
            string? bookingBlock = CourseBookingBlockReason(c, booked, capacity);
            if (price.HasValue && bookingBlock == null)
                Action("▦ Boka kurs →", async () => await ShowCourseBookingAsync(c.SkiSchoolCourseId), true);
            else
            {
                // Neutral statusetikett i stället för en lång röd feltext.
                // Hela förklaringen finns kvar när muspekaren hålls över etiketten.
                string caption = !price.HasValue ? "Pris saknas" :
                    booked >= capacity || capacity <= 0 ? "Fullbokad" :
                    c.Sessions.Count > 0 && c.Sessions.Min(s => s.StartDateTime) <= DateTime.Now ? "Påbörjad" :
                    c.Status != "Planerad" || c.Sessions.Any(s => s.Status == "Inställd") ? "Ej bokningsbar" :
                    "Ej tillgänglig";
                var status = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(238, 244, 250)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(219, 229, 239)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Height = 33,
                    Margin = new Thickness(5, 0, 0, 0),
                    ToolTip = bookingBlock ?? "Kursens pris saknas.",
                    Child = new TextBlock
                    {
                        Text = caption,
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = navy,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                };
                actions.Children.Add(status);
            }
            right.Children.Add(actions);
            Grid.SetColumn(right, 2); row.Children.Add(right);
            content.Children.Add(new Border
            {
                Child = row,
                Background = Brushes.White,
                Padding = new Thickness(14, 11, 14, 11),
                BorderBrush = new SolidColorBrush(Color.FromRgb(217, 229, 240)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15),
                Margin = new Thickness(0, 0, 0, 13)
            });
        }
        // Gemensam förhandskontroll för hela skidskolekurser.
        // Använder första lektionens exakta tid, inte enbart startdatumet.
        private static string? CourseBookingBlockReason(SkiSchoolCourse course, int occupied, int capacity)
        {
            if (course.Status != "Planerad")
                return "Kursen är inte längre öppen för bokning.";
            if (course.Sessions.Count == 0)
                return "Kursen saknar schemalagda lektionstillfällen.";
            if (course.Sessions.Any(s => s.Status == "Inställd"))
                return "Ett av kursens lektionstillfällen är inställt.";
            DateTime firstStart = course.Sessions.Min(s => s.StartDateTime);
            if (firstStart <= DateTime.Now)
                return $"Kursen började {firstStart:yyyy-MM-dd} kl. {firstStart:HH:mm} och kan inte längre bokas. Välj en framtida kurs.";
            if (occupied >= capacity || capacity <= 0)
                return "Kursen är fullbokad. Välj en kurs med lediga platser.";
            return null;
        }

        private async Task ShowCoursesAsync()
        {
            activeSection = "Kurser & bokning";
            Clear("Skidskola", "Planera kurser, boka deltagare och hantera deltagarlistor");
            // Planerade kurser hämtas via servicen (vyn känner inte till databasen).
            var courses = await new SkiSchoolDataService().GetPlannedCoursesAsync();
            // Filterfält i samma stil som referensbilden: vit yta, ikon till vänster,
            // tunna blågrå kanter och kompakt höjd. Ändrar inte söklogiken.
            var filterGrid = new Grid();
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.08, GridUnitType.Star) });
            content.Children.Add(new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15, 10, 15, 10),
                Margin = new Thickness(0, 0, 0, 12),
                Child = filterGrid
            });
            StackPanel FilterField(string title, int column)
            {
                var field = new StackPanel { Margin = new Thickness(0, 0, column == 3 ? 0 : 12, 0) };
                field.Children.Add(new TextBlock
                {
                    Text = title,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = navy,
                    Margin = new Thickness(0, 0, 0, 4)
                });
                Grid.SetColumn(field, column); filterGrid.Children.Add(field);
                return field;
            }
            // Egen ComboBox-template eftersom Windows standard-ComboBox annars är grå.
            // Template innehåller riktig Popup så tangentbord och listval fungerar.
            ControlTemplate comboChrome = FilterComboTemplate();
            Style optionStyle = FilterOptionStyle();
            Grid IconField(string title, int column, string symbol)
            {
                var field = FilterField(title, column);
                var frame = new Border
                {
                    Background = Brushes.White,
                    CornerRadius = new CornerRadius(5),
                    BorderBrush = stroke,
                    BorderThickness = new Thickness(1),
                    Height = 39
                };
                var layout = new Grid();
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var icon = Glyph(symbol, 17, navy);
                icon.HorizontalAlignment = HorizontalAlignment.Center;
                icon.IsHitTestVisible = false;
                layout.Children.Add(icon);
                frame.Child = layout;
                field.Children.Add(frame);
                return layout;
            }
            var ageLayout = IconField("Åldersgrupp", 0, "\uE716");
            var ageGroup = new ComboBox
            {
                Height = 37,
                FontSize = 12,
                Foreground = navy,
                Background = Brushes.White,
                BorderThickness = new Thickness(0),
                Template = comboChrome,
                ItemContainerStyle = optionStyle,
                Padding = new Thickness(2, 0, 6, 0)
            };
            ageGroup.Items.Add("Alla åldrar"); ageGroup.SelectedIndex = 0;
            ageGroup.ToolTip = "Åldersgränser är inte fastställda i kraven.";
            Grid.SetColumn(ageGroup, 1); ageLayout.Children.Add(ageGroup);
            var levelLayout = IconField("Nivå", 1, "\uE9D9");
            var lv = new ComboBox
            {
                Height = 37,
                FontSize = 12,
                Foreground = navy,
                Background = Brushes.White,
                BorderThickness = new Thickness(0),
                Template = comboChrome,
                ItemContainerStyle = optionStyle,
                Padding = new Thickness(2, 0, 6, 0)
            };
            foreach (var option in new[] { "Alla nivåer", "Grön", "Blå", "Röd", "Svart", "Privat" }) lv.Items.Add(option);
            lv.SelectedItem = levelFilter;
            Grid.SetColumn(lv, 1); levelLayout.Children.Add(lv);
            var dateLayout = IconField("Startdatum", 2, "\uE787");
            var dp = new DatePicker
            {
                Height = 37,
                FontSize = 12,
                Background = Brushes.White,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                SelectedDate = dateFilter,
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("sv-SE")
            };
            Grid.SetColumn(dp, 1); dateLayout.Children.Add(dp);
            var searchField = FilterField(" ", 3);
            var searchContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            searchContent.Children.Add(Glyph("\uE721", 17));
            searchContent.Children.Add(new TextBlock
            {
                Text = "Sök kurser",
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            });
            var search = new Button
            {
                Content = searchContent,
                Height = 39,
                Background = new SolidColorBrush(Color.FromRgb(22, 66, 113)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(6)
            };
            searchField.Children.Add(search);
            search.Click += async (_, __) => {
                levelFilter = lv.SelectedItem?.ToString() ?? "Alla nivåer";
                dateFilter = dp.SelectedDate; await ShowCoursesAsync();
            };

            // När ett datum eller en nivå har valts ska personalen alltid kunna
            // återgå till hela kurslistan med ett klick, utan att byta sida.
            if (dateFilter.HasValue || levelFilter != "Alla nivåer")
            {
                var resetRow = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 12) };
                var activeFilterInfo = new TextBlock
                {
                    Text = dateFilter.HasValue
                        ? $"Visar kurser med startdatum {dateFilter.Value:yyyy-MM-dd}" +
                          (levelFilter != "Alla nivåer" ? $" · Nivå: {levelFilter}" : "")
                        : $"Visar nivå: {levelFilter}",
                    Foreground = muted,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center
                };
                resetRow.Children.Add(activeFilterInfo);
                var showAll = new Button
                {
                    Content = "✕  Visa alla kurser",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = navy,
                    Background = Brushes.White,
                    BorderBrush = stroke,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(14, 8, 14, 8),
                    Cursor = Cursors.Hand,
                    Template = RoundedButtonTemplate(6)
                };
                DockPanel.SetDock(showAll, Dock.Right);
                resetRow.Children.Add(showAll);
                showAll.Click += async (_, __) =>
                {
                    dateFilter = null;
                    levelFilter = "Alla nivåer";
                    await ShowCoursesAsync();
                };
                content.Children.Add(resetRow);
            }
            AddLevelGuides();
            var filtered = courses.Where(c =>
                (!dateFilter.HasValue || c.StartDate.Date == dateFilter.Value.Date) &&
                (levelFilter == "Alla nivåer" || c.SkiLesson?.Level == levelFilter)).ToList();
            content.Children.Add(new TextBlock
            {
                Text = $"Tillgängliga kurser ({filtered.Count})",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = navy,
                Margin = new Thickness(0, 0, 0, 12)
            });
            if (filtered.Count == 0)
            {
                Card().Children.Add(Text("Inga planerade kurser matchar filtren. Välj ett annat datum eller skapa kurs under Planering.", 13, false, muted));
                return;
            }
            foreach (var c in filtered)
            {
                decimal? cost = null;
                try { cost = await new SkiSchoolDataService().GetCoursePriceAsync(c.SkiLesson?.Level ?? "", c.BookingPeriod, c.StartDate); }
                catch (Exception ex) { notice.Text = "Pris saknas för någon kurs: " + ex.Message; }
                AddCourseDisplayCard(c, cost, CourseCapacity(c), c.Enrollments.Count(e => e.Status != "Avbokad"));
            }
        }
        private static int CourseCapacity(SkiSchoolCourse course)
        {
            int max = course.SkiLesson?.Level == "Privat" ? 2 : 10;
            return course.Sessions.Count == 0 ? 0 : Math.Max(0, Math.Min(max, course.Sessions.Min(s => s.MaxParticipants)));
        }
        private static string PeriodName(string period) => period switch { "MonWed" => "Måndag–onsdag", "ThuFri" => "Torsdag–fredag", "MonFri" => "Privat", _ => period };

        private async Task ShowCoursePlanAsync()
        {
            if (!CanPlan) return;
            activeSection = "Planering";
            Clear("Planera skidskolekurs", "Skapa alla fyra­timmarstillfällen för kursen på en gång. En skidlärare får inte ha överlappande tider.");
            var quick = new WrapPanel(); AddButton(quick, "Skidlärare & kurstyper", async () => await ShowSetupAsync()); content.Children.Add(quick);
            var panel = Card();
            panel.Children.Add(Text("Ny skidskolekurs", 17, true, navy));
            panel.Children.Add(Text("Välj kursnivå, ansvarig skidlärare och period. Systemet skapar alla fyra­timmarstillfällen.", 12, false, muted));
            // Aktiva kursnivåer och skidlärare hämtas via servicen.
            var lessons = await new SkiSchoolDataService().GetSkiLessonsAsync(onlyActive: true);
            var instructors = await new SkiSchoolDataService().GetInstructorsAsync(onlyActive: true);
            var fields = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 8) };
            panel.Children.Add(fields);
            StackPanel PlanField()
            {
                var field = new StackPanel { Margin = new Thickness(0, 0, 20, 7) };
                fields.Children.Add(field);
                return field;
            }
            var lesson = Choice(PlanField(), "Kurs/nivå"); foreach (var l in lessons) lesson.Items.Add(new ComboBoxItem { Content = $"{l.Name} · {l.Level}", Tag = l.SkiLessonId });
            var instr = Choice(PlanField(), "Skidlärare"); foreach (var i in instructors) instr.Items.Add(new ComboBoxItem { Content = $"{i.FirstName} {i.LastName}", Tag = i.InstructorId });
            var period = Choice(PlanField(), "Kursperiod"); period.Items.Add("Måndag–onsdag (3 dagar)"); period.Items.Add("Torsdag–fredag (2 dagar)"); period.Items.Add("Privat (1 dag)"); period.SelectedIndex = 0;
            var date = Date(PlanField(), "Första kursdagen");
            // Välj automatiskt första giltiga kursstart när period ändras.
            // Mån-ons börjar måndag; tor-fre börjar torsdag; privat börjar nästa vardag.
            bool adjustingCourseDate = false;
            DateTime NextValidCourseDate(int selectedPeriod)
            {
                var candidate = DateTime.Today.AddDays(1);
                while (selectedPeriod switch
                {
                    0 => candidate.DayOfWeek != DayOfWeek.Monday,
                    1 => candidate.DayOfWeek != DayOfWeek.Thursday,
                    _ => candidate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
                })
                    candidate = candidate.AddDays(1);
                return candidate;
            }
            bool IsValidCourseDate(DateTime value) => period.SelectedIndex switch
            {
                0 => value.DayOfWeek == DayOfWeek.Monday,
                1 => value.DayOfWeek == DayOfWeek.Thursday,
                _ => value.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
            };
            void ApplyCourseDate()
            {
                if (adjustingCourseDate) return;
                adjustingCourseDate = true;
                try
                {
                    // Vi tilldelar även DisplayDate så att kalendern öppnas vid det föreslagna datumet.
                    DateTime suggested = NextValidCourseDate(period.SelectedIndex);
                    date.SelectedDate = suggested;
                    date.DisplayDate = suggested;
                }
                finally { adjustingCourseDate = false; }
            }
            period.SelectionChanged += (_, __) => ApplyCourseDate();
            date.SelectedDateChanged += (_, __) =>
            {
                if (adjustingCourseDate || !date.SelectedDate.HasValue) return;
                var picked = date.SelectedDate.Value.Date;
                if (picked >= DateTime.Today && IsValidCourseDate(picked)) return;
                ApplyCourseDate();
                MessageBox.Show("Det valda datumet passar inte kursperioden. Ett giltigt startdatum har valts automatiskt.",
                    "Skidskola – kursdatum", MessageBoxButton.OK, MessageBoxImage.Information);
            };
            ApplyCourseDate();
            var start = Choice(PlanField(), "Starttid"); foreach (var t in new[] { "08:00", "09:00", "13:00", "14:00" }) start.Items.Add(t); start.SelectedIndex = 1;
            var meeting = Input(PlanField(), "Samlingsplats", "Skidskolans mötesplats");
            // Smart förhandskontroll: visas på rätt plats i formuläret, före Skapa-knappen.
            var availabilityTitle = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = navy,
                TextWrapping = TextWrapping.Wrap
            };
            var availabilityDetail = new TextBlock
            {
                FontSize = 12,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var availabilityBody = new StackPanel();
            availabilityBody.Children.Add(availabilityTitle);
            availabilityBody.Children.Add(availabilityDetail);
            var availabilityNotice = new Border
            {
                Child = availabilityBody,
                Background = new SolidColorBrush(Color.FromRgb(242, 247, 253)),
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(15, 12, 15, 12),
                Margin = new Thickness(0, 12, 0, 3)
            };
            panel.Children.Add(availabilityNotice);

            AddButton(panel, "Skapa hela kursen", async () =>
            {
                if (lesson.SelectedItem is not ComboBoxItem l || instr.SelectedItem is not ComboBoxItem ins || !date.SelectedDate.HasValue || start.SelectedItem is not string st) throw new InvalidOperationException("Välj kurs, lärare, datum och tid.");
                var lr = lessons.Single(x => x.SkiLessonId == (int)l.Tag);
                string code = period.SelectedIndex switch { 0 => "MonWed", 1 => "ThuFri", _ => "MonFri" };
                if ((lr.Level == "Privat") != (code == "MonFri")) throw new InvalidOperationException("Privatlektion måste använda Privat (1 dag), gruppkurs måste använda måndag–onsdag eller torsdag–fredag.");
                DateTime first = date.SelectedDate.Value.Date;
                if ((code == "MonWed" && first.DayOfWeek != DayOfWeek.Monday) || (code == "ThuFri" && first.DayOfWeek != DayOfWeek.Thursday) || (code == "MonFri" && (first.DayOfWeek == DayOfWeek.Saturday || first.DayOfWeek == DayOfWeek.Sunday))) throw new InvalidOperationException("Välj måndag för mån–ons, torsdag för tor–fre eller en vardag för privat.");
                int days = code == "MonWed" ? 3 : code == "ThuFri" ? 2 : 1;
                var times = Enumerable.Range(0, days).Select(d => first.AddDays(d).Add(TimeSpan.Parse(st))).ToList();
                if (times[0] <= DateTime.Now) throw new InvalidOperationException("Kursstart måste vara i framtiden.");
                // Servicen kontrollerar pris och skidlärarens tider och sparar kursen med alla tillfällen.
                await new SkiSchoolDataService().CreateCourseAsync(lr, code, first, days, times, (int)ins.Tag, meeting.Text.Trim());
                MessageBox.Show("Kurs med " + days + " tillfällen sparad.", "Skidskola", MessageBoxButton.OK, MessageBoxImage.Information);
                await ShowCoursesAsync();
            });

            // Kontrollera alla tillfällen i kursen, även dag två/tre.
            // Detta är en UI-förhandskontroll; databaskontrollen i sparfunktionen ovan finns kvar.
            var createCourseButton = panel.Children.OfType<Button>().Last();
            int availabilityVersion = 0;
            void ShowAvailability(string heading, string description, bool allowed, bool isError = false)
            {
                availabilityTitle.Text = heading;
                availabilityDetail.Text = description;
                availabilityNotice.Background = allowed
                    ? new SolidColorBrush(Color.FromRgb(235, 248, 240))
                    : isError
                        ? new SolidColorBrush(Color.FromRgb(255, 243, 240))
                        : new SolidColorBrush(Color.FromRgb(242, 247, 253));
                availabilityNotice.BorderBrush = allowed
                    ? new SolidColorBrush(Color.FromRgb(191, 227, 201))
                    : isError
                        ? new SolidColorBrush(Color.FromRgb(245, 202, 194))
                        : inputBorder;
                availabilityTitle.Foreground = allowed
                    ? new SolidColorBrush(Color.FromRgb(29, 119, 72))
                    : isError
                        ? new SolidColorBrush(Color.FromRgb(164, 58, 51))
                        : navy;
                createCourseButton.IsEnabled = allowed;
                createCourseButton.Opacity = allowed ? 1.0 : 0.55;
            }
            async Task CheckInstructorAvailabilityAsync()
            {
                int currentVersion = ++availabilityVersion;
                createCourseButton.IsEnabled = false;
                if (lesson.SelectedItem is not ComboBoxItem selectedLesson ||
                    instr.SelectedItem is not ComboBoxItem selectedInstructor ||
                    !date.SelectedDate.HasValue || start.SelectedItem is not string startText)
                {
                    ShowAvailability("Fyll i kursuppgifterna",
                        "Välj kursnivå, skidlärare, datum och starttid för att kontrollera tillgänglighet.", false);
                    return;
                }

                string chosenLevel = lessons.First(x => x.SkiLessonId == (int)selectedLesson.Tag).Level;
                bool privateCourse = period.SelectedIndex == 2;
                if ((chosenLevel == "Privat") != privateCourse)
                {
                    ShowAvailability("Kurs och period passar inte ihop",
                        "Privatlektion kräver Privat (1 dag). Övriga nivåer kräver måndag–onsdag eller torsdag–fredag.", false, true);
                    return;
                }
                DateTime firstDay = date.SelectedDate.Value.Date;
                if (firstDay < DateTime.Today || !IsValidCourseDate(firstDay))
                {
                    ShowAvailability("Välj ett giltigt startdatum",
                        "Måndag–onsdag börjar på måndag, torsdag–fredag på torsdag och privatlektion på en vardag.", false, true);
                    return;
                }
                int numberOfDays = period.SelectedIndex == 0 ? 3 : period.SelectedIndex == 1 ? 2 : 1;
                if (!TimeSpan.TryParse(startText, out var hour))
                {
                    ShowAvailability("Välj en giltig starttid", "Kontrollera starttiden och försök igen.", false, true);
                    return;
                }
                var proposedStarts = Enumerable.Range(0, numberOfDays)
                    .Select(day => firstDay.AddDays(day).Add(hour)).ToList();
                if (proposedStarts[0] <= DateTime.Now)
                {
                    ShowAvailability("Kursstart måste ligga i framtiden",
                        "Välj ett senare datum eller en senare starttid.", false, true);
                    return;
                }
                ShowAvailability("Kontrollerar skidlärarens tider…",
                    "Söker efter överlappande lektioner under hela kursperioden.", false);
                try
                {
                    int teacherId = (int)selectedInstructor.Tag;
                    DateTime rangeStart = proposedStarts[0];
                    DateTime rangeEnd = proposedStarts[^1].AddHours(4);
                    // Skidlärarens bokade tider hämtas via servicen.
                    var scheduled = await new SkiSchoolDataService().GetInstructorBusyTimesAsync(teacherId, rangeStart, rangeEnd);
                    if (currentVersion != availabilityVersion || activeSection != "Planering") return;
                    var conflict = scheduled.FirstOrDefault(existing => proposedStarts.Any(proposed =>
                        existing.StartDateTime < proposed.AddHours(4) && existing.EndDateTime > proposed));
                    string teacher = selectedInstructor.Content?.ToString() ?? "Skidläraren";
                    if (conflict != null)
                    {
                        ShowAvailability("Skidläraren är redan bokad",
                            $"{teacher} är upptagen {conflict.StartDateTime:dddd d MMMM yyyy} " +
                            $"kl. {conflict.StartDateTime:HH:mm}–{conflict.EndDateTime:HH:mm}. " +
                            "Välj en annan skidlärare, starttid eller kursdag.", false, true);
                    }
                    else
                    {
                        ShowAvailability("Skidläraren är tillgänglig",
                            $"{teacher} har inga överlappande lektioner under kursens {numberOfDays} dag(ar). " +
                            "Du kan skapa kursen.", true);
                    }
                }
                catch (Exception ex)
                {
                    if (currentVersion != availabilityVersion) return;
                    ShowAvailability("Tillgängligheten kunde inte kontrolleras",
                        "Försök igen genom att ändra ett val. Detaljer: " + ex.Message, false, true);
                }
            }

            lesson.SelectionChanged += async (_, __) => await CheckInstructorAvailabilityAsync();
            instr.SelectionChanged += async (_, __) => await CheckInstructorAvailabilityAsync();
            period.SelectionChanged += async (_, __) => await CheckInstructorAvailabilityAsync();
            date.SelectedDateChanged += async (_, __) =>
            {
                if (!adjustingCourseDate) await CheckInstructorAvailabilityAsync();
            };
            start.SelectionChanged += async (_, __) => await CheckInstructorAvailabilityAsync();
            await CheckInstructorAvailabilityAsync();

            if (lessons.Count == 0 || instructors.Count == 0) panel.Children.Add(Text("Registrera först minst en kurstyp och skidlärare under Skidlärare & kurstyper.", 12, false, Brushes.Firebrick));
        }
        private async Task ShowCourseBookingAsync(int courseId, int? preselectedCustomerId = null)
        {
            activeSection = "Kurser & bokning";
            Clear("Boka deltagare", "Fyra enkla steg: kurs, kund, deltagare och bekräftelse. Ett pris gäller hela kursen.");
            // Kursen och priset hämtas via servicen (vyn känner inte till databasen).
            var dataService = new SkiSchoolDataService();
            var course = await dataService.GetCourseAsync(courseId);
            decimal price = await dataService.GetCoursePriceAsync(
                course.SkiLesson?.Level ?? "", course.BookingPeriod, course.StartDate);
            int capacity = CourseCapacity(course);
            int occupied = course.Enrollments.Count(e => e.Status != "Avbokad");

            var summary = Card();
            var summaryTop = new DockPanel { LastChildFill = true };
            var slots = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(233, 248, 239)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 7, 12, 7),
                Child = Text($"{Math.Max(0, capacity - occupied)} av {capacity} platser lediga", 12, true,
                    new SolidColorBrush(Color.FromRgb(25, 126, 75)))
            };
            DockPanel.SetDock(slots, Dock.Right); summaryTop.Children.Add(slots);

            summary.Children.Add(summaryTop);
            summary.Children.Add(new TextBlock
            {
                Text = course.SkiLesson?.Name ?? "Skidskolekurs",
                FontWeight = FontWeights.Bold,
                FontSize = 21,
                Foreground = navy,
                Margin = new Thickness(0, 9, 0, 7)
            });
            var courseFacts = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            void CourseFact(string value)
            {
                courseFacts.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(245, 248, 252)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 8, 8),
                    Child = Text(value, 12, false, navy)
                });
            }
            CourseFact($"▦  {PeriodName(course.BookingPeriod)}  ·  {course.StartDate:dd MMM yyyy}–{course.EndDate:dd MMM yyyy}");
            var firstLesson = course.Sessions.OrderBy(x => x.StartDateTime).FirstOrDefault();
            if (firstLesson != null)
            {
                CourseFact($"◷  {firstLesson.StartDateTime:HH:mm}–{firstLesson.EndDateTime:HH:mm}");
                CourseFact($"♙  {firstLesson.Instructor?.FirstName} {firstLesson.Instructor?.LastName}");
            }
            summary.Children.Add(courseFacts);
            summary.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(237, 244, 251)),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Child = Text($"Kurspris  {price:N0} kr / deltagare  ·  Gäller hela kursen", 14, true, navy)
            });
            string? unavailableReason = CourseBookingBlockReason(course, occupied, capacity);
            if (unavailableReason != null)
            {
                var full = Card();
                full.Children.Add(Text(unavailableReason, 14, true, Brushes.Firebrick));
                AddButton(full, "← Tillbaka till kurser", async () => await ShowCoursesAsync());
                return;
            }

            var customers = await new SkiSchoolDataService().GetCustomersAsync();
            var details = Card();

            details.Children.Add(Text("Hitta kunden snabbt eller skapa en ny kund här.", 15, true, navy));
            details.Children.Add(Text("Sök på namn, telefon eller kundnummer. Välj rätt person i listan.", 12, false, muted));
            details.Children.Add(Label("Sök på namn, telefon eller kundnummer"));
            // Sökfältet skapas EN gång i sin egen behållare, utan omparentning.
            var searchFrame = new Grid
            {
                Width = 440,
                Height = 44,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent
            };
            var searchBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10)
            };
            searchFrame.Children.Add(searchBorder);
            var search = new TextBox
            {
                Height = 40,
                Margin = new Thickness(36, 2, 38, 2),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = inputText,
                FontSize = 13,
                CaretBrush = inputText,
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Sök kund med namn, telefon eller kundnummer."
            };
            searchFrame.Children.Add(search);
            var searchIcon = Glyph("\uE721", 16, muted);
            searchIcon.IsHitTestVisible = false;
            searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
            searchIcon.Margin = new Thickness(13, 0, 0, 0);
            searchFrame.Children.Add(searchIcon);
            var clearSearch = new Button
            {
                Content = "✕",
                Height = 28,
                Width = 28,
                FontSize = 12,
                Foreground = muted,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Rensa och välj en annan kund",
                Visibility = Visibility.Collapsed,
                Template = RoundedButtonTemplate(7)
            };
            searchFrame.Children.Add(clearSearch);
            search.GotKeyboardFocus += (_, __) => searchBorder.BorderBrush =
                new SolidColorBrush(Color.FromRgb(45, 127, 212));
            search.LostKeyboardFocus += (_, __) => searchBorder.BorderBrush = inputBorder;
            details.Children.Add(searchFrame);

            // Osynlig databehållare: boknings- och betalningskoppling använder fortfarande CustomerId.
            var customer = new ComboBox();
            var selectedCustomer = new TextBlock
            {
                Text = "",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(24, 117, 73)),
                Margin = new Thickness(0, 5, 0, 7),
                Visibility = Visibility.Collapsed
            };
            details.Children.Add(selectedCustomer);

            var customerMatches = new StackPanel();
            var matchesBox = new Border
            {
                Width = 440,
                Background = Brushes.White,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(4),
                Child = new ScrollViewer
                {
                    MaxHeight = 185,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = customerMatches
                }
            };
            // Popup öppnas under sökfältet utan att flytta övriga formulärfält.
            var matchesPopup = new Popup
            {
                PlacementTarget = search,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 4,
                AllowsTransparency = true,
                StaysOpen = true,
                PopupAnimation = PopupAnimation.Fade,
                Child = matchesBox
            };
            bool updatingSearchFromSelection = false;
            void SelectCustomer(Customer item)
            {
                customer.Items.Clear();
                var chosen = new ComboBoxItem { Content = $"{item.Name} (#{item.CustomerId})", Tag = item.CustomerId };
                customer.Items.Add(chosen);
                customer.SelectedItem = chosen;
                selectedCustomer.Text = $"✓ Kund vald · #{item.CustomerId}";
                selectedCustomer.Visibility = Visibility.Visible;
                selectedCustomer.Foreground = new SolidColorBrush(Color.FromRgb(24, 117, 73));
                // Visa hela kundnamnet i sökfältet utan att nollställa kundvalet.
                updatingSearchFromSelection = true;
                try
                {
                    search.Text = item.Name;
                    search.CaretIndex = search.Text.Length;
                }
                finally { updatingSearchFromSelection = false; }
                matchesPopup.IsOpen = false;
            }

            void RefreshCustomers()
            {
                customerMatches.Children.Clear();
                string term = search.Text.Trim();
                clearSearch.Visibility = search.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (term.Length < 1 || customer.SelectedItem != null)
                {
                    matchesPopup.IsOpen = false;
                    return;
                }
                var found = customers.Where(c =>
                    c.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(c.Phone) && c.Phone.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                    c.CustomerId.ToString().Contains(term)).Take(5).ToList();

                if (found.Count == 0)
                {
                    customerMatches.Children.Add(new TextBlock
                    {
                        Text = "Ingen kund hittades – registrera en ny kund nedan.",
                        Padding = new Thickness(10),
                        FontSize = 12,
                        Foreground = muted
                    });
                }
                foreach (var item in found)
                {
                    var result = new Button
                    {
                        Content = $"{item.Name}   ·   #{item.CustomerId}" +
                                  (string.IsNullOrWhiteSpace(item.Phone) ? "" : $"   ·   {item.Phone}"),
                        Height = 34,
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                        Padding = new Thickness(11, 0, 8, 0),
                        Margin = new Thickness(0, 1, 0, 1),
                        Background = Brushes.White,
                        Foreground = navy,
                        BorderThickness = new Thickness(0),
                        FontSize = 12,
                        Cursor = Cursors.Hand,
                        Template = RoundedButtonTemplate(6)
                    };
                    result.Click += (_, __) => SelectCustomer(item);
                    customerMatches.Children.Add(result);
                }
                matchesPopup.IsOpen = true;
            }

            var newCustomerButton = new Button
            {
                Content = "+  Registrera ny kund",
                Height = 37,
                Width = 190,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.White,
                Foreground = navy,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(8),
                Margin = new Thickness(0, 4, 0, 8)
            };
            details.Children.Add(newCustomerButton);
            var formHost = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 251, 255)),
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 490
            };
            var form = new StackPanel(); formHost.Child = form;
            form.Children.Add(Text("Ny kund", 15, true, navy));
            form.Children.Add(Text("Sparas i samma kundregister som övriga systemet.", 12, false, muted));
            var newType = Choice(form, "Kundtyp");
            newType.Items.Add("Privatkund"); newType.Items.Add("Företagskund"); newType.SelectedIndex = 0;
            var newName = Input(form, "Namn / företagsnamn");
            var newPhone = Input(form, "Telefon");
            var newEmail = Input(form, "E-post (valfritt)");
            var newOrg = Input(form, "Organisationsnummer (företagskund)");
            var newAddress = Input(form, "Adress (valfritt)");
            void UpdateOrgVisibility() =>
                newOrg.IsEnabled = newType.SelectedIndex == 1;
            newType.SelectionChanged += (_, __) => UpdateOrgVisibility();
            UpdateOrgVisibility();
            var saveRow = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            form.Children.Add(saveRow);
            var saveCustomer = new Button
            {
                Content = "Spara och välj kund",
                Height = 39,
                MinWidth = 170,
                Padding = new Thickness(14, 0, 14, 0),
                Background = navy,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(8),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var cancelCustomer = new Button
            {
                Content = "Avbryt",
                Height = 39,
                Width = 95,
                Background = Brushes.White,
                Foreground = navy,
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(8)
            };
            saveRow.Children.Add(saveCustomer); saveRow.Children.Add(cancelCustomer);
            details.Children.Add(formHost);
            newCustomerButton.Click += (_, __) =>
            {
                formHost.Visibility = formHost.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                matchesPopup.IsOpen = false;
            };
            cancelCustomer.Click += (_, __) => formHost.Visibility = Visibility.Collapsed;
            saveCustomer.Click += async (_, __) =>
            {
                string name = newName.Text.Trim();
                string phone = newPhone.Text.Trim();
                string email = newEmail.Text.Trim();
                string org = newOrg.Text.Trim();
                bool company = newType.SelectedIndex == 1;
                if (name.Length < 2 || string.IsNullOrWhiteSpace(phone) ||
                    (company && string.IsNullOrWhiteSpace(org)) ||
                    (email.Length > 0 && (!email.Contains('@') || !email.Split('@').Last().Contains('.'))))
                {
                    MessageBox.Show("Ange namn och telefon. Företagskund behöver organisationsnummer. Kontrollera e-postadressen.",
                        "Kontrollera uppgifter", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                saveCustomer.IsEnabled = false;
                try
                {
                    // Varning vid möjliga dubbletter (kontrollen görs av servicen).
                    var duplicates = await new RentalLookupService().FindPossibleDuplicateCustomersAsync(phone, email, company, org);
                    if (duplicates.Count > 0)
                    {
                        var names = string.Join(", ", duplicates);
                        if (MessageBox.Show("Möjlig dubblett: " + names +
                            "\n\nVill du ändå registrera en ny kund?", "Möjlig dubblett",
                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    }
                    var added = new Customer
                    {
                        CustomerType = company ? "Företagskund" : "Privatkund",
                        Name = name,
                        Phone = phone,
                        Email = email,
                        Address = newAddress.Text.Trim(),
                        OrganizationNumber = company ? org : null,
                        Discount = 0,
                        CreditLimit = 0,
                        IsApproved = !company,
                        Comment = company ? "Ny företagskund – inväntar godkännande." : ""
                    };
                    await new CustomerService().AddCustomerAsync(added); // sparas via servicen
                    customers.Add(added);
                    SelectCustomer(added);
                    formHost.Visibility = Visibility.Collapsed;
                    MessageBox.Show(company
                        ? "Företagskunden är registrerad och vald. Kredit och rabatt kräver godkännande."
                        : "Kunden är registrerad och vald. Fortsätt bokningen.",
                        "Kund sparad", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Kunden kunde inte sparas: " + ex.Message,
                        "Skidskola", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally { saveCustomer.IsEnabled = true; }
            };
            details.Children.Add(Text("Betalning och boendekoppling", 16, true, navy));
            details.Children.Add(Text("Välj boende och hur kursavgiften ska hanteras redan vid bokning.", 12, false, muted));
            var booking = Choice(details, "Boendebokning (valfritt)");
            booking.Items.Add(new ComboBoxItem { Content = "Fristående skidskolebokning", Tag = null });
            booking.SelectedIndex = 0;
            var paymentChoice = Choice(details, "Betalningsalternativ");
            paymentChoice.Items.Add(SkiSchoolPaymentService.PayLater);
            paymentChoice.Items.Add(SkiSchoolPaymentService.DirectPayment);
            paymentChoice.SelectedIndex = 0;
            var paymentHelp = Text("Deltagaren bokas och betalningen registreras som obetald.", 12, false, muted);
            paymentHelp.Margin = new Thickness(0, 7, 0, 10);
            details.Children.Add(paymentHelp);
            void RefreshPaymentOptions()
            {
                bool hasRoom = (booking.SelectedItem as ComboBoxItem)?.Tag is int;
                string previous = paymentChoice.SelectedItem as string ?? SkiSchoolPaymentService.PayLater;
                paymentChoice.Items.Clear();
                paymentChoice.Items.Add(SkiSchoolPaymentService.PayLater);
                paymentChoice.Items.Add(SkiSchoolPaymentService.DirectPayment);
                if (hasRoom) paymentChoice.Items.Add(SkiSchoolPaymentService.ChargeToRoom);
                paymentChoice.SelectedItem = previous == SkiSchoolPaymentService.ChargeToRoom && !hasRoom
                    ? SkiSchoolPaymentService.PayLater : previous;
            }
            booking.SelectionChanged += (_, __) => RefreshPaymentOptions();
            paymentChoice.SelectionChanged += (_, __) =>
            {
                string chosen = paymentChoice.SelectedItem as string ?? SkiSchoolPaymentService.PayLater;
                paymentHelp.Text = chosen == SkiSchoolPaymentService.ChargeToRoom
                    ? $"Kursavgiften på {price:N0} kr läggs som obetald kostnad på vald boendebokning och visas direkt i Reception."
                    : chosen == SkiSchoolPaymentService.DirectPayment
                        ? $"Bekräfta endast om {price:N0} kr redan har betalats till personalen. Ingen korttransaktion görs i systemet."
                        : "Deltagaren bokas med obetald kursavgift. Betalning kan registreras senare.";
            };
            customer.SelectionChanged += async (_, __) =>
            {
                booking.Items.Clear();
                booking.Items.Add(new ComboBoxItem { Content = "Fristående skidskolebokning", Tag = null });
                booking.SelectedIndex = 0;
                if (customer.SelectedItem is not ComboBoxItem selected) return;
                int customerId = (int)selected.Tag;
                // Kundens boendebokningar hämtas via servicen.
                foreach (var b in await new SkiSchoolDataService().GetCustomerBookingsAsync(customerId))
                    booking.Items.Add(new ComboBoxItem { Content = $"Boendebokning {b.BookingNumber} · {b.CheckInDate:yyyy-MM-dd}–{b.CheckOutDate:yyyy-MM-dd}", Tag = b.BookingId });
            };
            clearSearch.Click += (_, __) =>
            {
                matchesPopup.IsOpen = false;
                search.Clear();
                search.Focus();
            };
            search.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { matchesPopup.IsOpen = false; e.Handled = true; }
                if (e.Key == Key.Down && matchesPopup.IsOpen && customerMatches.Children.Count > 0 &&
                    customerMatches.Children[0] is Button firstResult)
                { firstResult.Focus(); e.Handled = true; }
            };
            search.TextChanged += (_, __) =>
            {
                if (updatingSearchFromSelection) return;
                customer.SelectedItem = null;
                customer.Items.Clear();
                selectedCustomer.Foreground = muted;
                selectedCustomer.Text = "";
                selectedCustomer.Visibility = Visibility.Collapsed;
                RefreshCustomers();
            };
            RefreshCustomers();
            details.Children.Add(Text("En boendekoppling debiterar inte automatiskt rummet. Välj På rummet ovan för att lägga kostnaden på boendebokningen.", 12, false, muted));

            details.Unloaded += (_, __) => matchesPopup.IsOpen = false;

            var participantCard = Card();

            participantCard.Children.Add(Text("Vem ska delta i kursen?", 17, true, navy));
            participantCard.Children.Add(Text("Ange deltagarens uppgifter nedan.", 12, false, muted));
            var participantFields = new StackPanel();
            participantCard.Children.Add(participantFields);
            var participant = Input(participantFields, "Deltagarens fullständiga namn");
            var age = Input(participantFields, "Ålder (valfritt)");
            // Behåll de befintliga fungerande rundade fälten, men placera dem bredvid varandra.
            var participantGrid = new Grid { Margin = new Thickness(0, 3, 0, 7) };
            participantGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(440) });
            participantGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            participantGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            participantGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var participantLeft = new StackPanel();
            var participantRight = new StackPanel();
            // Flytta endast hela fältpar (etikett + ram); varje WPF-kontroll har fortfarande en förälder.
            while (participantFields.Children.Count > 0)
            {
                UIElement element = participantFields.Children[0];
                participantFields.Children.RemoveAt(0);
                if (participantLeft.Children.Count < 2) participantLeft.Children.Add(element);
                else participantRight.Children.Add(element);
            }
            foreach (var fieldBorder in participantLeft.Children.OfType<Border>())
                fieldBorder.Width = 440;
            foreach (var fieldBorder in participantRight.Children.OfType<Border>())
                fieldBorder.Width = 180;
            Grid.SetColumn(participantLeft, 0); Grid.SetColumn(participantRight, 2);
            participantGrid.Children.Add(participantLeft); participantGrid.Children.Add(participantRight);
            participantCard.Children.Remove(participantFields);
            participantCard.Children.Add(participantGrid);
            participantCard.Children.Add(Text("Kunden kan boka åt en annan person, till exempel sitt barn.", 12, false, muted));

            var confirm = Card();

            confirm.Children.Add(Text("Kontrollera uppgifterna innan bokningen sparas.", 16, true, navy));
            var review = new Grid { Margin = new Thickness(0, 14, 0, 10) };
            review.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
            review.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            void ReviewLine(string caption, string value, int position)
            {
                review.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var k = Text(caption, 12, false, muted); k.Margin = new Thickness(0, 0, 0, 9);
                var v = Text(value, 12, true, navy); v.Margin = new Thickness(0, 0, 0, 9);
                Grid.SetRow(k, position); Grid.SetRow(v, position); Grid.SetColumn(v, 1);
                review.Children.Add(k); review.Children.Add(v);
            }
            ReviewLine("Kurs", course.SkiLesson?.Name ?? "Skidskolekurs", 0);
            ReviewLine("Datum", $"{course.StartDate:dd MMM yyyy}–{course.EndDate:dd MMM yyyy}", 1);
            var customerReview = Text("Ingen kund vald", 12, true, navy);
            var participantReview = Text("Ej angiven", 12, true, navy);
            review.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            review.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var customerLabel = Text("Kund", 12, false, muted); customerLabel.Margin = new Thickness(0, 0, 0, 9);
            var participantLabel = Text("Deltagare", 12, false, muted); participantLabel.Margin = new Thickness(0, 0, 0, 9);
            customerReview.Margin = new Thickness(0, 0, 0, 9);
            participantReview.Margin = new Thickness(0, 0, 0, 9);
            Grid.SetRow(customerLabel, 2); Grid.SetRow(customerReview, 2); Grid.SetColumn(customerReview, 1);
            Grid.SetRow(participantLabel, 3); Grid.SetRow(participantReview, 3); Grid.SetColumn(participantReview, 1);
            review.Children.Add(customerLabel); review.Children.Add(customerReview);
            review.Children.Add(participantLabel); review.Children.Add(participantReview);
            customer.SelectionChanged += (_, __) =>
            {
                if (customer.SelectedItem is ComboBoxItem ci && ci.Tag is int id)
                    customerReview.Text = customers.FirstOrDefault(c => c.CustomerId == id)?.Name ?? "Ingen kund vald";
                else customerReview.Text = "Ingen kund vald";
            };
            participant.TextChanged += (_, __) => participantReview.Text =
                string.IsNullOrWhiteSpace(participant.Text) ? "Ej angiven" : participant.Text.Trim();
            // När personalen vill boka fler på samma kurs återväljs kunden efter att
            // alla SelectionChanged-händelser har kopplats. En ny deltagare anges separat.
            if (preselectedCustomerId.HasValue)
            {
                var previousCustomer = customers.FirstOrDefault(c => c.CustomerId == preselectedCustomerId.Value);
                if (previousCustomer != null) SelectCustomer(previousCustomer);
            }
            confirm.Children.Add(review);
            var totalRow = new DockPanel { LastChildFill = true };
            var totalValue = Text($"{price:N0} kr", 23, true, navy);
            DockPanel.SetDock(totalValue, Dock.Right); totalRow.Children.Add(totalValue);
            totalRow.Children.Add(Text("TOTALT ATT REGISTRERA", 12, true, blue));
            confirm.Children.Add(new Border
            {
                Child = totalRow,
                Background = new SolidColorBrush(Color.FromRgb(234, 243, 252)),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(17, 14, 17, 14)
            });
            confirm.Children.Add(new TextBlock
            {
                Text = "Priset sparas på kursbokningen. Betalning och eventuell återbetalning hanteras separat.",
                FontSize = 12,
                Foreground = muted,
                Margin = new Thickness(0, 11, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            var controls = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            confirm.Children.Add(controls);
            AddButton(controls, "← Tillbaka", async () => await ShowCoursesAsync());
            AddButton(controls, "Bekräfta kursbokning →", async () =>
            {
                if (customer.SelectedItem is not ComboBoxItem selected || string.IsNullOrWhiteSpace(participant.Text))
                    throw new InvalidOperationException("Välj en kund och ange deltagarens namn.");
                int? years = null;
                if (!string.IsNullOrWhiteSpace(age.Text))
                {
                    if (!int.TryParse(age.Text, out int a) || a < 0 || a > 120)
                        throw new InvalidOperationException("Ange en giltig ålder.");
                    years = a;
                }
                int? bookingId = (booking.SelectedItem as ComboBoxItem)?.Tag as int?;
                string chosenPayment = paymentChoice.SelectedItem as string ?? SkiSchoolPaymentService.PayLater;
                if (chosenPayment == SkiSchoolPaymentService.ChargeToRoom && !bookingId.HasValue)
                    throw new InvalidOperationException("Välj en boendebokning för På rummet.");
                string customerName = customers.First(c => c.CustomerId == (int)selected.Tag).Name;
                string relation = bookingId.HasValue ? "Kopplad till boendebokning" : "Fristående";
                string confirmation = $"Kurs: {course.SkiLesson?.Name}\nDatum: {course.StartDate:yyyy-MM-dd}–{course.EndDate:yyyy-MM-dd}\n" +
                    $"Kund: {customerName}\nDeltagare: {participant.Text.Trim()}\n{relation}\n\n" +
                    $"Pris för hela kursen: {price:N0} kr\nBetalningsalternativ: {chosenPayment}\n\n" +
                    (chosenPayment == SkiSchoolPaymentService.ChargeToRoom
                        ? "Kostnaden läggs på boendebokningen och visas direkt i Reception.\n\n"
                        : chosenPayment == SkiSchoolPaymentService.DirectPayment
                            ? "Du bekräftar att betalningen redan har tagits emot.\n\n" : "") +
                    "Bekräfta bokningen?";
                if (MessageBox.Show(confirmation, "Bekräfta skidskolebokning",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                // Ny kontroll efter bekräftelsen: kursen kan ha hunnit starta eller fyllas.
                // Bokningsservicen gör fortfarande den slutliga kontrollen vid sparandet.
                var freshCourse = await new SkiSchoolDataService().GetCourseAsync(courseId);
                string? freshReason = CourseBookingBlockReason(freshCourse,
                    freshCourse.Enrollments.Count(x => x.Status != "Avbokad"), CourseCapacity(freshCourse));
                if (freshReason != null)
                {
                    notice.Text = freshReason;
                    MessageBox.Show(freshReason, "Bokning inte möjlig",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                // Bokningen sparas av servicen, som gör den slutliga kontrollen.
                int enrollmentId = await new SkiSchoolDataService().BookCourseAsync(courseId, (int)selected.Tag,
                    participant.Text, years, bookingId, chosenPayment);
                await ShowCourseBookingSuccessAsync(courseId, (int)selected.Tag,
                    enrollmentId, participant.Text.Trim(), price);
            });
        }
        // Efter sparad bokning kan personalen lägga till nästa deltagare utan att söka upp kursen igen.
        private async Task ShowCourseBookingSuccessAsync(int courseId, int customerId,
            int enrollmentId, string participantName, decimal coursePrice)
        {
            activeSection = "Kurser & bokning";
            Clear("Bokningen är sparad", "Välj om du vill lägga till fler deltagare eller visa kursens deltagarlista.");
            // Hämtar kursen via servicen (vyn känner inte till databasen).
            var course = await new SkiSchoolDataService().GetCourseAsync(courseId);
            int capacity = CourseCapacity(course);
            int occupied = course.Enrollments.Count(x => x.Status != "Avbokad");
            int remaining = Math.Max(0, capacity - occupied);

            var panel = Card();
            var heading = new StackPanel { Orientation = Orientation.Horizontal };
            heading.Children.Add(Text("✓", 27, true, new SolidColorBrush(Color.FromRgb(28, 137, 80))));
            var headingText = new StackPanel { Margin = new Thickness(13, 0, 0, 0) };
            headingText.Children.Add(Text("Deltagaren är bokad!", 21, true, navy));
            headingText.Children.Add(Text($"Bokning #{enrollmentId} har sparats i systemet.", 13, false, muted));
            heading.Children.Add(headingText);
            panel.Children.Add(heading);
            panel.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(245, 249, 253)),
                BorderBrush = inputBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 18, 0, 5),
                Child = new StackPanel
                {
                    Children =
                    {
                        Text($"Kurs: {course.SkiLesson?.Name ?? "Skidskolekurs"}", 15, true, navy),
                        Text($"Deltagare: {participantName}", 13, false, inputText),
                        Text($"Kurspris: {coursePrice:N0} kr per person", 13, false, inputText),
                        Text($"Platser kvar: {remaining} av {capacity}", 13, true,
                            new SolidColorBrush(Color.FromRgb(28, 125, 75))),
                        Text("Betalningsalternativet registrerades tillsammans med bokningen.", 12, false, muted)
                    }
                }
            });
            var row = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
            panel.Children.Add(row);
            if (CourseBookingBlockReason(course, occupied, capacity) == null)
                AddButton(row, "+ Boka ytterligare deltagare på samma kurs", async () =>
                    await ShowCourseBookingAsync(courseId, customerId));
            else
                panel.Children.Add(Text("Kursen kan inte ta emot fler deltagare just nu.", 12, false, muted));
            AddButton(row, "Visa deltagarlistan", async () => await ShowCourseEnrollmentsAsync(courseId));
            AddButton(row, "Tillbaka till alla kurser", async () => await ShowCoursesAsync());
        }

        // Professionell deltagaröversikt: tabell med en separat detaljpanel.
        // Betalningar och avbokningar använder befintliga serviceanrop.
        private async Task ShowCourseEnrollmentsAsync(int? selectedCourseId = null)
        {
            activeSection = "Deltagare";
            Clear("Deltagare – kursbokningar", "Översikt över deltagare, bokningar och betalningar.");
            // Hämtar kurserna via servicen (vyn känner inte till databasen).
            var courses = await new SkiSchoolDataService().GetCoursesForParticipantListAsync();
            var panel = Card();
            panel.Children.Add(Text("Deltagaröversikt", 19, true, navy));
            panel.Children.Add(Text("Välj kurs och klicka på en deltagare för att se detaljer eller hantera betalning.", 12, false, muted));
            var choice = Choice(panel, "Kurs");
            foreach (var course in courses)
                choice.Items.Add(new ComboBoxItem
                {
                    Content = $"{course.SkiLesson?.Name} · {course.StartDate:yyyy-MM-dd}–{course.EndDate:yyyy-MM-dd}",
                    Tag = course.SkiSchoolCourseId
                });
            var listing = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
            panel.Children.Add(listing);

            Button ButtonStyle(string caption, bool primary = false)
                => new Button
                {
                    Content = caption,
                    MinWidth = 104,
                    Height = 36,
                    Padding = new Thickness(16, 0, 16, 0),
                    Background = primary ? navy : Brushes.White,
                    Foreground = primary ? Brushes.White : navy,
                    BorderBrush = inputBorder,
                    BorderThickness = new Thickness(1),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand,
                    Template = RoundedButtonTemplate(8),
                    Margin = new Thickness(0, 0, 9, 0)
                };
            Border Badge(string value)
            {
                Brush background = value == "Betald" ? new SolidColorBrush(Color.FromRgb(226, 246, 234))
                    : value == "Obetald" ? new SolidColorBrush(Color.FromRgb(255, 242, 223))
                    : new SolidColorBrush(Color.FromRgb(234, 242, 250));
                Brush foreground = value == "Betald" ? new SolidColorBrush(Color.FromRgb(24, 112, 70))
                    : value == "Obetald" ? new SolidColorBrush(Color.FromRgb(146, 89, 25)) : navy;
                return new Border
                {
                    Background = background,
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 5, 9, 5),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Child = Text(value, 11, true, foreground)
                };
            }
            Border Statistic(string caption, string value)
            {
                var inside = new StackPanel();
                inside.Children.Add(Text(caption, 11, false, muted));
                inside.Children.Add(new TextBlock
                {
                    Text = value,
                    FontSize = 23,
                    FontWeight = FontWeights.Bold,
                    Foreground = navy,
                    Margin = new Thickness(0, 5, 0, 0)
                });
                return new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(244, 248, 252)),
                    BorderBrush = inputBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(15, 12, 15, 12),
                    Margin = new Thickness(0, 0, 12, 0),
                    Child = inside
                };
            }
            choice.SelectionChanged += async (_, __) =>
            {
                listing.Children.Clear();
                if (choice.SelectedItem is not ComboBoxItem selectedCourse) return;
                int courseId = (int)selectedCourse.Tag;
                try
                {
                    // Hämtar anmälningar, betalningar och återbetalningar via servicen.
                    var enrollmentData = await new SkiSchoolDataService().GetCourseEnrollmentDataAsync(courseId);
                    var enrollments = enrollmentData.Enrollments;
                    var payments = enrollmentData.Payments;
                    var refunds = enrollmentData.Refunds;
                    var roomBookingNumbers = enrollmentData.RoomBookingNumbers;
                    var paymentService = new SkiSchoolPaymentService();
                    decimal Paid(SkiSchoolEnrollment e) => payments
                        .Where(p => p.SkiSchoolEnrollmentId == e.SkiSchoolEnrollmentId && p.Status == "Betald")
                        .Sum(p => p.Amount);
                    string PaymentStatus(SkiSchoolEnrollment e) => e.Status == "Avbokad" ? "Avbokad"
                        : e.CoursePrice <= Paid(e) ? "Betald" : Paid(e) > 0 ? "Delbetald" : "Obetald";
                    var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 21) };
                    metrics.Children.Add(Statistic("Bokade deltagare", enrollments.Count(e => e.Status == "Bokad").ToString()));
                    metrics.Children.Add(Statistic("Betalda", enrollments.Count(e => e.Status == "Bokad" && PaymentStatus(e) == "Betald").ToString()));
                    metrics.Children.Add(Statistic("Obetalda", enrollments.Count(e => e.Status == "Bokad" && PaymentStatus(e) != "Betald").ToString()));
                    listing.Children.Add(metrics);

                    var table = new StackPanel();
                    listing.Children.Add(new Border
                    {
                        Child = table,
                        Background = Brushes.White,
                        BorderBrush = stroke,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(11),
                        ClipToBounds = true
                    });
                    Grid NewRow()
                    {
                        var grid = new Grid { MinHeight = 53 };
                        foreach (double width in new[] { 2.2, 1.1, 1.0, 1.0, 0.9 })
                            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
                        return grid;
                    }
                    void Cell(Grid row, int column, UIElement element)
                    {
                        var frame = new Border
                        {
                            Padding = new Thickness(12, 11, 6, 11),
                            VerticalAlignment = VerticalAlignment.Center,
                            Child = element
                        };
                        Grid.SetColumn(frame, column); row.Children.Add(frame);
                    }
                    var header = NewRow(); header.Background = new SolidColorBrush(Color.FromRgb(241, 246, 251));
                    string[] columns = { "DELTAGARE / KUND", "KURSPRIS", "BETALNING", "KVAR", "DETALJER" };
                    for (int i = 0; i < columns.Length; i++) Cell(header, i, Text(columns[i], 10, true, muted));
                    table.Children.Add(header);
                    // Deltagardetaljer navigeras till en separat sida.
                    var detailHost = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };
                    listing.Children.Add(detailHost);

                    void ShowDetails(SkiSchoolEnrollment enrollment, Border rowFrame)
                    {
                        // Egen detaljsida i samma WPF-fönster – inte under tabellen.
                        // Ta loss värden innan Clear() så WPF inte får dubbla föräldrar.
                        listing.Children.Remove(detailHost);
                        activeSection = "Deltagare";
                        Clear("Deltagaruppgifter", "Skidskola / Deltagare / Detaljer och betalning");
                        // Enkel tillbaka-länk i samma stil som övriga SkiCenter-vyer.
                        var backLink = new Button
                        {
                            Content = "← Tillbaka till deltagarlistan",
                            Foreground = new SolidColorBrush(Color.FromRgb(38, 115, 195)),
                            Background = Brushes.Transparent,
                            BorderThickness = new Thickness(0),
                            FontSize = 13,
                            FontWeight = FontWeights.Medium,
                            Padding = new Thickness(0),
                            Margin = new Thickness(0, 4, 0, 19),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Cursor = Cursors.Hand,
                            Template = RoundedButtonTemplate(0)
                        };
                        backLink.Click += async (_, __) => await ShowCourseEnrollmentsAsync(courseId);
                        content.Children.Add(backLink);
                        content.Children.Add(detailHost);
                        detailHost.Children.Clear();
                        var participantPayments = payments
                            .Where(p => p.SkiSchoolEnrollmentId == enrollment.SkiSchoolEnrollmentId).ToList();
                        decimal paid = Paid(enrollment);
                        decimal remaining = Math.Max(0m, enrollment.CoursePrice - paid);
                        var body = new StackPanel();
                        detailHost.Children.Add(new Border
                        {
                            Child = body,
                            BorderBrush = inputBorder,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(12),
                            Background = new SolidColorBrush(Color.FromRgb(248, 251, 255)),
                            Padding = new Thickness(19)
                        });
                        var detailHeading = new DockPanel { LastChildFill = true };
                        var nameAndCustomer = new StackPanel();
                        nameAndCustomer.Children.Add(Text(enrollment.ParticipantName, 19, true, navy));
                        nameAndCustomer.Children.Add(Text($"Kund: {enrollment.Customer?.Name}  ·  Kursbokning #{enrollment.SkiSchoolEnrollmentId}", 12, false, muted));
                        detailHeading.Children.Add(nameAndCustomer);
                        body.Children.Add(detailHeading);
                        var summary = new WrapPanel { Margin = new Thickness(0, 15, 0, 14) };
                        summary.Children.Add(Statistic("Kurspris", $"{enrollment.CoursePrice:N0} kr"));
                        summary.Children.Add(Statistic("Betalt", $"{paid:N0} kr"));
                        summary.Children.Add(Statistic("Kvar att betala", $"{remaining:N0} kr"));
                        body.Children.Add(summary);
                        var state = new WrapPanel { Margin = new Thickness(0, 0, 0, 15) };
                        state.Children.Add(Badge(PaymentStatus(enrollment)));
                        var bookingBadge = Badge(enrollment.Status);
                        bookingBadge.Margin = new Thickness(9, 0, 0, 0);
                        state.Children.Add(bookingBadge);
                        body.Children.Add(state);

                        // Visa separat var kostnaden debiterades och hur pengarna mottogs.
                        // BookingId på deltagaren är en koppling, inte automatiskt en rumsdebitering.
                        var roomCharge = participantPayments.FirstOrDefault(p =>
                            (p.Comment ?? "").Contains("Debiteringssätt: På rummet", StringComparison.OrdinalIgnoreCase) ||
                            (p.BookingId.HasValue && p.SkiSchoolEnrollmentId.HasValue) ||
                            p.PaymentMethod == SkiSchoolPaymentService.ChargeToRoom);
                        if (roomCharge != null && roomCharge.BookingId.HasValue)
                        {
                            string roomNo = roomBookingNumbers.TryGetValue(roomCharge.BookingId.Value, out var foundNumber)
                                ? foundNumber : $"#{roomCharge.BookingId.Value}";
                            var roomNotice = new StackPanel { Margin = new Thickness(0, 0, 0, 13) };
                            roomNotice.Children.Add(Text("Debitering på boende", 13, true, navy));
                            roomNotice.Children.Add(Text($"{roomCharge.Amount:N0} kr har lagts på boendebokning {roomNo}.", 12, false, muted));
                            roomNotice.Children.Add(Text(roomCharge.Status == "Betald" ?
                                "Kostnaden är markerad som betald." : "Kostnaden är ännu obetald.", 12, false, muted));
                            body.Children.Add(new Border
                            {
                                Child = roomNotice,
                                Background = new SolidColorBrush(Color.FromRgb(237, 244, 251)),
                                BorderBrush = inputBorder,
                                BorderThickness = new Thickness(1),
                                CornerRadius = new CornerRadius(9),
                                Padding = new Thickness(13, 10, 13, 1),
                                Margin = new Thickness(0, 0, 0, 12)
                            });
                        }
                        if (participantPayments.Count > 0)
                        {
                            body.Children.Add(Text("Betalningshistorik", 13, true, navy));
                            foreach (var payment in participantPayments)
                            {
                                bool wasRoom = payment.BookingId.HasValue ||
                                    payment.PaymentMethod == SkiSchoolPaymentService.ChargeToRoom ||
                                    (payment.Comment ?? "").Contains("Debiteringssätt: På rummet", StringComparison.OrdinalIgnoreCase);
                                string origin = wasRoom ? "Debitering: På rummet" :
                                    (payment.Comment ?? "").Contains("Debiteringssätt: Betala senare", StringComparison.OrdinalIgnoreCase) ||
                                    payment.PaymentMethod == SkiSchoolPaymentService.PayLater ?
                                    "Debitering: Betala senare" : "Direktbetalning";
                                string receipt = payment.Status == "Betald" &&
                                    (payment.PaymentMethod == "Kort" || payment.PaymentMethod == "Kontant")
                                    ? $"  ·  Betald via {payment.PaymentMethod}" : "";
                                var history = Text($"#{payment.PaymentId}  ·  {origin}  ·  {payment.Amount:N0} kr  ·  {payment.Status}" + receipt +
                                    (payment.PaymentDate.HasValue ? $"  ·  {payment.PaymentDate:yyyy-MM-dd}" : ""), 12, false, muted);
                                history.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(history);
                            }
                        }
                        if (enrollment.Status == "Bokad" && participantPayments.Count == 0)
                        {
                            body.Children.Add(Text("Registrera betalning", 14, true, navy));
                            var modeChoice = Choice(body, "Betalningsalternativ");
                            modeChoice.Items.Add("Betala senare");
                            modeChoice.Items.Add("Direktbetalning (redan mottagen)");
                            if (enrollment.BookingId.HasValue) modeChoice.Items.Add("På rummet");
                            modeChoice.SelectedIndex = 0;
                            body.Children.Add(Text("Välj direktbetalning endast när betalningen verkligen har mottagits.", 11, false, muted));
                            var save = ButtonStyle("Spara betalningshantering", true);
                            save.Margin = new Thickness(0, 14, 0, 0);
                            save.HorizontalAlignment = HorizontalAlignment.Left;
                            body.Children.Add(save);
                            save.Click += async (_, __) =>
                            {
                                try
                                {
                                    string option = modeChoice.SelectedItem?.ToString() ?? "";
                                    string mode = option.StartsWith("Direktbetalning", StringComparison.Ordinal)
                                        ? SkiSchoolPaymentService.DirectPayment
                                        : option == "På rummet" ? SkiSchoolPaymentService.ChargeToRoom
                                        : SkiSchoolPaymentService.PayLater;
                                    string question = mode == SkiSchoolPaymentService.DirectPayment
                                        ? $"Bekräftar du att {enrollment.CoursePrice:N0} kr redan har betalats i kassan för {enrollment.ParticipantName}?"
                                        : mode == SkiSchoolPaymentService.ChargeToRoom
                                            ? $"Lägga {enrollment.CoursePrice:N0} kr på boendebokningen för {enrollment.ParticipantName}?"
                                            : $"Registrera {enrollment.CoursePrice:N0} kr som obetald kursavgift för {enrollment.ParticipantName}?";
                                    if (MessageBox.Show(question, "Bekräfta betalningshantering", MessageBoxButton.YesNo,
                                        MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                                    save.IsEnabled = false;
                                    await paymentService.RegisterChargeAsync(enrollment.SkiSchoolEnrollmentId, mode);
                                    await ShowCourseEnrollmentsAsync(courseId);
                                }
                                catch (Exception ex) { save.IsEnabled = true; Error(ex); MessageBox.Show(ex.Message, "Skidskola"); }
                            };
                        }
                        else if (enrollment.Status == "Bokad")
                        {
                            var unpaid = participantPayments.SingleOrDefault(p => p.Status == "Obetald");
                            if (unpaid != null && participantPayments.Count == 1)
                            {
                                var method = Choice(body, "Betalningsmetod");
                                method.Items.Add("Kort"); method.Items.Add("Kontant"); method.SelectedIndex = 0;
                                body.Children.Add(Text("Bekräfta endast när kunden faktiskt har betalat. Ingen korttransaktion görs i programmet.", 11, false, muted));
                                var pay = ButtonStyle("Bekräfta betalning", true);
                                pay.Margin = new Thickness(0, 14, 0, 0); pay.HorizontalAlignment = HorizontalAlignment.Left;
                                body.Children.Add(pay);
                                pay.Click += async (_, __) =>
                                {
                                    try
                                    {
                                        if (MessageBox.Show($"Bekräftar du att {unpaid.Amount:N0} kr har tagits emot för {enrollment.ParticipantName}?",
                                            "Bekräfta mottagen betalning", MessageBoxButton.YesNo,
                                            MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                                        pay.IsEnabled = false;
                                        await paymentService.MarkPaidAsync(unpaid.PaymentId, method.SelectedItem?.ToString() ?? "Kort");
                                        await ShowCourseEnrollmentsAsync(courseId);
                                    }
                                    catch (Exception ex) { pay.IsEnabled = true; Error(ex); MessageBox.Show(ex.Message, "Skidskola"); }
                                };
                            }
                        }
                        if (enrollment.Status == "Bokad")
                        {
                            var cancel = ButtonStyle("Avboka deltagare");
                            cancel.Margin = new Thickness(0, 18, 0, 0);
                            cancel.HorizontalAlignment = HorizontalAlignment.Left;
                            body.Children.Add(cancel);
                            cancel.Click += async (_, __) =>
                            {
                                try
                                {
                                    if (MessageBox.Show("Avboka hela kursbokningen för " + enrollment.ParticipantName +
                                        "? Eventuell återbetalning hanteras separat.", "Bekräfta",
                                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                                    // Avbokningen görs av servicen (vyn känner inte till databasen).
                                    await new SkiSchoolDataService().CancelEnrollmentAsync(enrollment.SkiSchoolEnrollmentId);
                                    await ShowCourseEnrollmentsAsync(courseId);
                                }
                                catch (Exception ex) { Error(ex); MessageBox.Show(ex.Message, "Skidskola"); }
                            };
                        }
                        else
                        {
                            body.Children.Add(Text("Deltagaren är avbokad. Återbetalningar registreras manuellt efter att pengarna har återbetalats.", 12, false, muted));

                            // Redovisa återbetalningar som egna händelser. Den ursprungliga
                            // betalningen och dess status ändras aldrig av återbetalningstjänsten.
                            var participantRefunds = refunds
                                .Where(r => r.SkiSchoolEnrollmentId == enrollment.SkiSchoolEnrollmentId).ToList();
                            decimal refundedTotal = participantRefunds.Sum(r => r.Amount);
                            decimal availableTotal = Math.Max(0m, paid - refundedTotal);
                            var refundOverview = new WrapPanel { Margin = new Thickness(0, 15, 0, 14) };
                            refundOverview.Children.Add(Statistic("Återbetalt", $"{refundedTotal:N0} kr"));
                            refundOverview.Children.Add(Statistic("Kvar att återbetala", $"{availableTotal:N0} kr"));
                            body.Children.Add(refundOverview);

                            if (participantRefunds.Count > 0)
                            {
                                body.Children.Add(Text("Återbetalningshistorik", 13, true, navy));
                                foreach (var refund in participantRefunds)
                                {
                                    var history = Text(
                                        $"{refund.RefundedAt:yyyy-MM-dd HH:mm}  ·  {refund.Amount:N2} kr  ·  {refund.RefundMethod}  ·  Betalning #{refund.PaymentId}" +
                                        (string.IsNullOrWhiteSpace(refund.Reference) ? "" : $"  ·  Ref: {refund.Reference}"),
                                        12, false, muted);
                                    history.Margin = new Thickness(0, 6, 0, 0);
                                    body.Children.Add(history);
                                }
                            }

                            var refundablePayments = participantPayments
                                .Where(p => p.Status == "Betald" && p.Amount >
                                    participantRefunds.Where(r => r.PaymentId == p.PaymentId).Sum(r => r.Amount))
                                .ToList();
                            if (refundablePayments.Count > 0)
                            {
                                var refundCard = new StackPanel { Margin = new Thickness(0, 17, 0, 0) };
                                refundCard.Children.Add(Text("Registrera genomförd återbetalning", 15, true, navy));
                                refundCard.Children.Add(Text(
                                    "Registrera bara här när pengarna faktiskt har återbetalats till kunden. Programmet skickar inga pengar.",
                                    12, false, muted));
                                var paymentChoice = Choice(refundCard, "Ursprunglig betalning");
                                foreach (var payment in refundablePayments)
                                {
                                    decimal refunded = participantRefunds.Where(r => r.PaymentId == payment.PaymentId).Sum(r => r.Amount);
                                    paymentChoice.Items.Add(new ComboBoxItem
                                    {
                                        Content = $"Betalning #{payment.PaymentId} · {payment.Amount - refunded:N2} kr kvar att återbetala",
                                        Tag = payment.PaymentId
                                    });
                                }
                                paymentChoice.SelectedIndex = 0;
                                var refundAmount = Input(refundCard, "Återbetalt belopp (kr)");
                                var refundMethod = Choice(refundCard, "Återbetalningsmetod");
                                foreach (string method in new[] { "Kort", "Kontant", "Banköverföring" }) refundMethod.Items.Add(method);
                                refundMethod.SelectedIndex = 0;
                                var reference = Input(refundCard, "Referens (valfritt)");
                                var comment = Input(refundCard, "Kommentar (valfritt)");
                                void RefreshRefundAmount()
                                {
                                    if (paymentChoice.SelectedItem is ComboBoxItem item)
                                    {
                                        int pid = (int)item.Tag;
                                        var chosen = refundablePayments.Single(p => p.PaymentId == pid);
                                        decimal already = participantRefunds.Where(r => r.PaymentId == pid).Sum(r => r.Amount);
                                        refundAmount.Text = (chosen.Amount - already).ToString("0.00");
                                    }
                                }
                                paymentChoice.SelectionChanged += (_, __) => RefreshRefundAmount();
                                RefreshRefundAmount();
                                var saveRefund = ButtonStyle("Registrera återbetalning", true);
                                saveRefund.Margin = new Thickness(0, 15, 0, 0);
                                saveRefund.HorizontalAlignment = HorizontalAlignment.Left;
                                refundCard.Children.Add(saveRefund);
                                body.Children.Add(new Border
                                {
                                    Child = refundCard,
                                    BorderBrush = inputBorder,
                                    BorderThickness = new Thickness(1),
                                    Background = Brushes.White,
                                    CornerRadius = new CornerRadius(10),
                                    Padding = new Thickness(16)
                                });
                                saveRefund.Click += async (_, __) =>
                                {
                                    try
                                    {
                                        if (paymentChoice.SelectedItem is not ComboBoxItem selectedPayment ||
                                            !decimal.TryParse(refundAmount.Text.Trim(), out decimal amount) || amount <= 0)
                                        {
                                            MessageBox.Show("Ange ett giltigt återbetalningsbelopp.", "Skidskola",
                                                MessageBoxButton.OK, MessageBoxImage.Warning);
                                            return;
                                        }
                                        int paymentId = (int)selectedPayment.Tag;
                                        string method = refundMethod.SelectedItem?.ToString() ?? "";
                                        string question = $"Bekräftar du att {amount:N2} kr redan har återbetalats till kunden " +
                                            $"för {enrollment.ParticipantName} via {method}?\n\n" +
                                            "Den här åtgärden registrerar återbetalningen i systemet. Inga pengar skickas.";
                                        if (MessageBox.Show(question, "Bekräfta återbetalning",
                                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                                        saveRefund.IsEnabled = false;
                                        var refundService = new SkiSchoolRefundService();
                                        await refundService.RegisterRefundAsync(enrollment.SkiSchoolEnrollmentId,
                                            paymentId, amount, method, reference.Text, comment.Text);
                                        MessageBox.Show("Återbetalningen är registrerad.", "Skidskola",
                                            MessageBoxButton.OK, MessageBoxImage.Information);
                                        await ShowCourseEnrollmentsAsync(courseId);
                                    }
                                    catch (Exception ex)
                                    {
                                        saveRefund.IsEnabled = true;
                                        Error(ex);
                                        MessageBox.Show(ex.Message, "Återbetalningen kunde inte registreras",
                                            MessageBoxButton.OK, MessageBoxImage.Warning);
                                    }
                                };
                            }
                            else if (paid > 0)
                                body.Children.Add(Text("Inget belopp återstår att återbetala.", 12, true,
                                    new SolidColorBrush(Color.FromRgb(24, 112, 70))));
                        }
                    }

                    foreach (var e in enrollments)
                    {
                        var grid = NewRow();
                        var identity = new StackPanel();
                        identity.Children.Add(Text(e.ParticipantName, 13, true, navy));
                        identity.Children.Add(Text(e.Customer?.Name ?? "–", 11, false, muted));
                        Cell(grid, 0, identity);
                        Cell(grid, 1, Text($"{e.CoursePrice:N0} kr", 12, true, navy));
                        Cell(grid, 2, Badge(PaymentStatus(e)));
                        Cell(grid, 3, Text($"{Math.Max(0m, e.CoursePrice - Paid(e)):N0} kr", 12, false, navy));
                        Cell(grid, 4, Text("Visa  →", 12, true, blue));
                        var rowFrame = new Border
                        {
                            Background = Brushes.White,
                            BorderBrush = stroke,
                            BorderThickness = new Thickness(0, 1, 0, 0),
                            Child = grid
                        };
                        table.Children.Add(rowFrame);
                        var target = e;
                        var targetRow = rowFrame;
                        var selectButton = new Button
                        {
                            Content = rowFrame,
                            Background = Brushes.Transparent,
                            BorderThickness = new Thickness(0),
                            HorizontalContentAlignment = HorizontalAlignment.Stretch,
                            Cursor = Cursors.Hand,
                            Padding = new Thickness(0)
                        };
                        // Flytta raden till knappen – endast en WPF-förälder per element.
                        table.Children.Remove(rowFrame);
                        table.Children.Add(selectButton);
                        selectButton.Click += async (_, __) => ShowDetails(target, targetRow);
                    }
                    if (enrollments.Count == 0) detailHost.Children.Add(Text("Inga deltagare finns på denna kurs.", 12, false, muted));
                }
                catch (Exception ex)
                {
                    Error(ex);
                    MessageBox.Show("Kunde inte läsa deltagare eller betalningar: " + ex.Message,
                        "Skidskola", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };
            if (choice.Items.Count > 0)
                choice.SelectedIndex = Math.Max(0, courses.FindIndex(c => c.SkiSchoolCourseId == selectedCourseId));
        }

    }
}