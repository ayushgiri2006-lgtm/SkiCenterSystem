using SkiCenterSystem.Data;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    public class BookingService
    {
        public const decimal PrivateCustomerCreditLimit = 12000m;

        private readonly BookingRepository bookingRepository;

        public BookingService()
        {
            bookingRepository = new BookingRepository();
        }

        public async Task<List<Booking>> GetAllBookingsAsync()
        {
            return await bookingRepository.GetAllBookingsAsync();
        }

        public async Task<Booking?> GetBookingByIdAsync(
            int bookingId)
        {
            return await bookingRepository.GetBookingByIdAsync(
                bookingId);
        }

        public async Task<List<Booking>> SearchBookingsAsync(
            string searchText)
        {
            return await bookingRepository.SearchBookingsAsync(
                searchText);
        }

        // =========================================================
        // PRIVATKUNDSRABATT
        // =========================================================

        /// <summary>
        /// Kontrollerar om en privatkund har rätt till
        /// Ski-Centers återkommande kund-rabatt på 8 %.
        ///
        /// Rabatten gäller om kunden har en tidigare,
        /// ej avbokad bokning som skapades inom de
        /// senaste 12 månaderna.
        /// </summary>
        public async Task<bool> HasPrivateCustomerDiscountAsync(
            int customerId)
        {
            List<Booking> bookings =
                await bookingRepository.GetAllBookingsAsync();

            DateTime today =
                DateTime.Today;

            DateTime twelveMonthsAgo =
                today.AddMonths(-12);

            Booking? latestPreviousBooking =
                bookings
                    .Where(b =>
                        b.CustomerId == customerId &&
                        b.Status != "Avbokad" &&
                        b.CreatedAt.Date < today.AddDays(1))
                    .OrderByDescending(b => b.CreatedAt)
                    .FirstOrDefault();

            if (latestPreviousBooking == null)
            {
                return false;
            }

            return latestPreviousBooking.CreatedAt >=
                   twelveMonthsAgo;
        }

        // =========================================================
        // KREDITGRÄNS FÖR PRIVATKUND OCH FÖRETAGSKUND
        // =========================================================

        /// <summary>
        /// Hämtar hur mycket av företagets kredit som
        /// redan används av definitiva och obetalda/
        /// delbetalda bokningar.
        /// </summary>
        public async Task<decimal> GetUsedCreditAsync(
            int customerId)
        {
            return await bookingRepository.GetUsedCreditAsync(
                customerId);
        }

        /// <summary>
        /// Kontrollerar om en ny bokning ryms inom
        /// företagets kreditgräns.
        /// </summary>
        public async Task<bool> IsWithinCreditLimitAsync(
            Customer customer,
            decimal newBookingAmount)
        {
            decimal limit = customer.CustomerType == "Företagskund"
                ? customer.CreditLimit
                : PrivateCustomerCreditLimit;

            if (newBookingAmount < 0m)
                throw new ArgumentOutOfRangeException(nameof(newBookingAmount));

            decimal usedCredit =
                await bookingRepository.GetUsedCreditAsync(
                    customer.CustomerId);

            decimal totalCreditAfterBooking =
                usedCredit + newBookingAmount;

            return totalCreditAfterBooking <= limit;
        }

        /// <summary>
        /// Räknar ut hur mycket kredit företaget
        /// fortfarande har tillgängligt.
        /// </summary>
        public async Task<decimal> GetAvailableCreditAsync(
            Customer customer)
        {
            decimal limit = customer.CustomerType == "Företagskund"
                ? customer.CreditLimit
                : PrivateCustomerCreditLimit;

            decimal usedCredit =
                await bookingRepository.GetUsedCreditAsync(
                    customer.CustomerId);

            decimal availableCredit =
                limit - usedCredit;

            if (availableCredit < 0)
            {
                return 0;
            }

            return availableCredit;
        }

        // =========================================================
        // BETALNING
        // =========================================================

        /// <summary>
        /// Hämtar alla registrerade betalningar för bokningen.
        /// Själva betalningen sker utanför systemet.
        /// </summary>
        public async Task<List<Payment>> GetPaymentsForBookingAsync(
            int bookingId)
        {
            return await bookingRepository
                .GetPaymentsForBookingAsync(
                    bookingId);
        }

        /// <summary>
        /// Hämtar hur mycket som hittills har registrerats
        /// som betalt för bokningen.
        /// </summary>
        public async Task<decimal> GetPaidAmountAsync(
            int bookingId)
        {
            return await bookingRepository.GetPaidAmountAsync(
                bookingId);
        }

        /// <summary>
        /// Registrerar en betalning som har genomförts
        /// utanför Ski-Center-systemet.
        /// </summary>
        public async Task RegisterPaymentAsync(
            int bookingId,
            decimal amount,
            string comment = "")
        {
            await bookingRepository.RegisterPaymentAsync(
                bookingId,
                amount,
                comment);
        }

        /// <summary>
        /// Registrerar hela återstående summan som betald.
        /// Behålls för de fall där hela restbeloppet
        /// ska registreras på en gång.
        /// </summary>
        public async Task MarkBookingAsPaidAsync(
            int bookingId)
        {
            await bookingRepository.MarkBookingAsPaidAsync(
                bookingId);
        }

        // =========================================================
        // CHECKA IN
        // =========================================================

        public async Task CheckInBookingAsync(
            int bookingId)
        {
            await bookingRepository.CheckInBookingAsync(
                bookingId);
        }

        // =========================================================
        // CHECKA UT
        // =========================================================

        public async Task CheckOutBookingAsync(
            int bookingId)
        {
            await bookingRepository.CheckOutBookingAsync(
                bookingId);
        }

        // =========================================================
        // LÄGG TILL BOKNING
        // =========================================================

        public async Task AddBookingAsync(
            Booking booking)
        {
            if (string.IsNullOrWhiteSpace(
                    booking.BookingNumber))
            {
                booking.BookingNumber =
                    await GenerateBookingNumberAsync();
            }

            await bookingRepository.AddBookingAsync(
                booking);
        }

        // =========================================================
        // UPPDATERA BOKNING
        // =========================================================

        public async Task UpdateBookingAsync(
            Booking updatedBooking)
        {
            await bookingRepository.UpdateBookingAsync(
                updatedBooking);
        }

        // =========================================================
        // AVBOKA BOKNING
        // =========================================================

        public async Task CancelBookingAsync(
            int bookingId)
        {
            await bookingRepository.CancelBookingAsync(
                bookingId);
        }


        // =========================================================
        // TA BORT BOKNING
        // =========================================================

        public async Task DeleteBookingAsync(
            int bookingId)
        {
            await bookingRepository.DeleteBookingAsync(
                bookingId);
        }

        // =========================================================
        // GENERERA BOKNINGSNUMMER
        // =========================================================

        private async Task<string> GenerateBookingNumberAsync()
        {
            List<Booking> bookings =
                await bookingRepository.GetAllBookingsAsync();

            int highestNumber = 0;

            foreach (Booking booking in bookings)
            {
                if (string.IsNullOrWhiteSpace(
                        booking.BookingNumber))
                {
                    continue;
                }

                string numberPart =
                    booking.BookingNumber.Trim();

                if (numberPart.StartsWith("B"))
                {
                    numberPart =
                        numberPart.Substring(1);
                }

                if (int.TryParse(
                        numberPart,
                        out int number))
                {
                    if (number > highestNumber)
                    {
                        highestNumber = number;
                    }
                }
            }

            int nextNumber =
                highestNumber + 1;

            return $"B{nextNumber:D5}";
        }
    }
}
