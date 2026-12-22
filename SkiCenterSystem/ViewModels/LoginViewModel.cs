using System.Collections.Generic;
using SkiCenterSystem.Models;
using SkiCenterSystem.Services;

namespace SkiCenterSystem.ViewModels;

public class LoginViewModel
{
    private readonly LoginService loginService;

    // Ny: vyn kan skapa ViewModel utan att känna till Service eller Repository
    public LoginViewModel()
        : this(new LoginService())
    {
    }

    public LoginViewModel(LoginService loginService)
    {
        this.loginService = loginService;
    }

    public User? Login(string username, string password)
    {
        return loginService.Login(username, password);
    }

    // Ny: konton till inloggningsrutan hämtas via servicen
    public List<User> GetAccountsForLogin()
    {
        return loginService.GetActiveUsersForLogin();
    }
}