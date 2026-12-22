using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Data
{
    public class AccommodationRepository
    {
        private readonly SkiCenterDbContextFactory _contextFactory;

        public AccommodationRepository()
        {
            _contextFactory = new SkiCenterDbContextFactory();
        }

        public async Task<List<Accommodation>> GetAllAccommodationsAsync()
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Accommodations
                .AsNoTracking()
                .Include(a => a.AccommodationType)
                .OrderBy(a => a.AccommodationNumber)
                .ToListAsync();
        }

        public async Task<Accommodation?> GetAccommodationByIdAsync(
            int accommodationId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Accommodations
                .AsNoTracking()
                .Include(a => a.AccommodationType)
                .FirstOrDefaultAsync(
                    a => a.AccommodationId == accommodationId);
        }

        public async Task<List<Accommodation>> SearchAccommodationsAsync(
            string searchText)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            searchText = searchText?.Trim() ?? "";

            IQueryable<Accommodation> query =
                context.Accommodations
                    .AsNoTracking()
                    .Include(a => a.AccommodationType);

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                query = query.Where(a =>
                    a.AccommodationNumber.Contains(searchText) ||
                    a.Status.Contains(searchText) ||
                    a.Description.Contains(searchText) ||
                    (a.AccommodationType != null &&
                     a.AccommodationType.Name.Contains(searchText)));
            }

            return await query
                .OrderBy(a => a.AccommodationNumber)
                .ToListAsync();
        }

        public async Task<List<AccommodationType>>
            GetAllAccommodationTypesAsync()
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.AccommodationTypes
                .AsNoTracking()
                .OrderBy(at => at.Name)
                .ToListAsync();
        }

        // Hämtar alla boenden som är lediga
        // mellan angivet inchecknings- och utcheckningsdatum.
        public async Task<List<Accommodation>>
            GetAvailableAccommodationsAsync(
                DateTime startDate,
                DateTime endDate)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            DateTime fromDate = startDate.Date;
            DateTime toDate = endDate.Date;

            if (toDate <= fromDate)
            {
                throw new ArgumentException(
                    "Utcheckningsdatum måste vara efter incheckningsdatum.");
            }

            return await context.Accommodations
                .AsNoTracking()
                .Include(a => a.AccommodationType)
                .Where(a =>
                    a.IsActive &&
                    a.Status != "Ur drift" &&

                    !context.BookingItems.Any(bi =>
                        bi.AccommodationId ==
                            a.AccommodationId &&

                        bi.StartDate < toDate &&

                        bi.EndDate > fromDate &&

                        bi.Status != "Avbokad"))
                .OrderBy(a => a.AccommodationNumber)
                .ToListAsync();
        }

        // Kontrollerar om ett specifikt boende
        // är ledigt under en viss period.
        public async Task<bool>
            IsAccommodationAvailableAsync(
                int accommodationId,
                DateTime startDate,
                DateTime endDate)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            DateTime fromDate = startDate.Date;
            DateTime toDate = endDate.Date;

            if (toDate <= fromDate)
            {
                return false;
            }

            // Först kontrollerar vi att boendet
            // finns, är aktivt och inte är ur drift.
            bool accommodationCanBeUsed =
                await context.Accommodations.AnyAsync(a =>
                    a.AccommodationId == accommodationId &&
                    a.IsActive &&
                    a.Status != "Ur drift");

            if (!accommodationCanBeUsed)
            {
                return false;
            }

            // Kontrollera om det redan finns
            // en bokning som överlappar perioden.
            bool hasOverlappingBooking =
                await context.BookingItems.AnyAsync(bi =>
                    bi.AccommodationId ==
                        accommodationId &&

                    bi.StartDate < toDate &&

                    bi.EndDate > fromDate &&

                    bi.Status != "Avbokad");

            return !hasOverlappingBooking;
        }

        public async Task AddAccommodationAsync(
            Accommodation accommodation)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            bool numberExists =
                await context.Accommodations.AnyAsync(
                    a => a.AccommodationNumber ==
                         accommodation.AccommodationNumber);

            if (numberExists)
            {
                throw new InvalidOperationException(
                    "Det finns redan ett boende med detta boendenummer.");
            }

            accommodation.AccommodationId = 0;

            context.Accommodations.Add(accommodation);

            await context.SaveChangesAsync();
        }

        public async Task UpdateAccommodationAsync(
            Accommodation accommodation)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            Accommodation? existingAccommodation =
                await context.Accommodations
                    .FirstOrDefaultAsync(
                        a => a.AccommodationId ==
                             accommodation.AccommodationId);

            if (existingAccommodation == null)
            {
                throw new InvalidOperationException(
                    "Boendet kunde inte hittas i databasen.");
            }

            bool numberExists =
                await context.Accommodations.AnyAsync(
                    a => a.AccommodationNumber ==
                         accommodation.AccommodationNumber &&
                         a.AccommodationId !=
                         accommodation.AccommodationId);

            if (numberExists)
            {
                throw new InvalidOperationException(
                    "Det finns redan ett annat boende med detta boendenummer.");
            }

            existingAccommodation.AccommodationNumber =
                accommodation.AccommodationNumber;

            existingAccommodation.AccommodationTypeId =
                accommodation.AccommodationTypeId;

            existingAccommodation.Capacity =
                accommodation.Capacity;

            existingAccommodation.Status =
                accommodation.Status;

            existingAccommodation.Description =
                accommodation.Description;

            existingAccommodation.IsActive =
                accommodation.IsActive;

            await context.SaveChangesAsync();
        }

        public async Task DeleteAccommodationAsync(
            int accommodationId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            Accommodation? accommodation =
                await context.Accommodations
                    .FirstOrDefaultAsync(
                        a => a.AccommodationId ==
                             accommodationId);

            if (accommodation == null)
            {
                return;
            }

            context.Accommodations.Remove(
                accommodation);

            await context.SaveChangesAsync();
        }
        // Boendelistan utan campingplatser. Två enkla frågor i stället för en JOIN,
        // eftersom JOIN-frågan ibland tog cirka 25 sekunder (flyttad från AccommodationsView).
        public async Task<List<Accommodation>> GetAccommodationListWithoutCampingAsync()
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            var types = await context.AccommodationTypes
                .AsNoTracking()
                .ToListAsync();

            var accommodations = await context.Accommodations
                .AsNoTracking()
                .Where(a => !a.AccommodationNumber.StartsWith("Camp"))
                .OrderBy(a => a.AccommodationNumber)
                .ToListAsync();

            // Kopplar rätt boendetyp till varje boende
            var typesById = types.ToDictionary(t => t.AccommodationTypeId);
            foreach (var accommodation in accommodations)
            {
                if (typesById.TryGetValue(accommodation.AccommodationTypeId, out var type))
                    accommodation.AccommodationType = type;
            }

            return accommodations;
        }

    }

} 
