namespace BuildBuddy.Agents.Developer.Models;

public sealed class GitHubIssue
{
    public required int Number { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string RepositoryFullName { get; init; }
    public required IReadOnlyList<string> Labels { get; init; }
    public required string Url { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}

public sealed class PullRequest
{
    public required int Number { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public required string BranchName { get; init; }
    public required string Url { get; init; }
    public required bool IsDraft { get; init; }
}

public sealed class ImplementationResult
{
    public bool Success { get; init; }
    public string? BranchName { get; init; }
    public string? Summary { get; init; }
    public string? FailureReason { get; init; }
}

public interface IGitHubClient
{
    Task<IReadOnlyList<GitHubIssue>> GetIssuesByLabelAsync(string label, CancellationToken cancellationToken);
    Task AddLabelAsync(string repo, int issueNumber, string label, CancellationToken cancellationToken);
    Task PostCommentAsync(string repo, int issueNumber, string body, CancellationToken cancellationToken);
    Task<PullRequest> CreateDraftPullRequestAsync(
        string repo,
        string title,
        string body,
        string headBranch,
        CancellationToken cancellationToken);
}

public interface ICopilotImplementer
{
    Task<ImplementationResult> ImplementFeatureAsync(
        GitHubIssue issue,
        CancellationToken cancellationToken);

    Task<ImplementationResult> ImplementBugFixAsync(
        GitHubIssue issue,
        CancellationToken cancellationToken);

    Task<string> ReviewPullRequestAsync(
        int prNumber,
        string repo,
        CancellationToken cancellationToken);
}
