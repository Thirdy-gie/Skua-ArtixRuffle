using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Models;
using Skua.Core.Utils;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Skua.WPF.Services;

public class HotKeyService : IHotKeyService, IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_QUIT = 0x0012;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;

    private const long RepeatSuppressMs = 350;

    private sealed record HookBinding(string Name, int VkCode, Key Key, ModifierKeys Modifiers, IRelayCommand Command);

    private static int _textFocusHandlersRegistered;
    private static volatile bool _wpfTextInputFocused;

    private readonly Dictionary<string, IRelayCommand> _hotKeys;
    private readonly ISettingsService _settingsService;
    private readonly IDecamelizer _decamelizer;
    private readonly IFlashUtil _flashUtil;
    private readonly List<KeyBinding> _registeredBindings = new();
    private readonly Dictionary<int, long> _lastTriggeredTicks = new();
    private readonly LowLevelKeyboardProc _hookProc;
    private readonly object _hookLifecycleLock = new();

    private volatile HookBinding[] _hookBindings = Array.Empty<HookBinding>();
    private volatile bool _isSuspended;
    private Thread? _hookThread;
    private uint _hookThreadId;
    private IntPtr _hookHandle = IntPtr.Zero;
    private bool _mainWindowHooked;
    private bool _disposed;

    public HotKeyService(
        Dictionary<string, IRelayCommand> hotKeys,
        ISettingsService settingsService,
        IDecamelizer decamelizer,
        IFlashUtil flashUtil)
    {
        _hotKeys = hotKeys;
        _settingsService = settingsService;
        _decamelizer = decamelizer;
        _flashUtil = flashUtil;
        _hookProc = HookCallback;
        EnsureTextInputTracking();
    }

    private static void EnsureTextInputTracking()
    {
        if (Interlocked.CompareExchange(ref _textFocusHandlersRegistered, 1, 0) != 0)
            return;

        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => _wpfTextInputFocused = true));
        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => _wpfTextInputFocused = false));
        EventManager.RegisterClassHandler(typeof(TextBoxBase), FrameworkElement.UnloadedEvent, new RoutedEventHandler((_, _) => _wpfTextInputFocused = false));
        EventManager.RegisterClassHandler(typeof(PasswordBox), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => _wpfTextInputFocused = true));
        EventManager.RegisterClassHandler(typeof(PasswordBox), UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => _wpfTextInputFocused = false));
        EventManager.RegisterClassHandler(typeof(PasswordBox), FrameworkElement.UnloadedEvent, new RoutedEventHandler((_, _) => _wpfTextInputFocused = false));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) =>
        {
            if (e.NewFocus is not TextBoxBase and not PasswordBox)
                _wpfTextInputFocused = false;
        }));
    }

    public bool IsSuspended
    {
        get => _isSuspended;
        set => _isSuspended = value;
    }

    public void Reload()
    {
        ClearRegisteredBindings();

        StringCollection? hotkeys = _settingsService.Get<StringCollection>("HotKeys");
        hotkeys ??= new StringCollection();

        EnsureAllBindingsExist(hotkeys);
        _settingsService.Set("HotKeys", hotkeys);

        List<HookBinding> parsedHookBindings = new();
        List<KeyBinding> fallbackWpfBindings = new();

        foreach (string? hk in hotkeys)
        {
            if (string.IsNullOrEmpty(hk))
                continue;

            string[] split = hk.Split('|');
            if (!_hotKeys.TryGetValue(split[0], out IRelayCommand? command))
                continue;

            if (split.Length < 2 || string.IsNullOrWhiteSpace(split[1]))
                continue;

            KeyBinding? kb = ParseToKeyBinding(split[1]);
            if (kb is null)
            {
                StrongReferenceMessenger.Default.Send<HotKeyErrorMessage>(new(split[0]));
                continue;
            }

            kb.Command = command;
            fallbackWpfBindings.Add(kb);

            int vk = KeyInterop.VirtualKeyFromKey(kb.Key);
            if (vk > 0)
                parsedHookBindings.Add(new HookBinding(split[0], vk, kb.Key, kb.Modifiers, command));
        }

        _hookBindings = parsedHookBindings.ToArray();

        bool hookActive = EnsureHookThreadRunning();
        if (Application.Current?.MainWindow is { } mainWindow && !_mainWindowHooked)
        {
            _mainWindowHooked = true;
            mainWindow.Activated += (_, _) =>
            {
                if (!_disposed && _hookHandle == IntPtr.Zero)
                    EnsureHookThreadRunning();
            };
        }
        if (!hookActive && Application.Current?.MainWindow != null)
        {
            foreach (KeyBinding kb in fallbackWpfBindings)
            {
                Application.Current.MainWindow.InputBindings.Add(kb);
                _registeredBindings.Add(kb);
            }
        }
    }

    private bool EnsureHookThreadRunning()
    {
        lock (_hookLifecycleLock)
        {
            if (_disposed)
                return false;

            if (_hookThread is { IsAlive: true } && _hookHandle != IntPtr.Zero)
                return true;

            using ManualResetEventSlim ready = new(false);
            bool installed = false;

            int hookErr = 0;
            Thread thread = new(() =>
            {
                _hookThreadId = GetCurrentThreadId();
                // Ensure the thread has a Win32 message queue before signaling readiness.
                PeekMessage(out _, IntPtr.Zero, 0, 0, 0);

                try
                {
                    IntPtr hMod = GetModuleHandle(null);
                    _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, hMod, 0);
                    installed = _hookHandle != IntPtr.Zero;
                    if (!installed)
                        hookErr = Marshal.GetLastWin32Error();
                }
                catch
                {
                    installed = false;
                }
                finally
                {
                    ready.Set();
                }

                if (!installed)
                    return;

                try
                {
                    while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                }
                finally
                {
                    IntPtr handle = Interlocked.Exchange(ref _hookHandle, IntPtr.Zero);
                    if (handle != IntPtr.Zero)
                    {
                        try { UnhookWindowsHookEx(handle); } catch { }
                    }
                    _hookThreadId = 0;
                }
            })
            {
                Name = "SkuaHotKeyHook",
                IsBackground = true
            };

            _hookThread = thread;
            thread.Start();
            ready.Wait(TimeSpan.FromSeconds(2));
            if (installed)
                Trace.WriteLine("[HotKeyService] Installed dedicated-thread WH_KEYBOARD_LL hook for Skua + Artix Ruffle hotkeys.");
            else
                Trace.WriteLine($"[HotKeyService] SetWindowsHookEx failed (err={hookErr}); falling back to WPF InputBindings.");
            return installed;
        }
    }

    private void StopHookThread()
    {
        Thread? thread;
        uint tid;
        lock (_hookLifecycleLock)
        {
            thread = _hookThread;
            tid = _hookThreadId;
            _hookThread = null;
        }

        if (tid != 0)
        {
            try { PostThreadMessage(tid, WM_QUIT, IntPtr.Zero, IntPtr.Zero); } catch { }
        }

        if (thread is { IsAlive: true })
        {
            try { thread.Join(500); } catch { }
        }

        IntPtr leftover = Interlocked.Exchange(ref _hookHandle, IntPtr.Zero);
        if (leftover != IntPtr.Zero)
        {
            try { UnhookWindowsHookEx(leftover); } catch { }
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_disposed && !_isSuspended)
        {
            int msg = wParam.ToInt32();
            if (msg is WM_KEYUP or WM_SYSKEYUP)
            {
                int upVk = Marshal.ReadInt32(lParam);
                _lastTriggeredTicks.Remove(upVk);
            }
            else if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                HookBinding[] bindings = _hookBindings;
                if (bindings.Length > 0)
                {
                    int vkCode = Marshal.ReadInt32(lParam);

                    // Fast exit for the 99.9% of keys not bound to any hotkey (WASD, typing, etc.)
                    bool candidateExists = false;
                    for (int i = 0; i < bindings.Length; i++)
                    {
                        if (bindings[i].VkCode == vkCode)
                        {
                            candidateExists = true;
                            break;
                        }
                    }

                    if (candidateExists && IsSkuaOrEngineForeground(out IntPtr fgHwnd, out uint fgPid, out uint fgThreadId))
                    {
                        ModifierKeys currentModifiers = GetCurrentModifiers();
                        HookBinding? matched = null;
                        for (int i = 0; i < bindings.Length; i++)
                        {
                            if (bindings[i].VkCode == vkCode && bindings[i].Modifiers == currentModifiers)
                            {
                                matched = bindings[i];
                                break;
                            }
                        }

                        if (matched is not null && !ShouldDeferToTextInput(matched, fgHwnd, fgPid, fgThreadId))
                        {
                            long now = Environment.TickCount64;
                            if (_lastTriggeredTicks.TryGetValue(vkCode, out long lastTick) && (now - lastTick) < RepeatSuppressMs)
                                return (IntPtr)1;

                            _lastTriggeredTicks[vkCode] = now;

                            Dispatcher? dispatcher = Application.Current?.Dispatcher;
                            if (dispatcher is not null && !dispatcher.HasShutdownStarted)
                            {
                                HookBinding toRun = matched;
                                _ = dispatcher.BeginInvoke(() =>
                                {
                                    try
                                    {
                                        if (toRun.Command.CanExecute(null))
                                            toRun.Command.Execute(null);
                                    }
                                    catch (Exception ex)
                                    {
                                        Trace.WriteLine($"[HotKeyService] Error executing hotkey '{toRun.Name}': {ex}");
                                    }
                                });
                            }

                            return (IntPtr)1;
                        }
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private bool IsSkuaOrEngineForeground(out IntPtr foregroundHwnd, out uint foregroundPid, out uint foregroundThreadId)
    {
        foregroundHwnd = GetForegroundWindow();
        foregroundPid = 0;
        foregroundThreadId = 0;
        if (foregroundHwnd == IntPtr.Zero)
            return false;

        foregroundThreadId = GetWindowThreadProcessId(foregroundHwnd, out foregroundPid);
        if (foregroundPid == (uint)Environment.ProcessId)
            return true;

        int enginePid = _flashUtil.ActiveProcessId;
        return enginePid > 0 && foregroundPid == (uint)enginePid;
    }

    private static ModifierKeys GetCurrentModifiers()
    {
        ModifierKeys mods = ModifierKeys.None;
        if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0)
            mods |= ModifierKeys.Control;
        if ((GetAsyncKeyState(VK_MENU) & 0x8000) != 0)
            mods |= ModifierKeys.Alt;
        if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0)
            mods |= ModifierKeys.Shift;
        return mods;
    }

    private static bool ShouldDeferToTextInput(HookBinding binding, IntPtr fgHwnd, uint fgPid, uint fgThreadId)
    {
        // Function keys (F1-F24) and Ctrl/Alt shortcuts never conflict with typing in text fields.
        if (binding.Modifiers.HasFlag(ModifierKeys.Control) || binding.Modifiers.HasFlag(ModifierKeys.Alt))
            return false;
        if (binding.Key is >= Key.F1 and <= Key.F24)
            return false;

        // If the foreground window is not a Skua WPF window, never defer.
        if (fgPid != (uint)Environment.ProcessId)
            return false;

        // Verify the actual Win32 keyboard-focused HWND on the foreground thread.
        // When the user clicks into the docked cross-process Artix Ruffle child HWND,
        // hwndFocus belongs to the Ruffle process (not Skua), so we are NOT in a WPF TextBox.
        GUITHREADINFO guiInfo = new() { cbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
        if (GetGUIThreadInfo(fgThreadId, ref guiInfo))
        {
            IntPtr focusHwnd = guiInfo.hwndFocus;
            if (focusHwnd != IntPtr.Zero)
            {
                GetWindowThreadProcessId(focusHwnd, out uint focusPid);
                if (focusPid != (uint)Environment.ProcessId)
                {
                    _wpfTextInputFocused = false;
                    return false;
                }
            }
            else
            {
                // No Win32 control has focus on the foreground thread (e.g. after closing/hiding a dialog).
                _wpfTextInputFocused = false;
                return false;
            }
        }

        // Also never hijack Insert / PageUp / PageDown / Pause / PrintScreen hotkeys even when a single-line search box has focus.
        if (binding.Key is Key.Insert or Key.Next or Key.Prior or Key.Pause or Key.PrintScreen)
            return false;

        // Avoid hijacking unmodified typing keys when actively typing inside a WPF TextBox / PasswordBox in Skua.
        return _wpfTextInputFocused;
    }

    private void ClearRegisteredBindings()
    {
        if (Application.Current?.MainWindow != null)
        {
            foreach (KeyBinding binding in _registeredBindings)
            {
                Application.Current.MainWindow.InputBindings.Remove(binding);
            }
        }
        _registeredBindings.Clear();
    }

    public List<T> GetHotKeys<T>()
        where T : IHotKey, new()
    {
        StringCollection hotkeys = _settingsService.Get<StringCollection>("HotKeys") ?? new StringCollection();

        EnsureAllBindingsExist(hotkeys);
        _settingsService.Set("HotKeys", hotkeys);

        List<T> parsed = new();
        foreach (string? hk in hotkeys)
        {
            if (string.IsNullOrEmpty(hk))
                continue;
            string[] split = hk.Split('|');
            string gesture = split.Length > 1 ? split[1] : string.Empty;
            parsed.Add(new() { Binding = split[0], Title = _decamelizer.Decamelize(split[0], null), KeyGesture = gesture });
        }
        return parsed;
    }

    public HotKey? ParseToHotKey(string keyGesture)
    {
        KeyBinding? kb = ParseToKeyBinding(keyGesture);
        return kb is null
            ? null
            : new HotKey(kb.Key.ToString(), kb.Modifiers.HasFlag(ModifierKeys.Control), kb.Modifiers.HasFlag(ModifierKeys.Alt), kb.Modifiers.HasFlag(ModifierKeys.Shift));
    }

    private KeyBinding? ParseToKeyBinding(string keyGesture)
    {
        string ksc = keyGesture.ToLower();
        KeyBinding kb = new();

        if (ksc.Contains("alt"))
            kb.Modifiers = ModifierKeys.Alt;
        if (ksc.Contains("shift"))
            kb.Modifiers |= ModifierKeys.Shift;
        if (ksc.Contains("ctrl") || ksc.Contains("ctl"))
            kb.Modifiers |= ModifierKeys.Control;

        string key =
            ksc.Replace("+", string.Empty)
               .Replace("alt", string.Empty)
               .Replace("shift", string.Empty)
               .Replace("ctrl", string.Empty)
               .Replace("ctl", string.Empty)
               .Trim();

        key = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(key);
        if (!string.IsNullOrEmpty(key))
        {
            KeyConverter keyConverter = new();
            object? convertedKey;
            try
            {
                convertedKey = keyConverter.ConvertFromString(key);
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (FormatException)
            {
                return null;
            }

            if (convertedKey is not Key parsedKey)
                return null;

            kb.Key = parsedKey;
        }

        return kb.Key == Key.None ? null : kb;
    }

    private void EnsureAllBindingsExist(StringCollection hotkeys)
    {
        HashSet<string> existing = new();
        HashSet<string> usedGestures = new(StringComparer.OrdinalIgnoreCase);
        foreach (string? hk in hotkeys)
        {
            if (string.IsNullOrWhiteSpace(hk))
                continue;
            string[] split = hk.Split('|');
            if (split.Length > 0 && !string.IsNullOrWhiteSpace(split[0]))
                existing.Add(split[0]);
            if (split.Length > 1 && !string.IsNullOrWhiteSpace(split[1]))
                usedGestures.Add(split[1]);
        }

        foreach (string key in _hotKeys.Keys)
        {
            if (existing.Contains(key))
                continue;

            string gesture = string.Empty;
            if (string.Equals(key, "ToggleLagKiller", StringComparison.Ordinal) && !usedGestures.Contains("F6"))
                gesture = "F6";

            hotkeys.Add($"{key}|{gesture}");
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            StopHookThread();
            if (disposing)
            {
                _hookBindings = Array.Empty<HookBinding>();
                ClearRegisteredBindings();
                _hotKeys.Clear();
            }
        }
    }

    ~HotKeyService()
    {
        Dispose(false);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public uint cbSize;
        public uint flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
}
