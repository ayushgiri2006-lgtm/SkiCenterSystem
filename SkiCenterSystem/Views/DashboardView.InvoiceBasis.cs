using SkiCenterSystem.Services;
using Microsoft.Win32;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;

namespace SkiCenterSystem.Views
{
    public partial class DashboardView
    {
        private sealed class BasisLine
        {
            public string Article { get; set; } = "";
            public string Origin { get; set; } = "";
            public int Quantity { get; set; } = 1;
            public decimal Gross { get; set; }
            public decimal Discount { get; set; }
            public decimal? VatRate { get; set; }
            public decimal? SavedVat { get; set; }
            public string? VatClassification { get; set; }
            public decimal? Vat => SavedVat ?? (VatRate.HasValue ? Math.Round(Gross * VatRate.Value / (100m + VatRate.Value), 2, MidpointRounding.AwayFromZero) : null);
            public string Note { get; set; } = "";
        }

        private sealed class BasisDocument
        {
            public string Number { get; set; } = "";
            public string Customer { get; set; } = "";
            public string CustomerType { get; set; } = "";
            public string OrganizationNumber { get; set; } = "";
            public string Email { get; set; } = "";
            public string Address { get; set; } = "";
            public string Status { get; set; } = "";
            public string Kind { get; set; } = "";
            public DateTime CreatedAt { get; set; }
            public List<BasisLine> Lines { get; } = new();
            public decimal Paid { get; set; }
            public HashSet<int> CountedPaymentIds { get; } = new();
            public decimal Total => Lines.Sum(x => x.Gross);
            public decimal Discount => Lines.Sum(x => x.Discount);
            public decimal? Vat => Lines.All(x => x.Vat.HasValue) ? Lines.Sum(x => x.Vat ?? 0m) : null;
            public bool HasPossibleDuplicates { get; set; }
            public bool Complete => !HasPossibleDuplicates && Lines.Count > 0 && Lines.All(x => x.Vat.HasValue && x.SavedVat.HasValue && x.VatRate >= 0 && x.VatRate <= 100 &&
                (x.VatClassification == "Taxable" && x.VatRate > 0m ||
                 x.VatClassification == "Exempt" && x.VatRate == 0m && x.Vat == 0m));
        }

