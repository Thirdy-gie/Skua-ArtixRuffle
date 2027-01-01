using AxShockwaveFlashObjects;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.WPF.Flash;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Skua.WPF.UserControls;

/// <summary>
/// Interaction logic for GameContainerUserControl.xaml
/// </summary>
public partial class GameContainerUserControl : UserControl
{
    private readonly IScriptInterface _bot;
    private readonly RuffleHostPanel _ruffleHostPanel;
    private readonly RuffleWindowEmbedder _embedder;
    private int _currentEnginePid;
    private bool _syncingLagKillerUi;

    public GameContainerUserControl()
    {
        InitializeComponent();
        _bot = Ioc.Default.GetRequiredService<IScriptInterface>();

        _ruffleHostPanel = new RuffleHostPanel();
        _embedder = new RuffleWindowEmbedder(_ruffleHostPanel);
        gameContainer.Child = _ruffleHostPanel;

        if (_bot.Flash is RuffleFlashUtil ruffleFlash)
        {
            _syncingLagKillerUi = true;
            AllowLagKillerCheckBox.IsChecked = ruffleFlash.AllowLagKiller;
            _syncingLagKillerUi = false;
        }

        WeakReferenceMessenger.Default.Register<GameContainerUserControl, FlashChangedMessage<AxShockwaveFlash>>(this, FlashChanged);
        WeakReferenceMessenger.Default.Register<GameContainerUserControl, RuffleEngineStartedMessage>(this, RuffleStarted);
        WeakReferenceMessenger.Default.Register<GameContainerUserControl, RuffleBridgeReadyMessage>(this, RuffleBridgeReady);
        WeakReferenceMessenger.Default.Register<GameContainerUserControl, RuffleLagKillerChangedMessage>(this, RuffleLagKillerChanged);
        Loaded += GameContainer_Loaded;
        Unloaded += GameContainer_Unloaded;
    }

    private void FlashChanged(GameContainerUserControl recipient, FlashChangedMessage<AxShockwaveFlash> message)
    {
        recipient.EngineBar.Visibility = Visibility.Collapsed;
        recipient.gameContainer.Child = message.Flash;
    }

    private void RuffleStarted(GameContainerUserControl recipient, RuffleEngineStartedMessage message)
    {
        recipient._currentEnginePid = message.ProcessId;
        recipient.Dispatcher.BeginInvoke(() =>
        {
            recipient.EngineBar.Visibility = Visibility.Visible;
            recipient.EngineStatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xD9, 0xA7, 0x4A));
            recipient.EngineStatusText.Text = $"Artix BattleOn Engine (Ruffle) · PID {message.ProcessId} · Connecting bridge...";
            recipient.gameContainer.Child = recipient._ruffleHostPanel;
            recipient.gameContainer.Visibility = Visibility.Visible;
        });
    }

    private void RuffleBridgeReady(GameContainerUserControl recipient, RuffleBridgeReadyMessage message)
    {
        recipient._currentEnginePid = message.ProcessId;
        recipient.Dispatcher.BeginInvoke(() =>
        {
            recipient.EngineStatusText.Text = $"Artix BattleOn Engine (Ruffle) · PID {message.ProcessId} · Loading AQW...";
        });
    }

    private void RuffleLagKillerChanged(GameContainerUserControl recipient, RuffleLagKillerChangedMessage message)
    {
        recipient.Dispatcher.BeginInvoke(() =>
        {
            recipient._syncingLagKillerUi = true;
            try
            {
                recipient.AllowLagKillerCheckBox.IsChecked = message.Enabled;
                if (recipient._bot.Options.LagKiller != message.Enabled)
                    recipient._bot.Options.LagKiller = message.Enabled;
            }
            finally
            {
                recipient._syncingLagKillerUi = false;
            }
        });
    }

    private void GameContainer_Loaded(object sender, RoutedEventArgs e)
    {
        Window? owner = Window.GetWindow(this);
        if (owner is not null)
            owner.Activated += OwnerWindow_Activated;

        _bot.Flash.FlashCall += LoadingFlash;
        _bot.Flash.InitializeFlash();
        Loaded -= GameContainer_Loaded;
    }

    private void OwnerWindow_Activated(object? sender, System.EventArgs e)
    {
        if (!_embedder.IsDocked || !_embedder.HasWindow)
            return;

        // Avoid stealing focus if the user clicked into a menu, popup (Auto/Jump), or text input.
        if (Mouse.Captured is not null || Keyboard.FocusedElement is MenuItem or TextBoxBase or ComboBox or ToggleButton)
            return;

        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            if (Mouse.Captured is null && Keyboard.FocusedElement is not (MenuItem or TextBoxBase or ComboBox or ToggleButton))
                _embedder.FocusChild();
        });
    }

    private void GameContainer_Unloaded(object sender, RoutedEventArgs e)
    {
        Window? owner = Window.GetWindow(this);
        if (owner is not null)
            owner.Activated -= OwnerWindow_Activated;

        WeakReferenceMessenger.Default.UnregisterAll(this);
        _embedder.Dispose();
    }

    private void LoadingFlash(string function, params object[] args)
    {
        if (function == "loaded")
        {
            Dispatcher.BeginInvoke(async () =>
            {
                LoadingBar.Visibility = Visibility.Hidden;
                gameContainer.Visibility = Visibility.Visible;
                int pid = _currentEnginePid;
                if (pid > 0 && !_embedder.HasWindow)
                {
                    await _embedder.AttachToProcessAsync(pid);
                    UpdateDockUiState(pid);
                }
                else
                {
                    _embedder.ResizeChild();
                }
            });
            _bot.Flash.FlashCall -= LoadingFlash;
        }
    }

    private void UpdateDockUiState(int pid)
    {
        PopOutButton.Content = _embedder.IsDocked ? "Pop Out Engine" : "Dock Engine";
        EngineStatusDot.Fill = _embedder.IsDocked
            ? new SolidColorBrush(Color.FromRgb(0x39, 0xB9, 0x80))
            : new SolidColorBrush(Color.FromRgb(0x5B, 0x9B, 0xD5));
        if (pid > 0)
        {
            EngineStatusText.Text = _embedder.IsDocked
                ? $"Artix BattleOn Engine (Ruffle) · PID {pid} · AQW Loaded (Docked)"
                : $"Artix BattleOn Engine (Ruffle) · PID {pid} · AQW Loaded (Standalone)";
        }
    }

    private void PopOutButton_Click(object sender, RoutedEventArgs e)
    {
        if (_embedder.IsDocked)
            _embedder.PopOut();
        else
            _embedder.Dock();

        UpdateDockUiState(_currentEnginePid);
    }

    private void AllowLagKillerCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingLagKillerUi)
            return;

        if (_bot.Flash is RuffleFlashUtil ruffleFlash)
        {
            bool enabled = AllowLagKillerCheckBox.IsChecked == true;
            ruffleFlash.AllowLagKiller = enabled;
        }
    }

    private void ReloadEngineButton_Click(object sender, RoutedEventArgs e)
    {
        LoadingBar.Visibility = Visibility.Visible;
        _embedder.Reset();
        _bot.Flash.FlashCall -= LoadingFlash;
        _bot.Flash.FlashCall += LoadingFlash;
        _bot.Flash.InitializeFlash();
    }
}
