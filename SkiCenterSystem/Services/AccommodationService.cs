using SkiCenterSystem.Data;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    public class AccommodationService
    {
        private readonly AccommodationRepository accommodationRepository;

        public AccommodationService()
        {
            accommodationRepository =
                new AccommodationRepository();
        }

        public async Task<List<Accommodation>>
            GetAllAccommodationsAsync()
        {
            return await accommodationRepository
                .GetAllAccommodationsAsync();
        }

        // Boendelistan till AccommodationsView (campingplatser är dolda)
        public async Task<List<Accommodation>>
            GetAccommodationListWithoutCampingAsync()
        {
            return await accommodationRepository
                .GetAccommodationListWithoutCampingAsync();
        }

        public async Task<Accommodation?>
            GetAccommodationByIdAsync(
                int accommodationId)
        {
            return await accommodationRepository
                .GetAccommodationByIdAsync(
                    accommodationId);
        }

        public async Task<List<Accommodation>>
            SearchAccommodationsAsync(
                string searchText)
        {
            return await accommodationRepository
                .SearchAccommodationsAsync(
                    searchText);
        }

        public async Task<List<AccommodationType>>
            GetAllAccommodationTypesAsync()
        {
            return await accommodationRepository
                .GetAllAccommodationTypesAsync();
        }

        public async Task<List<Accommodation>>
            GetAvailableAccommodationsAsync(
                DateTime startDate,
                DateTime endDate)
        {
            ValidateDatePeriod(
                startDate,
                endDate);

            return await accommodationRepository
                .GetAvailableAccommodationsAsync(
                    startDate,
                    endDate);
        }

        public async Task<bool>
            IsAccommodationAvailableAsync(
                int accommodationId,
                DateTime startDate,
                DateTime endDate)
        {
            if (accommodationId <= 0)
            {
                throw new ArgumentException(
                    "Ett giltigt boende måste väljas.");
            }

            ValidateDatePeriod(
                startDate,
                endDate);

            return await accommodationRepository
                .IsAccommodationAvailableAsync(
                    accommodationId,
                    startDate,
                    endDate);
        }

        public async Task AddAccommodationAsync(
            Accommodation accommodation)
        {
            ValidateAccommodation(
                accommodation);

            await accommodationRepository
                .AddAccommodationAsync(
                    accommodation);
        }

        public async Task UpdateAccommodationAsync(
            Accommodation accommodation)
        {
            ValidateAccommodation(
                accommodation);

            await accommodationRepository
                .UpdateAccommodationAsync(
                    accommodation);
        }

        public async Task DeleteAccommodationAsync(
            int accommodationId)
        {
            await accommodationRepository
                .DeleteAccommodationAsync(
                    accommodationId);
        }

        private void ValidateAccommodation(
            Accommodation accommodation)
        {
            if (string.IsNullOrWhiteSpace(
                    accommodation.AccommodationNumber))
            {
                throw new ArgumentException(
                    "Boendenummer måste anges.");
            }

            if (accommodation.AccommodationTypeId <= 0)
            {
                throw new ArgumentException(
                    "En boendetyp måste väljas.");
            }

            if (accommodation.Capacity <= 0)
            {
                throw new ArgumentException(
                    "Kapaciteten måste vara minst 1 person.");
            }

            if (string.IsNullOrWhiteSpace(
                    accommodation.Status))
            {
                throw new ArgumentException(
                    "Status måste anges.");
            }
        }

        private void ValidateDatePeriod(
            DateTime startDate,
            DateTime endDate)
        {
            if (endDate.Date <= startDate.Date)
            {
                throw new ArgumentException(
                    "Utcheckningsdatum måste vara efter incheckningsdatum.");
            }
        }
    }
}