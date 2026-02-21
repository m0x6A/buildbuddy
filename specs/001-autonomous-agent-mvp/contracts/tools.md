# Tool Interface Contracts

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

These contracts define the typed C# interfaces for every `[KernelFunction]` tool in the agent system. Each tool is a method on a service class registered in the DI container and decorated with `[KernelFunction]` + `[Description]` attributes. All tool methods accept a `CancellationToken` as the final parameter.

---

## Shared Types

```csharp
public enum AgentId { Manager, Developer }

public enum TaskStatus { Pending, InProgress, Completed, Escalated, Failed }

public record EmailSummary(
    string MessageId,
    string Sender,
    string Subject,
    DateTimeOffset ReceivedAt
);

public record ConfidenceResult(
    string MessageId,
    double Score,           // 0.0 – 1.0
    string Category,        // "routine" | "technical" | "legal" | "pricing" | "unknown"
    bool MeetsThreshold     // Score >= AgentConfiguration.ConfidenceThreshold
);

public record FeedbackCategory(
    string MessageId,
    string Category,        // BugReport | FeatureRequest | Praise | Complaint | Question | Other
    double SentimentScore,  // -1.0 to +1.0
    string UrgencyLevel,    // Low | Medium | High | Critical
    string KeyTheme,
    bool IsHighPriority
);

public record GitHubIssue(
    int Number,
    string Title,
    string Body,
    string[] Labels,
    string State
);

public record PullRequest(
    int Number,
    string Title,
    string Body,
    string HeadBranch,
    string BaseBranch,
    string State
);
```

---

## Manager Agent Tools

### EmailPollerTool

Polls the monitored inbox for new messages not yet in the processed-message log.

```csharp
[KernelFunction("poll_inbox")]
[Description("Poll the monitored email inbox and return a list of new unprocessed message summaries. Call this at the start of each email processing cycle.")]
Task<IReadOnlyList<EmailSummary>> PollInboxAsync(
    [Description("Maximum number of new messages to retrieve in one cycle")] int maxMessages = 20,
    CancellationToken cancellationToken = default
);
```

**Input constraints**: `maxMessages` must be between 1 and 100.
**Output**: Empty list if no new messages. Never throws for empty inbox.
**Side-effect**: None — does NOT mark messages as processed; that is done by downstream tools.

---

### EmailConfidenceScorerTool

Assigns a confidence score to a single email message, determining whether the agent should auto-respond or escalate.

```csharp
[KernelFunction("score_email_confidence")]
[Description("Analyse an email message and return a confidence score (0-1) indicating how suitable it is for autonomous response. Scores at or above the configured threshold allow auto-response; scores below require human review.")]
Task<ConfidenceResult> ScoreEmailConfidenceAsync(
    [Description("The unique message ID of the email to score")] string messageId,
    [Description("The email subject line")] string subject,
    [Description("The name or email address of the sender")] string sender,
    CancellationToken cancellationToken = default
);
```

**Note**: Only subject and sender are passed — email body is never persisted (FR-007). The confidence scorer operates on metadata only. If full body analysis is needed, it must be done in-memory within the same request scope and not logged.

---

### EmailResponderTool

Generates and sends an autonomous response to a client email.

```csharp
[KernelFunction("send_email_response")]
[Description("Generate and send an autonomous response to a client email. Only call this when the email's confidence score meets or exceeds the configured threshold.")]
Task<bool> SendEmailResponseAsync(
    [Description("The unique message ID of the email being responded to")] string messageId,
    [Description("The sender's email address")] string recipientAddress,
    [Description("Context for the response: the email subject and any relevant details for crafting a reply")] string emailContext,
    CancellationToken cancellationToken = default
);
```

**Side-effects**: Sends email via Microsoft Graph; appends entry to processed-message log (disposition: Responded); records Task as Completed.

---

### EmailFlagTool

Flags an email for human review without sending a response.

```csharp
[KernelFunction("flag_email_for_review")]
[Description("Flag an email as requiring human review. Use when confidence score is below threshold, or when the email contains legal, pricing, or contractual content.")]
Task FlagEmailForReviewAsync(
    [Description("The unique message ID of the email to flag")] string messageId,
    [Description("Brief reason for escalation (e.g., 'confidence below threshold', 'legal content detected')")] string escalationReason,
    CancellationToken cancellationToken = default
);
```

**Side-effects**: Appends entry to processed-message log (disposition: Flagged); records Task as Escalated; triggers human-review notification via AlertService.

---

### FeedbackCategorizerTool

Classifies a feedback email message into a structured category.

```csharp
[KernelFunction("categorize_feedback")]
[Description("Classify a feedback message into a structured category with sentiment and urgency. Use for emails identified as feedback (tagged or labelled as feedback in the inbox).")]
Task<FeedbackCategory> CategorizeFeedbackAsync(
    [Description("The unique message ID of the feedback message")] string messageId,
    [Description("The feedback subject")] string subject,
    [Description("The sender's name or email")] string sender,
    [Description("Key phrases or themes extracted from the feedback (do not include full body text)")] string keyPhrases,
    CancellationToken cancellationToken = default
);
```

