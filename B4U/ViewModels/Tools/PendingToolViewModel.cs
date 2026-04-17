namespace B4U.ViewModels.Tools;

internal sealed class PendingToolViewModel : ToolViewModelBase
{
    public PendingToolViewModel()
        : base("Pending", "Pending")
    {
    }

    public string Description => "Pending is in the queue..................";
}
