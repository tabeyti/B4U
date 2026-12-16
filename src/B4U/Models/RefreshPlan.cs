using System.Collections.Generic;

namespace B4U.Models;

public record RefreshPlan
{
    public HashSet<string> OpenedChanges { get; } = new();
    public HashSet<string> ShelvedChanges { get; } = new();
    public HashSet<string> PendingStatusChanges { get; } = new();
    public HashSet<string> PendingListChanges { get; } = new();
    public HashSet<string> NavDepotFiles { get; } = new();

    public RefreshPlan AddOpened(string changeId)
    {
        if (!string.IsNullOrWhiteSpace(changeId)) OpenedChanges.Add(changeId);
        return this;
    }

    public RefreshPlan AddShelved(string changeId)
    {
        if (!string.IsNullOrWhiteSpace(changeId)) ShelvedChanges.Add(changeId);
        return this;
    }

    public RefreshPlan AddBoth(string changeId)
    {
        AddOpened(changeId);
        AddShelved(changeId);
        return this;
    }

    public RefreshPlan AddPendingStatus(string changeId)
    {
        if (!string.IsNullOrWhiteSpace(changeId)) PendingStatusChanges.Add(changeId);
        return this;
    }

    public RefreshPlan AddPendingList(string changeId)
    {
        if (!string.IsNullOrWhiteSpace(changeId)) PendingListChanges.Add(changeId);
        return this;
    }

    public RefreshPlan AddNavDepotFile(string depotFile)
    {
        if (!string.IsNullOrWhiteSpace(depotFile)) NavDepotFiles.Add(depotFile);
        return this;
    }

    public RefreshPlan AddNavDepotFiles(IEnumerable<string> depotFiles)
    {
        foreach (string depotFile in depotFiles)
        {
            AddNavDepotFile(depotFile);
        }
        return this;
    }

    public static RefreshPlan Merge(params RefreshPlan[] plans)
    {
        var result = new RefreshPlan();
        foreach (var p in plans)
        {
            foreach (var o in p.OpenedChanges) result.OpenedChanges.Add(o);
            foreach (var s in p.ShelvedChanges) result.ShelvedChanges.Add(s);
            foreach (var changeId in p.PendingStatusChanges) result.PendingStatusChanges.Add(changeId);
            foreach (var changeId in p.PendingListChanges) result.PendingListChanges.Add(changeId);
            foreach (var depotFile in p.NavDepotFiles) result.NavDepotFiles.Add(depotFile);
        }
        return result;
    }
}
