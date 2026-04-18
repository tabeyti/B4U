using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Dock.Model.Core;
using ReactiveUI;
using System;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.Views;
using B4U.Views.Tools;
using System.Collections.Generic;
using B4U.Views.Tools.Pending;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Dialogs.Base;
using B4U.Views.Dialogs;
using B4U.Views.Dialogs.Base;

namespace B4U;

public partial class ViewLocator : IDataTemplate
{
    private static Dictionary<Type, Func<Control>> ViewFactories { get; } = new()
    {
        // Tools
        { typeof(NavToolViewModel), () => new NavToolView() },
        { typeof(HistoryToolViewModel), () => new HistoryToolView() },
        { typeof(CommandLogViewModel), () => new CommandLogView() },
        { typeof(DiffToolViewModel), () => new DiffToolView() },
        { typeof(DiffDocumentViewModel), () => new DiffDocumentView() },
        { typeof(BlameToolViewModel), () => new BlameToolView() },
        { typeof(BlameDocumentViewModel), () => new BlameDocumentView() },
        { typeof(ChangeDetailsToolViewModel), () => new ChangeDetailsToolView() },
        { typeof(ChangeDetailsViewModel), () => new ChangeDetailsDocumentView() },
        { typeof(SearchToolViewModel), () => new SearchToolView() },
        { typeof(PendingViewModel), () => new PendingView() },
        { typeof(PendingChangeDetailsViewModel), () => new PendingChangeDetailsView() },
        { typeof(ShelvedFilesGridViewModel), () => new ShelvedFilesGridView() },
        { typeof(OpenedFilesGridViewModel), () => new OpenedFilesGridView() },
        { typeof(UsersToolViewModel), () => new UsersToolView() },
        { typeof(WorkspacesToolViewModel), () => new WorkspacesToolView() },
        { typeof(BookmarkToolViewModel), () => new BookmarkToolView() },
        { typeof(ResolveToolViewModel), () => new ResolveToolView() },
        
        // Dialog Base Views
        { typeof(ConfirmationDialogViewModel), () => new ConfirmationDialog() },
        { typeof(InputDialogViewModel), () => new InputDialog() },
        
        // Custom Dialogs
        { typeof(ChangeGroupDialogViewModel), () => new ChangeGroupDialogView() },
        { typeof(PasswordDialogViewModel), () => new PasswordDialogView() },
        { typeof(ConnectionManagerDialogViewModel), () => new ConnectionManagerDialogView() },
        
        // Overlays
        { typeof(ToolSwitcherViewModel), () => new ToolSwitcherView() },
    };

    public Control? Build(object? data)
    {
        if (data is null)
        {
            return null;
        }

        var type = data.GetType();

        if (ViewFactories.TryGetValue(type, out var factory))
        {
            return factory();
        }

        return new TextBlock { Text = "Couldn't find view" };
    }

    public bool Match(object? data)
    {
        return data is ReactiveObject || data is IDockable;
    }
}


//public class ViewLocator : ViewLocatorBase
//{
//    /// <inheritdoc />
//    protected override string GetViewName(object viewModel) =>
//        viewModel.GetType().FullName!.Replace("ViewModel", "View");
//}
