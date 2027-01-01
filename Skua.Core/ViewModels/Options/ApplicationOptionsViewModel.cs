namespace Skua.Core.ViewModels;

public class ApplicationOptionsViewModel : BotControlViewModelBase
{
    public ApplicationOptionsViewModel(List<DisplayOptionItemViewModelBase> appOptions)
        : base("Application Options", 480, 560)
    {
        ApplicationOptions = appOptions;
    }

    public List<DisplayOptionItemViewModelBase> ApplicationOptions { get; }
}