        private static Brush BasisBrush(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;
        private void InvoiceBasisButton_Click(object sender, RoutedEventArgs e) => ShowInvoiceBasis();

        // Samma betalning kan nås via Booking.Payments och Rental.Payments.
        // Räkna varje unik PaymentId en gång per fakturaunderlag.
        private static void AddPaidPayments(BasisDocument document, IEnumerable<Payment> payments)
        {
            foreach (var payment in payments)
            {
                if ((payment.Status == "Betald" || payment.Status == "Delbetald")
                    && document.CountedPaymentIds.Add(payment.PaymentId))
                {
                    document.Paid += payment.Amount;
                }
            }
        }

        // Faktureringsunderlag bygger på sparade priser. Okända momssatser gissas aldrig.
        private async Task<List<BasisDocument>> LoadBasisDocumentsAsync()
        {
            // Hämtar underlagets data via servicen (vyn känner inte till databasen).
            var data = await new InvoiceBasisService().LoadAsync();
            var bookings = data.Bookings;
            var rentals = data.Rentals;
            var enrollments = data.Enrollments;
            var schoolPayments = data.SchoolPayments;
            var documents = new List<BasisDocument>();
            BasisDocument Make(string number, string kind, string status, DateTime created, Customer? customer, string fallback)
                => new BasisDocument
                {
                    Number = number,
                    Kind = kind,
                    Status = status,
                    CreatedAt = created,
                    Customer = customer?.Name ?? fallback,
                    CustomerType = customer?.CustomerType ?? "",
                    OrganizationNumber = customer?.OrganizationNumber ?? "",
                    Email = customer?.Email ?? "",
                    Address = customer?.Address ?? ""
                };

            foreach (var b in bookings)
            {
                var d = Make(b.BookingNumber, "Bokning", b.Status, b.CreatedAt, b.Customer, b.CustomerName);
                AddPaidPayments(d, b.Payments);
                foreach (var i in b.BookingItems.Where(i => i.Status != "Avbokad"))
                    d.Lines.Add(new BasisLine
                    {
                        Origin = "Bokning",
                        Article = string.IsNullOrWhiteSpace(i.Comment) ? i.ServiceType : i.ServiceType + " – " + i.Comment,
                        Quantity = i.Quantity,
                        Gross = i.TotalAmount,
                        Discount = i.DiscountAmount,
                        VatRate = i.VatClassification == "Taxable" || i.VatClassification == "Exempt"
                            ? i.VatRate : (decimal?)null,
                        SavedVat = i.VatClassification == "Taxable" || i.VatClassification == "Exempt"
                            ? i.VatAmount : null,
                        VatClassification = i.VatClassification,
                        Note = $"{i.StartDate:yyyy-MM-dd} – {i.EndDate:yyyy-MM-dd}"
                    });
                // Kontrollera historiskt totalpris; visa differens men ändra aldrig sparat pris automatiskt.
                if (d.Lines.Count == 0 && b.TotalPrice != 0)
                    d.Lines.Add(new BasisLine { Origin = "Bokning", Article = "Bokningsbelopp (artikelrader saknas)", Gross = b.TotalPrice, VatRate = null });
                var difference = b.TotalPrice - d.Total;
                if (difference != 0)
                    d.Lines.Add(new BasisLine { Origin = "Avstämning", Article = "Differens mot sparat bokningstotal – kräver granskning", Gross = difference, VatRate = null });
                documents.Add(d);
            }
            // Kopplade uthyrningar läggs på boendebokningen, annars eget underlag.
            foreach (var r in rentals.Where(r => r.Status != "Avbokad"))
            {
                var linked = r.BookingId.HasValue ? documents.FirstOrDefault(d =>
                    bookings.Any(b => b.BookingId == r.BookingId && b.BookingNumber == d.Number)) : null;
                var d = linked ?? Make(r.RentalNumber, "Skidshop", r.Status, r.CreatedAt, r.Customer, "Okänd kund");
                foreach (var ri in r.RentalItems.Where(x => x.Status != "Avbokad"))
                    d.Lines.Add(new BasisLine
                    {
                        Origin = "Skidshop " + r.RentalNumber,
                        Article = (ri.EquipmentItem?.ItemNumber ?? "Exemplar") + " – " + (ri.EquipmentItem?.EquipmentType?.Name ?? "Utrustning"),
                        Gross = ri.TotalAmount,
                        Discount = ri.DiscountAmount,
                        VatRate = ri.VatClassification == "Taxable" || ri.VatClassification == "Exempt"
                            ? ri.VatRate : null,
                        SavedVat = ri.VatClassification == "Taxable" || ri.VatClassification == "Exempt"
                            ? ri.VatAmount : null,
                        VatClassification = ri.VatClassification,
                        Note = $"{r.StartDate:yyyy-MM-dd} – {r.EndDate:yyyy-MM-dd}"
                    });
                // Uthyrningar skapar separata Payment-poster även vid "På rummet".
                if (linked != null && bookings.Any(b => b.BookingId == r.BookingId && b.BookingItems.Any(i => i.ServiceType == "Equipment" && i.Status != "Avbokad")))
                    d.HasPossibleDuplicates = true;
                AddPaidPayments(d, r.Payments);
                if (linked == null) documents.Add(d);
            }
            // Skidskolans deltagarbokning har fryst kurspris men saknar lagrad momssats.
            foreach (var e in enrollments.Where(e => e.Status != "Avbokad"))
            {
                var linked = e.BookingId.HasValue ? documents.FirstOrDefault(d =>
                    bookings.Any(b => b.BookingId == e.BookingId && b.BookingNumber == d.Number)) : null;
                var d = linked ?? Make("SK-" + e.SkiSchoolEnrollmentId, "Skidskola", e.Status, e.CreatedAt, e.Customer, "Okänd kund");
                d.Lines.Add(new BasisLine
                {
                    Origin = "Skidskola",
                    Article =
                    (e.SkiSchoolCourse?.SkiLesson?.Name ?? "Skidskolekurs") + " – " + e.ParticipantName,
                    Gross = e.CoursePrice,
                    VatRate = e.VatClassification == "Taxable" || e.VatClassification == "Exempt"
                        ? e.VatRate : null,
                    SavedVat = e.VatClassification == "Taxable" || e.VatClassification == "Exempt"
                        ? e.VatAmount : null,
                    VatClassification = e.VatClassification,
                    Note = e.SkiSchoolCourse == null ? "" : $"{e.SkiSchoolCourse.StartDate:yyyy-MM-dd} – {e.SkiSchoolCourse.EndDate:yyyy-MM-dd}"
                });
                if (linked != null && bookings.Any(b => b.BookingId == e.BookingId && b.BookingItems.Any(i => i.ServiceType == "SkiSchool" && i.Status != "Avbokad")))
                    d.HasPossibleDuplicates = true;
                AddPaidPayments(d, schoolPayments.Where(p => p.SkiSchoolEnrollmentId == e.SkiSchoolEnrollmentId));
                if (linked == null) documents.Add(d);
            }
            return documents.OrderByDescending(x => x.CreatedAt).ToList();
        }

        private static Border BasisCard(string title, string body)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = BasisBrush("#163C65")
            });
            stack.Children.Add(new TextBlock
            {
                Text = body,
                FontSize = 12,
                Foreground = BasisBrush("#475569"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 9, 0, 0),
                LineHeight = 19
            });
            return new Border
            {
                Child = stack,
                CornerRadius = new CornerRadius(12),
                Background = Brushes.White,
                BorderBrush = BasisBrush("#DCE6F0"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(17),
                Margin = new Thickness(0, 0, 0, 11)
            };
        }

