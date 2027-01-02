using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skua.Core.Flash;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Utils;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Dynamic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Xml.Linq;

namespace Skua.WPF.Flash;

public sealed record RuffleEngineStartedMessage(int ProcessId);
public sealed record RuffleBridgeReadyMessage(int ProcessId);
public sealed record RuffleLagKillerChangedMessage(bool Enabled);

/// <summary>
/// Runs skua.swf inside Artix Entertainment's unmodified BattleOn Engine (Ruffle desktop binary)
/// and bridges Skua's IFlashUtil calls over an authenticated loopback TCP NDJSON socket.
/// </summary>
public class RuffleFlashUtil : IFlashUtil
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(15);
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    private static readonly HashSet<string> BlockedAntiLagLitePaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "litePreference.data.bDisMonAnim",
        "litePreference.data.bDisSelfMAnim",
        "litePreference.data.bDisSkillAnim",
        "litePreference.data.bDisWepAnim",
        "litePreference.data.bDisAuraAnim",
        "litePreference.data.bDisDmgStrobe",
        "litePreference.data.bDisDmgDisplay",
        "litePreference.data.bDisHealBubble",
        "litePreference.data.bDisGround",
        "litePreference.data.bDisSoundFX",
        "litePreference.data.bCachePlayers",
        "litePreference.data.bFreezeMons",
        "litePreference.data.bHideMons",
        "litePreference.data.bHidePlayers",
    };

    private static readonly HashSet<string> BlockedAntiLagModules = new(StringComparer.OrdinalIgnoreCase)
    {
        "DisableFX",
        "HidePlayers",
    };

    private static readonly string BridgeLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Skua-ArtixRuffle",
        "bridge.log");
    private static readonly object LogLock = new();

    private static void LogBridge(string message)
    {
        try
        {
            lock (LogLock)
            {
                string? dir = Path.GetDirectoryName(BridgeLogPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                FileInfo fi = new(BridgeLogPath);
                if (fi.Exists && fi.Length > 2 * 1024 * 1024)
                    File.WriteAllText(BridgeLogPath, string.Empty);
                File.AppendAllText(BridgeLogPath, $"{DateTime.UtcNow:O} [PID={Environment.ProcessId}] {message}{Environment.NewLine}");
            }
        }
        catch { }
    }

    private readonly IMessenger _messenger;
    private readonly Lazy<IScriptManager> _lazyManager;
    private readonly ISettingsService _settingsService;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JObject>> _pending = new();
    private readonly Channel<(string Name, object[] Args)> _eventChannel = Channel.CreateUnbounded<(string, object[])>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly object _writeLock = new();

    private ChildProcessJob? _job;
    private TcpListener? _listener;
    private TcpClient? _bridgeClient;
    private StreamWriter? _writer;
    private Process? _engineProcess;
    private string _sessionToken = string.Empty;
    private int _generation;
    private int _nextCallId;
    private int _visualsRestoredForSession;
    private volatile bool _allowLagKiller;
    private double _bridgeLatencyMs;
    private bool _disposed;

    public const string AllowLagKillerSettingKey = "RuffleAllowLagKiller";

    public RuffleFlashUtil(IMessenger messenger, Lazy<IScriptManager> manager, ISettingsService settingsService)
    {
        _messenger = messenger;
        _lazyManager = manager;
        _settingsService = settingsService;
        _allowLagKiller = string.Equals(Environment.GetEnvironmentVariable("SKUA_ALLOW_LAGKILLER"), "1", StringComparison.OrdinalIgnoreCase)
            || _settingsService.Get(AllowLagKillerSettingKey, false);
        _ = Task.Run(ProcessFlashCallChannelAsync);
    }

    public bool AllowLagKiller
    {
        get => _allowLagKiller;
        set
        {
            if (_allowLagKiller == value)
                return;
            _allowLagKiller = value;
            LogBridge($"LagKiller mode set to {value}");
            _messenger.Send(new RuffleLagKillerChangedMessage(value));
            _ = Task.Run(() =>
            {
                try { _settingsService.Set(AllowLagKillerSettingKey, value); } catch { }
            });
            if (_writer is not null)
            {
                _ = value
                    ? Task.Run(() => ApplyLagKillerModeAsync(reassertAfterDelay: false))
                    : Task.Run(() => RestoreFullVisualsAndAnimationsAsync(reassertAfterDelay: false));
            }
        }
    }

    public event FlashCallHandler? FlashCall;

    public int EngineProcessId => _engineProcess is { HasExited: false } p ? p.Id : 0;
    public int ActiveProcessId => EngineProcessId;
    public bool IsRuffleEngine => true;
    public bool LagKillerActive
    {
        get => AllowLagKiller;
        set => AllowLagKiller = value;
    }

    public double BridgeLatencyMs => Volatile.Read(ref _bridgeLatencyMs);

    public static string? ResolveEnginePath()
    {
        string? envPath = Environment.GetEnvironmentVariable("SKUA_RUFFLE_ENGINE");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            return envPath;

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string versionsDir = Path.Combine(localAppData, "Programs", "Artix Games Launcher", "versions");
        if (Directory.Exists(versionsDir))
        {
            string? bestVersionExe = Directory.GetDirectories(versionsDir)
                .OrderByDescending(d => Version.TryParse(Path.GetFileName(d), out Version? parsed) ? parsed : new Version(0, 0))
                .ThenByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, "Artix Games Launcher.exe"))
                .FirstOrDefault(File.Exists);
            if (bestVersionExe is not null)
                return bestVersionExe;
        }

        string docsExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Artix Games Launcher.exe");
        if (File.Exists(docsExe))
            return docsExe;

        string besideExe = Path.Combine(AppContext.BaseDirectory, "Artix Games Launcher.exe");
        if (File.Exists(besideExe))
            return besideExe;

        return null;
    }

    public void InitializeFlash()
    {
        StopEngine();

        string swfPath = Path.Combine(AppContext.BaseDirectory, "skua.swf");
        if (!File.Exists(swfPath))
            throw new FileNotFoundException($"Missing skua.swf at {swfPath}");

        string? enginePath = ResolveEnginePath();
        if (string.IsNullOrEmpty(enginePath))
        {
            MessageBox.Show(
                "Artix Games Launcher (BattleOn Engine / Ruffle) was not found.\r\n" +
                "Install it or set SKUA_RUFFLE_ENGINE to the path of Artix Games Launcher.exe.",
                "Artix BattleOn Engine Missing",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        int gen = Interlocked.Increment(ref _generation);
        Interlocked.Exchange(ref _visualsRestoredForSession, 0);
        _sessionToken = Guid.NewGuid().ToString("N");

        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        _listener = listener;
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        _ = Task.Run(() => AcceptLoopAsync(listener, gen, _sessionToken));

        ProcessStartInfo psi = new(enginePath)
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory
        };
        psi.ArgumentList.Add("--no-gui");
        psi.ArgumentList.Add("--width");
        psi.ArgumentList.Add("958");
        psi.ArgumentList.Add("--height");
        psi.ArgumentList.Add("550");
        psi.ArgumentList.Add("--tcp-connections");
        psi.ArgumentList.Add("allow");
        psi.ArgumentList.Add("--socket-allow");
        psi.ArgumentList.Add($"127.0.0.1:{port}");
        psi.ArgumentList.Add("--spoof-url");
        psi.ArgumentList.Add("https://game.aq.com/game/gamefiles/Loader4.swf");
        psi.ArgumentList.Add("--referer");
        psi.ArgumentList.Add("https://game.aq.com/game/");
        psi.ArgumentList.Add("--dummy-external-interface");
        psi.ArgumentList.Add("--title");
        psi.ArgumentList.Add("Skua - Artix BattleOn Engine");
        psi.ArgumentList.Add("-P");
        psi.ArgumentList.Add($"skuaPort={port}");
        psi.ArgumentList.Add("-P");
        psi.ArgumentList.Add($"skuaToken={_sessionToken}");
        psi.ArgumentList.Add(swfPath);

        _job ??= new ChildProcessJob();

        try
        {
            Process proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start Artix BattleOn Engine.");
            _engineProcess = proc;
            _job.AddProcess(proc);
            LogBridge($"Started Artix BattleOn Engine PID={proc.Id} on bridge port {port} ({enginePath}) args=[{string.Join(" ", psi.ArgumentList)}]");
            _messenger.Send(new RuffleEngineStartedMessage(proc.Id));
        }
        catch (Exception ex)
        {
            LogBridge($"Failed to start engine: {ex}");
            StopEngine();
            throw;
        }
    }

    private void StopEngine()
    {
        Interlocked.Increment(ref _generation);

        try { Interlocked.Exchange(ref _listener, null)?.Stop(); } catch { }

        lock (_writeLock)
        {
            FailAllPending(new OperationCanceledException("Ruffle engine restarted or disposed."));
            try { Interlocked.Exchange(ref _writer, null)?.Dispose(); } catch { }
            try { Interlocked.Exchange(ref _bridgeClient, null)?.Dispose(); } catch { }
        }

        Process? proc = Interlocked.Exchange(ref _engineProcess, null);
        if (proc is not null)
        {
            try
            {
                if (!proc.HasExited)
                    proc.Kill(entireProcessTree: true);
            }
            catch { }
            try { proc.Dispose(); } catch { }
        }
    }

    private void FailAllPending(Exception ex)
    {
        foreach (KeyValuePair<int, TaskCompletionSource<JObject>> kv in _pending)
        {
            if (_pending.TryRemove(kv.Key, out TaskCompletionSource<JObject>? tcs))
                tcs.TrySetException(ex);
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener, int generation, string expectedToken)
    {
        while (Volatile.Read(ref _generation) == generation)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                LogBridge($"Accepted TCP connection from {client.Client.RemoteEndPoint}");
            }
            catch (Exception ex)
            {
                LogBridge($"AcceptLoopAsync exited: {ex.Message}");
                return;
            }

            _ = Task.Run(() => HandleClientAsync(client, generation, expectedToken));
        }
    }

    private async Task HandleClientAsync(TcpClient client, int generation, string expectedToken)
    {
        try
        {
            client.NoDelay = true;
            NetworkStream stream = client.GetStream();

            // Check if this is a Flash socket policy request (<policy-file-request/>\0)
            byte[] firstByte = new byte[1];
            int read = await stream.ReadAsync(firstByte.AsMemory(0, 1)).ConfigureAwait(false);
            if (read == 0)
            {
                client.Dispose();
                return;
            }

            if (firstByte[0] == (byte)'<')
            {
                byte[] policyReply = Encoding.ASCII.GetBytes(
                    "<cross-domain-policy><allow-access-from domain=\"*\" to-ports=\"*\"/></cross-domain-policy>\0");
                await stream.WriteAsync(policyReply).ConfigureAwait(false);
                await stream.FlushAsync().ConfigureAwait(false);
                client.Dispose();
                return;
            }

            // Reconstruct the first line including firstByte[0]
            using MemoryStream prefix = new();
            prefix.WriteByte(firstByte[0]);
            using CombinedReadStream combined = new(firstByte[0], stream);
            using StreamReader reader = new(combined, Utf8NoBom, detectEncodingFromByteOrderMarks: false, bufferSize: 16384, leaveOpen: true);

            string? helloLine = await reader.ReadLineAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(helloLine))
            {
                LogBridge("Closed connection: empty helloLine.");
                client.Dispose();
                return;
            }

            JObject helloObj = JObject.Parse(helloLine);
            if (helloObj["t"]?.Value<string>() != "hello" ||
                !string.Equals(helloObj["token"]?.Value<string>(), expectedToken, StringComparison.Ordinal))
            {
                LogBridge($"Rejected unauthorized bridge connection: {helloLine}");
                client.Dispose();
                return;
            }

            if (Volatile.Read(ref _generation) != generation)
            {
                client.Dispose();
                return;
            }

            StreamWriter writer = new(stream, Utf8NoBom, bufferSize: 16384, leaveOpen: true)
            {
                NewLine = "\n",
                AutoFlush = false
            };

            lock (_writeLock)
            {
                if (Volatile.Read(ref _generation) != generation)
                {
                    writer.Dispose();
                    client.Dispose();
                    return;
                }
                try { _writer?.Dispose(); } catch { }
                try { _bridgeClient?.Dispose(); } catch { }
                _bridgeClient = client;
                _writer = writer;
            }

            LogBridge("AS3 socket bridge authenticated and connected.");
            int pid = EngineProcessId;
            if (pid > 0)
                _messenger.Send(new RuffleBridgeReadyMessage(pid));

            while (Volatile.Read(ref _generation) == generation)
            {
                string? line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    LogBridge("ReadLineAsync returned null (EOF).");
                    break;
                }
                if (line.Length == 0)
                    continue;

                JObject msg;
                try
                {
                    msg = JObject.Parse(line);
                }
                catch (Exception ex)
                {
                    LogBridge($"Invalid JSON from SWF: {ex.Message} | raw={line}");
                    continue;
                }

                if (msg["id"] is JToken idTok && idTok.Type == JTokenType.Integer)
                {
                    int id = idTok.Value<int>();
                    if (_pending.TryRemove(id, out TaskCompletionSource<JObject>? tcs))
                        tcs.TrySetResult(msg);
                    continue;
                }

                if (msg["t"]?.Value<string>() == "call")
                {
                    string fn = msg["name"]?.Value<string>() ?? string.Empty;
                    if (fn is "requestLoadGame" or "pre-load" or "loaded" or "debug")
                        LogBridge($"SWF->Skua call: {fn}");
                    object[] callArgs = ConvertCallArgs(msg["args"] as JArray, fn);
                    if (fn == "pext" && Volatile.Read(ref _visualsRestoredForSession) == 0 &&
                        callArgs.Length > 0 && callArgs[0] is string pextStr && pextStr.Contains("\"moveToArea\"", StringComparison.Ordinal))
                    {
                        if (Interlocked.CompareExchange(ref _visualsRestoredForSession, 1, 0) == 0)
                        {
                            _ = _allowLagKiller
                                ? Task.Run(() => ApplyLagKillerModeAsync(reassertAfterDelay: true))
                                : Task.Run(() => RestoreFullVisualsAndAnimationsAsync(reassertAfterDelay: true));
                        }
                    }
                    DispatchFlashCall(fn, callArgs);
                    if (fn is "requestLoadGame" or "pre-load" or "loaded" or "debug")
                        LogBridge($"Dispatched SWF->Skua call: {fn}");
                }
            }
            LogBridge($"Exited bridge read loop. gen={generation}, currentGen={Volatile.Read(ref _generation)}");
        }
        catch (Exception ex)
        {
            if (Volatile.Read(ref _generation) == generation)
                LogBridge($"Bridge loop ended: {ex}");
        }
        finally
        {
            if (Volatile.Read(ref _generation) == generation)
            {
                lock (_writeLock)
                {
                    if (ReferenceEquals(_bridgeClient, client))
                    {
                        _writer = null;
                        _bridgeClient = null;
                        FailAllPending(new IOException("Ruffle socket bridge disconnected."));
                    }
                }
            }
            try { client.Dispose(); } catch { }
        }
    }

    private async Task ProcessFlashCallChannelAsync()
    {
        await foreach ((string function, object[] args) in _eventChannel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (function is "requestLoadGame" or "pre-load" or "loaded" or "debug")
                LogBridge($"Channel invoking FlashCall: {function}");

            void InvokeHandlers()
            {
                FlashCallHandler? subscribers = FlashCall;
                if (subscribers is null)
                    return;

                foreach (FlashCallHandler handler in subscribers.GetInvocationList().Cast<FlashCallHandler>())
                {
                    try
                    {
                        handler(function, args);
                    }
                    catch (Exception ex)
                    {
                        _messenger.Send(new FlashErrorMessage(ex, function, args));
                    }
                }
            }

            // PacketLoggerViewModel updates an ObservableCollection on "packet"; other handlers are thread-safe
            // or already marshal UI work via Dispatcher.BeginInvoke.
            Application? app = Application.Current;
            if (function == "packet" && app?.Dispatcher is not null && !app.Dispatcher.HasShutdownStarted)
            {
                _ = app.Dispatcher.BeginInvoke((Action)InvokeHandlers);
            }
            else
            {
                InvokeHandlers();
            }
        }
    }

    private void DispatchFlashCall(string function, object[] args)
    {
        _eventChannel.Writer.TryWrite((function, args));
    }

    private static object[] ConvertCallArgs(JArray? arr, string function)
    {
        if (arr is null || arr.Count == 0)
            return Array.Empty<object>();

        object[] result = new object[arr.Count];
        for (int i = 0; i < arr.Count; i++)
        {
            object? val = FromJToken(arr[i]);
            if (function == "pext" && i == 0 && val is string pextJson)
                val = NormalizeJsonWholeNumbers(pextJson);
            result[i] = val!;
        }
        return result;
    }

    private static object? FromJToken(JToken? token)
    {
        if (token is null || token.Type is JTokenType.Null or JTokenType.Undefined)
            return null;

        switch (token.Type)
        {
            case JTokenType.Boolean:
                return token.Value<bool>();
            case JTokenType.Integer:
                long l = token.Value<long>();
                return l is >= int.MinValue and <= int.MaxValue ? (int)l : l;
            case JTokenType.Float:
                double d = token.Value<double>();
                if (double.IsFinite(d) && Math.Truncate(d) == d && Math.Abs(d) < 9007199254740992d)
                {
                    long li = (long)d;
                    return li is >= int.MinValue and <= int.MaxValue ? (int)li : li;
                }
                return d;
            case JTokenType.String:
                return token.Value<string>() ?? string.Empty;
            case JTokenType.Array:
                return ((JArray)token).Select(FromJToken).ToArray();
            case JTokenType.Object:
                IDictionary<string, object?> expando = new ExpandoObject();
                foreach (JProperty prop in ((JObject)token).Properties())
                    expando[prop.Name] = FromJToken(prop.Value);
                return expando;
            default:
                return token.ToString();
        }
    }

    public string Call(string function, params object[] args)
    {
        return Call<string>(function, args)!;
    }

    public T Call<T>(string function, params object[] args)
    {
        try
        {
            object? o = Call(function, typeof(T), args);
            return o is not null ? (T)o : (T)DefaultProvider.GetDefault<T>(typeof(T));
        }
        catch
        {
            return (T)DefaultProvider.GetDefault<T>(typeof(T));
        }
    }

    public object? Call(string function, Type type, params object[] args)
    {
        bool isScriptThread = Thread.CurrentThread.Name == "Script Thread";
        if (_lazyManager.Value.ShouldExit && isScriptThread)
            _lazyManager.Value.ScriptCts?.Token.ThrowIfCancellationRequested();

        bool isUiThread = Application.Current?.Dispatcher?.CheckAccess() == true;

        // When the user toggles Lag Killer from Game Options or F6 (UI thread), synchronize it with
        // Ruffle's full Lag Killer mode asynchronously so we never block the WPF UI thread on TCP/disk I/O.
        if (isUiThread && function.Equals("killLag", StringComparison.OrdinalIgnoreCase) && args is { Length: > 0 })
        {
            bool enable = IsTruthy(args[0]);
            if (_allowLagKiller != enable)
                AllowLagKiller = enable;
            return default;
        }

        // Only intercept automatic script/timer anti-lag calls when Lag Killer is off;
        // manual toggles clicked by the user on the UI thread (Options -> Game) are always respected.
        if (!isUiThread && !_allowLagKiller && ShouldBlockAntiLagCall(function, args, out object? rewrittenResult))
            return rewrittenResult;

        int id = Interlocked.Increment(ref _nextCallId);
        TaskCompletionSource<JObject> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        long startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            string payload = JsonConvert.SerializeObject(new
            {
                id,
                name = function,
                args = args ?? Array.Empty<object>()
            });

            if (function is "loadClient" or "setBackgroundValues")
                LogBridge($"Skua->SWF Call: {function} (id={id})");

            lock (_writeLock)
            {
                if (_writer is null)
                {
                    _pending.TryRemove(id, out _);
                    return default;
                }
                _writer.WriteLine(payload);
                _writer.Flush();
            }

            CancellationToken ct = isScriptThread && _lazyManager.Value.ScriptCts is not null
                ? _lazyManager.Value.ScriptCts.Token
                : CancellationToken.None;

            Task<JObject> waitTask = tcs.Task.WaitAsync(CallTimeout, ct);
            JObject resp = waitTask.GetAwaiter().GetResult();

            double elapsedMs = (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
            double prev = Volatile.Read(ref _bridgeLatencyMs);
            Volatile.Write(ref _bridgeLatencyMs, prev <= 0 ? elapsedMs : (prev * 0.8) + (elapsedMs * 0.2));

            if (resp["ok"]?.Value<bool>() == false)
            {
                string err = resp["err"]?.Value<string>() ?? "Unknown AS3 error";
                _messenger.Send(new FlashErrorMessage(new InvalidOperationException(err), function, args ?? Array.Empty<object>()));
                return default;
            }

            JToken? r = resp["r"];
            return ConvertReturnToken(r, type);
        }
        catch (OperationCanceledException)
        {
            _pending.TryRemove(id, out _);
            if (isScriptThread && _lazyManager.Value.ShouldExit)
                throw;
            return default;
        }
        catch (Exception ex)
        {
            _pending.TryRemove(id, out _);
            _messenger.Send(new FlashErrorMessage(ex, function, args ?? Array.Empty<object>()));
            return default;
        }
    }

    private static bool IsTruthy(object? value)
    {
        if (value is bool b)
            return b;
        if (value is string s)
            return s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";
        if (value is int i)
            return i != 0;
        if (value is long l)
            return l != 0;
        return false;
    }

    /// <summary>
    /// On Artix BattleOn Engine (Ruffle), lag killer, animation-disabling flags, low FPS throttling,
    /// and monster/player hiding are unnecessary. Intercept them globally at the Ruffle bridge level so
    /// every script runs with full visuals and animations active without editing any script files.
    /// </summary>
    private static bool ShouldBlockAntiLagCall(string function, object[]? args, out object? result)
    {
        result = default;

        if (function.Equals("killLag", StringComparison.OrdinalIgnoreCase))
        {
            if (args is { Length: > 0 } && IsTruthy(args[0]))
                return true;
            return false;
        }

        if (function.Equals("disableFX", StringComparison.OrdinalIgnoreCase) ||
            function.Equals("hidePlayers", StringComparison.OrdinalIgnoreCase))
        {
            if (args is { Length: > 0 } && IsTruthy(args[0]))
                return true;
            return false;
        }

        if (function.Equals("modEnable", StringComparison.OrdinalIgnoreCase) &&
            args is { Length: > 0 } &&
            args[0] is string modName &&
            BlockedAntiLagModules.Contains(modName))
        {
            return true;
        }

        if ((function.Equals("callGameFunction0", StringComparison.OrdinalIgnoreCase) ||
             function.Equals("callGameFunction", StringComparison.OrdinalIgnoreCase)) &&
            args is { Length: > 0 } &&
            args[0] is string fnPath &&
            fnPath.Equals("world.toggleMonsters", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (function.Equals("setGameObject", StringComparison.OrdinalIgnoreCase) && args is { Length: >= 2 } && args[0] is string path)
        {
            if (BlockedAntiLagLitePaths.Contains(path) && IsTruthy(args[1]))
            {
                args[1] = false;
                return false;
            }

            if (path.Equals("world.showAnimations", StringComparison.OrdinalIgnoreCase) && !IsTruthy(args[1]))
            {
                args[1] = true;
                return false;
            }

            if (path.Equals("litePreference.data.sCrowd", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Convert.ToString(args[1], CultureInfo.InvariantCulture), "off", StringComparison.OrdinalIgnoreCase))
            {
                args[1] = "off";
                return false;
            }

            if (path.Equals("stage.frameRate", StringComparison.OrdinalIgnoreCase))
            {
                if (double.TryParse(Convert.ToString(args[1], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out double fps) && fps < 30)
                    return true;
            }
        }

        if (function.Equals("setGameObjectKey", StringComparison.OrdinalIgnoreCase) && args is { Length: >= 3 } &&
            args[0] is string basePath && args[1] is string key)
        {
            string fullPath = $"{basePath}.{key}";
            if (BlockedAntiLagLitePaths.Contains(fullPath) && IsTruthy(args[2]))
            {
                args[2] = false;
                return false;
            }
        }

        return false;
    }

    private async Task ApplyLagKillerModeAsync(bool reassertAfterDelay)
    {
        try
        {
            if (reassertAfterDelay)
                await Task.Delay(800).ConfigureAwait(false);
            if (!_allowLagKiller)
                return;
            LogBridge("Applying Lag Killer mode (disabling visuals, VFX, SFX, and animations).");
            Call("killLag", true);
            Call("modEnable", "DisableFX");
            Call("modEnable", "HidePlayers");
            Call("setGameObject", "world.showAnimations", false);
            foreach (string path in BlockedAntiLagLitePaths)
                Call("setGameObject", path, true);
            if (reassertAfterDelay)
            {
                await Task.Delay(2000).ConfigureAwait(false);
                if (_allowLagKiller)
                {
                    Call("killLag", true);
                    Call("setGameObject", "world.showAnimations", false);
                }
            }
        }
        catch (Exception ex)
        {
            LogBridge($"ApplyLagKillerModeAsync warning: {ex.Message}");
        }
    }

    private async Task RestoreFullVisualsAndAnimationsAsync(bool reassertAfterDelay)
    {
        try
        {
            if (reassertAfterDelay)
                await Task.Delay(800).ConfigureAwait(false);
            if (_allowLagKiller)
                return;
            LogBridge("Restoring full visuals, VFX, SFX, and animations for Artix Ruffle session.");
            Call("killLag", false);
            Call("modDisable", "DisableFX");
            Call("modDisable", "HidePlayers");
            Call("setGameObject", "stage.frameRate", 30);
            Call("setGameObject", "world.showAnimations", true);
            Call("setGameObject", "litePreference.data.sCrowd", "off");
            foreach (string path in BlockedAntiLagLitePaths)
                Call("setGameObject", path, false);
            SyncVisualGameOptionsUi(enabled: false);
            if (reassertAfterDelay)
            {
                // Re-assert world.showAnimations once more after initUserDatas finishes loading server prefs (ia1 bit 17)
                await Task.Delay(2000).ConfigureAwait(false);
                if (!_allowLagKiller)
                    Call("setGameObject", "world.showAnimations", true);
            }
        }
        catch (Exception ex)
        {
            LogBridge($"RestoreFullVisualsAndAnimationsAsync warning: {ex.Message}");
        }
    }

    private static void SyncVisualGameOptionsUi(bool enabled)
    {
        try
        {
            Dispatcher? dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted)
                return;

            _ = dispatcher.BeginInvoke(() =>
            {
                try
                {
                    IScriptOption? options = Ioc.Default.GetService<IScriptOption>();
                    if (options is null)
                        return;
                    if (options.HidePlayers != enabled)
                        options.HidePlayers = enabled;
                    if (options.DisableFX != enabled)
                        options.DisableFX = enabled;
                }
                catch { }
            });
        }
        catch { }
    }

    private static object? ConvertReturnToken(JToken? token, Type targetType)
    {
        if (token is null || token.Type is JTokenType.Null or JTokenType.Undefined)
            return default;

        Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (underlying == typeof(string))
        {
            string s = token.Type == JTokenType.String
                ? token.Value<string>()!
                : token.ToString(Formatting.None);
            return NormalizeJsonWholeNumbers(s);
        }

        if (underlying == typeof(bool))
        {
            if (token.Type == JTokenType.Boolean)
                return token.Value<bool>();
            string s = token.ToString().Trim();
            if (bool.TryParse(s, out bool b))
                return b;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bi))
                return bi != 0;
            return false;
        }

        if (underlying == typeof(int) || underlying == typeof(long) || underlying == typeof(short) || underlying == typeof(byte))
        {
            if (token.Type == JTokenType.Integer)
                return Convert.ChangeType(token.Value<long>(), underlying, CultureInfo.InvariantCulture);
            if (token.Type == JTokenType.Float)
                return Convert.ChangeType((long)Math.Truncate(token.Value<double>()), underlying, CultureInfo.InvariantCulture);
            string s = token.ToString().Trim();
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                return Convert.ChangeType((long)Math.Truncate(d), underlying, CultureInfo.InvariantCulture);
            return Convert.ChangeType(s, underlying, CultureInfo.InvariantCulture);
        }

        if (underlying == typeof(double) || underlying == typeof(float) || underlying == typeof(decimal))
        {
            if (token.Type is JTokenType.Integer or JTokenType.Float)
                return Convert.ChangeType(token.Value<double>(), underlying, CultureInfo.InvariantCulture);
            return Convert.ChangeType(token.ToString(), underlying, CultureInfo.InvariantCulture);
        }

        if (underlying == typeof(object))
            return FromJToken(token);

        return token.ToObject(targetType);
    }

    /// <summary>
    /// Ruffle's AVM2 JSON.stringify formats large whole Number values (e.g. >= 2^28) with a trailing ".0"
    /// (like 383618675.0), whereas Adobe Flash writes 383618675. This JSON-aware scanner strips ".0" only
    /// from numeric tokens outside quoted strings so Newtonsoft.Json integer deserialization matches Flash.
    /// </summary>
    internal static string NormalizeJsonWholeNumbers(string input)
    {
        if (string.IsNullOrEmpty(input) || !input.Contains(".0", StringComparison.Ordinal))
            return input;

        StringBuilder? sb = null;
        bool inString = false;
        bool escaped = false;
        int len = input.Length;
        int lastCopy = 0;

        for (int i = 0; i < len; i++)
        {
            char c = input[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                inString = true;
                continue;
            }

            if (c == '.' && i + 1 < len && input[i + 1] == '0' && i > 0 && char.IsDigit(input[i - 1]))
            {
                int after = i + 2;
                if (after == len || (!char.IsDigit(input[after]) && input[after] != 'e' && input[after] != 'E'))
                {
                    sb ??= new StringBuilder(len);
                    sb.Append(input, lastCopy, i - lastCopy);
                    lastCopy = after;
                    i = after - 1;
                }
            }
        }

        if (sb is null)
            return input;

        if (lastCopy < len)
            sb.Append(input, lastCopy, len - lastCopy);
        return sb.ToString();
    }

    public object FromFlashXml(XElement el)
    {
        switch (el.Name.ToString())
        {
            case "number":
                return int.TryParse(el.Value, out int i) ? i : float.TryParse(el.Value, out float f) ? f : 0;
            case "true":
                return true;
            case "false":
                return false;
            case "null":
                return null!;
            case "array":
                return el.Elements().Select(FromFlashXml).ToArray();
            case "object":
                dynamic d = new ExpandoObject();
                el.Elements().ForEach(e => d[e.Attribute("id")!.Value] = FromFlashXml(e.Elements().First()));
                return d;
            default:
                return el.Value;
        }
    }

    public IFlashObject<T> CreateFlashObject<T>(string path)
    {
        return new FlashObject<T>(Call<int>("lnkCreate", path), this);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        StopEngine();
        _job?.Dispose();
        _job = null;
    }

    private sealed class CombinedReadStream : Stream
    {
        private readonly Stream _inner;
        private int _prefixByte;

        public CombinedReadStream(byte prefix, Stream inner)
        {
            _prefixByte = prefix;
            _inner = inner;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count <= 0)
                return 0;
            if (_prefixByte >= 0)
            {
                buffer[offset] = (byte)_prefixByte;
                _prefixByte = -1;
                return 1;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (buffer.Length == 0)
                return ValueTask.FromResult(0);
            if (_prefixByte >= 0)
            {
                buffer.Span[0] = (byte)_prefixByte;
                _prefixByte = -1;
                return ValueTask.FromResult(1);
            }
            return _inner.ReadAsync(buffer, cancellationToken);
        }

        public override void Flush() => _inner.Flush();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
