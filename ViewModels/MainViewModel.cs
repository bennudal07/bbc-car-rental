using CommunityToolkit.Mvvm.ComponentModel;
using AracKiralama.Models;

namespace AracKiralama.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private ViewModelBase _currentView;

    [ObservableProperty]
    private User? _currentUser;

    public MainViewModel()
    {
        DatabaseService.InitializeDatabase();
        ShowLogin();
    }

    public void ShowLogin()
    {
        CurrentUser = null;
        CurrentView = new LoginViewModel(OnLoginSuccess);
    }

private void OnLoginSuccess(User user)
    {
        CurrentUser = user;
        if (user.Role == "Customer")
        {
            CurrentView = new CustomerViewModel(user, ShowLogin);
        }
        else if (user.Role == "Staff")
        {
            CurrentView = new StaffViewModel(user, ShowLogin);
        }
        else if (user.Role == "Admin")
        {
            CurrentView = new AdminViewModel(user, ShowLogin);
        }
    }
}