using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Skua.Core.Interfaces;
using Skua.Core.Messaging;
using Skua.Core.Models;
using Skua.Core.Utils;

namespace Skua.Core.ViewModels;

public partial class LogTabViewModel : ObservableRecipient
{
    private const int MaxLogEntries = 5000;

    public LogTabViewModel(string title, ILogService logService, IDispatcherService dispatcherService, LogType logType)
    {
        Messenger.Register<LogTabViewModel, AddLogMessage>(this, AddLog);

        Title = title;
        _logService = logService;
        _dispatcherService = dispatcherService;
        _logType = logType;
    }

    private readonly ILogService _logService;
    private readonly IDispatcherService _dispatcherService;
    private readonly LogType _logType;
    private readonly List<string> _allLogs = new();

    public string Title { get; }
    public RangedObservableCollection<string> Logs { get; } = new();

    [ObservableProperty]
    private string _filterText = string.Empty;

    partial void OnFilterTextChanged(string value)
    {
        RebuildFilteredLogs();
    }

    private void RebuildFilteredLogs()
    {
        string filter = FilterText?.Trim() ?? string.Empty;
        Logs.Clear();
        if (string.IsNullOrEmpty(filter))
        {
            Logs.AddRange(_allLogs);
            return;
        }

        List<string> matched = new();
        foreach (string line in _allLogs)
        {
            if (line.Contains(filter, StringComparison.OrdinalIgnoreCase))
                matched.Add(line);
        }
        Logs.AddRange(matched);
    }

    [RelayCommand]
    private void SaveLog()
    {
        Ioc.Default.GetRequiredService<IFileDialogService>().SaveText(LogsToString(Logs));
    }

    [RelayCommand]
    private void ClearLog()
    {
        _logService.ClearLog(_logType);
        _allLogs.Clear();
        Logs.Clear();
    }

    [RelayCommand]
    private void CopyLog()
    {
        Ioc.Default.GetRequiredService<IClipboardService>().SetText(LogsToString(Logs));
    }

    private void AddLog(LogTabViewModel recipient, AddLogMessage message)
    {
        if (message.LogType != recipient._logType)
            return;

        // Non-blocking UI dispatch prevents Bot.Log calls from stalling the script thread.
        _dispatcherService.InvokeAsync(() =>
        {
            if (recipient._allLogs.Count >= MaxLogEntries)
                recipient._allLogs.RemoveAt(0);
            recipient._allLogs.Add(message.Text);

            string filter = recipient.FilterText?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(filter) || message.Text.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                if (recipient.Logs.Count >= MaxLogEntries)
                    recipient.Logs.RemoveAt(0);
                recipient.Logs.Add(message.Text);
            }
        });
    }

    private static string LogsToString(IEnumerable<string> logs)
    {
        return string.Join(Environment.NewLine, logs);
    }
}