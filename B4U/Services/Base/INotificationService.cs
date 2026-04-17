namespace B4U.Services.Base;

internal interface INotificationService
{
    string? LastMessage { get; }

    void Publish(string message);
}
