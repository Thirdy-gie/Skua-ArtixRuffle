using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using Skua.Core.Interfaces;
using Skua.Core.Models.Servers;

namespace Skua.Core.ViewModels;

public class GameOptionsViewModel : BotControlViewModelBase
{
    private readonly IScriptServers _servers;
    private readonly IScriptOption _options;

    public GameOptionsViewModel(List<DisplayOptionItemViewModelBase> gameOptions, IScriptServers servers, IScriptOption options)
        : base("Game Options", 620, 580)
    {
        _servers = servers;
        _options = options;
        _selectedServer = _options.ReloginServer;
        GameOptions = gameOptions;
        ResetOptionsCommand = new RelayCommand(_options.Reset);
        ResetDefaultOptionsCommand = new RelayCommand(_options.ResetToDefault);
        SaveOptionsCommand = new RelayCommand(_options.Save);
    }

    protected override void OnActivated()
    {
        Messenger.Register<GameOptionsViewModel, PropertyChangedMessage<List<Server>>>(this, ServersChanged);
        Messenger.Register<GameOptionsViewModel, PropertyChangedMessage<string>>(this, OptionServerChanged);
        if (_servers.CachedServers.Count == 0)
            _ = _servers.GetServers();
        SyncServerSelection();
    }

    private void SyncServerSelection()
    {
        List<string> servers = ServersList;
        OnPropertyChanged(nameof(ServersList));
        string? saved = _options.ReloginServer;
        string? matched = null;
        if (!string.IsNullOrWhiteSpace(saved) && servers.Count > 0)
        {
            matched = servers.FirstOrDefault(s => string.Equals(s, saved, StringComparison.OrdinalIgnoreCase))
                   ?? servers.FirstOrDefault(s => s.StartsWith(saved, StringComparison.OrdinalIgnoreCase));
        }
        _selectedServer = matched ?? saved;
        OnPropertyChanged(nameof(SelectedServer));
    }

    public List<DisplayOptionItemViewModelBase> GameOptions { get; }
    public List<string> ServersList
    {
        get
        {
            List<string> servers = new(_servers.CachedServers.Count);
            foreach (Server server in _servers.CachedServers)
                servers.Add(server.Name);
            return servers;
        }
    }
    private string? _selectedServer;

    public string? SelectedServer
    {
        get => _selectedServer;
        set
        {
            if (SetProperty(ref _selectedServer, value) && value is not null && _options.ReloginServer != value)
                _options.ReloginServer = value;
        }
    }

    private int _columns = 2;

    public int Columns
    {
        get => _columns; set => SetProperty(ref _columns, value);
    }

    public IRelayCommand ResetOptionsCommand { get; }
    public IRelayCommand ResetDefaultOptionsCommand { get; }
    public IRelayCommand SaveOptionsCommand { get; }

    private void ServersChanged(GameOptionsViewModel recipient, PropertyChangedMessage<List<Server>> message)
    {
        if (message.PropertyName == nameof(IScriptServers.CachedServers))
            recipient.SyncServerSelection();
    }

    private void OptionServerChanged(GameOptionsViewModel recipient, PropertyChangedMessage<string> message)
    {
        if (message.PropertyName == nameof(IScriptOption.ReloginServer) && message.NewValue != recipient.SelectedServer)
            recipient.SelectedServer = message.NewValue;
    }
}