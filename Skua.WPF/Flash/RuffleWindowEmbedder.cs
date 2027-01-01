using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Skua.WPF.Flash;

/// <summary>
/// WinForms Panel host that intercepts focus and child mouse-click notifications so a cross-process
/// WS_CHILD Ruffle/winit window reliably receives Win32 keyboard focus (typing, WASD, skills).
/// </summary>
internal sealed class RuffleHostPanel : Panel
{
    private const int WM_SETFOCUS = 0x0007;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int WM_PARENTNOTIFY = 0x0210;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_XBUTTONDOWN = 0x020B;

    internal Action<bool>? FocusChildRequested;

    public RuffleHostPanel()
    {
        BackColor = Color.FromArgb(18, 18, 18);
        Dock = DockStyle.Fill;
        TabStop = true;
        SetStyle(ControlStyles.Selectable, true);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_SETFOCUS:
                base.WndProc(ref m);
                FocusChildRequested?.Invoke(false);
                if (IsHandleCreated)
                    BeginInvoke((Action)(() => FocusChildRequested?.Invoke(false)));
                return;

            case WM_MOUSEACTIVATE:
                base.WndProc(ref m);
                FocusChildRequested?.Invoke(true);
                if (IsHandleCreated)
                    BeginInvoke((Action)(() => FocusChildRequested?.Invoke(false)));
                return;

            case WM_PARENTNOTIFY:
                int lowWord = unchecked((int)(m.WParam.ToInt64() & 0xFFFF));
                if (lowWord is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN)
                {
                    base.WndProc(ref m);
                    FocusChildRequested?.Invoke(true);
                    // Also re-assert focus after WPF/WinForms finishes processing the click activation.
                    if (IsHandleCreated)
                        BeginInvoke((Action)(() => FocusChildRequested?.Invoke(false)));
                    return;
                }
                break;
        }

        base.WndProc(ref m);
    }
}

/// <summary>
/// Locates the Artix BattleOn Engine top-level Win32 window and embeds it as a WS_CHILD window
/// inside a WinForms Panel hosted by WPF's WindowsFormsHost, with support for Pop-Out / Re-Dock
/// and reliable cross-process Win32 keyboard focus forwarding.
/// </summary>
internal sealed class RuffleWindowEmbedder : IDisposable
{
    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;

    private const long WS_CHILD = 0x40000000L;
    private const long WS_POPUP = 0x80000000L;
    private const long WS_CAPTION = 0x00C00000L;
    private const long WS_THICKFRAME = 0x00040000L;
    private const long WS_MINIMIZEBOX = 0x00020000L;
    private const long WS_MAXIMIZEBOX = 0x00010000L;
    private const long WS_SYSMENU = 0x00080000L;
    private const long WS_TABSTOP = 0x00010000L;
    private const long WS_CLIPSIBLINGS = 0x04000000L;
    private const long WS_CLIPCHILDREN = 0x02000000L;

    private const long WS_EX_APPWINDOW = 0x00040000L;
    private const long WS_EX_WINDOWEDGE = 0x00000100L;
    private const long WS_EX_CLIENTEDGE = 0x00000200L;
    private const long WS_EX_DLGMODALFRAME = 0x00000001L;
    private const long WS_EX_NOPARENTNOTIFY = 0x00000004L;
    private const long WS_EX_NOACTIVATE = 0x08000000L;
    private const long WS_EX_CONTROLPARENT = 0x00010000L;

    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const int SW_RESTORE = 9;
    private const uint GW_OWNER = 4;
    private const uint GA_ROOT = 2;

    private readonly RuffleHostPanel _hostPanel;
    private CancellationTokenSource? _findCts;
    private nint _childHwnd;
    private uint _childThreadId;
    private nint _originalStyle;
    private nint _originalExStyle;
    private bool _isDocked;

    public RuffleWindowEmbedder(RuffleHostPanel hostPanel)
    {
        _hostPanel = hostPanel;
        _hostPanel.Resize += HostPanel_Resize;
        _hostPanel.FocusChildRequested = FocusChild;
    }

    public bool IsDocked => _isDocked;
    public bool HasWindow => _childHwnd != IntPtr.Zero && IsWindow(_childHwnd);
    public nint ChildHwnd => _childHwnd;

    public void Reset()
    {
        CancelFind();
        _childHwnd = IntPtr.Zero;
        _childThreadId = 0;
        _originalStyle = IntPtr.Zero;
        _originalExStyle = IntPtr.Zero;
        _isDocked = false;
    }

