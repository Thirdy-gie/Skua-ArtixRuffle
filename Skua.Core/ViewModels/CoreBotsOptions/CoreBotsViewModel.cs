using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Skua.Core.Interfaces;
using Skua.Core.Models;
using System.Text;

namespace Skua.Core.ViewModels;

public partial class CoreBotsViewModel : BotControlViewModelBase
{
    public CoreBotsViewModel(List<TabItemViewModel> tabs, IScriptPlayer player, IDialogService dialogService)
        : base("CoreBots Options")
    {
        CoreBotsTabs = tabs;
        _selectedTab = CoreBotsTabs[0];
        _player = player;
        _dialogService = dialogService;
    }

    protected override void OnActivated()
    {
        Load();
    }

    protected override void OnDeactivated()
    {
        // Auto-save when closing the window, but only if we actually loaded this player's profile
        if (!string.IsNullOrEmpty(_player.Username)
            && string.Equals(_loadedPlayer, _player.Username, StringComparison.OrdinalIgnoreCase))
        {
            SaveInternal(showDialog: false);
        }
        base.OnDeactivated();
    }

    private readonly IScriptPlayer _player;
    private readonly IDialogService _dialogService;
    private string _loadedPlayer = string.Empty;
    private Dictionary<string, Dictionary<string, string>> _readValues = new();

    [ObservableProperty]
    private TabItemViewModel _selectedTab;

    [ObservableProperty]
    private string _currentPlayer = string.Empty;

    public List<TabItemViewModel> CoreBotsTabs { get; }

    [RelayCommand]
    private void Save()
    {
        SaveInternal(showDialog: true);
    }

    private void SaveInternal(bool showDialog)
    {
        if (string.IsNullOrEmpty(_player.Username))
        {
            if (showDialog)
            {
                _dialogService.ShowMessageBox("Login first so that we can fetch your username for the save file", "Save");
                CurrentPlayer = string.Empty;
            }
            return;
        }

        StringBuilder bob = new();
        foreach (TabItemViewModel tab in CoreBotsTabs)
        {
            if (tab.Content is IManageCBOptions cbo)
                cbo.Save(bob);
        }
        File.WriteAllText(ClientFileSources.SkuaOptionsDIR + $@"\CBO_Storage({_player.Username}).txt", bob.ToString());
        _loadedPlayer = _player.Username;
        if (showDialog)
        {
            _dialogService.ShowMessageBox($@"Saved to \options\CBO_Storage({_player.Username}).txt", "Save Successful!");
        }
        _readValues[_player.Username] = ReadValues(File.ReadAllLines(ClientFileSources.SkuaOptionsDIR + $@"\CBO_Storage({_player.Username}).txt"));
    }

    [RelayCommand]
    private void Load()
    {
        if (string.IsNullOrEmpty(_player.Username))
        {
            _dialogService.ShowMessageBox("Login first so that we can fetch your username to load the options file.", "Load");
            CurrentPlayer = string.Empty;
            _loadedPlayer = string.Empty;
            return;
        }

        CurrentPlayer = _player.Username;
        _loadedPlayer = _player.Username;

        string path = ClientFileSources.SkuaOptionsDIR + $@"\CBO_Storage({_player.Username}).txt";
        if (!File.Exists(path))
            return;

        Dictionary<string, string> optionsDict = ReadValues(File.ReadAllLines(path));

        SetValues(optionsDict);

        _readValues[_player.Username] = optionsDict;
    }

    private Dictionary<string, string> ReadValues(IEnumerable<string> lines)
    {
        Dictionary<string, string> optionsDict = new();
        foreach (string option in lines)
        {
            string[] value = option.Split(_separator, 2, StringSplitOptions.TrimEntries);
            if (value.Length == 2 && !string.IsNullOrWhiteSpace(value[0]))
                optionsDict[value[0]] = value[1];
        }
        return optionsDict;
    }

    private void SetValues(Dictionary<string, string> options)
    {
        foreach (TabItemViewModel tab in CoreBotsTabs)
        {
            if (tab.Content is IManageCBOptions setable)
                setable.SetValues(options);
        }
    }

    private readonly char _separator = ':';
}

internal interface IManageCBOptions
{
    StringBuilder Save(StringBuilder builder);

    void SetValues(Dictionary<string, string> values);
}