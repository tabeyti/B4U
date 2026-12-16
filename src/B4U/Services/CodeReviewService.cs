using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Serilog;
using B4U.Models;
using B4U.Models.CodeReview;
using B4U.Models.Swarm;
using B4U.Perforce;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Aggregates Swarm API data into desktop-friendly domain models.
/// Handles DTO mapping, comment threading, transition enablement, and version mapping.
/// </summary>
public sealed class CodeReviewService : ICodeReviewService
{
    private readonly ILogger _logger;
    private readonly ISwarmReviewQueryService _swarmQueries;
    private readonly ISwarmReviewFileService _swarmFiles;
    private readonly ISwarmReviewCommentService _swarmComments;
    private readonly ISwarmReviewMutationService _swarmMutations;
    private readonly PerforceService _perforceService;

    public CodeReviewService(
        ILogger logger,
        ISwarmReviewQueryService swarmQueries,
        ISwarmReviewFileService swarmFiles,
        ISwarmReviewCommentService swarmComments,
        ISwarmReviewMutationService swarmMutations,
        PerforceService perforceService)
    {
        _logger = logger;
        _swarmQueries = swarmQueries;
        _swarmFiles = swarmFiles;
        _swarmComments = swarmComments;
        _swarmMutations = swarmMutations;
        _perforceService = perforceService;
    }

    public string? CurrentUser => _perforceService.User;

