using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Services.Base;

namespace B4U.Services;

internal sealed partial class NotificationService : ReactiveObject, INotificationService
{
    [Reactive] private string? _lastMessage;

    public void Publish(string message)
    {
        LastMessage = message;
    }
}
