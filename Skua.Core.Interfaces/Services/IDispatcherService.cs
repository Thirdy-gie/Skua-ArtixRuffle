namespace Skua.Core.Interfaces;

public interface IDispatcherService
{
    void Invoke(Action action);
    void InvokeAsync(Action action) => Invoke(action);
}