        // Svenskt Excel-format: semikolon, decimalkomma och UTF-8 med BOM.
        // All text citeras. Text som inleds med en formelmarkör görs ofarlig
        // så att importerad kunddata inte kan köra Excel-formler.
        private static string CsvCell(object? value)
        {
            string cell;
            if (value is decimal amount)
                cell = amount.ToString("0.00", CultureInfo.GetCultureInfo("sv-SE"));
            else if (value is DateTime date)
                cell = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            else if (value is IFormattable formatted)
                cell = formatted.ToString(null, CultureInfo.InvariantCulture) ?? "";
            else
                cell = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

            if (value is string && cell.Length > 0 &&
                (cell[0] == '=' || cell[0] == '+' || cell[0] == '-' ||
                 cell[0] == '@' || cell[0] == '\t' || cell[0] == '\r' || cell[0] == '\n'))
                cell = "'" + cell;

            return "\"" + cell.Replace("\"", "\"\"") + "\"";
        }

        private static void ExportBasis(BasisDocument d, string path, string format)
        {
            if (!d.Complete) throw new InvalidOperationException("Underlaget saknar verifierad moms eller innehåller möjliga dubbla artiklar. Export stoppad för att förhindra felaktig bokföring.");
            var entries = d.Lines.Select(x => new {
                Artikel = x.Article,
                Ursprung = x.Origin,
                Antal = x.Quantity,
                Brutto = x.Gross,
                Rabatt = x.Discount,
                Momssats = x.VatRate!.Value,
                Momsklassificering = x.VatClassification!,
                Momsstatus = x.VatClassification == "Exempt" ? "Undantagen från moms – försäkringstjänst" : "Momspliktig",
                Moms = x.Vat!.Value,
                Netto = x.Gross - x.Vat.Value,
                Anmarkning = x.Note
            }).ToList();
            if (format == "json")
            {
                var payload = new
                {
                    SchemaVersion = 1,
                    Dokumentnummer = d.Number,
                    Kund = d.Customer,
                    Kundtyp = d.CustomerType,
                    Organisationsnummer = d.OrganizationNumber,
                    Epost = d.Email,
                    Adress = d.Address,
                    Status = d.Status,
                    Skapad = d.CreatedAt,
                    Poster = entries,
                    TotalBrutto = d.Total,
                    TotalRabatt = d.Discount,
                    TotalMoms = d.Vat!.Value,
                    RegistreratBetalt = d.Paid,
                    Aterstar = d.Total - d.Paid
                };
                File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(true));
            }
            else if (format == "xml")
            {
                var xml = new XDocument(new XElement("Fakturaunderlag",
                    new XElement("Dokumentnummer", d.Number), new XElement("Kund", d.Customer),
                    new XElement("Kundtyp", d.CustomerType), new XElement("Organisationsnummer", d.OrganizationNumber),
                    new XElement("Status", d.Status), new XElement("TotalBrutto", d.Total),
                    new XElement("TotalMoms", d.Vat!.Value), new XElement("RegistreratBetalt", d.Paid),
                    new XElement("Rader", entries.Select(x => new XElement("Rad",
                        new XElement("Artikel", x.Artikel), new XElement("Ursprung", x.Ursprung),
                        new XElement("Antal", x.Antal), new XElement("Brutto", x.Brutto),
                        new XElement("Rabatt", x.Rabatt), new XElement("Momssats", x.Momssats),
                        new XElement("Momsklassificering", x.Momsklassificering), new XElement("Momsstatus", x.Momsstatus),
                        new XElement("Moms", x.Moms), new XElement("Netto", x.Netto))))));
                xml.Save(path);
            }
            else if (format == "csv")
            {
                // En artikel per rad, med fakturauppgifter upprepade på varje rad.
                // Brutto är radens faktiska pris INKLUSIVE moms, EFTER rabatt.
                // Rabatt visas separat som information och dras inte av igen.
                string[] headers =
                {
                    "Dokumentnummer", "Dokumenttyp", "Dokumentdatum", "Status",
                    "Kundnamn", "Kundtyp", "Organisationsnummer", "E-post", "Adress",
                    "Ursprung", "Artikel", "Antal", "Period / anmärkning",
                    "Radbelopp inkl. moms (kr)", "Rabatt (kr)", "Momssats (%)",
                    "Momsklassificering", "Momsstatus", "Momsbelopp (kr)", "Radbelopp exkl. moms (kr)",
                    "Dokument totalt inkl. moms (kr)", "Dokument totalt moms (kr)",
                    "Registrerat betalt (kr)", "Kvar att betala (kr)"
                };
                var lines = new List<string> { string.Join(";", headers.Select(CsvCell)) };
                foreach (var x in entries)
                {
                    object?[] fields =
                    {
                        d.Number, d.Kind, d.CreatedAt, d.Status,
                        d.Customer, d.CustomerType, d.OrganizationNumber, d.Email, d.Address,
                        x.Ursprung, x.Artikel, x.Antal, x.Anmarkning,
                        x.Brutto, x.Rabatt, x.Momssats, x.Momsklassificering, x.Momsstatus, x.Moms, x.Netto,
                        d.Total, d.Vat!.Value, d.Paid, d.Total - d.Paid
                    };
                    lines.Add(string.Join(";", fields.Select(CsvCell)));
                }
                File.WriteAllLines(path, lines, new UTF8Encoding(true));
            }
            else
            {
                throw new ArgumentException("Okänt exportformat: " + format, nameof(format));
            }
        }

        // =============================================================
        // PB16 – PROFESSIONELL EKONOMIVY
        // Samma datakälla och kontroller som i den granskade versionen.
        // =============================================================

        private static TextBlock BasisText(string text, int size = 12, string color = "#475569", bool bold = false)
            => new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = BasisBrush(color),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };

        private static Border BasisPanel(UIElement content, Thickness? padding = null)
            => new Border
            {
                Background = Brushes.White,
                BorderBrush = BasisBrush("#DEE7F0"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = padding ?? new Thickness(20),
                Child = content
            };

        private static Border BasisTag(string text, bool good)
            => new Border
            {
                Background = BasisBrush(good ? "#E9F7EF" : "#FFF4E5"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 5, 10, 5),
                Child = BasisText(text, 11, good ? "#217A4E" : "#9B5C10", true),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };

        private static Border BasisMetric(string label, string value, string note)
        {
            var content = new StackPanel();
            content.Children.Add(BasisText(label.ToUpperInvariant(), 10, "#64748B", true));
            content.Children.Add(new TextBlock
            {
                Text = value,
                FontSize = 23,
                FontWeight = FontWeights.Bold,
                Foreground = BasisBrush("#153C67"),
                Margin = new Thickness(0, 6, 0, 4)
            });
            content.Children.Add(BasisText(note, 11, "#64748B"));
            return BasisPanel(content, new Thickness(16, 9, 16, 9));
        }

        private static Button BasisButton(string text, bool primary = false)
            => new Button
            {
                Content = text,
                Height = 36,
                MinWidth = 105,
                Padding = new Thickness(15, 6, 15, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Background = BasisBrush(primary ? "#1E4F8C" : "#F1F6FB"),
                Foreground = BasisBrush(primary ? "#FFFFFF" : "#1E4F8C"),
                BorderBrush = BasisBrush(primary ? "#1E4F8C" : "#CFDBE9"),
                BorderThickness = new Thickness(1)
            };

        private static Grid BasisLineRow(string heading, string amount, string extra = "")
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            left.Children.Add(BasisText(heading, 12, "#334155"));
            if (!string.IsNullOrWhiteSpace(extra))
            {
                var extraText = BasisText(extra, 11, "#8491A5");
                extraText.Margin = new Thickness(0, 3, 0, 0);
                left.Children.Add(extraText);
            }
            grid.Children.Add(left);
            var right = BasisText(amount, 13, "#1E4F8C", true);
            right.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
            return grid;
        }

        private static Grid BasisCompactLine(string heading, string amount)
        {
            var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(BasisText(heading, 11, "#52667F"));
            var value = BasisText(amount, 11, "#1E4F8C", true);
            value.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            return row;
        }

        private async void ShowInvoiceBasis()
        {
            if (currentUser.Role != UserRole.Ekonomi && currentUser.Role != UserRole.Administrator)
            {
                MessageBox.Show("Endast Ekonomi och Administratör har behörighet till fakturaunderlagen.", "Behörighet");
                return;
            }

            SetActiveMenuButton(InvoiceBasisButton);
            var root = new Grid { Background = BasisBrush("#F4F7FB") };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Titel och subtil kontext.
            var heading = new Grid { Margin = new Thickness(28, 12, 28, 10) };
            heading.ColumnDefinitions.Add(new ColumnDefinition());
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var headingText = new StackPanel();
            headingText.Children.Add(BasisText("Fakturaunderlag", 27, "#152F50", true));
            var subtitle = BasisText("Ekonomi  /  PB16  /  Underlag för externt ekonomisystem", 12, "#64748B");
            subtitle.Margin = new Thickness(0, 5, 0, 0);
            headingText.Children.Add(subtitle);
            heading.Children.Add(headingText);
            var moduleTag = BasisTag("EKONOMI · GRANSKNING", true);
            Grid.SetColumn(moduleTag, 1);
            heading.Children.Add(moduleTag);
            Grid.SetRow(heading, 0);
            root.Children.Add(heading);

            // Sammanfattning från verkligt inlästa underlag.
            var metrics = new Grid { Margin = new Thickness(28, 0, 28, 8) };
            for (int i = 0; i < 3; i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
            var metricHosts = new Border[3];
            for (int i = 0; i < 3; i++)
            {
                var host = new Border { Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 2 ? 0 : 6, 0) };
                Grid.SetColumn(host, i);
                metrics.Children.Add(host);
                metricHosts[i] = host;
            }
            metricHosts[0].Child = BasisMetric("Underlag", "…", "Hämtar uppgifter");
            metricHosts[1].Child = BasisMetric("Underlag att granska", "…", "Moms eller avstämning saknas");
            metricHosts[2].Child = BasisMetric("Summa underlag", "…", "Värde inklusive moms");
            Grid.SetRow(metrics, 1);
            root.Children.Add(metrics);

            // Filter i tydlig vit panel.
            var filterGrid = new Grid();
            filterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            filterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            filterGrid.Children.Add(BasisText("SÖK KUND ELLER DOKUMENT", 10, "#64748B", true));
            var labelStatus = BasisText("STATUS", 10, "#64748B", true);
            Grid.SetColumn(labelStatus, 2);
            filterGrid.Children.Add(labelStatus);
            var search = new TextBox
            {
                Height = 38,
                FontSize = 13,
                Padding = new Thickness(12, 8, 12, 8),
                ToolTip = "Sök på bokningsnummer, uthyrningsnummer eller kundnamn",
                BorderBrush = BasisBrush("#CCD9E8"),
                Background = BasisBrush("#FCFDFE"),
                Margin = new Thickness(0, 8, 0, 0)
            };
            Grid.SetRow(search, 1);
            filterGrid.Children.Add(search);
            var status = new ComboBox
            {
                Height = 38,
                FontSize = 12,
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = BasisBrush("#CCD9E8"),
                Background = Brushes.White,
                Margin = new Thickness(0, 8, 0, 0)
            };
            foreach (var entry in new[] { "Alla", "Definitiv", "Preliminär", "Avbokad", "Reserverad", "Uthyrd", "Bokad" })
                status.Items.Add(entry);
            status.SelectedIndex = 0;
            Grid.SetRow(status, 1);
            Grid.SetColumn(status, 2);
            filterGrid.Children.Add(status);
            var filterPanel = BasisPanel(filterGrid, new Thickness(18, 14, 18, 16));
            filterPanel.Margin = new Thickness(28, 0, 28, 8);
            Grid.SetRow(filterPanel, 2);
            root.Children.Add(filterPanel);

            var note = new Border
            {
                Margin = new Thickness(28, 0, 28, 8),
                Background = BasisBrush("#EAF2FB"),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 10, 14, 10),
                Child = BasisText("Underlagen bygger på sparade priser och betalningar. Export stoppas när momsuppgifter saknas eller artiklar behöver stämmas av.", 11, "#2B557E")
            };
            Grid.SetRow(note, 3);
            root.Children.Add(note);

            // Helsidesnavigering: lista och detalj visas växelvis i samma innehållsyta.
            var main = new Grid { Margin = new Thickness(28, 0, 28, 12) };
            // Inga separata kolumner eller nya fönster.
            var listContent = new StackPanel();
            var listScroller = new ScrollViewer
            {
                Content = listContent,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var listGrid = new Grid();
            listGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            listGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var listTitle = new StackPanel { Margin = new Thickness(18, 15, 18, 14) };
            listTitle.Children.Add(BasisText("Underlag", 16, "#163C65", true));
            var listCount = BasisText("Laddar …", 11, "#718096");
            listCount.Margin = new Thickness(0, 5, 0, 0);
            listTitle.Children.Add(listCount);
            listGrid.Children.Add(listTitle);
            Grid.SetRow(listScroller, 1);
            listGrid.Children.Add(listScroller);
            var leftPanel = BasisPanel(listGrid, new Thickness(0));
            main.Children.Add(leftPanel);

            // Fast disposition: sammanfattning överst, bara artiklar skrollar, export synlig nederst.
            var detailsLayout = new Grid();
            detailsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailsLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            detailsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var detailsHeader = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            detailsLayout.Children.Add(detailsHeader);
            var detailsSummary = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            detailsSummary.ColumnDefinitions.Add(new ColumnDefinition());
            detailsSummary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            detailsSummary.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(detailsSummary, 1);
            detailsLayout.Children.Add(detailsSummary);
            var articlesContent = new StackPanel();
            var articlesScroller = new ScrollViewer
            {
                Content = articlesContent,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var articlesPanel = BasisPanel(articlesScroller, new Thickness(10, 8, 5, 8));
            Grid.SetRow(articlesPanel, 2);
            detailsLayout.Children.Add(articlesPanel);
            var detailsFooter = new StackPanel { Margin = new Thickness(0, 9, 0, 0) };
            Grid.SetRow(detailsFooter, 3);
            detailsLayout.Children.Add(detailsFooter);
            var detailPanel = BasisPanel(detailsLayout, new Thickness(15, 12, 15, 12));
            detailPanel.Visibility = Visibility.Collapsed;
            main.Children.Add(detailPanel);
            Grid.SetRow(main, 4);
            root.Children.Add(main);
            MainContent.Content = root;

            listContent.Children.Add(BasisText("Hämtar ekonomiska underlag …", 13, "#64748B"));


            List<BasisDocument> docs;
            try { docs = await LoadBasisDocumentsAsync(); }
            catch (Exception ex)
            {
                if (!ReferenceEquals(MainContent.Content, root)) return;
                listContent.Children.Clear();
                listContent.Children.Add(BasisText("Kunde inte hämta underlag: " + ex.Message, 12, "#A13A3A"));
                return;
            }
            if (!ReferenceEquals(MainContent.Content, root)) return;

            metricHosts[0].Child = BasisMetric("Underlag", docs.Count.ToString("N0"), "Från boende, Skidshop och Skidskola");
            metricHosts[1].Child = BasisMetric("Underlag att granska", docs.Count(d => !d.Complete).ToString("N0"), "Export kräver korrekt moms och avstämning");
            metricHosts[2].Child = BasisMetric("Summa underlag", docs.Sum(d => d.Total).ToString("N0") + " kr", "Dokumentvärde, inte inbetalda pengar");

            BasisDocument? selectedDocument = null;

            void ShowDetails(BasisDocument d)
            {
                selectedDocument = d;
                // Växla vy inne i Dashboard, inte via nytt Window.
                leftPanel.Visibility = Visibility.Collapsed;
                detailPanel.Visibility = Visibility.Visible;
                metrics.Visibility = Visibility.Collapsed;
                filterPanel.Visibility = Visibility.Collapsed;
                note.Visibility = Visibility.Collapsed;
                detailsHeader.Children.Clear();
                detailsSummary.Children.Clear();
                articlesContent.Children.Clear();
                detailsFooter.Children.Clear();

                var back = BasisButton("← Tillbaka till underlagen");
                back.HorizontalAlignment = HorizontalAlignment.Left;
                back.Margin = new Thickness(0, 0, 0, 12);
                back.Click += (_, _) =>
                {
                    detailPanel.Visibility = Visibility.Collapsed;
                    leftPanel.Visibility = Visibility.Visible;
                    metrics.Visibility = Visibility.Visible;
                    filterPanel.Visibility = Visibility.Visible;
                    note.Visibility = Visibility.Visible;
                    listScroller.ScrollToTop();
                };
                detailsHeader.Children.Add(back);

                var title = new Grid();
                title.ColumnDefinitions.Add(new ColumnDefinition());
                title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var titleTexts = new StackPanel();
                titleTexts.Children.Add(BasisText(d.Number + "  ·  " + d.Kind, 18, "#163C65", true));
                var kind = BasisText(d.Status + "  ·  " + d.CreatedAt.ToString("yyyy-MM-dd"), 11, "#64748B");
                kind.Margin = new Thickness(0, 2, 0, 0);
                titleTexts.Children.Add(kind);
                title.Children.Add(titleTexts);
                var badge = BasisTag(d.Complete ? "REDO FÖR EXPORT" : "KRÄVER GRANSKNING", d.Complete);
                Grid.SetColumn(badge, 1);
                title.Children.Add(badge);
                detailsHeader.Children.Add(title);

                var customer = new StackPanel();
                customer.Children.Add(BasisText("KUND", 10, "#718096", true));
                var customerName = BasisText(d.Customer, 14, "#193B61", true);
                customerName.Margin = new Thickness(0, 4, 0, 3);
                customer.Children.Add(customerName);
                customer.Children.Add(BasisText(d.CustomerType + (string.IsNullOrWhiteSpace(d.OrganizationNumber) ? "" : "  ·  Org.nr " + d.OrganizationNumber), 11));
                if (!string.IsNullOrWhiteSpace(d.Address)) customer.Children.Add(BasisText(d.Address, 11));
                if (!string.IsNullOrWhiteSpace(d.Email)) customer.Children.Add(BasisText(d.Email, 11));
                var customerPanel = BasisPanel(customer, new Thickness(12, 9, 12, 9));
                customerPanel.Background = BasisBrush("#F8FAFC");
                detailsSummary.Children.Add(customerPanel);

                var totals = new StackPanel();
                totals.Children.Add(BasisText("EKONOMISK SUMMERING", 10, "#718096", true));
                var bigTotal = BasisText(d.Total.ToString("N2") + " kr", 18, "#1E4F8C", true);
                bigTotal.Margin = new Thickness(0, 4, 0, 4);
                totals.Children.Add(bigTotal);
                totals.Children.Add(BasisCompactLine("Rabatt", d.Discount.ToString("N2") + " kr"));
                totals.Children.Add(BasisCompactLine("Moms", d.Vat.HasValue ? d.Vat.Value.ToString("N2") + " kr" : "Ej fastställd"));
                totals.Children.Add(BasisCompactLine("Betalt", d.Paid.ToString("N2") + " kr"));
                totals.Children.Add(BasisCompactLine("Kvar", (d.Total - d.Paid).ToString("N2") + " kr"));
                var totalPanel = BasisPanel(totals, new Thickness(12, 9, 12, 9));
                totalPanel.Background = BasisBrush("#EAF2FB");
                Grid.SetColumn(totalPanel, 2);
                detailsSummary.Children.Add(totalPanel);

                var articlesHeading = new Grid { Margin = new Thickness(3, 2, 8, 8) };
                articlesHeading.ColumnDefinitions.Add(new ColumnDefinition());
                articlesHeading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                articlesHeading.Children.Add(BasisText("Artiklar och tjänster", 13, "#1E4F8C", true));
                var linesCount = BasisText(d.Lines.Count + " rader", 11, "#64748B");
                Grid.SetColumn(linesCount, 1);
                articlesHeading.Children.Add(linesCount);
                articlesContent.Children.Add(articlesHeading);
                foreach (var line in d.Lines)
                {
                    var cardGrid = new Grid();
                    cardGrid.ColumnDefinitions.Add(new ColumnDefinition());
                    cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var info = new StackPanel();
                    info.Children.Add(BasisText(line.Article, 12, "#243F5E", true));
                    var secondary = BasisText(line.Origin + "  ·  Antal " + line.Quantity + (string.IsNullOrWhiteSpace(line.Note) ? "" : "  ·  " + line.Note), 10, "#64748B");
                    secondary.Margin = new Thickness(0, 2, 0, 0);
                    info.Children.Add(secondary);
                    var vatText = BasisText("Rabatt " + line.Discount.ToString("N2") + " kr  ·  Moms " +
                        (line.VatClassification == "Exempt" && line.Vat == 0m ? "0,00 kr (momsfri försäkringstjänst)" :
                         line.Vat.HasValue ? line.Vat.Value.ToString("N2") + " kr (" + line.VatRate!.Value.ToString("0.##") + " %)" : "ej fastställd"),
                        10, line.Vat.HasValue ? "#64748B" : "#A36A18");
                    vatText.Margin = new Thickness(0, 2, 0, 0);
                    info.Children.Add(vatText);
                    cardGrid.Children.Add(info);
                    var price = BasisText(line.Gross.ToString("N2") + " kr", 12, "#163C65", true);
                    price.Margin = new Thickness(8, 0, 0, 0);
                    Grid.SetColumn(price, 1);
                    cardGrid.Children.Add(price);
                    var itemBorder = BasisPanel(cardGrid, new Thickness(10, 7, 10, 7));
                    itemBorder.Margin = new Thickness(0, 0, 4, 5);
                    articlesContent.Children.Add(itemBorder);
                }
                if (!d.Complete)
                {
                    var warning = new Border
                    {
                        Background = BasisBrush("#FFF6E8"),
                        CornerRadius = new CornerRadius(7),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 0, 7),
                        Child = BasisText("Export spärrad: moms saknas eller underlaget behöver stämmas av.", 11, "#86551B")
                    };
                    detailsFooter.Children.Add(warning);
                }
                var exportRow = new Grid();
                exportRow.ColumnDefinitions.Add(new ColumnDefinition());
                exportRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                exportRow.Children.Add(BasisText("Exportera underlag", 13, "#1E4F8C", true));
                var exports = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var ext in new[] { "CSV", "JSON", "XML" })
                {
                    string extension = ext.ToLowerInvariant();
                    var button = BasisButton(ext, ext == "CSV");
                    button.MinWidth = 64;
                    button.Height = 31;
                    button.Padding = new Thickness(10, 4, 10, 4);
                    button.Margin = new Thickness(6, 0, 0, 0);
                    button.IsEnabled = d.Complete;
                    button.Click += (_, _) =>
                    {
                        try
                        {
                            var dialog = new SaveFileDialog
                            {
                                Filter = ext + "-fil (*." + extension + ")|*." + extension,
                                FileName = "Fakturaunderlag_" + string.Concat(d.Number.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + "." + extension
                            };
                            if (dialog.ShowDialog() == true)
                            {
                                ExportBasis(d, dialog.FileName, extension);
                                MessageBox.Show("Underlaget exporterades. Kontrollera filformatet mot ekonomisystemets importspecifikation.", "Export klar");
                            }
                        }
                        catch (Exception ex) { MessageBox.Show(ex.Message, "Export misslyckades", MessageBoxButton.OK, MessageBoxImage.Error); }
                    };
                    exports.Children.Add(button);
                }
                Grid.SetColumn(exports, 1);
                exportRow.Children.Add(exports);
                detailsFooter.Children.Add(exportRow);
                articlesScroller.ScrollToTop();
            }

            void Filter()
            {
                if (!ReferenceEquals(MainContent.Content, root)) return;
                listContent.Children.Clear();
                string needle = search.Text.Trim();
                string selectedStatus = status.SelectedItem?.ToString() ?? "Alla";
                var found = docs.Where(d => (selectedStatus == "Alla" || d.Status == selectedStatus) &&
                    (needle.Length == 0 || d.Number.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                     d.Customer.Contains(needle, StringComparison.OrdinalIgnoreCase))).ToList();
                listCount.Text = found.Count + " träffar av " + docs.Count + " underlag";

                if (found.Count == 0)
                {
                    var emptyText = BasisText("Inga underlag matchar din sökning. Prova ett annat namn, nummer eller status.", 12, "#64748B");
                    emptyText.Margin = new Thickness(18, 20, 18, 20);
                    listContent.Children.Add(emptyText);
                    return;
                }
                foreach (var d in found)
                {
                    var content = new Grid();
                    content.ColumnDefinitions.Add(new ColumnDefinition());
                    content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var info = new StackPanel();
                    info.Children.Add(BasisText(d.Number + "  ·  " + d.Kind, 13, "#1E4F8C", true));
                    var customerLine = BasisText(d.Customer, 12, "#475569");
                    customerLine.Margin = new Thickness(0, 6, 0, 0);
                    info.Children.Add(customerLine);
                    var statusLine = BasisText(d.Status + (d.Complete ? "  ·  Klar för export" : "  ·  Moms/avstämning saknas"),
                        11, d.Complete ? "#258059" : "#A36A18");
                    statusLine.Margin = new Thickness(0, 5, 0, 0);
                    info.Children.Add(statusLine);
                    content.Children.Add(info);
                    var amount = BasisText(d.Total.ToString("N2") + " kr", 12, "#1E4F8C", true);
                    amount.Margin = new Thickness(8, 0, 0, 0);
                    amount.VerticalAlignment = VerticalAlignment.Top;
                    Grid.SetColumn(amount, 1);
                    content.Children.Add(amount);
                    var button = new Button
                    {
                        Content = content,
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Background = ReferenceEquals(selectedDocument, d) ? BasisBrush("#E5F2FF") : Brushes.White,
                        BorderBrush = ReferenceEquals(selectedDocument, d) ? BasisBrush("#9BC7F0") : BasisBrush("#E6EDF4"),
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(13, 12, 13, 12),
                        Cursor = System.Windows.Input.Cursors.Hand,
                        Margin = new Thickness(12, 0, 12, 8)
                    };
                    var document = d;
                    button.Click += (_, _) => ShowDetails(document);
                    listContent.Children.Add(button);
                }
            }

            search.TextChanged += (_, _) => Filter();
            status.SelectionChanged += (_, _) => Filter();
            Filter();
        }
    }
}
