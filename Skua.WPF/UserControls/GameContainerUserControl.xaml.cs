using AxShockwaveFlashObjects;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.WPF.Flash;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;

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

    public GameContainerUserControl()
    {
        InitializeComponent();
        _bot = Ioc.Default.GetRequiredService<IScriptInterface>();

        _ruffleHostPanel = new RuffleHostPanel();
        _embedder = new RuffleWindowEmbedder(_ruffleHostPanel);
        gameContainer.Child = _ruffleHostPanel;

        if (_bot.Flash is RuffleFlashUtil ruffleFlash)
            AllowLagKillerCheckBox.IsChecked = ruffleFlash.AllowLagKiller;

        WeakReferenceMessenger.Default.Register<GameContainerUserControl, FlashChangedMessage<AxShockwaveFlash>>(this, FlashChanged);
        WeakReferenceMessenger.Default.Register<GameContainerUserControl, RuffleEngineStartedMessage>(this, RuffleStarted);
        WeakReferenceMessenger.Default.Register<GameContainerUserControl, RuffleBridgeReadyMessage>(this, RuffleBridgeReady);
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
        if (_embedder.IsDocked && _embedder.HasWindow)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, _embedder.FocusChild);
        }
    }

    private void GameContainer_Unloaded(object sender, RoutedEventArgs e)
    {
        Window? owner = Window.GetWindow(this);
        if (owner is not null)
            owner.Activated -= OwnerWindow_Activated;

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
                    PopOutButton.Content = _embedder.IsDocked ? "Pop Out Engine" : "Dock Engine";
                    EngineStatusText.Text = _embedder.IsDocked
                        ? $"Artix BattleOn Engine (Ruffle) · PID {pid} · AQW Loaded (Docked)"
                        : $"Artix BattleOn Engine (Ruffle) · PID {pid} · AQW Loaded (Standalone)";
                }
                else
                {
                    _embedder.ResizeChild();
                }
            });
            _bot.Flash.FlashCall -= LoadingFlash;
        }
    }

    private void PopOutButton_Click(object sender, RoutedEventArgs e)
    {
        if (_embedder.IsDocked)
        {
            _embedder.PopOut();
            PopOutButton.Content = "Dock Engine";
        }
        else
        {
            _embedder.Dock();
            PopOutButton.Content = "Pop Out Engine";
        }
    }

    private void AllowLagKillerCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_bot.Flash is RuffleFlashUtil ruffleFlash)
        {
            ruffleFlash.AllowLagKiller = AllowLagKillerCheckBox.IsChecked == true;
        }
    }

    private void ReloadEngineButton_Click(object sender, RoutedEventArgs e)
    {
        LoadingBar.Visibility = Visibility.Visible;
        _bot.Flash.FlashCall -= LoadingFlash;
        _bot.Flash.FlashCall += LoadingFlash;
        _bot.Flash.InitializeFlash();
    }
}
