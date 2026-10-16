using B4U.ViewModels;
using ReactiveUI.SourceGenerators;
using B4U.Perforce.Records;
using B4U.Perforce.Models;
using B4U.Models;

namespace B4U.State;

public partial class AppState : ViewModelBase
{
    [Reactive] private string _currentDepotPath = "/";

    [Reactive] private string _currentLocalPath = string.Empty;

    [Reactive] private InfoRecord _userInfo = new();

    [Reactive] private DescribeFile? _activeDescribeFile;

    [Reactive] private ChangeRecord? _activeChangeRecord;

    [Reactive] private FStatRecord? _activeFileRecord;

    [Reactive] private FStatRecord? _activeOpenInEditorFileRecord;

    [Reactive] private string? _activeOpenedChangeFilePath;

    [Reactive] private StreamRecord? _activeStreamRecord;

    [Reactive] private string? _activeStreamPath;

    [Reactive] private LastSyncInfo? _lastSyncInfo;
}
