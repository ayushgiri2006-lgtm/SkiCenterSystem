using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// Bokningsbekräftelser via SMTP. Läser inställningar från miljövariabler.
    /// Inga lösenord ska finnas i källkoden.
    /// </summary>
    public sealed class BookingConfirmationEmailService
    {
        private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

        /// <summary>
        /// Registrerar ett utskick i databasen före SMTP-försöket.
        /// En befintlig bokning påverkas inte om mejlet misslyckas.
        /// </summary>
        public async Task SendAsync(Booking booking, Customer customer)
        {
            if (booking == null) throw new ArgumentNullException(nameof(booking));
            if (customer == null) throw new ArgumentNullException(nameof(customer));
            if (booking.BookingId <= 0)
                throw new InvalidOperationException("Bokningen måste sparas innan ett mejl kan skickas.");

            string recipient = customer.Email?.Trim() ?? "";
            string emailType = GetEmailType(booking);
            var log = new BookingEmailLog
            {
                BookingId = booking.BookingId,
                RecipientEmail = recipient,
                EmailType = emailType,
                Status = "Vantar",
                CreatedAt = DateTime.Now,
                AttemptCount = 0
            };

            // Denna post sparas först, så att ett fel inte försvinner ur historiken.
            await using (var db = new SkiCenterDbContextFactory()
                .CreateDbContext(Array.Empty<string>()))
            {
                db.BookingEmailLogs.Add(log);
                await db.SaveChangesAsync();
            }

            // Öka försöksräknaren redan innan SMTP ansluter.
            log.AttemptCount = 1;
            log.LastAttemptAt = DateTime.Now;
            await SaveLogStateAsync(log);

            try
            {
                if (string.IsNullOrWhiteSpace(recipient))
                    throw new InvalidOperationException(
                        "Kunden saknar e-postadress. Bokningen har sparats, men inget mejl skickades.");

                string host = Required("SKICENTER_SMTP_HOST");
                string from = Required("SKICENTER_MAIL_FROM");
                string user = Required("SKICENTER_SMTP_USER");
                string password = Required("SKICENTER_SMTP_PASSWORD");
                if (!int.TryParse(Required("SKICENTER_SMTP_PORT"), out int port) ||
                    port < 1 || port > 65535)
                    throw new InvalidOperationException(
                        "SKICENTER_SMTP_PORT måste vara ett giltigt portnummer.");

                // S4-F04: utrustning och skidskola kopplade till bokningen.
                var extras = await LoadExtrasAsync(booking.BookingId);

                using var message = new MailMessage
                {
                    From = new MailAddress(from, "Fjälldalen Ski Center", Encoding.UTF8),
                    Subject = SubjectFor(booking),
                    SubjectEncoding = Encoding.UTF8,
                    BodyEncoding = Encoding.UTF8,
                    IsBodyHtml = false,
                    Body = BuildBody(booking, customer, extras)
                };
                message.To.Add(new MailAddress(recipient));
                message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                    BuildBody(booking, customer, extras), Encoding.UTF8, MediaTypeNames.Text.Plain));
                message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                    BuildHtmlBody(booking, customer, extras), Encoding.UTF8, MediaTypeNames.Text.Html));

                using var smtp = new SmtpClient(host, port)
                {
                    EnableSsl = true,
                    UseDefaultCredentials = false,
                    Credentials = new NetworkCredential(user, password),
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    Timeout = 20000
                };
                await smtp.SendMailAsync(message);
            }
            catch (Exception ex)
            {
                log.Status = "Misslyckat";
                log.ErrorMessage = Truncate(ex.Message, 2000);
                await SaveLogStateAsync(log);
                throw;
            }

            // Gmail har accepterat mejlet för vidare leverans.
            // Det är inte bevis för att mottagaren har läst det.
            log.Status = "Skickat";
            log.SentAt = DateTime.Now;
            log.ErrorMessage = null;
            await SaveLogStateAsync(log);
        }

        private static string GetEmailType(Booking booking)
        {
            if (booking.Status == "Avbokad") return "Avbokning";
            if (booking.UpdatedAt.HasValue) return "AndradBokning";
            return "NyBokning";
        }

        private static string Truncate(string value, int maxLength) =>
            value.Length <= maxLength ? value : value.Substring(0, maxLength);

        private static async Task SaveLogStateAsync(BookingEmailLog log)
        {
            await using var db = new SkiCenterDbContextFactory()
                .CreateDbContext(Array.Empty<string>());
            db.BookingEmailLogs.Update(log);
            await db.SaveChangesAsync();
        }

        private static string Required(string key)
        {
            string? value = Environment.GetEnvironmentVariable(key);
            return !string.IsNullOrWhiteSpace(value)
                ? value.Trim()
                : throw new InvalidOperationException($"E-post är inte konfigurerad: {key} saknas.");
        }

        private static bool Protection(Booking b) =>
            b.BookingItems != null && b.BookingItems.Any(x =>
                x.ServiceType == "CancellationProtection" && x.Status != "Avbokad");

        // Visa momsfrihet endast när bokningsraden uttryckligen har klassificerats.
        // Äldre bokningar med null/okänd moms behåller sin osäkerhet.
        private static string ProtectionVatText(Booking b)
        {
            var rows = b.BookingItems?.Where(x =>
                x.ServiceType == "CancellationProtection" && x.Status != "Avbokad").ToList();
            if (rows == null || rows.Count == 0) return "Ej aktuellt";
            return rows.All(x => x.VatClassification == "Exempt" && x.VatRate == 0m && x.VatAmount == 0m)
                ? "Momsfri försäkringstjänst (undantagen från moms)"
                : "Ej fastställd i underlaget";
        }

        private static decimal AccommodationTotal(Booking b) =>
            b.BookingItems == null ? b.TotalPrice :
            b.BookingItems.Where(x => x.ServiceType == "Accommodation").Sum(x => x.TotalAmount);

        private static decimal LodgingVat(Booking b) =>
            Math.Round(AccommodationTotal(b) * 12m / 112m, 2, MidpointRounding.AwayFromZero);

        private static string Money(decimal v) => v.ToString("N2", Swedish) + " kr";
        private static string Date(DateTime v) => v.ToString("yyyy-MM-dd", Swedish);
        private static string Html(string? s) => WebUtility.HtmlEncode(s ?? "");
        private static string Place(Booking b) =>
            string.IsNullOrWhiteSpace(b.AccommodationType)
                ? b.AccommodationNumber
                : $"{b.AccommodationType} · {b.AccommodationNumber}";

        private static string SubjectFor(Booking b) => b.Status switch
        {
            "Avbokad" => $"Din bokning är avbokad · {b.BookingNumber} | Fjälldalen Ski Center",
            "Preliminär" => $"Preliminär bokning · {b.BookingNumber} | Fjälldalen Ski Center",
            _ => $"Din bokningsbekräftelse · {b.BookingNumber} | Fjälldalen Ski Center"
        };

        private static string Heading(Booking b) => b.Status switch
        {
            "Avbokad" => "Din bokning är avbokad",
            "Preliminär" => "Din bokning är preliminär",
            _ => "Din vistelse är bokad!"
        };

        private static string Introduction(Booking b) => b.Status switch
        {
            "Avbokad" => "Vi bekräftar att din bokning har avbokats. Eventuell återbetalning hanteras separat av Ski-Center.",
            "Preliminär" => "Tack för din bokning! Vi har registrerat din förfrågan. Bokningen är preliminär och ännu inte definitiv.",
            _ => "Tack för att du väljer oss! Din bokning är registrerad som definitiv. Här hittar du alla viktiga uppgifter inför vistelsen."
        };

        private static DateTime FirstDue(Booking b) => b.CreatedAt.Date.AddDays(30);
        private static DateTime LastDue(Booking b) => b.CheckInDate.Date.AddDays(Protection(b) ? -5 : -30);
        private static bool Immediate(Booking b) => b.CreatedAt.Date >= b.CheckInDate.Date.AddDays(-30);
        private static decimal Deposit(Booking b) => Math.Round(b.TotalPrice * .20m, 2, MidpointRounding.AwayFromZero);

        // Befintligt metodnamn behålls för kompatibilitet med övrig kod.
        public static string BuildBody(Booking booking, Customer customer, IReadOnlyList<ExtraLine>? extras = null)
        {
            if (booking == null) throw new ArgumentNullException(nameof(booking));
            if (customer == null) throw new ArgumentNullException(nameof(customer));
            var s = new StringBuilder();
            s.AppendLine("FJÄLLDALEN SKI CENTER");
            s.AppendLine(Heading(booking).ToUpper(Swedish));
            s.AppendLine();
            s.AppendLine($"Hej {customer.Name}!");
            s.AppendLine(Introduction(booking));
            s.AppendLine();
            s.AppendLine("BOKNINGSUPPGIFTER");
            s.AppendLine($"Bokningsnummer: {booking.BookingNumber}");
            s.AppendLine($"Status: {booking.Status}");
            s.AppendLine($"Boende: {Place(booking)}");
            s.AppendLine($"Ankomst: {Date(booking.CheckInDate)}");
            s.AppendLine($"Avresa: {Date(booking.CheckOutDate)}");
            s.AppendLine($"Antal gäster: {booking.NumberOfGuests}");
            s.AppendLine($"Totalpris inkl. moms: {Money(booking.TotalPrice)}");
            if (booking.DiscountAmount > 0)
                s.AppendLine($"Rabatt, redan avdragen: {Money(booking.DiscountAmount)}");
            s.AppendLine($"Avbeställningsskydd: {(Protection(booking) ? "Ja (300 kr ingår i totalpriset)" : "Nej")}");
            if (customer.CustomerType == "Företagskund")
            {
                s.AppendLine($"Moms på logi 12 % (ingår i priset): {Money(LodgingVat(booking))}");
                if (Protection(booking)) s.AppendLine("Avbeställningsskydd: " + ProtectionVatText(booking));
            }
            s.AppendLine();
            if (booking.Status == "Avbokad")
            {
                s.AppendLine("AVBOKNING");
                s.AppendLine("Inga nya betalningar ska göras för denna bokning.");
                s.AppendLine("Eventuell återbetalning hanteras separat.");
            }
            else
            {
                s.AppendLine("BETALNINGSPLAN");
                if (Immediate(booking))
                    s.AppendLine($"Hela beloppet {Money(booking.TotalPrice)} förfaller direkt vid bokning.");
                else
                {
                    s.AppendLine($"Första betalning (20 %): {Money(Deposit(booking))}, senast {Date(FirstDue(booking))}");
                    s.AppendLine($"Slutbetalning (80 %): {Money(booking.TotalPrice - Deposit(booking))}, senast {Date(LastDue(booking))}");
                }
            }
            s.AppendLine();
            // S4-F04 och S4-F05: tillval och regler.
            AppendExtrasAndRulesText(s, booking, extras);
            s.AppendLine();
            s.AppendLine("Detta är ett automatiskt utskick. Du behöver inte svara på mejlet.");
            s.AppendLine("Vänliga hälsningar,");
            s.AppendLine("Fjälldalen Ski Center");
            return s.ToString();
        }

        // =========================================================
        // S4-F04: ARTIKELRADER FÖR UTRUSTNING OCH SKIDSKOLA
        // =========================================================

        public sealed record ExtraLine(string Area, string Text, string Period, decimal Amount);

        // Hämtar uthyrning och skidskola som är kopplade till bokningen.
        // Går det inte att läsa skickas mejlet ändå, utan tillval.
        private static async Task<List<ExtraLine>> LoadExtrasAsync(int bookingId)
        {
            var lines = new List<ExtraLine>();
            try
            {
                await using var db = new SkiCenterDbContextFactory()
                    .CreateDbContext(Array.Empty<string>());

                var rentals = await db.Rentals.AsNoTracking()
                    .Include(r => r.RentalItems)
                        .ThenInclude(i => i.EquipmentItem)
                            .ThenInclude(e => e!.EquipmentType)
                    .Where(r => r.BookingId == bookingId && r.Status != "Avbokad")
                    .ToListAsync();

                foreach (var rental in rentals)
                {
                    foreach (var item in rental.RentalItems.Where(i => i.Status != "Avbokad"))
                    {
                        var e = item.EquipmentItem;
                        string name = e == null
                            ? "Utrustning"
                            : string.Join(" ", new[] { e.EquipmentType?.Name, e.Brand, e.Model }
                                .Where(p => !string.IsNullOrWhiteSpace(p)));
                        if (e != null && !string.IsNullOrWhiteSpace(e.Size))
                            name += $", stl {e.Size}";
                        lines.Add(new ExtraLine("Utrustning", name,
                            $"{Date(rental.StartDate)} – {Date(rental.EndDate)}", item.TotalAmount));
                    }
                }

                var enrollments = await db.SkiSchoolEnrollments.AsNoTracking()
                    .Include(x => x.SkiSchoolCourse)
                        .ThenInclude(c => c!.SkiLesson)
                    .Where(x => x.BookingId == bookingId && x.Status != "Avbokad")
                    .ToListAsync();

                foreach (var enrollment in enrollments)
                {
                    var course = enrollment.SkiSchoolCourse;
                    string name = course?.SkiLesson?.Name ?? "Skidskola";
                    if (!string.IsNullOrWhiteSpace(enrollment.ParticipantName))
                        name += $" – {enrollment.ParticipantName}";
                    string period = course == null
                        ? ""
                        : $"{Date(course.StartDate)} – {Date(course.EndDate)}";
                    lines.Add(new ExtraLine("Skidskola", name, period, enrollment.CoursePrice));
                }

                // Enstaka lektioner (inte del av en kurs).
                var lessons = await db.SkiLessonParticipants.AsNoTracking()
                    .Include(x => x.SkiLessonSession)
                        .ThenInclude(se => se!.SkiLesson)
                    .Where(x => x.BookingId == bookingId && x.SkiSchoolEnrollmentId == null &&
                                x.Status != "Avbokad")
                    .ToListAsync();

                foreach (var lesson in lessons)
                {
                    var session = lesson.SkiLessonSession;
                    string name = session?.SkiLesson?.Name ?? "Skidlektion";
                    if (!string.IsNullOrWhiteSpace(lesson.ParticipantName))
                        name += $" – {lesson.ParticipantName}";
                    string period = session == null ? "" : session.StartDateTime.ToString("yyyy-MM-dd HH:mm", Swedish);
                    lines.Add(new ExtraLine("Skidskola", name, period, lesson.Price));
                }
            }
            catch
            {
                // Tillvalen får aldrig stoppa mejlet.
            }
            return lines;
        }

        // =========================================================
        // S4-F05: BOKNINGS- OCH AVBOKNINGSREGLER
        // =========================================================

        // Samma regler som systemet använder vid bokning och avbokning.
        private static List<string> Rules(Booking b)
        {
            var rules = new List<string>();

            rules.Add(Immediate(b)
                ? "Bokningen gjordes mindre än 30 dagar före ankomst. Hela beloppet betalas direkt."
                : $"20 % av totalpriset betalas senast {Date(FirstDue(b))}. Resten betalas senast {Date(LastDue(b))}.");

            rules.Add(Protection(b)
                ? $"Bokningen har avbeställningsskydd. Sista avbokningsdag är {Date(b.CheckInDate.Date.AddDays(-5))} (5 dagar före ankomst). De första 20 % av totalpriset återbetalas inte."
                : $"Bokningen har inget avbeställningsskydd. Sista avbokningsdag är {Date(b.CheckInDate.Date.AddDays(-30))} (30 dagar före ankomst).");

            rules.Add("Eventuell återbetalning hanteras manuellt av Ski-Center.");
            rules.Add("Utrustning och skidskola har egna priser och ingår inte i boendets totalpris.");
            return rules;
        }

        // Textversionen av mejlet.
        private static void AppendExtrasAndRulesText(StringBuilder s, Booking b, IReadOnlyList<ExtraLine>? extras)
        {
            if (b.Status == "Avbokad") return;

            if (extras != null && extras.Count > 0)
            {
                s.AppendLine();
                s.AppendLine("TILLVAL KOPPLADE TILL BOKNINGEN");
                foreach (var x in extras)
                    s.AppendLine($"{x.Area}: {x.Text} ({x.Period}) – {Money(x.Amount)}");
                s.AppendLine($"Summa tillval: {Money(extras.Sum(x => x.Amount))} (ingår inte i boendets totalpris)");
            }

            s.AppendLine();
            s.AppendLine("BOKNINGS- OCH AVBOKNINGSREGLER");
            foreach (string rule in Rules(b))
                s.AppendLine("• " + rule);
        }

        // HTML-versionen av mejlet.
        private static string ExtrasAndRulesHtml(Booking b, IReadOnlyList<ExtraLine>? extras)
        {
            if (b.Status == "Avbokad") return "";

            var html = new StringBuilder();

            if (extras != null && extras.Count > 0)
            {
                var rows = new StringBuilder();
                foreach (var x in extras)
                    rows.Append(Row($"{x.Area} · {x.Text}" + (x.Period.Length > 0 ? $" ({x.Period})" : ""), Money(x.Amount)));
                rows.Append(Row("Summa tillval (ingår inte i boendets totalpris)", Money(extras.Sum(x => x.Amount))));

                html.Append($@"<tr><td style=""padding:25px 38px 0"">
<h2 style=""margin:0 0 14px;color:#1E4F8C;font-size:17px"">Tillval kopplade till bokningen</h2>
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""border-collapse:collapse"">{rows}</table>
</td></tr>");
            }

            var items = new StringBuilder();
            foreach (string rule in Rules(b))
                items.Append($@"<li style=""margin:0 0 8px"">{Html(rule)}</li>");

            html.Append($@"<tr><td style=""padding:25px 38px 0"">
<h2 style=""margin:0 0 14px;color:#1E4F8C;font-size:17px"">Boknings- och avbokningsregler</h2>
<ul style=""margin:0;padding-left:20px;color:#475569;font-size:14px;line-height:1.7"">{items}</ul>
</td></tr>");

            return html.ToString();
        }

        private static string Row(string name, string value) => $@"
<tr>
  <td style=""padding:11px 0;border-bottom:1px solid #e9eef4;color:#64748b;font-size:14px;vertical-align:top"">{Html(name)}</td>
  <td align=""right"" style=""padding:11px 0;border-bottom:1px solid #e9eef4;color:#122c48;font-size:14px;font-weight:700;vertical-align:top"">{Html(value)}</td>
</tr>";

        public static string BuildHtmlBody(Booking booking, Customer customer, IReadOnlyList<ExtraLine>? extras = null)
        {
            if (booking == null) throw new ArgumentNullException(nameof(booking));
            if (customer == null) throw new ArgumentNullException(nameof(customer));

            string accent = booking.Status switch
            {
                "Avbokad" => "#b91c1c",
                "Preliminär" => "#9a6700",
                _ => "#047857"
            };
            string badgeBackground = booking.Status switch
            {
                "Avbokad" => "#fef2f2",
                "Preliminär" => "#fffbeb",
                _ => "#ecfdf5"
            };
            var bookingRows = new StringBuilder();
            bookingRows.Append(Row("Bokningsnummer", booking.BookingNumber));
            bookingRows.Append(Row("Status", booking.Status));
            bookingRows.Append(Row("Boende", Place(booking)));
            bookingRows.Append(Row("Ankomst", Date(booking.CheckInDate)));
            bookingRows.Append(Row("Avresa", Date(booking.CheckOutDate)));
            bookingRows.Append(Row("Antal gäster", booking.NumberOfGuests.ToString(Swedish)));
            bookingRows.Append(Row("Avbeställningsskydd", Protection(booking) ? "Ja · 300 kr ingår" : "Nej"));
            if (booking.DiscountAmount > 0)
                bookingRows.Append(Row("Rabatt (redan avdragen)", "− " + Money(booking.DiscountAmount)));
            if (customer.CustomerType == "Företagskund")
            {
                bookingRows.Append(Row("Moms på logi, 12 % (ingår)", Money(LodgingVat(booking))));
                if (Protection(booking))
                    bookingRows.Append(Row("Avbeställningsskyddets momsstatus", ProtectionVatText(booking)));
            }

            string payment;
            if (booking.Status == "Avbokad")
                payment = "<p style=\"margin:0;color:#475569;font-size:14px;line-height:1.8\">Bokningen är avbokad. Inga nya betalningar ska göras. Eventuell återbetalning hanteras separat.</p>";
            else if (Immediate(booking))
                payment = $@"<p style=""margin:0;color:#475569;font-size:14px;line-height:1.8"">Hela beloppet <strong style=""color:#123457"">{Html(Money(booking.TotalPrice))}</strong> förfaller direkt vid bokning.</p>";
            else
                payment = $@"<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""border-collapse:collapse"">
{Row("Första betalning · 20 %", Money(Deposit(booking)))}
{Row("Betalas senast", Date(FirstDue(booking)))}
{Row("Slutbetalning · 80 %", Money(booking.TotalPrice - Deposit(booking)))}
{Row("Betalas senast", Date(LastDue(booking)))}
</table>";

            return $@"<!DOCTYPE html>
<html lang=""sv""><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1""><title>{Html(Heading(booking))}</title></head>
<body style=""margin:0;padding:0;background-color:#eff4f8;font-family:Arial,Helvetica,sans-serif;color:#17324f"">
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""background-color:#eff4f8""><tr><td align=""center"" style=""padding:34px 12px"">
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""max-width:620px;background:#ffffff;border-collapse:separate;border-spacing:0;border-radius:14px;overflow:hidden"">
<tr><td style=""background:#1E4F8C;padding:34px 38px 29px;text-align:center"">
<div style=""font-size:12px;letter-spacing:5px;font-weight:700;color:#b4d4ee"">FJÄLLDALEN</div>
<div style=""font-size:27px;letter-spacing:2px;font-weight:800;color:#ffffff;margin-top:8px"">SKI CENTER</div>
<div style=""height:1px;background:#376283;margin:19px auto 0;max-width:220px""></div>
<div style=""font-size:12px;letter-spacing:2px;color:#b4d4ee;margin-top:16px"">VÄLKOMMEN TILL FJÄLLEN</div>
</td></tr>
<tr><td style=""padding:34px 38px 4px"">
<div style=""font-size:12px;letter-spacing:1.8px;font-weight:700;color:#5c7f9a;margin-bottom:10px"">DIN BOKNING · {Html(booking.BookingNumber)}</div>
<h1 style=""font-size:27px;line-height:1.28;margin:0 0 18px;color:#1E4F8C"">{Html(Heading(booking))}</h1>
<p style=""font-size:16px;line-height:1.6;margin:0 0 8px;color:#233f5b"">Hej {Html(customer.Name)}!</p>
<p style=""font-size:15px;line-height:1.8;margin:0 0 22px;color:#556678"">{Html(Introduction(booking))}</p>
<table role=""presentation"" cellspacing=""0"" cellpadding=""0""><tr><td style=""background:{badgeBackground};color:{accent};padding:10px 16px;border-radius:6px;font-size:13px;font-weight:700"">● {Html(booking.Status)}</td></tr></table>
</td></tr>
<tr><td style=""padding:23px 38px 0"">
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""background:#f7fafc;border:1px solid #e4ecf2;border-radius:10px""><tr><td style=""padding:24px"">
<h2 style=""margin:0 0 13px;color:#1E4F8C;font-size:17px"">Bokningsöversikt</h2>
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""border-collapse:collapse"">{bookingRows}</table>
</td></tr></table>
</td></tr>
<tr><td style=""padding:24px 38px 0"">
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""background:#1E4F8C;border-radius:9px""><tr>
<td style=""padding:19px 22px;color:#d0e4f3;font-size:14px"">Totalt inklusive moms</td>
<td align=""right"" style=""padding:19px 22px;color:#ffffff;font-size:23px;font-weight:700;white-space:nowrap"">{Html(Money(booking.TotalPrice))}</td>
</tr></table>
</td></tr>
<tr><td style=""padding:25px 38px 0"">
<h2 style=""margin:0 0 14px;color:#1E4F8C;font-size:17px"">{(booking.Status == "Avbokad" ? "Information om avbokning" : "Betalningsplan")}</h2>
{payment}
</td></tr>
{ExtrasAndRulesHtml(booking, extras)}
<tr><td style=""padding:30px 38px 34px"">
<table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""background:#edf5fb;border-left:4px solid #2c79aa;border-radius:4px""><tr><td style=""padding:16px 18px;color:#325572;font-size:13px;line-height:1.7"">Detta mejl skickas automatiskt från vårt bokningssystem. Du behöver inte svara på det.</td></tr></table>
<p style=""margin:25px 0 0;font-size:14px;color:#475569;line-height:1.8"">Vänliga hälsningar,<br><strong style=""color:#1E4F8C"">Fjälldalen Ski Center</strong></p>
</td></tr>
<tr><td align=""center"" style=""padding:20px 30px;background:#e7eef4;color:#698096;font-size:11px;line-height:1.8"">FJÄLLDALEN SKI CENTER<br>Automatisk bokningsinformation · {Html(booking.BookingNumber)}</td></tr>
</table>
</td></tr></table>
</body></html>";
        }
    }
}