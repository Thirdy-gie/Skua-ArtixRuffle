using Skua.Core.Interfaces;
using System;
using System.Windows;

namespace Skua.WPF.Services;

public class DispatcherService : IDispatcherService
{
    public void Invoke(Action action)
    {
        Application.Current?.Dispatcher.Invoke(action);
    }

    public void InvokeAsync(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.HasShutdownStarted)
            _ = dispatcher.BeginInvoke(action);
    }
}