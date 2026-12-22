using SkiCenterSystem.Data;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    public class CustomerService
    {
        private readonly CustomerRepository customerRepository;

        public CustomerService()
        {
            customerRepository = new CustomerRepository();
        }

        public async Task<List<Customer>> GetAllCustomersAsync()
        {
            return await customerRepository.GetAllCustomersAsync();
        }

        public async Task<Customer?> GetCustomerByIdAsync(int customerId)
        {
            return await customerRepository.GetCustomerByIdAsync(customerId);
        }

        public async Task<List<Customer>> SearchCustomersAsync(
            string searchText)
        {
            return await customerRepository.SearchCustomersAsync(searchText);
        }

        // =========================================================
        // FÖRETAGSKUNDER SOM VÄNTAR PÅ GODKÄNNANDE
        // =========================================================

        public async Task<List<Customer>>
            GetPendingCompanyCustomersAsync()
        {
            List<Customer> customers =
                await customerRepository.GetAllCustomersAsync();

            return customers
                .Where(customer =>
                    customer.CustomerType == "Företagskund" &&
                    !customer.IsApproved)
                .ToList();
        }

        public async Task AddCustomerAsync(Customer customer)
        {
            await customerRepository.AddCustomerAsync(customer);
        }

        public async Task UpdateCustomerAsync(Customer customer)
        {
            await customerRepository.UpdateCustomerAsync(customer);
        }

        public async Task DeleteCustomerAsync(int customerId)
        {
            await customerRepository.DeleteCustomerAsync(customerId);
        }
    }
}