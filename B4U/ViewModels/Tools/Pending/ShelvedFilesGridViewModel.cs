using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Configuration;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace B4U.ViewModels.Tools.Pending;

public partial class ShelvedFilesGridViewModel : PendingChangeGridViewModel
{
    /// <summary>
    /// Gets the header text shown by the shared file-grid control.
    /// </summary>
    public override string HeaderText => "Shelved Files";

    /// <summary>
    /// Gets the loading message shown by the shared file-grid control.
    /// </summary>
    public override string LoadingMessage => "Loading Shelved Files";

    public ShelvedFilesGridViewModel(UserSettings userSettings, IFileOpenService fileOpenService)
        : base(userSettings, fileOpenService)
    {
    }

    protected override string GetFileKey(PendingFileViewModel file) => file.StableKey;
}
