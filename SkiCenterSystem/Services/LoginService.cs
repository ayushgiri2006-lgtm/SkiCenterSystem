using System.Collections.Generic;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services;

public class LoginService
{
    private readonly UserRepository userRepository;

    // Ny: servicen skapar själv repositoryt, så att vyn inte behöver känna till datalagret
    public LoginService()
        : this(new UserRepository())
    {
    }

    public LoginService(UserRepository userRepository)
    {
        this.userRepository = userRepository;
    }

    public User? Login(string username, string password)
    {
        return userRepository.FindUser(username, password);
    }

    // Ny: hämtar aktiva konton till inloggningsrutan via repositoryt
    public List<User> GetActiveUsersForLogin()
    {
        return userRepository.GetActiveUsersForLogin();
    }
}