using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.Data
{
    public class CustomerRepository
    {
        private readonly SkiCenterDbContextFactory _contextFactory;

        public CustomerRepository()
        {
            _contextFactory = new SkiCenterDbContextFactory();
        }

        public async Task<List<Customer>> GetAllCustomersAsync()
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Customers
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<Customer?> GetCustomerByIdAsync(int customerId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CustomerId == customerId);
        }

        public async Task<List<Customer>> SearchCustomersAsync(string searchText)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            searchText = searchText?.Trim() ?? "";
            IQueryable<Customer> query = context.Customers.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                query = query.Where(c =>
                    c.Name.Contains(searchText) ||
                    c.Phone.Contains(searchText) ||
                    c.Email.Contains(searchText) ||
                    c.CustomerId.ToString().Contains(searchText));
            }

            return await query.OrderBy(c => c.Name).ToListAsync();
        }

        public async Task AddCustomerAsync(Customer customer)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            customer.CustomerId = 0;
            customer.CreatedAt = DateTime.Now;
            customer.UpdatedAt = null;

            // En transaktion behövs eftersom kundens databasgenererade ID
            // måste finnas innan vi kan skriva en korrekt loggpost.
            await using var transaction = await context.Database.BeginTransactionAsync();

            context.Customers.Add(customer);
            await context.SaveChangesAsync();

            context.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserService.UserId, // Inloggat gemensamt konto, t.ex. reception1.
                Action = "Create",
                EntityType = "Customer",
                EntityId = customer.CustomerId,
                Description = $"Kund {customer.CustomerId} registrerades.",
                CreatedAt = DateTime.Now
            });

            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        public async Task UpdateCustomerAsync(Customer customer)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            var existingCustomer = await context.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == customer.CustomerId);

            if (existingCustomer == null)
            {
                throw new InvalidOperationException(
                    "Kunden kunde inte hittas i databasen.");
            }

            var changedFields = new List<string>();

            TrackChange("kundtyp", existingCustomer.CustomerType, customer.CustomerType, changedFields);
            TrackChange("namn", existingCustomer.Name, customer.Name, changedFields);
            TrackChange("organisationsnummer", existingCustomer.OrganizationNumber, customer.OrganizationNumber, changedFields);
            TrackChange("telefonnummer", existingCustomer.Phone, customer.Phone, changedFields);
            TrackChange("e-postadress", existingCustomer.Email, customer.Email, changedFields);
            TrackChange("adress", existingCustomer.Address, customer.Address, changedFields);
            TrackChange("rabatt", existingCustomer.Discount, customer.Discount, changedFields);
            TrackChange("kreditgräns", existingCustomer.CreditLimit, customer.CreditLimit, changedFields);
            TrackChange("godkännandestatus", existingCustomer.IsApproved, customer.IsApproved, changedFields);
            TrackChange("kommentar", existingCustomer.Comment, customer.Comment, changedFields);

            if (changedFields.Count == 0)
            {
                return; // Inget ändrades: ingen falsk logghändelse.
            }

            existingCustomer.CustomerType = customer.CustomerType;
            existingCustomer.Name = customer.Name;
            existingCustomer.OrganizationNumber = customer.OrganizationNumber;
            existingCustomer.Phone = customer.Phone;
            existingCustomer.Email = customer.Email;
            existingCustomer.Address = customer.Address;
            existingCustomer.Discount = customer.Discount;
            existingCustomer.CreditLimit = customer.CreditLimit;
            existingCustomer.IsApproved = customer.IsApproved;
            existingCustomer.Comment = customer.Comment;
            existingCustomer.UpdatedAt = DateTime.Now;

            context.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserService.UserId, // Inloggat gemensamt konto, t.ex. reception1.
                Action = "Update",
                EntityType = "Customer",
                EntityId = existingCustomer.CustomerId,
                Description = $"Kund {existingCustomer.CustomerId} uppdaterades. Ändrade fält: {string.Join(", ", changedFields)}.",
                CreatedAt = DateTime.Now
            });

            // Kunduppdatering och loggpost sparas atomärt i samma SaveChanges.
            await context.SaveChangesAsync();
        }

        private static void TrackChange<T>(
            string fieldName,
            T oldValue,
            T newValue,
            List<string> changedFields)
        {
            if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
            {
                changedFields.Add(fieldName);
            }
        }

        public async Task<bool> CustomerHasBookingsAsync(int customerId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Bookings
                .AsNoTracking()
                .AnyAsync(b => b.CustomerId == customerId);
        }

        public async Task DeleteCustomerAsync(int customerId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            bool hasBookings = await context.Bookings
                .AsNoTracking()
                .AnyAsync(b => b.CustomerId == customerId);

            if (hasBookings)
            {
                throw new InvalidOperationException(
                    "Kunden kan inte tas bort eftersom det finns bokningar kopplade till kunden.");
            }

            var customer = await context.Customers
                .FirstOrDefaultAsync(c => c.CustomerId == customerId);

            if (customer == null)
            {
                throw new InvalidOperationException(
                    "Kunden kunde inte hittas i databasen.");
            }

            context.Customers.Remove(customer);

            context.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserService.UserId, // Inloggat gemensamt konto, t.ex. reception1.
                Action = "Delete",
                EntityType = "Customer",
                EntityId = customerId,
                Description = $"Kund {customerId} raderades.",
                CreatedAt = DateTime.Now
            });

            // Om databasen nekar borttagningen sparas inte loggposten heller.
            await context.SaveChangesAsync();
        }
    }
}
