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
using B4U.ViewModels.Embedded;
using B4U.ViewModels.Tools.CodeReview;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Streams;
using B4U.Views.Dialogs;
using B4U.Views.Dialogs.Base;
using B4U.Views.Embedded;
using B4U.Views.Tools.CodeReview;
using B4U.Views.Tools.MergeCopy;
using B4U.Views.Tools.Streams;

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
        { typeof(StreamsToolViewModel), () => new StreamsToolView() },
        { typeof(LabelsToolViewModel), () => new LabelsToolView() },
        { typeof(WorkspacesToolViewModel), () => new WorkspacesToolView() },
        { typeof(BookmarkToolViewModel), () => new BookmarkToolView() },
        { typeof(ResolveToolViewModel), () => new ResolveToolView() },
        { typeof(CodeReviewToolViewModel), () => new CodeReviewToolView() },
        { typeof(CodeReviewDocumentViewModel), () => new CodeReviewDocumentView() },
        { typeof(CodeReviewListingViewModel), () => new CodeReviewListingView() },
        { typeof(MergeCopyToolViewModel), () => new MergeCopyToolView() },
        { typeof(RevisionGraphToolViewModel), () => new RevisionGraphToolView() },
        { typeof(TimeLapseToolViewModel), () => new TimeLapseToolView() },
        { typeof(BranchDiffDocumentViewModel), () => new BranchDiffDocumentView() },
        
        // Dialog Base Views
        { typeof(ConfirmationDialogViewModel), () => new ConfirmationDialog() },
        { typeof(InputDialogViewModel), () => new InputDialog() },
        
        // Custom Dialogs
        { typeof(ChangeGroupDialogViewModel), () => new ChangeGroupDialogView() },
        { typeof(PasswordDialogViewModel), () => new PasswordDialogView() },
        { typeof(ConnectionManagerDialogViewModel), () => new ConnectionManagerDialogView() },
        { typeof(StreamSpecDialogViewModel), () => new StreamSpecDialogView() },

        // Embedded content
        { typeof(ConnectionManagerViewModel), () => new ConnectionManagerView() },
        { typeof(ExternalToolsViewModel), () => new ExternalToolsView() },
        { typeof(WorkspaceEditorViewModel), () => new WorkspaceEditorView() },
        { typeof(WorkspaceDetailsViewModel), () => new WorkspaceDetailsView() },
        
        // Icon Editor
        { typeof(IconEditorDialogViewModel), () => new IconEditorDialogView() },
        
        // Overlays
        { typeof(ToolSwitcherViewModel), () => new ToolSwitcherView() },
        { typeof(ToolPaletteViewModel), () => new ToolPaletteView() },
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
