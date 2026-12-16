using System;
using System.Collections.Generic;

namespace B4U.Models.TimeLapse;

public enum TimeLapseMode
{
    SingleRevision
}

public enum TimeLapseScale
{
    Revisions,
    Changelists
}

public sealed record TimeLapseRevision(
    string DepotFile,
    int Revision,
    long Change,
    string User,
    string Client,
    string Action,
    string FileType,
    long FileSize,
    DateTimeOffset? SubmittedAt,
    string Description)
{
    public string RevisionSpec => $"{DepotFile}#{Revision}";
}

public sealed record TimeLapseLine(
    int LineNumber,
    string Change,
    int LowerChange,
    int UpperChange,
    string User,
    DateTimeOffset? SubmittedAt,
    string Text,
    bool IsDeleted,
    double AgeRatio);

public sealed record TimeLapseIndex(
    string DepotFile,
    IReadOnlyList<TimeLapseRevision> Revisions,
    IReadOnlyList<TimeLapseLine> Lines,
    IReadOnlyDictionary<string, TimeLapseRevisionMetadata> MetadataByChange);

public sealed record TimeLapseRevisionMetadata(
    string Change,
    string User,
    string Client,
    DateTimeOffset? SubmittedAt,
    string Description);
