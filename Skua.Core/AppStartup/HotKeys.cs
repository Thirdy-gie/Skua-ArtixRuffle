using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.ViewModels;
using System.Runtime.InteropServices;

namespace Skua.Core.AppStartup;

internal class HotKeys
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    internal static Dictionary<string, IRelayCommand> CreateHotKeys(IServiceProvider s)
    {
        Dictionary<string, IRelayCommand> hotKeys = new()
        {
            { "ToggleScript", new RelayCommand(ToggleScript, CanExecuteHotKey) },
            { "LoadScript", new RelayCommand(LoadScript, CanExecuteHotKey) },
            { "OpenBank", new RelayCommand(OpenBank, CanExecuteHotKey) },
            { "OpenConsole", new RelayCommand(OpenConsole, CanExecuteHotKey) },
            { "ToggleAutoAttack", new RelayCommand(ToggleAutoAttack, CanExecuteHotKey) },
            { "ToggleAutoHunt", new RelayCommand(ToggleAutoHunt, CanExecuteHotKey) },
            { "ToggleLagKiller", new RelayCommand(ToggleLagKiller, CanExecuteHotKey) }
        };

        return hotKeys;
    }

    private static void OpenBank()
    {
        IScriptBank bank = Ioc.Default.GetRequiredService<IScriptBank>();
        _ = Task.Run(bank.Open);
    }

    private static bool CanExecuteHotKey()
    {
        try
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            if (foregroundWindow == IntPtr.Zero)
                return false;

            GetWindowThreadProcessId(foregroundWindow, out uint foregroundProcessId);
            if (foregroundProcessId == (uint)Environment.ProcessId)
                return true;

            IFlashUtil? flash = Ioc.Default.GetService<IFlashUtil>();
            int enginePid = flash?.ActiveProcessId ?? 0;
            return enginePid > 0 && foregroundProcessId == (uint)enginePid;
        }
        catch
        {
            return false;
        }
    }

    private static void ToggleAutoHunt()
    {
        if (Ioc.Default.GetRequiredService<IScriptAuto>().IsRunning)
        {
            StrongReferenceMessenger.Default.Send<StopAutoMessage>();
            return;
        }

        StrongReferenceMessenger.Default.Send<StartAutoHuntMessage>();
    }

    private static void ToggleAutoAttack()
    {
        if (Ioc.Default.GetRequiredService<IScriptAuto>().IsRunning)
        {
            StrongReferenceMessenger.Default.Send<StopAutoMessage>();
            return;
        }

        StrongReferenceMessenger.Default.Send<StartAutoAttackMessage>();
    }

    private static void OpenConsole()
    {
        Ioc.Default.GetRequiredService<IWindowService>().ShowManagedWindow("Console");
    }

    private static void ToggleScript()
    {
        _ = Ioc.Default.GetRequiredService<ScriptLoaderViewModel>();
        StrongReferenceMessenger.Default.Send<ToggleScriptMessage, int>((int)MessageChannels.ScriptStatus);
    }

    private static void LoadScript()
    {
        _ = Ioc.Default.GetRequiredService<ScriptLoaderViewModel>();
        StrongReferenceMessenger.Default.Send<LoadScriptMessage, int>(new(null), (int)MessageChannels.ScriptStatus);
    }

    private static void ToggleLagKiller()
    {
        IScriptOption options = Ioc.Default.GetRequiredService<IScriptOption>();
        IFlashUtil? flash = Ioc.Default.GetService<IFlashUtil>();
        if (flash is { IsRuffleEngine: true })
        {
            bool next = !flash.LagKillerActive;
            flash.LagKillerActive = next;
            options.LagKiller = next;
            return;
        }

        options.LagKiller = !options.LagKiller;
    }
}
