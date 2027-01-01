using CommunityToolkit.Mvvm.Input;
using LANCommander.Launcher.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LANCommander.Launcher.ViewModels.Components;

public partial class GameActionBarViewModel
{
    public bool IsFavorite => _serviceProvider.GetService<FavoriteGames>()?.Contains(GameId) == true;

    public string FavoriteLabel => IsFavorite ? "Remove from Favorites" : "Add to Favorites";

    [RelayCommand]
    private void ToggleFavorite()
    {
        _serviceProvider.GetService<FavoriteGames>()?.Toggle(GameId);

        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteLabel));
    }
}