**Side-effects**: Persists `FeedbackItem` to feedback log; appends to processed-message log (disposition: Categorized). If `IsHighPriority = true`, also calls `flag_feedback_for_review`.

---

### FeedbackSummarizerTool

Produces a structured summary of collected feedback items grouped by category.

```csharp
[KernelFunction("summarize_feedback")]
[Description("Generate a structured feedback summary report grouped by category. Call when an operator requests a feedback overview.")]
Task<string> SummarizeFeedbackAsync(
    [Description("Start of the date range for the summary (ISO 8601)")] DateTimeOffset from,
    [Description("End of the date range for the summary (ISO 8601)")] DateTimeOffset to,
    CancellationToken cancellationToken = default
);
```

**Output**: Markdown-formatted summary string with category groups, item counts, top themes, and high-priority flag count.

---

## Developer Agent Tools

### IssuePollerTool

Polls the GitHub issue tracker for open issues tagged for agent action.

```csharp
[KernelFunction("poll_issues")]
[Description("Poll the GitHub issue tracker for open issues tagged for agent action that have not yet been claimed. Returns unprocessed issues ordered by creation date (oldest first).")]
Task<IReadOnlyList<GitHubIssue>> PollIssuesAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The label that marks issues as agent-eligible")] string agentLabel,
    [Description("Maximum number of issues to retrieve")] int maxIssues = 10,
    CancellationToken cancellationToken = default
);
```

---

### IssueClaimerTool

Claims an issue by updating its status label before beginning work, preventing duplicate processing.

```csharp
[KernelFunction("claim_issue")]
[Description("Claim a GitHub issue by adding an 'agent-in-progress' label and assigning it, preventing another agent instance from processing it simultaneously. Must be called before any work begins on an issue.")]
Task<bool> ClaimIssueAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The issue number to claim")] int issueNumber,
    CancellationToken cancellationToken = default
);
```

**Side-effects**: Adds `agent-in-progress` label to issue on GitHub; appends to processed-message log (disposition: Claimed).

---

### FeatureDeveloperTool

Implements a feature based on an issue description, producing code changes and opening a draft PR.

```csharp
[KernelFunction("implement_feature")]
[Description("Implement a feature described in a GitHub issue. Produces code changes in a new branch and opens a draft pull request for human review. Use for issues labelled as feature requests.")]
Task<PullRequest?> ImplementFeatureAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The issue number to implement")] int issueNumber,
    [Description("The issue title")] string issueTitle,
    [Description("The issue body describing the feature requirements")] string issueBody,
    CancellationToken cancellationToken = default
);
```

**Output**: `PullRequest` record if a PR was created; `null` if the agent determined the issue lacks sufficient detail (in which case it comments on the issue and escalates).

---

### BugFixerTool

Applies a targeted fix for a bug described in a GitHub issue.

```csharp
[KernelFunction("fix_bug")]
[Description("Analyse and fix a bug described in a GitHub issue. Produces a targeted code fix in a new branch and opens a pull request with a root cause description. Use for issues labelled as bug reports.")]
Task<PullRequest?> FixBugAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The issue number to fix")] int issueNumber,
    [Description("The issue title")] string issueTitle,
    [Description("The issue body describing the bug, steps to reproduce, and expected behaviour")] string issueBody,
    CancellationToken cancellationToken = default
);
```

---

### PullRequestTool

Opens or updates a draft pull request with a structured description.

```csharp
[KernelFunction("open_pull_request")]
[Description("Open a draft pull request linking the code changes to the originating issue. Call after code changes have been pushed to a branch.")]
Task<PullRequest> OpenPullRequestAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The branch containing the code changes")] string headBranch,
    [Description("The base branch to merge into (usually 'main')")] string baseBranch,
    [Description("The pull request title")] string title,
    [Description("Markdown body describing the changes, root cause (for bugs), and linked issue number")] string body,
    CancellationToken cancellationToken = default
);
```

---

### PrReviewerTool

Reviews an open pull request and posts structured feedback comments.

```csharp
[KernelFunction("review_pull_request")]
[Description("Review an open pull request and post structured feedback comments covering code quality, potential issues, and an overall assessment. Use for PRs tagged with the agent-review label.")]
Task ReviewPullRequestAsync(
    [Description("The GitHub repository in owner/repo format")] string repository,
    [Description("The pull request number to review")] int pullRequestNumber,
    CancellationToken cancellationToken = default
);
```

**Side-effects**: Posts one or more review comments to the PR on GitHub. Posts an overall review summary as a PR review (approve / request-changes / comment).

---

## Skill System Tools (available to all agents)

### SkillFetchTool

Fetches updated skills from the configured external repository.

```csharp
[KernelFunction("fetch_remote_skills")]
[Description("Fetch the latest skill definitions from the configured external skills repository and update the local skills directory. If new or updated skills are detected, they are incorporated immediately.")]
Task<int> FetchRemoteSkillsAsync(
    CancellationToken cancellationToken = default
);
```

**Output**: Count of skills added or updated. **Side-effects**: Downloads `.md` files from remote repo to local `skills/` directory; triggers `SkillWatcher` reload automatically.
