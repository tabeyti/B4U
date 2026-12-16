using System;
using ReactiveUI.SourceGenerators;
using B4U.Perforce.Records;

namespace B4U.ViewModels.Tools.MergeCopy;

/// <summary>
/// Row view model for a single branch spec in the branch list.
/// </summary>
public partial class BranchListItemViewModel : ViewModelBase
{
    public string Name { get; }
    public string Owner { get; }
    public string Description { get; }
    public DateTime? Updated { get; }
    public DateTime? Accessed { get; }

    public BranchListItemViewModel(BranchRecord record)
    {
        Name = record.Branch;
        Owner = record.Owner;
        Description = record.Description;
        Updated = record.Update > 0 ? record.UpdateDateTime : null;
        Accessed = record.Access > 0 ? record.AccessDateTime : null;
    }

    /// <summary>
    /// Creates an instance for testing without a real record.
    /// </summary>
    // For testability
    public BranchListItemViewModel(string name, string owner, string description = "")
    {
        Name = name;
        Owner = owner;
        Description = description;
    }
}
