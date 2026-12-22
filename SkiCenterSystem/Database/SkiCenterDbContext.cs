using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SkiCenterSystem.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Database
{
    public class SkiCenterDbContext : DbContext
    {
        public SkiCenterDbContext(
            DbContextOptions<SkiCenterDbContext> options)
            : base(options)
        {
        }

        // Automatisk revisionslogg för centrala verksamhetshändelser.
        // Kundhändelser loggas redan i CustomerRepository och ingår därför inte här.
        private sealed class PendingAudit
        {
            public EntityEntry Entry { get; init; } = null!;
            public string EntityName { get; init; } = "";
            public string Action { get; init; } = "";
            public string Detail { get; init; } = "";
            public int? OriginalKey { get; init; }
        }

        private static readonly HashSet<Type> AuditedEntities = new()
        {
            typeof(Booking), typeof(BookingItem), typeof(Payment),
            typeof(Rental), typeof(RentalItem), typeof(EquipmentItem),
            typeof(SkiSchoolCourse), typeof(SkiSchoolEnrollment),
            typeof(SkiSchoolRefund), typeof(SkiLessonSession)
        };

        private List<PendingAudit> CollectAuditEvents()
        {
            ChangeTracker.DetectChanges();
            var result = new List<PendingAudit>();
            foreach (var entry in ChangeTracker.Entries())
            {
                if (!AuditedEntities.Contains(entry.Entity.GetType())) continue;
                if (entry.State != EntityState.Added &&
                    entry.State != EntityState.Modified &&
                    entry.State != EntityState.Deleted) continue;

                var changed = entry.State == EntityState.Modified
                    ? entry.Properties.Where(x => x.IsModified &&
                        !Equals(x.OriginalValue, x.CurrentValue))
                        .Select(x => x.Metadata.Name).ToArray()
                    : Array.Empty<string>();
                if (entry.State == EntityState.Modified && changed.Length == 0) continue;

                var pk = entry.Metadata.FindPrimaryKey()?.Properties.FirstOrDefault();
                var key = pk == null ? null : entry.Property(pk.Name);
                int? oldId = null;
                if (key?.CurrentValue is int n && n > 0) oldId = n;
                var action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Deleted => "Delete",
                    _ => "Update"
                };
                var typeName = entry.Metadata.ClrType.Name;
                var detail = changed.Length > 0
                    ? $"Ändrade fält: {string.Join(", ", changed)}."
                    : action == "Create" ? "Post registrerad." : "Post borttagen.";
                // Inga personuppgifter, betalningsreferenser eller fältvärden i loggen.
                result.Add(new PendingAudit
                {
                    Entry = entry,
                    EntityName = typeName,
                    Action = action,
                    Detail = detail,
                    OriginalKey = oldId
                });
            }
            return result;
        }

        private void AddAuditEntries(IEnumerable<PendingAudit> events)
        {
            foreach (var evt in events)
            {
                var key = evt.Entry.Metadata.FindPrimaryKey()?.Properties.FirstOrDefault();
                var id = evt.OriginalKey;
                if (id == null && key != null &&
                    evt.Entry.Property(key.Name).CurrentValue is int generatedId && generatedId > 0)
                    id = generatedId;

                AuditLogs.Add(new AuditLog
                {
                    UserId = CurrentUserService.UserId,
                    EntityType = evt.EntityName,
                    EntityId = id,
                    Action = evt.Action,
                    Description = evt.Detail,
                    CreatedAt = DateTime.Now
                });
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            // Sällsynt specialfall: EF-anrop som avsiktligt behåller spårningstillståndet.
            if (!acceptAllChangesOnSuccess) return base.SaveChanges(false);
            var events = CollectAuditEvents();
            if (events.Count == 0) return base.SaveChanges(true);

            using var transaction = Database.CurrentTransaction == null
                ? Database.BeginTransaction() : null;
            var count = base.SaveChanges(true);
            AddAuditEntries(events);
            base.SaveChanges(true);
            transaction?.Commit();
            return count;
        }

        public override int SaveChanges() => SaveChanges(true);

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            if (!acceptAllChangesOnSuccess)
                return await base.SaveChangesAsync(false, cancellationToken);
            var events = CollectAuditEvents();
            if (events.Count == 0)
                return await base.SaveChangesAsync(true, cancellationToken);

            await using var transaction = Database.CurrentTransaction == null
                ? await Database.BeginTransactionAsync(cancellationToken) : null;
            var count = await base.SaveChangesAsync(true, cancellationToken);
            AddAuditEntries(events);
            await base.SaveChangesAsync(true, cancellationToken);
            if (transaction != null) await transaction.CommitAsync(cancellationToken);
            return count;
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => SaveChangesAsync(true, cancellationToken);

        // Kunder och bokningar
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<BookingItem> BookingItems { get; set; }

        // Historik för automatiska bokningsmejl
        public DbSet<BookingEmailLog> BookingEmailLogs { get; set; }

        // Boende
        public DbSet<AccommodationType> AccommodationTypes { get; set; }
        public DbSet<Accommodation> Accommodations { get; set; }

        // Konferens
        public DbSet<ConferenceRoom> ConferenceRooms { get; set; }

        // Priser och betalningar
        public DbSet<PriceList> PriceLists { get; set; }
        public DbSet<Price> Prices { get; set; }
        public DbSet<Payment> Payments { get; set; }

        // Skidshop
        public DbSet<EquipmentType> EquipmentTypes { get; set; }
        public DbSet<EquipmentItem> EquipmentItems { get; set; }
        public DbSet<Rental> Rentals { get; set; }
        public DbSet<RentalItem> RentalItems { get; set; }

        // Skidskola
        public DbSet<Instructor> Instructors { get; set; }
        public DbSet<SkiLesson> SkiLessons { get; set; }
        public DbSet<SkiLessonSession> SkiLessonSessions { get; set; }
        public DbSet<SkiLessonParticipant> SkiLessonParticipants { get; set; }
        public DbSet<SkiSchoolCourse> SkiSchoolCourses { get; set; }
        public DbSet<SkiSchoolEnrollment> SkiSchoolEnrollments { get; set; }
        public DbSet<SkiSchoolRefund> SkiSchoolRefunds { get; set; }

        // Ekonomi
        public DbSet<AccountingExport> AccountingExports { get; set; }
        public DbSet<AccountingExportLine> AccountingExportLines { get; set; }

        // Loggning
        public DbSet<AuditLog> AuditLogs { get; set; }

        // Notiser
        public DbSet<Notification> Notifications { get; set; }

        // Administratör: användarkonton och roller (komplettering)
        public DbSet<User> Users { get; set; }

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // =========================
            // CUSTOMER
            // =========================

            modelBuilder.Entity<Customer>()
                .HasKey(c => c.CustomerId);

            modelBuilder.Entity<Customer>()
                .Property(c => c.Name)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<Customer>()
                .Property(c => c.Email)
                .HasMaxLength(200);

            modelBuilder.Entity<Customer>()
                .Property(c => c.Phone)
                .HasMaxLength(50);

            modelBuilder.Entity<Customer>()
                .Property(c => c.Discount)
                .HasPrecision(10, 2);

            modelBuilder.Entity<Customer>()
                .Property(c => c.CreditLimit)
                .HasPrecision(18, 2);

            // =========================
            // BOOKING
            // =========================

            modelBuilder.Entity<Booking>()
                .HasKey(b => b.BookingId);

            modelBuilder.Entity<Booking>()
                .HasIndex(b => b.BookingNumber)
                .IsUnique();

            modelBuilder.Entity<Booking>()
                .Property(b => b.BookingNumber)
                .HasMaxLength(50);

            modelBuilder.Entity<Booking>()
                .Property(b => b.TotalPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Booking>()
                .Property(b => b.DiscountAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Booking>()
                .Property(b => b.VatAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.Customer)
                .WithMany(c => c.Bookings)
                .HasForeignKey(b => b.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // BOOKING EMAIL LOG
            // =========================

            modelBuilder.Entity<BookingEmailLog>()
                .HasKey(x => x.BookingEmailLogId);

            modelBuilder.Entity<BookingEmailLog>()
                .Property(x => x.RecipientEmail)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<BookingEmailLog>()
                .Property(x => x.EmailType)
                .HasMaxLength(40)
                .IsRequired();

            modelBuilder.Entity<BookingEmailLog>()
                .Property(x => x.Status)
                .HasMaxLength(30)
                .IsRequired();

            modelBuilder.Entity<BookingEmailLog>()
                .Property(x => x.ErrorMessage)
                .HasMaxLength(2000);

            modelBuilder.Entity<BookingEmailLog>()
                .HasOne(x => x.Booking)
                .WithMany(b => b.EmailLogs)
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BookingEmailLog>()
                .HasIndex(x => new { x.BookingId, x.CreatedAt });

            // =========================
            // BOOKING ITEM
            // =========================

            modelBuilder.Entity<BookingItem>()
                .HasKey(bi => bi.BookingItemId);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.UnitPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.DiscountAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.VatRate)
                .HasPrecision(5, 2);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.VatAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.VatClassification)
                .HasMaxLength(24);

            modelBuilder.Entity<BookingItem>()
                .Property(bi => bi.TotalAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<BookingItem>()
                .HasOne(bi => bi.Booking)
                .WithMany(b => b.BookingItems)
                .HasForeignKey(bi => bi.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BookingItem>()
                .HasOne(bi => bi.Accommodation)
                .WithMany()
                .HasForeignKey(bi => bi.AccommodationId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // ACCOMMODATION
            // =========================

            modelBuilder.Entity<AccommodationType>()
                .HasKey(at => at.AccommodationTypeId);

            modelBuilder.Entity<Accommodation>()
                .HasKey(a => a.AccommodationId);

            modelBuilder.Entity<Accommodation>()
                .HasIndex(a => a.AccommodationNumber)
                .IsUnique();

            modelBuilder.Entity<Accommodation>()
                .HasOne(a => a.AccommodationType)
                .WithMany(at => at.Accommodations)
                .HasForeignKey(a => a.AccommodationTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // CONFERENCE ROOM
            // =========================

            modelBuilder.Entity<ConferenceRoom>()
                .HasKey(cr => cr.ConferenceRoomId);

            modelBuilder.Entity<ConferenceRoom>()
                .HasIndex(cr => cr.RoomNumber)
                .IsUnique();

            modelBuilder.Entity<ConferenceRoom>()
                .Property(cr => cr.RoomNumber)
                .HasMaxLength(50)
                .IsRequired();

            modelBuilder.Entity<ConferenceRoom>()
                .Property(cr => cr.RoomType)
                .HasMaxLength(100)
                .IsRequired();

            // =========================
            // PRICE
            // =========================

            modelBuilder.Entity<PriceList>()
                .HasKey(pl => pl.PriceListId);

            modelBuilder.Entity<Price>()
                .HasKey(p => p.PriceId);

            modelBuilder.Entity<Price>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Price>()
                .Property(p => p.VatRate)
                .HasPrecision(5, 2);

            modelBuilder.Entity<Price>()
                .HasOne(p => p.PriceList)
                .WithMany(pl => pl.Prices)
                .HasForeignKey(p => p.PriceListId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Price>()
                .HasOne(p => p.AccommodationType)
                .WithMany()
                .HasForeignKey(p => p.AccommodationTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Skidshop: valfri utrustningskategori, produktkod och antal hyrdagar.
            // Produktkod används även för paket och modeller, t.ex. Lynx/Yamaha.
            modelBuilder.Entity<Price>()
                .HasOne(p => p.EquipmentType)
                .WithMany()
                .HasForeignKey(p => p.EquipmentTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Price>()
                .Property(p => p.ProductCode)
                .HasMaxLength(80);

            modelBuilder.Entity<Price>()
                .HasIndex(p => new { p.ServiceType, p.ProductCode, p.RentalDays });

            // =========================
            // PAYMENT
            // =========================

            modelBuilder.Entity<Payment>()
                .HasKey(p => p.PaymentId);

            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            // En betalning kan kopplas till en boendebokning.
            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Booking)
                .WithMany(b => b.Payments)
                .HasForeignKey(p => p.BookingId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // En betalning kan också kopplas till en fristående skidshopsuthyrning.
            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Rental)
                .WithMany(r => r.Payments)
                .HasForeignKey(p => p.RentalId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // Skidskola: En betalning kan kopplas till en deltagarbokning.
            modelBuilder.Entity<Payment>()
                .HasOne(p => p.SkiSchoolEnrollment)
                .WithMany()
                .HasForeignKey(p => p.SkiSchoolEnrollmentId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // EQUIPMENT
            // =========================

            modelBuilder.Entity<EquipmentType>()
                .HasKey(et => et.EquipmentTypeId);

            modelBuilder.Entity<EquipmentItem>()
                .HasKey(ei => ei.EquipmentItemId);

            modelBuilder.Entity<EquipmentItem>()
                .HasIndex(ei => ei.ItemNumber)
                .IsUnique();

            modelBuilder.Entity<EquipmentItem>()
                .HasOne(ei => ei.EquipmentType)
                .WithMany(et => et.EquipmentItems)
                .HasForeignKey(ei => ei.EquipmentTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // RENTAL
            // =========================

            modelBuilder.Entity<Rental>()
                .HasKey(r => r.RentalId);

            modelBuilder.Entity<Rental>()
                .HasIndex(r => r.RentalNumber)
                .IsUnique();

            modelBuilder.Entity<Rental>()
                .Property(r => r.TotalPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Rental>()
                .HasOne(r => r.Customer)
                .WithMany()
                .HasForeignKey(r => r.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Rental>()
                .HasOne(r => r.Booking)
                .WithMany()
                .HasForeignKey(r => r.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RentalItem>()
                .HasKey(ri => ri.RentalItemId);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.UnitPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.DiscountAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.TotalAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.VatRate)
                .HasPrecision(5, 2);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.VatAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.VatClassification)
                .HasMaxLength(24);

            // Datum då ett specifikt exemplar lämnades ut eller återlämnades.
            // DateTime? blir valfria kolumner i databasen.
            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.HandedOutAt);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.ReturnedAt);

            // Skadeanmärkning och markering per uthyrt exemplar.
            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.DamageNotes)
                .HasMaxLength(2000);

            modelBuilder.Entity<RentalItem>()
                .Property(ri => ri.IsDamaged);

            modelBuilder.Entity<RentalItem>()
                .HasOne(ri => ri.Rental)
                .WithMany(r => r.RentalItems)
                .HasForeignKey(ri => ri.RentalId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RentalItem>()
                .HasOne(ri => ri.EquipmentItem)
                .WithMany()
                .HasForeignKey(ri => ri.EquipmentItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // SKI SCHOOL
            // =========================

            modelBuilder.Entity<Instructor>()
                .HasKey(i => i.InstructorId);

            modelBuilder.Entity<SkiLesson>()
                .HasKey(sl => sl.SkiLessonId);

            modelBuilder.Entity<SkiLesson>()
                .Property(sl => sl.PricePerPerson)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SkiLessonSession>()
                .HasKey(s => s.SkiLessonSessionId);

            modelBuilder.Entity<SkiLessonSession>()
                .HasOne(s => s.SkiLesson)
                .WithMany(sl => sl.Sessions)
                .HasForeignKey(s => s.SkiLessonId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkiLessonSession>()
                .HasOne(s => s.Instructor)
                .WithMany(i => i.SkiLessonSessions)
                .HasForeignKey(s => s.InstructorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Kursbokning: gammal skidskoledata fungerar vidare med nullable FK.
            modelBuilder.Entity<SkiSchoolCourse>()
                .HasKey(c => c.SkiSchoolCourseId);
            modelBuilder.Entity<SkiSchoolCourse>()
                .HasOne(c => c.SkiLesson)
                .WithMany()
                .HasForeignKey(c => c.SkiLessonId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SkiSchoolCourse>()
                .HasMany(c => c.Sessions)
                .WithOne(s => s.SkiSchoolCourse)
                .HasForeignKey(s => s.SkiSchoolCourseId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .HasKey(e => e.SkiSchoolEnrollmentId);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .Property(e => e.CoursePrice).HasPrecision(18, 2);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .Property(e => e.VatRate).HasPrecision(5, 2);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .Property(e => e.VatAmount).HasPrecision(18, 2);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .Property(e => e.VatClassification).HasMaxLength(24);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .HasOne(e => e.SkiSchoolCourse)
                .WithMany(c => c.Enrollments)
                .HasForeignKey(e => e.SkiSchoolCourseId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .HasOne(e => e.Booking)
                .WithMany()
                .HasForeignKey(e => e.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<SkiSchoolEnrollment>()
                .HasMany(e => e.SessionAttendances)
                .WithOne(p => p.SkiSchoolEnrollment)
                .HasForeignKey(p => p.SkiSchoolEnrollmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // Separat historik över manuellt genomförda återbetalningar.
            // Ursprungliga Payment-poster behålls oförändrade.
            modelBuilder.Entity<SkiSchoolRefund>()
                .HasKey(r => r.SkiSchoolRefundId);

            modelBuilder.Entity<SkiSchoolRefund>()
                .Property(r => r.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SkiSchoolRefund>()
                .HasOne(r => r.SkiSchoolEnrollment)
                .WithMany()
                .HasForeignKey(r => r.SkiSchoolEnrollmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkiSchoolRefund>()
                .HasOne(r => r.Payment)
                .WithMany()
                .HasForeignKey(r => r.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkiLessonParticipant>()
                .HasKey(sp => sp.SkiLessonParticipantId);

            modelBuilder.Entity<SkiLessonParticipant>()
                .Property(sp => sp.Price)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SkiLessonParticipant>()
                .HasOne(sp => sp.SkiLessonSession)
                .WithMany(s => s.Participants)
                .HasForeignKey(sp => sp.SkiLessonSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SkiLessonParticipant>()
                .HasOne(sp => sp.Customer)
                .WithMany()
                .HasForeignKey(sp => sp.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkiLessonParticipant>()
                .HasOne(sp => sp.Booking)
                .WithMany()
                .HasForeignKey(sp => sp.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // ACCOUNTING
            // =========================

            modelBuilder.Entity<AccountingExport>()
                .HasKey(ae => ae.AccountingExportId);

            modelBuilder.Entity<AccountingExport>()
                .HasIndex(ae => ae.ExportNumber)
                .IsUnique();

            modelBuilder.Entity<AccountingExportLine>()
                .HasKey(ael => ael.AccountingExportLineId);

            modelBuilder.Entity<AccountingExportLine>()
                .Property(ael => ael.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<AccountingExportLine>()
                .Property(ael => ael.VatAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<AccountingExportLine>()
                .HasOne(ael => ael.AccountingExport)
                .WithMany(ae => ae.Lines)
                .HasForeignKey(ael => ael.AccountingExportId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AccountingExportLine>()
                .HasOne(ael => ael.Booking)
                .WithMany()
                .HasForeignKey(ael => ael.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            // =========================
            // AUDIT LOG
            // =========================

            modelBuilder.Entity<AuditLog>()
                .HasKey(al => al.AuditLogId);

            // =========================
            // NOTIFICATION
            // =========================

            modelBuilder.Entity<Notification>()
                .HasKey(n => n.NotificationId);

            modelBuilder.Entity<Notification>()
                .Property(n => n.Category)
                .HasMaxLength(100)
                .IsRequired();

            modelBuilder.Entity<Notification>()
                .Property(n => n.Title)
                .HasMaxLength(200)
                .IsRequired();

            modelBuilder.Entity<Notification>()
                .Property(n => n.Message)
                .HasMaxLength(1000);

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new
                {
                    n.UserId,
                    n.IsRead,
                    n.Category
                });

            // =========================
            // USER (Administratör – komplettering)
            // =========================

            modelBuilder.Entity<User>()
                .HasKey(u => u.UserId);

            modelBuilder.Entity<User>()
                .Property(u => u.Username)
                .HasMaxLength(50)
                .IsRequired();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<User>()
                .Property(u => u.PasswordHash)
                .HasMaxLength(200)
                .IsRequired();

            // Rollen sparas som text, t.ex. "Reception".
            modelBuilder.Entity<User>()
                .Property(u => u.Role)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            modelBuilder.Entity<User>()
                .Property(u => u.FullName)
                .HasMaxLength(150);

            modelBuilder.Entity<User>()
                .Property(u => u.Email)
                .HasMaxLength(200);

            // De fem gamla kontona, samma UserId 1–5 och lösenord 1234 (som hash).
            DateTime seedCreatedAt = new DateTime(2026, 10, 22);
            modelBuilder.Entity<User>().HasData(
                new User
                {
                    UserId = 1,
                    Username = "reception1",
                    PasswordHash = "PBKDF2-SHA256$100000$ENac5EWsJBT5zoggRDxo7Q==$YDIbZERk0DEa8vhS+5GHcs9bc4YQJRc/UzpcD89onMY=",
                    Role = UserRole.Reception,
                    FullName = "Reception (gemensamt konto)",
                    Email = "",
                    IsActive = true,
                    CreatedAt = seedCreatedAt
                },
                new User
                {
                    UserId = 2,
                    Username = "skishop1",
                    PasswordHash = "PBKDF2-SHA256$100000$mtt7cKwMsJzAxDRHsf6CGA==$XZSN5zfguq6oZvObaDH9BNDgLJA3UWla0xqtQRGBZpY=",
                    Role = UserRole.Skidshop,
                    FullName = "Skidshop (gemensamt konto)",
                    Email = "",
                    IsActive = true,
                    CreatedAt = seedCreatedAt
                },
                new User
                {
                    UserId = 3,
                    Username = "ekonomi1",
                    PasswordHash = "PBKDF2-SHA256$100000$ukWyjHDv8MZlIKkTS+UnCg==$f9N6vZB6Yg8eCcuJL1G9g+SA7R3SRWJGDHRlRN5Fin0=",
                    Role = UserRole.Ekonomi,
                    FullName = "Ekonomi (gemensamt konto)",
                    Email = "",
                    IsActive = true,
                    CreatedAt = seedCreatedAt
                },
                new User
                {
                    UserId = 4,
                    Username = "chef1",
                    PasswordHash = "PBKDF2-SHA256$100000$iDhDjqQ2uqr5A0G2lhuD4A==$0UkeahEHycK97B8fo2p1dBudvkZdTT5iZmkrwV4AR7A=",
                    Role = UserRole.Chef,
                    FullName = "Chef (gemensamt konto)",
                    Email = "",
                    IsActive = true,
                    CreatedAt = seedCreatedAt
                },
                new User
                {
                    UserId = 5,
                    Username = "admin1",
                    PasswordHash = "PBKDF2-SHA256$100000$Nuk6pwXSWtB0KidkP489xA==$lb/ZefQu3IPDAzqVVoS7zzMZD9niTsrtrQA1kUHRXr0=",
                    Role = UserRole.Administrator,
                    FullName = "Administratör (gemensamt konto)",
                    Email = "",
                    IsActive = true,
                    CreatedAt = seedCreatedAt
                });
        }
    }
}