    public async Task AttachToProcessAsync(int pid)
    {
        CancelFind();
        _childHwnd = IntPtr.Zero;
        _childThreadId = 0;
        _isDocked = false;

        CancellationTokenSource cts = new(TimeSpan.FromSeconds(20));
        _findCts = cts;
        CancellationToken token = cts.Token;

        nint found = IntPtr.Zero;
        while (!token.IsCancellationRequested)
        {
            found = FindMainWindowForProcess(pid);
            if (found != IntPtr.Zero)
                break;

            try
            {
                await Task.Delay(50, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (found == IntPtr.Zero || token.IsCancellationRequested)
            return;

        _childHwnd = found;
        _childThreadId = GetWindowThreadProcessId(found, out _);
        _originalStyle = GetWindowLongPtr(found, GWL_STYLE);
        _originalExStyle = GetWindowLongPtr(found, GWL_EXSTYLE);

        if (_hostPanel.IsHandleCreated)
        {
            if (_hostPanel.InvokeRequired)
                _hostPanel.Invoke(Dock);
            else
                Dock();
        }
    }

    public void Dock()
    {
        if (!HasWindow || !_hostPanel.IsHandleCreated)
            return;

        if (IsIconic(_childHwnd))
            ShowWindow(_childHwnd, SW_RESTORE);

        // Allow host panel to delegate focus cleanly into child windows
        nint hostEx = GetWindowLongPtr(_hostPanel.Handle, GWL_EXSTYLE);
        SetWindowLongPtr(_hostPanel.Handle, GWL_EXSTYLE, new nint(hostEx.ToInt64() | WS_EX_CONTROLPARENT));

        nint style = GetWindowLongPtr(_childHwnd, GWL_STYLE);
        long newStyle = (style.ToInt64() & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU))
                        | WS_CHILD | WS_TABSTOP | WS_CLIPSIBLINGS | WS_CLIPCHILDREN;
        SetWindowLongPtr(_childHwnd, GWL_STYLE, new nint(newStyle));

        nint exStyle = GetWindowLongPtr(_childHwnd, GWL_EXSTYLE);
        long newExStyle = exStyle.ToInt64() & ~(WS_EX_APPWINDOW | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE | WS_EX_DLGMODALFRAME | WS_EX_NOPARENTNOTIFY | WS_EX_NOACTIVATE);
        SetWindowLongPtr(_childHwnd, GWL_EXSTYLE, new nint(newExStyle));

        SetParent(_childHwnd, _hostPanel.Handle);
        _isDocked = true;
        ResizeChild();
        FocusChild();
        Trace.WriteLine($"[RuffleWindowEmbedder] Docked engine HWND=0x{_childHwnd:X} into host HWND=0x{_hostPanel.Handle:X}");
    }

    public void FocusChild() => FocusChild(ensureForeground: false);

    public void FocusChild(bool ensureForeground)
    {
        if (!_isDocked || !HasWindow || !_hostPanel.IsHandleCreated)
            return;

        if (ensureForeground)
        {
            nint rootHwnd = GetAncestor(_hostPanel.Handle, GA_ROOT);
            if (rootHwnd != IntPtr.Zero && GetForegroundWindow() != rootHwnd)
                SetForegroundWindow(rootHwnd);
        }

        if (!ensureForeground && GetFocus() == _childHwnd)
            return;

        // SetParent across processes already attaches the parent/child Win32 input queues.
        // Calling SetFocus directly hands WM_SETFOCUS and all subsequent WM_KEYDOWN/WM_CHAR to Ruffle.
        nint prev = SetFocus(_childHwnd);
        if (prev == IntPtr.Zero && GetFocus() != _childHwnd)
        {
            // Fallback: temporarily ensure thread input is attached if Windows hasn't attached it yet.
            uint cur = GetCurrentThreadId();
            uint target = _childThreadId != 0 ? _childThreadId : GetWindowThreadProcessId(_childHwnd, out _);
            if (target != 0 && target != cur)
            {
                AttachThreadInput(cur, target, true);
                SetFocus(_childHwnd);
            }
        }
    }

    public void PopOut()
    {
        if (!HasWindow)
            return;

        _isDocked = false;
        SetParent(_childHwnd, IntPtr.Zero);
        if (_originalStyle != IntPtr.Zero)
            SetWindowLongPtr(_childHwnd, GWL_STYLE, _originalStyle);
        if (_originalExStyle != IntPtr.Zero)
            SetWindowLongPtr(_childHwnd, GWL_EXSTYLE, _originalExStyle);

        SetWindowPos(_childHwnd, IntPtr.Zero, 100, 100, 974, 589, SWP_NOZORDER | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        SetForegroundWindow(_childHwnd);
        Trace.WriteLine($"[RuffleWindowEmbedder] Popped out engine HWND=0x{_childHwnd:X}");
    }

    public void ResizeChild()
    {
        if (!_isDocked || !HasWindow || !_hostPanel.IsHandleCreated)
            return;

        int w = _hostPanel.ClientSize.Width;
        int h = _hostPanel.ClientSize.Height;
        if (w < 16 || h < 16)
            return;

        SetWindowPos(_childHwnd, IntPtr.Zero, 0, 0, w, h, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    }

    private void HostPanel_Resize(object? sender, EventArgs e)
    {
        ResizeChild();
    }

    private void CancelFind()
    {
        try
        {
            _findCts?.Cancel();
            _findCts?.Dispose();
        }
        catch { }
        _findCts = null;
    }

    private static nint FindMainWindowForProcess(int pid)
    {
        nint result = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint winPid);
            if ((int)winPid != pid)
                return true;
            if (!IsWindowVisible(hwnd))
                return true;
            if (GetWindow(hwnd, GW_OWNER) != IntPtr.Zero)
                return true;
            if (GetWindowTextLengthW(hwnd) <= 0)
                return true;
            if (!IsIconic(hwnd))
            {
                if (!GetWindowRect(hwnd, out RECT rect))
                    return true;
                if ((rect.Right - rect.Left) < 200 || (rect.Bottom - rect.Top) < 150)
                    return true;
            }

            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public void Dispose()
    {
        CancelFind();
        _hostPanel.Resize -= HostPanel_Resize;
        _hostPanel.FocusChildRequested = null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint uCmd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLengthW(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetParent(nint hWndChild, nint hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetFocus(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetFocus();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint gaFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool fAttach);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong32(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

    private static nint GetWindowLongPtr(nint hWnd, int nIndex) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new nint(GetWindowLong32(hWnd, nIndex));

    private static nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong) =>
        IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : new nint(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
}
