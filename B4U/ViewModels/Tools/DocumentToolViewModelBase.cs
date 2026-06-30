using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI;
using System;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Base class for tools that host a nested <see cref="IDocumentDock"/>.
/// </summary>
public abstract class DocumentToolViewModelBase : ToolViewModelBase
{
    // These Dock-owned references need protected setters; keep manual setters until generator support is verified.
    private Factory? _documentFactory;
    private IRootDock? _documentLayout;
    private IDocumentDock? _documentDock;

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public Factory? DocumentFactory
    {
        get => _documentFactory;
        protected set => this.RaiseAndSetIfChanged(ref _documentFactory, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IRootDock? DocumentLayout
    {
        get => _documentLayout;
        protected set => this.RaiseAndSetIfChanged(ref _documentLayout, value);
    }

    [Newtonsoft.Json.JsonIgnore]
    [System.Text.Json.Serialization.JsonIgnore]
    public IDocumentDock? DocumentDock
    {
        get => _documentDock;
        protected set => this.RaiseAndSetIfChanged(ref _documentDock, value);
    }

    protected void EnsureDocumentDockInitialized(
        string dockId,
        string dockTitle,
        string dockGroup,
        string emptyContent,
        string rootId,
        string rootTitle,
        Action<Factory, IDocumentDock> initializeDocuments)
    {
        if (DocumentDock != null)
        {
            return;
        }

        Factory documentFactory = new();
        DocumentDock documentDock = new()
        {
            Id = dockId,
            Title = dockTitle,
            DockGroup = dockGroup,
            CanCreateDocument = false,
            CanClose = false,
            CanFloat = false,
            CanPin = false,
            CanDockAsDocument = true,
            CanCloseLastDockable = false,
            EnableWindowDrag = true,
            EnableGlobalDocking = false,
            VisibleDockables = documentFactory.CreateList<IDockable>(),
            EmptyContent = emptyContent
        };

        IRootDock documentLayout = documentFactory.CreateRootDock();
        documentLayout.Id = rootId;
        documentLayout.Title = rootTitle;
        documentLayout.DockGroup = dockGroup;
        documentLayout.IsCollapsable = false;
        documentLayout.EnableGlobalDocking = false;
        documentLayout.ActiveDockable = documentDock;
        documentLayout.DefaultDockable = documentDock;
        documentLayout.VisibleDockables = documentFactory.CreateList<IDockable>(documentDock);

        DocumentFactory = documentFactory;
        DocumentLayout = documentLayout;
        DocumentDock = documentDock;
        documentFactory.InitLayout(documentLayout);

        initializeDocuments(documentFactory, documentDock);
    }

    protected void ActivateDockable(IDockable dockable)
    {
        if (DocumentDock == null)
        {
            return;
        }

        DocumentDock.ActiveDockable = dockable;
        DocumentFactory?.SetFocusedDockable(DocumentDock, dockable);
    }
}