    public async Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListFilter filter)
    {
        string? user = _perforceService.User;
        if (string.IsNullOrWhiteSpace(user))
        {
            return [];
        }

        SwarmReviewListQuery query = filter switch
        {
            CodeReviewListFilter.MyReviews => new SwarmReviewListQuery
            {
                Author = user,
                Max = 50,
                Metadata = true,
                Fields = ListingFields
            },
            CodeReviewListFilter.NeedsMyReview => new SwarmReviewListQuery
            {
                HasReviewer = user,
                States = ["needsReview", "needsRevision"],
                Max = 50,
                Metadata = true,
                Fields = ListingFields
            },
            CodeReviewListFilter.Recent => new SwarmReviewListQuery
            {
                Max = 50,
                Metadata = true,
                Fields = ListingFields
            },
            _ => new SwarmReviewListQuery { Max = 50, Metadata = true, Fields = ListingFields }
        };

        SwarmReviewListResult result = await _swarmQueries.ListReviewsAsync(query).ConfigureAwait(false);
        return result.Reviews.Select(MapToSummary).ToList();
    }

    public async Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListQuery query)
    {
        // If a preset is specified, delegate to the enum-based overload
        if (query.Preset.HasValue)
        {
            return await ListReviewsAsync(query.Preset.Value).ConfigureAwait(false);
        }

        SwarmReviewListQuery swarmQuery = new()
        {
            Author = query.Author,
            Participant = query.Participant,
            States = query.States,
            Max = query.Max,
            Metadata = true,
            Fields = ListingFields
        };

        SwarmReviewListResult result = await _swarmQueries.ListReviewsAsync(swarmQuery).ConfigureAwait(false);
        return result.Reviews.Select(MapToSummary).ToList();
    }

    public async Task<CodeReviewDetail?> GetReviewDetailAsync(int reviewId)
    {
        SwarmApiReviewDetail? detail = await _swarmQueries.GetReviewDetailAsync(reviewId).ConfigureAwait(false);
        if (detail == null)
        {
            return null;
        }

        List<SwarmApiComment> rawComments = await _swarmComments.GetReviewCommentsAsync(reviewId).ConfigureAwait(false);
        List<SwarmApiTransition> rawTransitions = await _swarmQueries.GetReviewTransitionsAsync(reviewId).ConfigureAwait(false);

        string? currentUser = _perforceService.User;
        List<CodeReviewThread> threads = GroupCommentsIntoThreads(rawComments, currentUser);
        CodeReviewTransitions transitions = MapTransitions(rawTransitions);
        List<CodeReviewVersion> versions = MapVersions(detail.Versions);
        List<CodeReviewParticipant> participants = MapParticipants(detail);

        TaskSummary tasks = BuildTaskSummary(threads);

        return new CodeReviewDetail
        {
            ReviewId = detail.Id,
            Author = detail.Author ?? string.Empty,
            Description = detail.Description ?? string.Empty,
            State = ParseReviewState(detail.State),
            CreatedUtc = DateTimeOffset.FromUnixTimeSeconds(detail.Created).UtcDateTime,
            UpdatedUtc = DateTimeOffset.FromUnixTimeSeconds(detail.Updated ?? detail.Created).UtcDateTime,
            TestStatus = detail.TestStatus ?? string.Empty,
            CommitStatus = ExtractCommitStatus(detail.CommitStatus),
            CommentCount = rawComments.Count,
            Changes = detail.Changes ?? [],
            Versions = versions,
            Participants = participants,
            Threads = threads,
            Projects = detail.Projects?.Keys.ToList() ?? [],
            Groups = detail.Groups ?? [],
            Transitions = transitions,
            Tasks = tasks
        };
    }

    public async Task<CodeReviewFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null)
    {
        SwarmFilesResult result = await _swarmFiles.GetReviewFilesAsync(reviewId, fromVersion, toVersion).ConfigureAwait(false);
        List<CodeReviewFileChange> files = result.Files.Select(MapFileEntry).ToList();
        IReadOnlyList<SwarmFileReadState> readStates = await _swarmFiles.GetReviewFileReadStatesAsync(reviewId).ConfigureAwait(false);
        ApplyReadStates(files, readStates, CurrentUser, toVersion ?? 0);

        ComputeRelativePaths(files);

        return new CodeReviewFilesResult
        {
            Files = files,
            Limited = result.Limited
        };
    }

    public Task<bool> SetReviewFileReadAsync(int reviewId, CodeReviewFileChange file, bool isRead, int version)
    {
        if (reviewId <= 0 || string.IsNullOrWhiteSpace(file.DepotPath) || version <= 0)
        {
            return Task.FromResult(false);
        }

        return isRead
            ? _swarmFiles.MarkReviewFileReadAsync(reviewId, file.DepotPath, version, file.Digest)
            : _swarmFiles.MarkReviewFileUnreadAsync(reviewId, file.DepotPath, version, file.Digest);
    }

    public async Task<IReadOnlyList<CodeReviewActivity>> GetReviewActivityAsync(int reviewId)
    {
        List<SwarmApiActivity> rawActivities = await _swarmQueries.GetReviewActivityAsync(reviewId).ConfigureAwait(false);
        return rawActivities.Select(MapActivity).ToList();
    }

    public CodeReviewVersionPair? BuildVersionPair(IReadOnlyList<CodeReviewVersion> versions, int fromVersion, int toVersion)
    {
        if (versions.Count == 0 || toVersion < 1)
        {
            return null;
        }

        CodeReviewVersion? toVer = versions.FirstOrDefault(v => v.VersionNumber == toVersion);
        if (toVer == null)
        {
            return null;
        }

        CodeReviewVersion? fromVer = fromVersion > 0
            ? versions.FirstOrDefault(v => v.VersionNumber == fromVersion)
            : null;

        return new CodeReviewVersionPair
        {
            FromVersion = fromVersion,
            ToVersion = toVersion,
            FromChange = fromVer?.Change,
            ToChange = toVer.Change,
            FromPending = fromVer?.Pending ?? false,
            ToPending = toVer.Pending
        };
    }

    public DiffRequest? BuildDiffRequest(CodeReviewVersionPair versionPair, CodeReviewFileChange file)
    {
        if (file.IsBinary)
            return null;

        string depotPath = file.DepotPath;

        // Base → version: diff depot head vs shelved/committed content
        if (versionPair.FromVersion == 0)
        {
            if (versionPair.ToPending)
            {
                // Shelved file: use ForShelvedFile which produces diff2 @=changeId
                return DiffRequest.ForShelvedFile(depotPath, versionPair.ToChange.ToString(), file.Action);
            }

            // Committed change
            return DiffRequest.ForSubmittedChange(depotPath, versionPair.ToChange.ToString());
        }

        // Version → version: explicit two-spec diff
        string leftSpec = versionPair.FromPending
            ? $"{depotPath}@={versionPair.FromChange}"
            : $"{depotPath}@{versionPair.FromChange}";

        string rightSpec = versionPair.ToPending
            ? $"{depotPath}@={versionPair.ToChange}"
            : $"{depotPath}@{versionPair.ToChange}";

        return DiffRequest.ForExplicitDiff(leftSpec, rightSpec);
    }

    public async Task<CodeReviewComment?> PostReviewCommentAsync(int reviewId, string body)
    {
        SwarmPostCommentRequest request = new()
        {
            Body = NormalizeCommentBody(body)
        };

        SwarmApiComment? result = await _swarmComments.PostReviewCommentAsync(reviewId, request);
        if (result == null) return null;

        return MapComment(result, _perforceService.User);
    }

    public async Task<CodeReviewComment?> PostFileCommentAsync(
        int reviewId,
        string body,
        string depotFile,
        int? rightLine = null,
        int? version = null,
        CodeReviewLineSide lineSide = CodeReviewLineSide.Right,
        string? content = null)
    {
        SwarmPostCommentRequest request = new()
        {
            Body = NormalizeCommentBody(body),
            File = depotFile,
            LeftLine = lineSide == CodeReviewLineSide.Left ? rightLine : null,
            RightLine = lineSide == CodeReviewLineSide.Right ? rightLine : null,
            Version = version,
            StartLine = rightLine,
            EndLine = rightLine,
            Content = content,
            TaskState = "comment",
            Notify = "delayed"
        };

        SwarmApiComment? result = await _swarmComments.PostReviewCommentAsync(reviewId, request);
        if (result == null) return null;

        return MapComment(result, _perforceService.User);
    }

    private static string NormalizeCommentBody(string body)
    {
        return body.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
    }

    public async Task<CodeReviewComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body)
    {
        SwarmApiComment? result = await _swarmComments.ReplyToCommentAsync(reviewId, parentCommentId, NormalizeCommentBody(body));
        if (result == null) return null;

        return MapComment(result, _perforceService.User);
    }

    public async Task<bool> EditCommentAsync(int commentId, string body)
    {
        return await _swarmComments.EditCommentAsync(commentId, NormalizeCommentBody(body));
    }

    public async Task<bool> DeleteCommentAsync(int commentId)
    {
        return await _swarmComments.DeleteCommentAsync(commentId);
    }

    public async Task<bool> UpdateTaskStateAsync(int commentId, CommentTaskState newState)
    {
        string stateString = newState switch
        {
            CommentTaskState.Open => "open",
            CommentTaskState.Addressed => "addressed",
            CommentTaskState.Verified => "verified",
            _ => "comment"
        };

        return await _swarmComments.EditCommentAsync(commentId, body: null!, taskState: stateString);
    }

    public async Task<bool> AddReactionAsync(int commentId, string emoji)
    {
        string? user = _perforceService.User;
        if (string.IsNullOrEmpty(user)) return false;
        return await _swarmComments.AddCommentReactionAsync(commentId, emoji, user).ConfigureAwait(false);
    }

    public async Task<bool> RemoveReactionAsync(int commentId, string emoji)
    {
        string? user = _perforceService.User;
        if (string.IsNullOrEmpty(user)) return false;
        return await _swarmComments.RemoveCommentReactionAsync(commentId, emoji, user).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────────────────────
    // Review state actions (Milestone 6)
    // ──────────────────────────────────────────────────────────────

    public async Task<bool> ApproveReviewAsync(int reviewId, string? comment = null)
    {
        return await _swarmMutations.ApproveReviewAsync(reviewId, comment).ConfigureAwait(false);
    }

    public async Task<bool> RejectReviewAsync(int reviewId)
    {
        return await _swarmMutations.RejectReviewAsync(reviewId).ConfigureAwait(false);
    }

    public async Task<bool> RequestRevisionsAsync(int reviewId, string? comment = null)
    {
        return await _swarmMutations.RequestRevisionsAsync(reviewId, comment ?? string.Empty).ConfigureAwait(false);
    }

    public async Task<bool> ArchiveReviewAsync(int reviewId)
    {
        return await _swarmMutations.ArchiveReviewAsync(reviewId).ConfigureAwait(false);
    }

    public async Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null)
    {
        return await _swarmMutations.VoteOnReviewAsync(reviewId, vote, version).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────────────────────
    // Participation actions
    // ──────────────────────────────────────────────────────────────

    public async Task<bool> JoinReviewAsync(int reviewId)
    {
        return await _swarmMutations.JoinReviewAsync(reviewId).ConfigureAwait(false);
    }

    public async Task<bool> LeaveReviewAsync(int reviewId)
    {
        return await _swarmMutations.LeaveReviewAsync(reviewId).ConfigureAwait(false);
    }

    public async Task<bool> AddReviewersAsync(int reviewId, List<string> users, bool required = false)
    {
        return await _swarmMutations.UpdateReviewParticipantsAsync(reviewId, users, removeUsers: null, required: required).ConfigureAwait(false);
    }

    public async Task<bool> RemoveReviewersAsync(int reviewId, List<string> users)
    {
        return await _swarmMutations.UpdateReviewParticipantsAsync(reviewId, addUsers: [], removeUsers: users).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────────────────────
    // Review mutation
    // ──────────────────────────────────────────────────────────────

    public async Task<bool> UpdateDescriptionAsync(int reviewId, string description)
    {
        return await _swarmMutations.UpdateReviewDescriptionAsync(reviewId, description).ConfigureAwait(false);
    }

    public async Task<bool> AppendChangeAsync(int reviewId, string changeId)
    {
        return await _swarmMutations.AppendChangeToReviewAsync(reviewId, changeId).ConfigureAwait(false);
    }

    public async Task<bool> ReplaceChangeAsync(int reviewId, string changeId)
    {
        return await _swarmMutations.ReplaceReviewChangeAsync(reviewId, changeId).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────────────────────
    // DTO → Domain mapping
    // ──────────────────────────────────────────────────────────────

    private static readonly string[] ListingFields =
    [
        "id", "author", "description", "state", "created", "updated",
        "testStatus", "changes", "participants", "complexity"
    ];

    private static CodeReviewSummary MapToSummary(SwarmApiReviewDetail dto)
    {
        string description = dto.Description ?? string.Empty;
        int newlineIndex = description.IndexOf('\n');
        string title = newlineIndex > 0 ? description[..newlineIndex].Trim() : description.Trim();

        // Metadata fields (populated when metadata=true is requested)
        int commentCount = dto.Metadata?.Comments is { Count: > 0 } ? dto.Metadata.Comments[0] : 0;
        int upVotes = dto.Metadata?.UpVotes?.Count ?? 0;
        int downVotes = dto.Metadata?.DownVotes?.Count ?? 0;

        return new CodeReviewSummary
        {
            ReviewId = dto.Id,
            Title = title,
            Author = dto.Author ?? string.Empty,
            State = ParseReviewState(dto.State),
            CreatedUtc = DateTimeOffset.FromUnixTimeSeconds(dto.Created).UtcDateTime,
            UpdatedUtc = DateTimeOffset.FromUnixTimeSeconds(dto.Updated ?? dto.Created).UtcDateTime,
            CommentCount = commentCount,
            UpVotes = upVotes,
            DownVotes = downVotes,
            ComplexityScore = dto.Complexity?.Total ?? 0,
            FilesModified = dto.Complexity?.FilesModified ?? 0,
            TestStatus = dto.TestStatus ?? string.Empty,
            Pending = dto.Changes?.Count > 0 && dto.State != "approved"
        };
    }

    internal static List<CodeReviewThread> GroupCommentsIntoThreads(List<SwarmApiComment> rawComments, string? currentUser)
    {
        if (rawComments.Count == 0)
        {
            return [];
        }

        // Index all comments by ID
        Dictionary<int, SwarmApiComment> byId = new(rawComments.Count);
        foreach (SwarmApiComment c in rawComments)
        {
            byId[c.Id] = c;
        }

        // Walk parent chains to find the true root for each comment.
        // Swarm chains replies: A→B→C means C.context.comment = B, B.context.comment = A.
        // We need to flatten all descendants under A (the root).
        Dictionary<int, List<SwarmApiComment>> repliesByRoot = new();
        List<SwarmApiComment> roots = [];

        foreach (SwarmApiComment comment in rawComments)
        {
            int? parentId = comment.Context?.Comment;
            if (parentId.HasValue && byId.ContainsKey(parentId.Value))
            {
                // Walk up the chain to find the true root
                int rootId = parentId.Value;
                int guard = 0;
                while (guard++ < rawComments.Count)
                {
                    SwarmApiComment ancestor = byId[rootId];
                    int? ancestorParent = ancestor.Context?.Comment;
                    if (ancestorParent.HasValue && byId.ContainsKey(ancestorParent.Value))
                    {
                        rootId = ancestorParent.Value;
                    }
                    else
                    {
                        break;
                    }
                }

                if (!repliesByRoot.TryGetValue(rootId, out List<SwarmApiComment>? replies))
                {
                    replies = [];
                    repliesByRoot[rootId] = replies;
                }
                replies.Add(comment);
            }
            else
            {
                roots.Add(comment);
            }
        }

        List<CodeReviewThread> threads = new(roots.Count);
        foreach (SwarmApiComment root in roots)
        {
            List<SwarmApiComment> replyList = repliesByRoot.GetValueOrDefault(root.Id) ?? [];
            replyList.Sort((a, b) => a.Time.CompareTo(b.Time));

            CodeReviewComment rootComment = MapComment(root, currentUser);
            List<CodeReviewComment> replies = replyList.Select(r => MapComment(r, currentUser)).ToList();

            bool hasUnresolvedTask = rootComment.TaskState is CommentTaskState.Open
                || replies.Any(r => r.TaskState is CommentTaskState.Open);

            bool isDescription = root.Context?.Description.HasValue == true;

            threads.Add(new CodeReviewThread
            {
                ThreadId = root.Id,
                RootComment = rootComment,
                Replies = replies,
                FilePath = root.Context?.File,
                LeftLine = root.Context?.LeftLine,
                RightLine = root.Context?.RightLine,
                Version = root.Context?.Version,
                IsDescriptionComment = isDescription,
                HasUnresolvedTask = hasUnresolvedTask
            });
        }

        // Sort: file threads grouped by file then line, review-level threads last
        threads.Sort((a, b) =>
        {
            if (a.FilePath != null && b.FilePath != null)
            {
                int fileCompare = string.Compare(a.FilePath, b.FilePath, StringComparison.Ordinal);
                if (fileCompare != 0) return fileCompare;

                int aLine = a.RightLine ?? a.LeftLine ?? 0;
                int bLine = b.RightLine ?? b.LeftLine ?? 0;
                return aLine.CompareTo(bLine);
            }
            if (a.FilePath != null) return -1;
            if (b.FilePath != null) return 1;
            return a.RootComment.CreatedUtc.CompareTo(b.RootComment.CreatedUtc);
        });

        return threads;
    }

    private static CodeReviewComment MapComment(SwarmApiComment dto, string? currentUser)
    {
        List<CommentReaction> reactions = ParseReactions(dto.ReactionsRaw, currentUser);

        return new CodeReviewComment
        {
            CommentId = dto.Id,
            Body = dto.Body ?? string.Empty,
            Author = dto.User ?? string.Empty,
            CreatedUtc = DateTimeOffset.FromUnixTimeSeconds(dto.Time).UtcDateTime,
            UpdatedUtc = DateTimeOffset.FromUnixTimeSeconds(dto.Updated ?? dto.Time).UtcDateTime,
            Edited = dto.Edited,
            TaskState = ParseTaskState(dto.TaskState),
            ParentCommentId = dto.Context?.Comment,
            Reactions = reactions,
            IsOwnComment = !string.IsNullOrEmpty(currentUser)
                && string.Equals(dto.User, currentUser, StringComparison.OrdinalIgnoreCase)
        };
    }

    /// <summary>
    /// Parses the Swarm reactions JSON field into a list of <see cref="CommentReaction"/>.
    /// Swarm returns reactions as: {"1f44d": ["alice", "bob"], "1fae1": ["charlie"]}
    /// or as an empty array [] when no reactions exist.
    /// </summary>
    internal static List<CommentReaction> ParseReactions(JsonElement? reactionsRaw, string? currentUser)
    {
        if (reactionsRaw is not { } el) return [];

        // Swarm returns [] (empty array) when no reactions, or an object when reactions exist
        if (el.ValueKind != JsonValueKind.Object) return [];

        List<CommentReaction> result = [];
        foreach (JsonProperty prop in el.EnumerateObject())
        {
            string emoji = prop.Name;
            List<string> users = [];

            if (prop.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement userEl in prop.Value.EnumerateArray())
                {
                    string? username = userEl.GetString();
                    if (!string.IsNullOrEmpty(username))
                        users.Add(username);
                }
            }

            if (users.Count == 0) continue;

            bool hasCurrentUser = !string.IsNullOrEmpty(currentUser)
                && users.Exists(u => UserNamesEqual(u, currentUser));

            result.Add(new CommentReaction
            {
                Emoji = emoji,
                Users = users,
                HasCurrentUser = hasCurrentUser
            });
        }

        return result;
    }

    private static bool UserNamesEqual(string reactionUser, string currentUser)
    {
        static string Normalize(string value)
        {
            string trimmed = value.Trim();
            int slash = trimmed.LastIndexOf('\\');
            if (slash >= 0 && slash < trimmed.Length - 1)
            {
                trimmed = trimmed[(slash + 1)..];
            }

            int at = trimmed.IndexOf('@');
            if (at > 0)
            {
                trimmed = trimmed[..at];
            }

            return trimmed;
        }

        return string.Equals(reactionUser, currentUser, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Normalize(reactionUser), Normalize(currentUser), StringComparison.OrdinalIgnoreCase);
    }

    internal static CodeReviewTransitions MapTransitions(List<SwarmApiTransition> rawTransitions)
    {
        bool canApprove = false;
        bool canReject = false;
        bool canNeedsRevision = false;
        bool canArchive = false;
        bool canCommit = false;

        foreach (SwarmApiTransition transition in rawTransitions)
        {
            switch (transition.State?.ToLowerInvariant())
            {
                case "approved": canApprove = true; break;
                case "rejected": canReject = true; break;
                case "needsrevision": canNeedsRevision = true; break;
                case "archived": canArchive = true; break;
                case "committed": canCommit = true; break;
            }
        }

        return new CodeReviewTransitions
        {
            CanApprove = canApprove,
            CanReject = canReject,
            CanNeedsRevision = canNeedsRevision,
            CanArchive = canArchive,
            CanCommit = canCommit
        };
    }

    private static List<CodeReviewVersion> MapVersions(List<SwarmApiVersion>? rawVersions)
    {
        if (rawVersions == null || rawVersions.Count == 0)
        {
            return [];
        }

        List<CodeReviewVersion> versions = new(rawVersions.Count);
        for (int i = 0; i < rawVersions.Count; i++)
        {
            SwarmApiVersion v = rawVersions[i];
            versions.Add(new CodeReviewVersion
            {
                VersionNumber = i + 1,
                Change = v.Change,
                ArchiveChange = v.ArchiveChange,
                Stream = v.Stream ?? string.Empty,
                AddChangeMode = v.AddChangeMode ?? string.Empty,
                Pending = v.Pending
            });
        }

        return versions;
    }

    private static List<CodeReviewParticipant> MapParticipants(SwarmApiReviewDetail detail)
    {
        HashSet<string> userNames = new(StringComparer.OrdinalIgnoreCase);
        if (detail.Participants != null)
        {
            foreach (string p in detail.Participants)
            {
                if (!string.IsNullOrWhiteSpace(p)) userNames.Add(p);
            }
        }
        if (detail.ParticipantsData != null)
        {
            foreach (string p in detail.ParticipantsData.Keys)
            {
                if (!string.IsNullOrWhiteSpace(p)) userNames.Add(p);
            }
        }

        List<CodeReviewParticipant> result = new(userNames.Count);
        foreach (string userName in userNames)
        {
            SwarmApiParticipantDetail? data = null;
            if (detail.ParticipantsData != null
                && detail.ParticipantsData.TryGetValue(userName, out JsonElement rawElement))
            {
                data = SwarmApiParticipantDetail.FromJsonElement(rawElement);
            }

            bool isRequired = IsRequired(data?.Required);
            SwarmVote vote = ParseVote(data?.Vote);
            bool isAuthor = string.Equals(userName, detail.Author, StringComparison.OrdinalIgnoreCase);

            result.Add(new CodeReviewParticipant
            {
                User = userName,
                Role = isAuthor
                    ? CodeReviewParticipantRole.Author
                    : isRequired
                        ? CodeReviewParticipantRole.RequiredReviewer
                        : CodeReviewParticipantRole.Reviewer,
                Vote = vote,
                Required = isRequired
            });
        }

        return result;
    }

    private static CodeReviewFileChange MapFileEntry(SwarmApiFileEntry dto)
    {
        string fileType = dto.Type ?? string.Empty;
        bool isBinary = fileType.Contains("binary", StringComparison.OrdinalIgnoreCase)
            || fileType.Contains("resource", StringComparison.OrdinalIgnoreCase);

        return new CodeReviewFileChange
        {
            DepotPath = dto.DepotFile ?? string.Empty,
            Action = dto.Action ?? string.Empty,
            FileType = fileType,
            Revision = dto.Rev,
            Digest = dto.Digest ?? string.Empty,
            IsBinary = isBinary
        };
    }

    private static void ApplyReadStates(
        IReadOnlyList<CodeReviewFileChange> files,
        IReadOnlyList<SwarmFileReadState> readStates,
        string? currentUser,
        int reviewVersion)
    {
        if (files.Count == 0 || readStates.Count == 0 || string.IsNullOrWhiteSpace(currentUser))
        {
            return;
        }

        Dictionary<string, SwarmFileReadState> statesByPath = readStates
            .Where(state => !string.IsNullOrWhiteSpace(state.DepotFile))
            .GroupBy(state => state.DepotFile!, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(state => state.DepotFile!, state => state, StringComparer.OrdinalIgnoreCase);

        foreach (CodeReviewFileChange file in files)
        {
            if (!statesByPath.TryGetValue(file.DepotPath, out SwarmFileReadState? state) ||
                state.ReadBy == null ||
                !state.ReadBy.TryGetValue(currentUser, out SwarmFileReadByEntry? marker))
            {
                continue;
            }

            bool digestMatches = string.IsNullOrWhiteSpace(marker.Digest) ||
                string.Equals(marker.Digest, file.Digest, StringComparison.OrdinalIgnoreCase);
            bool versionMatches = reviewVersion <= 0 || marker.Version == reviewVersion;
            file.IsRead = versionMatches && digestMatches;
        }
    }

    private static CodeReviewActivity MapActivity(SwarmApiActivity dto)
    {
        string target = dto.Target ?? string.Empty;
        string description = dto.Description ?? string.Empty;

        return new CodeReviewActivity
        {
            ActivityId = dto.Id,
            Type = dto.Type ?? string.Empty,
            User = dto.User ?? string.Empty,
            TimestampUtc = DateTimeOffset.FromUnixTimeSeconds(dto.Time).UtcDateTime,
            Description = description,
            Action = dto.Action ?? string.Empty,
            Target = target,
            CommentId = TryExtractCommentId(target) ?? TryExtractCommentId(description),
            FilePath = TryExtractDepotPath(target) ?? TryExtractDepotPath(description) ?? string.Empty
        };
    }

    private static int? TryExtractCommentId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string[] parts = value.Split([' ', '#', ':', '/', '\\', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index < parts.Length; index++)
        {
            if (!parts[index].Contains("comment", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            for (int candidateIndex = index + 1; candidateIndex < parts.Length; candidateIndex++)
            {
                if (int.TryParse(parts[candidateIndex].TrimStart('@'), out int id))
                {
                    return id;
                }
            }
        }

        return null;
    }

    private static string? TryExtractDepotPath(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        int start = value.IndexOf("//", StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        int end = value.IndexOfAny([' ', '\t', '\r', '\n', '"', '\'', ')', ']'], start);
        string path = end < 0 ? value[start..] : value[start..end];
        return path.TrimEnd('.', ',', ';', ':');
    }

    internal static void ComputeRelativePaths(List<CodeReviewFileChange> files)
    {
        if (files.Count == 0) return;

        // Find common prefix of all depot paths
        string[] firstParts = files[0].DepotPath.Split('/');
        int commonLength = firstParts.Length;

        for (int i = 1; i < files.Count; i++)
        {
            string[] parts = files[i].DepotPath.Split('/');
            int minLen = Math.Min(commonLength, parts.Length);
            int match = 0;
            for (int j = 0; j < minLen; j++)
            {
                if (!string.Equals(firstParts[j], parts[j], StringComparison.Ordinal))
                    break;
                match++;
            }
            commonLength = match;
        }

        // Keep at least the file name (trim directories only)
        foreach (CodeReviewFileChange file in files)
        {
            string[] parts = file.DepotPath.Split('/');
            if (commonLength < parts.Length)
            {
                file.RelativePath = string.Join("/", parts.Skip(commonLength));
            }
            else
            {
                file.RelativePath = parts[^1];
            }
        }
    }

    // ──────────────────────────────────────────────────────────────
    // Shared parsing helpers
    // ──────────────────────────────────────────────────────────────

    private static SwarmReviewState ParseReviewState(string? state)
    {
        return state?.ToLowerInvariant() switch
        {
            "draft" => SwarmReviewState.Draft,
            "needsreview" => SwarmReviewState.NeedsReview,
            "needsrevision" => SwarmReviewState.NeedsRevision,
            "approved" => SwarmReviewState.Approved,
            "rejected" => SwarmReviewState.Rejected,
            "archived" => SwarmReviewState.Archived,
            "dead" => SwarmReviewState.Dead,
            _ => SwarmReviewState.NeedsReview
        };
    }

    /// <summary>
    /// Builds a <see cref="TaskSummary"/> from the threaded comment list by counting
    /// all comments (root + replies) whose TaskState is not Comment.
    /// </summary>
    internal static TaskSummary BuildTaskSummary(List<CodeReviewThread> threads)
    {
        int open = 0, addressed = 0, verified = 0;

        foreach (CodeReviewThread thread in threads)
        {
            CountTask(thread.RootComment.TaskState, ref open, ref addressed, ref verified);
            foreach (CodeReviewComment reply in thread.Replies)
            {
                CountTask(reply.TaskState, ref open, ref addressed, ref verified);
            }
        }

        int total = open + addressed + verified;
        if (total == 0) return TaskSummary.Empty;

        return new TaskSummary
        {
            Total = total,
            Open = open,
            Addressed = addressed,
            Verified = verified
        };

        static void CountTask(CommentTaskState state, ref int o, ref int a, ref int v)
        {
            switch (state)
            {
                case CommentTaskState.Open: o++; break;
                case CommentTaskState.Addressed: a++; break;
                case CommentTaskState.Verified: v++; break;
            }
        }
    }

    private static CommentTaskState ParseTaskState(string? taskState)
    {
        return taskState?.ToLowerInvariant() switch
        {
            "open" => CommentTaskState.Open,
            "addressed" => CommentTaskState.Addressed,
            "verified" => CommentTaskState.Verified,
            _ => CommentTaskState.Comment
        };
    }

    private static bool IsRequired(JsonElement? requiredElement)
    {
        if (requiredElement == null) return false;

        JsonElement value = requiredElement.Value;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => value.GetString() switch
            {
                "1" => true,
                string s when bool.TryParse(s, out bool parsed) => parsed,
                _ => false
            },
            JsonValueKind.Number => value.TryGetInt32(out int n) && n != 0,
            _ => false
        };
    }

    private static SwarmVote ParseVote(JsonElement? voteElement)
    {
        if (voteElement == null || voteElement.Value.ValueKind != JsonValueKind.Object)
            return SwarmVote.None;

        JsonElement voteObject = voteElement.Value;
        if (!voteObject.TryGetProperty("value", out JsonElement valueElement))
            return SwarmVote.None;

        if (!valueElement.TryGetInt32(out int numericVote))
            return SwarmVote.None;

        return numericVote > 0 ? SwarmVote.Up : numericVote < 0 ? SwarmVote.Down : SwarmVote.None;
    }

    private static string ExtractCommitStatus(JsonElement? commitStatus)
    {
        if (commitStatus == null) return string.Empty;

        JsonElement element = commitStatus.Value;
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Object when element.TryGetProperty("status", out JsonElement statusEl) =>
                statusEl.GetString() ?? string.Empty,
            _ => string.Empty
        };
    }
}
