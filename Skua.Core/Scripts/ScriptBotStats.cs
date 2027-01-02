using CommunityToolkit.Mvvm.ComponentModel;
using Skua.Core.Interfaces;
using System.Diagnostics;

namespace Skua.Core.Scripts;

public partial class ScriptBotStats : ObservableObject, IScriptBotStats, IAsyncDisposable
{

    private readonly Lazy<IScriptInventory> _lazyInventory;
    private readonly Lazy<IScriptBank> _lazyBank;
    private readonly Lazy<IFlashUtil> _lazyFlash;

    private IScriptInventory Inventory => _lazyInventory.Value;
    private IScriptBank Bank => _lazyBank.Value;
    private IFlashUtil Flash => _lazyFlash.Value;

    public ScriptBotStats(Lazy<IScriptInventory> inventory, Lazy<IScriptBank> bank, Lazy<IFlashUtil> flash)
    {
        _lazyInventory = inventory;
        _lazyBank = bank;
        _lazyFlash = flash;

        _sw = Stopwatch.StartNew();
        _ctsTimer = new();
        _timer = new(TimeSpan.FromMilliseconds(1000));
        _taskTimer = HandleTimerAsync(_timer, _ctsTimer.Token);
    }

    private readonly Stopwatch _sw;
    private readonly PeriodicTimer _timer;
    private readonly Task _taskTimer;
    private readonly CancellationTokenSource _ctsTimer;

    [ObservableProperty]
    private int _kills;

    [ObservableProperty]
    private int _questsAccepted;

    [ObservableProperty]
    private int _questsCompleted;

    [ObservableProperty]
    private int _deaths;

    [ObservableProperty]
    private int _relogins;

    [ObservableProperty]
    private int _drops;

    [ObservableProperty]
    private int _inventorySpace;

    [ObservableProperty]
    private int _inventoryFilledSpace;

    [ObservableProperty]
    private int _inventoryFreeSpace;

    [ObservableProperty]
    private int _bankSpace;

    [ObservableProperty]
    private int _bankFilledSpace;

    [ObservableProperty]
    private int _bankFreeSpace;

    [ObservableProperty]
    private string _killsPerMin = "0.0/m";

    [ObservableProperty]
    private string _dropsPerMin = "0.0/m";

    [ObservableProperty]
    private string _questsPerHour = "0.0/h";

    [ObservableProperty]
    private string _bridgeLatency = "0.0 ms";

    [ObservableProperty]
    private TimeSpan _time;

    public void Reset()
    {
        Kills = 0;
        QuestsAccepted = 0;
        QuestsCompleted = 0;
        Deaths = 0;
        Relogins = 0;
        Drops = 0;
        KillsPerMin = "0.0/m";
        DropsPerMin = "0.0/m";
        QuestsPerHour = "0.0/h";
        _sw.Restart();
    }

    public void GetSpace()
    {
        _ = Task.Run(() =>
        {
            try
            {
                InventoryFreeSpace = Inventory.FreeSlots;
                InventoryFilledSpace = Inventory.UsedSlots;
                InventorySpace = Inventory.Slots;
                BankFreeSpace = Bank.FreeSlots;
                BankFilledSpace = Bank.UsedSlots;
                BankSpace = Bank.Slots;
            }
            catch { }
        });
    }

    private async Task HandleTimerAsync(PeriodicTimer timer, CancellationToken token)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                TimeSpan elapsed = _sw.Elapsed;
                Time = elapsed;
                double minutes = Math.Max(elapsed.TotalMinutes, 1.0 / 60.0);
                double hours = Math.Max(elapsed.TotalHours, 1.0 / 3600.0);
                KillsPerMin = $"{Kills / minutes:0.0}/m";
                DropsPerMin = $"{Drops / minutes:0.0}/m";
                QuestsPerHour = $"{QuestsCompleted / hours:0.0}/h";
                double rtt = Flash.BridgeLatencyMs;
                BridgeLatency = rtt > 0 ? $"{rtt:0.0} ms" : "—";
            }
        }
        catch { }
    }

    public async ValueTask DisposeAsync()
    {
        _ctsTimer.Cancel();
        await _taskTimer;
        _timer.Dispose();
        _ctsTimer?.Dispose();
        GC.SuppressFinalize(this);
    }
}