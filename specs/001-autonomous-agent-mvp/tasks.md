# Tasks: Autonomous Agent Network MVP

**Input**: Design documents from `/specs/001-autonomous-agent-mvp/`
**Prerequisites**: plan.md ✅ · spec.md ✅ · research.md ✅ · data-model.md ✅ · contracts/ ✅ · quickstart.md ✅

**Tests**: Included — BuildBuddy constitution mandates TDD + BDD (NON-NEGOTIABLE). All BDD `.feature` files map 1-to-1 to `spec.md` Acceptance Scenarios. Tests MUST be written and confirmed failing before any implementation code is authored.

**Organization**: Tasks are grouped by user story to enable independent implementation and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: Which user story this task belongs to (US1–US6)
- Exact file paths included in all task descriptions

---

## Phase 1: Setup (Project Initialization)

**Purpose**: Initialize the .NET 10 solution, all projects, Docker infrastructure, and AGENT.md persona files.

- [x] T001 Create .NET 10 solution file `BuildBuddy.sln` at repository root with `dotnet new sln`
- [x] T002 Create `src/BuildBuddy.Agents.Core/BuildBuddy.Agents.Core.csproj` with NuGet refs: `Microsoft.Agents.Core`, `Microsoft.Agents.AI`, `YamlDotNet`, `Markdig`, `OpenTelemetry.Extensions.Hosting`
- [x] T003 [P] Create `src/BuildBuddy.Agents.Manager/BuildBuddy.Agents.Manager.csproj` with refs: Core project, `Microsoft.Graph`, `Microsoft.Agents.AI.OpenAI`
- [x] T004 [P] Create `src/BuildBuddy.Agents.Developer/BuildBuddy.Agents.Developer.csproj` with refs: Core project, `Octokit`, `Microsoft.Agents.AI.OpenAI`
- [x] T005 [P] Create `src/BuildBuddy.Agents.Host/BuildBuddy.Agents.Host.csproj` with refs: all three src projects, `Microsoft.Agents.Hosting.AspNetCore`
- [x] T006 Create test projects `tests/BuildBuddy.Agents.Core.Tests/`, `tests/BuildBuddy.Agents.Manager.Tests/`, `tests/BuildBuddy.Agents.Developer.Tests/`, `tests/BuildBuddy.Agents.Integration.Tests/` each with `xUnit`, `FluentAssertions`, `NSubstitute`, `Reqnroll` refs
- [x] T007 [P] Create `.editorconfig` at repository root enforcing C# latest style (nullable enabled, implicit usings, 4-space indent)
- [x] T008 [P] Create `src/BuildBuddy.Agents.Host/Dockerfile` (multi-stage: `dotnet/sdk:10` build, `dotnet/aspnet:10` runtime, Linux)
- [x] T009 [P] Create `docker-compose.yml` at repository root: `buildbuddy-agents` service mounting `agents/` config volume, port 8080
- [x] T010 [P] Create `src/BuildBuddy.Agents.Host/appsettings.json` with all `Agents:Manager`, `Agents:Developer`, `SkillSync`, `Alerting` config sections per quickstart.md
- [x] T011 [P] Create `src/BuildBuddy.Agents.Host/appsettings.example.json` and `.env.example` at repository root with placeholder secrets per quickstart.md
- [x] T012 [P] Create `src/BuildBuddy.Agents.Manager/agents/manager/AGENT.md` with Manager persona (role, responsibilities, behaviour guidelines, constraints) per data-model.md AGENT.md format
- [x] T013 [P] Create `src/BuildBuddy.Agents.Developer/agents/developer/AGENT.md` with Developer persona (role, responsibilities, constraints on autonomous merge) per data-model.md AGENT.md format

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core shared models, skill system, deduplication, and alert infrastructure. ALL user story phases depend on this.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

> **TDD ORDER**: Write failing tests first → confirm failure → implement → confirm green

- [x] T014 Write failing unit tests for all Core models (`HeartbeatRecord`, `SkillDefinition`, `AgentConfiguration`, `AgentWorkerOptions`, `ProcessedMessageEntry`) in `tests/BuildBuddy.Agents.Core.Tests/Unit/Models/CoreModelTests.cs`
- [x] T015 [P] Implement `HeartbeatRecord` model in `src/BuildBuddy.Agents.Core/Heartbeat/Models/HeartbeatRecord.cs` (fields: AgentId, Timestamp, Status enum, TaskQueueDepth, SequenceNumber)
- [x] T016 [P] Implement `SkillDefinition` model in `src/BuildBuddy.Agents.Core/Skills/SkillDefinition.cs` (fields: SkillId, AgentId, Name, Description, ToolNames, ScriptPaths, InstructionBody, LoadedAt, SourceFilePath, IsUserInvokable, Version)
- [x] T017 [P] Implement `AgentConfiguration` + `AgentWorkerOptions` in `src/BuildBuddy.Agents.Core/Models/AgentConfiguration.cs` (all configurable fields per data-model.md: PollInterval, HeartbeatInterval, MissedHeartbeatThreshold, ConfidenceThreshold, ExternalSkillSync*)
- [x] T018 [P] Implement `ProcessedMessageEntry` model and `FeedbackItem` model in `src/BuildBuddy.Agents.Core/Models/` (all fields per data-model.md)
- [x] T019 Write failing unit tests for `SkillLoader` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Skills/SkillLoaderTests.cs` (test: valid SKILL.md parsed → SkillDefinition; missing `name` → ArgumentException; name/dir mismatch → ArgumentException)
- [x] T020 Write failing unit tests for `SkillRegistry` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Skills/SkillRegistryTests.cs` (test: GetAll returns loaded skills; ReloadAsync updates in-memory registry; thread-safe concurrent access)
- [x] T021 Implement `SkillLoader` in `src/BuildBuddy.Agents.Core/Skills/SkillLoader.cs` (parse YAML frontmatter with YamlDotNet; parse markdown body with Markdig; validate name matches directory; return `SkillDefinition`)
- [x] T022 Implement `SkillRegistry` in `src/BuildBuddy.Agents.Core/Skills/SkillRegistry.cs` (thread-safe `ConcurrentDictionary`; `LoadFromDirectoryAsync(string path)`; `ReloadAsync()`; `GetAll()`)
- [x] T023 Write failing unit tests for `SkillWatcher` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Skills/SkillWatcherTests.cs` (test: file change event → `SkillRegistry.ReloadAsync` called; dispose stops watching)
- [x] T024 Implement `SkillWatcher` in `src/BuildBuddy.Agents.Core/Skills/SkillWatcher.cs` (`FileSystemWatcher` on `*.md` in skills dir; debounce 500ms; calls `SkillRegistry.ReloadAsync` on change/create/delete; implements `IDisposable`)
- [x] T025 Write failing unit tests for `ProcessedMessageLog` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Processing/ProcessedMessageLogTests.cs` (test: IsProcessed returns false for unknown ID; AddAsync persists ID; IsProcessed returns true after add; file loaded on startup)
- [x] T026 Implement `ProcessedMessageLog` in `src/BuildBuddy.Agents.Core/Processing/ProcessedMessageLog.cs` (load JSON file at startup; `IsProcessedAsync(string id)`; `AddAsync(string id, string disposition)`; atomic append; persists to `processed-messages.json`)
- [x] T027 Write failing unit tests for `AlertService` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Alerting/AlertServiceTests.cs` (test: webhook POST sent on alert; retry on HTTP 500 up to 3 times; email fallback when webhook type = Email)
- [x] T028 Implement `AlertService` in `src/BuildBuddy.Agents.Core/Alerting/AlertService.cs` (send outbound alert per `contracts/alert-webhook.md`; HTTP POST with exponential backoff 1s/2s/4s; log failure after 3 retries; `IAlertService` interface)
- [x] T029 Implement `AgentWorkerBase` in `src/BuildBuddy.Agents.Core/AgentWorkerBase.cs` (abstract `BackgroundService`; constructor injects `HeartbeatService`, `SkillRegistry`, `SkillWatcher`, `ILogger`; `ExecuteAsync` loop: emit heartbeat → `RunPollCycleAsync(ct)` → delay; catch + retry; abstract `RunPollCycleAsync`)

**Checkpoint**: Core shared infrastructure complete — user story phases can now proceed.

---

## Phase 3: User Story 1 — Agent Heartbeat & Autonomous Lifecycle (Priority: P1) 🎯 MVP

**Goal**: Both agents emit heartbeats, auto-recover from failures, and expose live status to operators.

**Independent Test**: Start host → `curl http://localhost:8080/agents/status` within 30 seconds → both agents show `"status": "Active"` with a recent `lastHeartbeat`. Simulate crash → agent returns to `Active` within 2 minutes without manual intervention.

> **TDD ORDER**: Write failing BDD feature → write failing unit tests → implement → green

- [x] T030 [US1] Write failing BDD feature `tests/BuildBuddy.Agents.Manager.Tests/BDD/Features/AgentLifecycle.feature` mapping all 4 US1 acceptance scenarios from spec.md (heartbeat within 30s; interval emission; auto-restart within 2 min; operator status visibility)
- [x] T031 [US1] Write failing unit tests for `HeartbeatService` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Heartbeat/HeartbeatServiceTests.cs` (test: RecordAsync writes HeartbeatRecord to file; sequence numbers increment; file read on startup)
- [x] T032 [US1] Write failing unit tests for `HeartbeatMonitor` in `tests/BuildBuddy.Agents.Core.Tests/Unit/Heartbeat/HeartbeatMonitorTests.cs` (test: N consecutive missed beats triggers AlertService; alert not sent when beats are current; monitor sees both agents independently)
- [x] T033 [US1] Implement `HeartbeatService` in `src/BuildBuddy.Agents.Core/Heartbeat/HeartbeatService.cs` (`IHeartbeatService`; `RecordAsync(string agentId, AgentStatus status, int queueDepth, ct)`; persist to `heartbeat-status.json`; expose `GetLatestAsync(string agentId)`)
- [x] T034 [US1] Implement `HeartbeatMonitor` in `src/BuildBuddy.Agents.Core/Heartbeat/HeartbeatMonitor.cs` (`BackgroundService`; poll each registered agent's last heartbeat timestamp at HeartbeatInterval; count consecutive misses; call `AlertService.SendAsync` when threshold met per FR-021)
- [x] T035 [US1] Implement `GET /agents/status` and `GET /agents/{agentId}/status` Minimal API endpoints in `src/BuildBuddy.Agents.Host/Program.cs` per `contracts/agent-status.md` schema (reads from `HeartbeatService`; returns within 10 s)
- [x] T036 [US1] Implement `ManagerAgentWorker` skeleton in `src/BuildBuddy.Agents.Manager/ManagerAgentWorker.cs` (extends `AgentWorkerBase`; overrides `RunPollCycleAsync` with no-op stub; heartbeat emitted each cycle)
- [x] T037 [US1] Implement `DeveloperAgentWorker` skeleton in `src/BuildBuddy.Agents.Developer/DeveloperAgentWorker.cs` (extends `AgentWorkerBase`; overrides `RunPollCycleAsync` with no-op stub; heartbeat emitted each cycle)
- [x] T038 [US1] Wire `HeartbeatService`, `HeartbeatMonitor`, `ManagerAgentWorker`, `DeveloperAgentWorker`, status API, and `SkillRegistry`/`SkillWatcher` for both agents in `src/BuildBuddy.Agents.Host/Program.cs`
- [x] T039 [US1] Verify all `AgentLifecycle.feature` BDD scenarios pass; confirm `GET /agents/status` returns `"status": "Active"` for both agents within 30 s of `docker-compose up`

**Checkpoint**: US1 complete. Both agents heartbeat, auto-recover, and status is queryable. Deployable and demonstrable independently.

---

## Phase 4: User Story 2 — Manager Agent: Client Email Monitoring (Priority: P2)

**Goal**: Manager Agent polls inbox, auto-responds to high-confidence emails, flags low-confidence ones.

**Independent Test**: Send test email to monitored inbox → within 5 minutes agent responds autonomously (confidence ≥ 80%). Send a legal/contractual email → agent flags it (no reply sent); flag appears in log.

> **TDD ORDER**: Write failing BDD feature + failing unit tests → implement → green

- [x] T040 [US2] Write failing BDD feature `tests/BuildBuddy.Agents.Manager.Tests/BDD/Features/ClientEmailMonitoring.feature` mapping all 4 US2 acceptance scenarios (email logged within poll interval; response sent within 5 min; low-confidence → flag; audit log contains metadata only)
- [x] T041 [P] [US2] Write failing unit tests for `EmailPollerTool` in `tests/BuildBuddy.Agents.Manager.Tests/Unit/Tools/EmailPollerToolTests.cs` (test: returns only unprocessed IDs; skips IDs in ProcessedMessageLog; handles empty inbox; Graph API error → empty list)
- [x] T042 [P] [US2] Write failing unit tests for `EmailConfidenceScorerTool` in `tests/BuildBuddy.Agents.Manager.Tests/Unit/Tools/EmailConfidenceScorerToolTests.cs` (test: known-routine subject → score ≥ 0.80; legal keyword in subject → score < 0.80; unknown sender → reduced score; body is NOT passed to LLM)
- [x] T043 [P] [US2] Implement `EmailPollerTool` in `src/BuildBuddy.Agents.Manager/Tools/EmailPollerTool.cs` (`[KernelFunction("poll_inbox")]`; Microsoft Graph `Users[mailbox].Messages` delta query; filter by ProcessedMessageLog; return `IReadOnlyList<EmailSummary>`)
- [x] T044 [P] [US2] Implement `EmailConfidenceScorerTool` in `src/BuildBuddy.Agents.Manager/Tools/EmailConfidenceScorerTool.cs` (`[KernelFunction("score_email_confidence")]`; LLM call with subject+sender only; returns `ConfidenceResult` with score 0–1 and category; NEVER passes email body to LLM)
- [x] T045 [US2] Implement `EmailResponderTool` in `src/BuildBuddy.Agents.Manager/Tools/EmailResponderTool.cs` (`[KernelFunction("send_email_response")]`; generate reply via LLM using email context; send via Microsoft Graph `SendMail`; call `ProcessedMessageLog.AddAsync` with disposition `Responded`; log metadata only per FR-007)
- [x] T046 [US2] Implement `EmailFlagTool` in `src/BuildBuddy.Agents.Manager/Tools/EmailFlagTool.cs` (`[KernelFunction("flag_email_for_review")]`; call `ProcessedMessageLog.AddAsync` with disposition `Flagged`; call `AlertService.SendAsync` with alert type `HumanReviewRequired`; record Task as Escalated)
- [x] T047 [US2] Create `src/BuildBuddy.Agents.Manager/agents/manager/skills/check-email/SKILL.md` (frontmatter: name, description per data-model.md format; body: full polling + dedup instructions + error handling per data-model.md example)
- [x] T048 [US2] Create `src/BuildBuddy.Agents.Manager/agents/manager/skills/respond-to-client/SKILL.md` (frontmatter + body: confidence check → auto-respond or flag; audit log requirement; constraints on commitments)
- [x] T049 [US2] Implement `ManagerAgent` in `src/BuildBuddy.Agents.Manager/ManagerAgent.cs` (`AIAgent`; load system prompt from `AGENT.md` via `SkillLoader`; register `EmailPollerTool`, `EmailConfidenceScorerTool`, `EmailResponderTool`, `EmailFlagTool` as KernelPlugins; inject `SkillRegistry` descriptions into kernel context)
- [x] T050 [US2] Update `ManagerAgentWorker.RunPollCycleAsync` to invoke `ManagerAgent` for email processing cycle in `src/BuildBuddy.Agents.Manager/ManagerAgentWorker.cs`
- [x] T051 [US2] Verify all `ClientEmailMonitoring.feature` BDD scenarios pass; confirm email body never appears in any log output

**Checkpoint**: US2 complete. Manager Agent autonomously handles client email. Deployable independently of Developer Agent.

---

## Phase 5: User Story 3 — Manager Agent: Client Feedback Collection (Priority: P3)

**Goal**: Manager Agent identifies and categorizes feedback messages from the same inbox; produces structured summaries on demand.

**Independent Test**: Send email with `[Feedback]` subject prefix → agent categorizes it (category, sentiment, urgency logged). Request feedback summary → structured markdown report returned with item counts by category.

> **TDD ORDER**: Write failing BDD feature + unit tests → implement → green

- [x] T052 [US3] Write failing BDD feature `tests/BuildBuddy.Agents.Manager.Tests/BDD/Features/FeedbackCollection.feature` mapping all 3 US3 acceptance scenarios (feedback categorized within poll; summary by category; urgent flag for high-priority items)
- [x] T053 [US3] Write failing unit tests for `FeedbackCategorizerTool` in `tests/BuildBuddy.Agents.Manager.Tests/Unit/Tools/FeedbackCategorizerToolTests.cs` (test: returns category + sentiment + urgency; IsHighPriority=true when urgency is High or Critical; persists FeedbackItem to feedback-log.json)
- [x] T054 [US3] Implement `FeedbackCategorizerTool` in `src/BuildBuddy.Agents.Manager/Tools/FeedbackCategorizerTool.cs` (`[KernelFunction("categorize_feedback")]`; LLM-based classification with subject+sender+keyPhrases; returns `FeedbackCategory`; persists `FeedbackItem` to `feedback-log.json`; calls `AlertService` when `IsHighPriority=true`)
- [x] T055 [US3] Implement `FeedbackSummarizerTool` in `src/BuildBuddy.Agents.Manager/Tools/FeedbackSummarizerTool.cs` (`[KernelFunction("summarize_feedback")]`; reads `feedback-log.json` for date range; groups by category; returns markdown summary with counts and top themes)
- [x] T056 [P] [US3] Create `src/BuildBuddy.Agents.Manager/agents/manager/skills/categorize-feedback/SKILL.md` (name, description, instructions for identifying feedback by label, categorization rules)
- [x] T057 [P] [US3] Create `src/BuildBuddy.Agents.Manager/agents/manager/skills/flag-urgent/SKILL.md` (name, description, instructions for urgency assessment and high-priority escalation)
- [x] T058 [US3] Update `ManagerAgent` in `src/BuildBuddy.Agents.Manager/ManagerAgent.cs` to include `FeedbackCategorizerTool` and `FeedbackSummarizerTool` as KernelPlugins; add feedback label pattern check to routing logic
- [x] T059 [US3] Update `ManagerAgentWorker.RunPollCycleAsync` in `src/BuildBuddy.Agents.Manager/ManagerAgentWorker.cs` to distinguish feedback messages (by configurable label/subject pattern) from client emails and route accordingly
- [x] T060 [US3] Verify all `FeedbackCollection.feature` BDD scenarios pass

**Checkpoint**: US3 complete. Full Manager Agent functionality active (email + feedback). Operator can request feedback summaries.

---

## Phase 6: User Story 4 — Developer Agent: Issue-to-Feature Development (Priority: P4)

**Goal**: Developer Agent polls issue tracker, claims feature issues, produces code changes, and opens draft PRs.

**Independent Test**: Create GitHub issue labelled `agent-eligible` + `feature-request` → within 30 minutes agent adds `agent-in-progress` label and opens a draft PR referencing the issue, without any developer action.

> **TDD ORDER**: Write failing BDD feature + unit tests → implement → green

- [x] T061 [US4] Write failing BDD feature `tests/BuildBuddy.Agents.Developer.Tests/BDD/Features/IssueToFeature.feature` mapping all 3 US4 acceptance scenarios (issue claimed and marked in-progress; draft PR opened with description and summary; PR passes automated checks)
- [x] T062 [P] [US4] Write failing unit tests for `IssuePollerTool` in `tests/BuildBuddy.Agents.Developer.Tests/Unit/Tools/IssuePollerToolTests.cs` (test: returns only issues with agent label; skips already-claimed issues in ProcessedMessageLog; handles rate-limit response; empty repo → empty list)
- [x] T063 [P] [US4] Implement `IssuePollerTool` in `src/BuildBuddy.Agents.Developer/Tools/IssuePollerTool.cs` (`[KernelFunction("poll_issues")]`; Octokit `Issues.GetAllForRepository` filtered by `agentLabel`; skip IDs in `ProcessedMessageLog`; return `IReadOnlyList<GitHubIssue>`)
- [x] T064 [US4] Implement `IssueClaimerTool` in `src/BuildBuddy.Agents.Developer/Tools/IssueClaimerTool.cs` (`[KernelFunction("claim_issue")]`; Octokit add `agent-in-progress` label; call `ProcessedMessageLog.AddAsync` with disposition `Claimed`; return bool indicating success)
- [x] T065 [US4] Implement `FeatureDeveloperTool` in `src/BuildBuddy.Agents.Developer/Tools/FeatureDeveloperTool.cs` (`[KernelFunction("implement_feature")]`; Copilot SDK integration to generate code changes on a new branch; if insufficient detail → return null + comment on issue via Octokit; otherwise return branch name for PR creation)
- [x] T066 [US4] Implement `PullRequestTool` in `src/BuildBuddy.Agents.Developer/Tools/PullRequestTool.cs` (`[KernelFunction("open_pull_request")]`; Octokit `PullRequests.Create` with draft=true; body includes `Closes #<issue>`, summary of changes; return `PullRequest` record)
- [x] T067 [US4] Create `src/BuildBuddy.Agents.Developer/agents/developer/skills/claim-issue/SKILL.md` (description: when and how to claim an issue; dedup check; in-progress label)
- [x] T068 [US4] Create `src/BuildBuddy.Agents.Developer/agents/developer/skills/develop-feature/SKILL.md` (description: feature development workflow; PR requirements; escalation when detail is insufficient)
- [x] T069 [US4] Implement `DeveloperAgent` in `src/BuildBuddy.Agents.Developer/DeveloperAgent.cs` (`AIAgent`; load `AGENT.md` system prompt; register `IssuePollerTool`, `IssueClaimerTool`, `FeatureDeveloperTool`, `PullRequestTool` as KernelPlugins; inject SkillRegistry descriptions)
- [x] T070 [US4] Update `DeveloperAgentWorker.RunPollCycleAsync` to invoke `DeveloperAgent` for issue processing cycle in `src/BuildBuddy.Agents.Developer/DeveloperAgentWorker.cs`
- [x] T071 [US4] Verify all `IssueToFeature.feature` BDD scenarios pass

**Checkpoint**: US4 complete. Developer Agent autonomously handles feature issues end-to-end. Works independently of Manager Agent.

---

## Phase 7: User Story 5 — Developer Agent: Bug Resolution (Priority: P5)

**Goal**: Developer Agent picks up bug issues, produces targeted fixes, opens PRs with root cause descriptions.

**Independent Test**: Create GitHub issue labelled `agent-eligible` + `bug` → within 30 minutes agent claims it, produces a fix PR with a root cause description in the body, or comments on the issue explaining why it cannot resolve it.

> **TDD ORDER**: Write failing BDD feature → implement → green

- [x] T072 [US5] Write failing BDD feature `tests/BuildBuddy.Agents.Developer.Tests/BDD/Features/BugResolution.feature` mapping all 3 US5 acceptance scenarios (bug claimed; fix PR opened with root cause; escalation with comment when unresolvable)
- [x] T073 [US5] Implement `BugFixerTool` in `src/BuildBuddy.Agents.Developer/Tools/BugFixerTool.cs` (`[KernelFunction("fix_bug")]`; Copilot SDK analysis of issue + codebase; produce targeted fix on new branch; if cannot resolve → Octokit comment on issue with findings + return null; otherwise return branch name)
- [x] T074 [US5] Create `src/BuildBuddy.Agents.Developer/agents/developer/skills/fix-bug/SKILL.md` (description: bug triage → root cause analysis → targeted fix; escalation criteria; PR body must include root cause section)
- [x] T075 [US5] Update `DeveloperAgent` in `src/BuildBuddy.Agents.Developer/DeveloperAgent.cs` to include `BugFixerTool`; update routing: `bug` label → `BugFixerTool`, `feature-request` label → `FeatureDeveloperTool`
- [x] T076 [US5] Verify all `BugResolution.feature` BDD scenarios pass

**Checkpoint**: US5 complete. Developer Agent handles both feature and bug issue types.

---

## Phase 8: User Story 6 — Developer Agent: Pull Request Review (Priority: P6)

**Goal**: Developer Agent reviews PRs tagged for agent review, posts structured feedback, approves clean PRs.

**Independent Test**: Open a GitHub PR labelled `agent-review` → within 30 minutes agent posts structured review comments covering code quality, issues, and an overall assessment. Open a trivially correct PR → agent posts approval or clean assessment.

> **TDD ORDER**: Write failing BDD feature + unit tests → implement → green

- [x] T077 [US6] Write failing BDD feature `tests/BuildBuddy.Agents.Developer.Tests/BDD/Features/PrReview.feature` mapping all 3 US6 acceptance scenarios (acknowledgement post; structured review comments; approval or clean-bill on no issues)
- [x] T078 [US6] Write failing unit tests for `PrReviewerTool` in `tests/BuildBuddy.Agents.Developer.Tests/Unit/Tools/PrReviewerToolTests.cs` (test: posts acknowledgement comment on start; posts structured review body; calls Octokit PR review approve when no issues found)
- [x] T079 [US6] Implement `PrReviewerTool` in `src/BuildBuddy.Agents.Developer/Tools/PrReviewerTool.cs` (`[KernelFunction("review_pull_request")]`; Octokit post acknowledgement comment; Copilot SDK code review analysis; Octokit `PullRequestReviews.Create` with structured body; approve or request-changes)
- [x] T080 [US6] Create `src/BuildBuddy.Agents.Developer/agents/developer/skills/review-pr/SKILL.md` (description: PR review workflow; what to cover — code quality, issues, suggestions, overall assessment; approval criteria)
- [x] T081 [US6] Update `DeveloperAgent` in `src/BuildBuddy.Agents.Developer/DeveloperAgent.cs` to include `PrReviewerTool`; add PR polling to the poll cycle (Octokit: list PRs with `agent-review` label not yet in ProcessedMessageLog)
- [x] T082 [US6] Verify all `PrReview.feature` BDD scenarios pass

**Checkpoint**: US6 complete. Full Developer Agent functionality active (feature issues + bugs + PR review).

---

## Phase 9: Skill Self-Improvement (External Repo + Hot Reload)

**Purpose**: Enable agents to fetch updated skills from an external GitHub repository and incorporate them immediately via hot reload. Applies to both agents.

- [x] T083 Write failing BDD feature `tests/BuildBuddy.Agents.Core.Tests/BDD/Features/SkillHotReload.feature` (scenarios: file change → SkillWatcher fires → SkillRegistry reloads within 5 s; new SKILL.md added → appears in GetAll; remote fetch → file written → watcher fires)
- [x] T084 Implement `SkillSyncService` in `src/BuildBuddy.Agents.Core/Skills/SkillSyncService.cs` (`BackgroundService`; periodic GET to GitHub Raw Content API for each configured skill path; write files to local `agents/<name>/skills/` dir; log count of added/updated skills; emit `agent.skill.synced` OTel metric; retry up to 3× on network error)
- [x] T085 Implement `SkillFetchTool` in `src/BuildBuddy.Agents.Core/Skills/SkillFetchTool.cs` (`[KernelFunction("fetch_remote_skills")]`; calls `SkillSyncService.SyncNowAsync(ct)` for operator or agent-triggered immediate sync; returns count of updated skills)
- [x] T086 Register `SkillSyncService` in `src/BuildBuddy.Agents.Host/Program.cs` DI; add `SkillFetchTool` to both `ManagerAgent` and `DeveloperAgent` KernelPlugins
- [x] T087 Verify all `SkillHotReload.feature` BDD scenarios pass; confirm file edit → skill reloaded in agent logs within 5 seconds without restart

---

## Phase 10: Agent Isolation & Integration

**Purpose**: Verify agents operate independently; full host composition; end-to-end Docker validation.

- [x] T088 Write failing BDD feature `tests/BuildBuddy.Agents.Integration.Tests/BDD/Features/AgentIsolation.feature` mapping SC-008 (Developer Agent remains Active when ManagerAgentWorker is forcibly stopped; and vice versa)
- [x] T089 Complete full DI composition in `src/BuildBuddy.Agents.Host/Program.cs`: both agents + workers, `HeartbeatMonitor`, `SkillSyncService`, `AlertService`, status Minimal API, OTel pipeline
- [x] T090 Verify `AgentIsolation.feature` BDD scenarios pass
- [ ] T091 Run `docker-compose up --build` and execute quickstart.md validation steps end-to-end (status endpoint responds; test email handled; test issue claimed)

---

## Phase 11: Polish & Cross-Cutting Concerns

**Purpose**: Observability instrumentation, code hygiene, security scanning.

- [x] T092 [P] Add OpenTelemetry traces to all `BackgroundService` workers (`agent.poll_cycle` span; child span per tool invocation) across `src/BuildBuddy.Agents.Manager/` and `src/BuildBuddy.Agents.Developer/`
- [x] T093 [P] Add OTel metric instruments to all Core services: `agent.heartbeat.emitted`, `agent.email.processed`, `agent.email.confidence_score` histogram, `agent.issue.claimed`, `agent.pr.opened`, `agent.skill.reloaded`, `agent.alert.sent` per plan.md instrumentation table in `src/BuildBuddy.Agents.Core/`
- [x] T094 [P] Verify structured logging (`LogInformation`/`LogWarning`/`LogError`) is present on every exception path, every agent lifecycle event, and every skill reload across all `src/` workers and services
- [x] T095 [P] Run `dotnet format --verify-no-changes` across all projects; fix any formatting issues
- [x] T096 [P] Run `dotnet list package --vulnerable` across all projects; address any HIGH/CRITICAL findings before merge
- [x] T097 [P] Run `npm audit` (if any frontend tooling added) — N/A for MVP; verify no JS dependencies introduced
- [x] T098 Update `CLAUDE.md` with final project structure, key commands (`dotnet test`, `docker-compose up`), and agent persona/skill edit instructions

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — can start immediately
- **Foundational (Phase 2)**: Depends on Phase 1 — **BLOCKS all user story phases**
- **US1 — Phase 3**: Depends on Phase 2 — no other user story dependencies
- **US2 — Phase 4**: Depends on Phase 2 — independent of US1 (heartbeat infrastructure shared, not dependent)
- **US3 — Phase 5**: Depends on Phase 4 (shares Manager email infrastructure)
- **US4 — Phase 6**: Depends on Phase 2 — independent of Manager Agent phases
- **US5 — Phase 7**: Depends on Phase 6 (shares DeveloperAgent and IssuePoller/PullRequestTool)
- **US6 — Phase 8**: Depends on Phase 6 (shares DeveloperAgent)
- **Skill Sync — Phase 9**: Depends on Phase 2 (SkillWatcher/SkillRegistry) — can run in parallel with US2–US6
- **Integration — Phase 10**: Depends on all prior phases complete
- **Polish — Phase 11**: Depends on Phase 10

### User Story Dependencies

```
Phase 1 (Setup)
    ↓
Phase 2 (Foundational) ─── blocks ──→ All story phases
    ↓                                      ↓
Phase 3 (US1)    Phase 4 (US2) ←── Phase 5 (US3) depends on US2
                      ↓ (parallel)
Phase 6 (US4) ←── Phase 7 (US5) depends on US4
              ←── Phase 8 (US6) depends on US4

Phase 9 (Skill Sync) — parallel with US2–US8 after Phase 2
```

### Within Each User Story

1. BDD `.feature` file written and confirmed **failing**
2. Unit tests written and confirmed **failing**
3. Models implemented
4. Tools/services implemented
5. Agent + Worker updated
6. Tests confirmed **green**

### Parallel Opportunities

- **Phase 1**: T003, T004, T005, T007, T008, T009, T010, T011, T012, T013 all run in parallel after T001+T002
- **Phase 2**: T015–T018 run in parallel after T014 passes; T019+T020 in parallel; T023+T025+T027 in parallel after T021+T022
- **Phase 4**: T041+T042 in parallel; T043+T044 in parallel
- **Phase 6**: T062 in parallel; T067+T068 in parallel
- **US4, US5, US6 worker phases** can run in parallel after Phase 6 DeveloperAgent is wired (T069)
- **Phase 11**: T092–T097 all run in parallel

---

## Parallel Example: Phase 1 Setup

```
# After T001 + T002, launch all in parallel:
T003: Create Manager project
T004: Create Developer project
T005: Create Host project
T007: Create .editorconfig
T008: Create Dockerfile
T009: Create docker-compose.yml
T010: Create appsettings.json
T011: Create .env.example
T012: Create manager AGENT.md
T013: Create developer AGENT.md
```

## Parallel Example: Phase 4 (US2) Email Tools

```
# After T040 BDD feature written:
T041: EmailPollerTool tests     ← parallel
T042: ConfidenceScorerTool tests ← parallel

# After tests confirmed failing:
T043: EmailPollerTool impl      ← parallel
T044: ConfidenceScorerTool impl ← parallel
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete **Phase 1**: Setup
2. Complete **Phase 2**: Foundational (CRITICAL — blocks all stories)
3. Complete **Phase 3**: User Story 1 (heartbeat + lifecycle)
4. **STOP and VALIDATE**: `docker-compose up` → both agents Active → status endpoint responds
5. Deploy/demo: autonomous heartbeat with operator visibility

### Incremental Delivery

1. Setup + Foundational → infrastructure ready
2. **US1** → autonomous agents with heartbeat → Demo #1 (proof of autonomous operation)
3. **US2** → Manager email auto-response → Demo #2 (client value)
4. **US3** → Manager feedback collection → Demo #3 (full Manager Agent)
5. **US4** → Developer feature implementation → Demo #4 (developer value)
6. **US5** → Developer bug fixing → Demo #5 (full issue handling)
7. **US6** → Developer PR review → Demo #6 (full Developer Agent)
8. **Phase 9** → Skill self-improvement → Demo #7 (live skill update)

### Parallel Team Strategy (3+ developers)

After Phase 2 (Foundational) completes:
- **Dev A**: US1 (Phase 3) → US2 (Phase 4) → US3 (Phase 5) — Manager track
- **Dev B**: US4 (Phase 6) → US5 (Phase 7) → US6 (Phase 8) — Developer track
- **Dev C**: Phase 9 (Skill Sync) → Phase 10 (Integration) → Phase 11 (Polish)

---

## Notes

- `[P]` tasks operate on different files with no incomplete-task dependencies
- `[US#]` label maps each task to its spec.md user story for full traceability
- BDD `.feature` files MUST be written before implementation commits (constitution Principle II is non-negotiable)
- Every `[KernelFunction]` `[Description]` attribute is critical — LLM tool selection is entirely description-driven
- Email body MUST NEVER appear in any log, file, or persisted record (clarification Q1; FR-007)
- All credentials sourced from environment only — never hardcoded (FR-019, constitution Principle V)
- Commit after each checkpoint; PRs require Constitution Check section in description

---

## Phase 12: Orleans Virtual Actor Model Refactor (T099–T121)

**Purpose**: Replace BackgroundService poll loops, file-based JSON persistence, and manual
locking with Microsoft Orleans 10.x virtual actor grains. Each agent, heartbeat tracker,
skill registry, and sync service becomes a grain — single-threaded, persistent, and
reminder-driven. Semantic Kernel `[KernelFunction]` tools are retained unchanged.

### T099 — Update NuGet Packages in All 8 `.csproj` Files ✅
Add Orleans 10.0.1 packages; remove `Microsoft.SemanticKernel.Agents.Core` from Manager/Developer.

### T100 — `[GenerateSerializer]` + `[Id(N)]` on Existing Types ✅
Annotate `HeartbeatRecord`, `SkillDefinition`, `ProcessedMessageEntry`, `AgentStatus` enum,
`MessageDisposition` enum for Orleans serialization.

### T101 — Create 5 Grain State Classes ✅
`HeartbeatGrainState`, `SkillRegistryGrainState`, `SkillSyncGrainState`, `ManagerAgentState`,
`DeveloperAgentState` in `src/BuildBuddy.Agents.Core/Grains/`.

### T102 — Create 5 Grain Interfaces ✅
`IHeartbeatGrain`, `ISkillRegistryGrain`, `ISkillSyncGrain`, `IManagerAgentGrain`,
`IDeveloperAgentGrain` — all extend `IGrainWithStringKey`.

### T103–T104 — HeartbeatGrainTests (TDD) + HeartbeatGrain Implementation ✅
TestCluster-based tests; grain registers "monitor" reminder; records heartbeats; alerts on misses.

### T105–T106 — SkillRegistryGrainTests (TDD) + SkillRegistryGrain Implementation ✅
Tests verify `LoadFromDirectoryAsync`, `ReloadAsync`, `GetByNameAsync`. Skills stored in-memory;
path stored in persistent state.

### T107–T108 — SkillSyncGrainTests (TDD) + SkillSyncGrain Implementation ✅
Tests verify `SyncNowAsync` updates `LastSyncAt`. "sync-cycle" reminder triggers sync every 30 min.

### T109 — Adapt EmailPollerTool Constructor ✅
Replace `ProcessedMessageLog` with `Func<string, Task<bool>>`. Update `EmailPollerToolTests`.

### T110 — Adapt IssuePollerTool Constructor ✅
Replace `ProcessedMessageLog` with `Func<string, Task<bool>>`. Update `IssuePollerToolTests`.

### T111 — Adapt Remaining Tools (IssueClaimerTool, PrReviewerTool, EmailFlagTool, EmailResponderTool) ✅
Replace `ProcessedMessageLog` with `Func<string, MessageDisposition, CancellationToken, Task>`
mark-processed delegate. PrReviewerTool also accepts isProcessed delegate.

### T112–T113 — ManagerAgentGrainTests (TDD) + ManagerAgentGrain Implementation ✅
Records initial heartbeat on `OnActivateAsync`; poll-cycle and heartbeat reminders; status API.

### T114–T115 — DeveloperAgentGrainTests (TDD) + DeveloperAgentGrain Implementation ✅
Mirrors ManagerAgentGrain.

### T116 — Create `SkillWatcherService` (Hosted Service Wrapper) ✅
BackgroundService wrapping `AgentSkillWatcher` (inlines old SkillWatcher logic). Callback calls
`IGrainFactory.GetGrain<ISkillRegistryGrain>(agentId).ReloadAsync()`.

### T117 — Rewrite `Program.cs` for Orleans Silo ✅
`builder.Host.UseOrleans(...)`, named options, grain activation on startup, HTTP endpoints via
`IGrainFactory → IHeartbeatGrain`.

### T118 — Delete Replaced Source and Test Files ✅
Deleted: `AgentWorkerBase.cs`, `HeartbeatService.cs`, `IHeartbeatService.cs`,
`HeartbeatMonitor.cs`, `SkillRegistry.cs`, `SkillWatcher.cs`, `ProcessedMessageLog.cs`,
`ManagerAgentWorker.cs`, `DeveloperAgentWorker.cs` + corresponding test files.

### T119 — Fix BDD Step Definitions ✅
Updated `ClientEmailMonitoringSteps`, `BugResolutionSteps`, `IssueToFeatureSteps`,
`PrReviewSteps` to use `Dictionary<string, MessageDisposition>` + lambda delegates.
Updated `SkillHotReloadSteps` to use TestCluster + `ISkillRegistryGrain`.
Removed IDisposable temp-dir boilerplate from step files.

### T120 — Update `constitution.md` ✅
Section I: Orleans virtual actor model replaces Microsoft Agent Framework.
Section III: `Microsoft.Orleans.*` replaces `Microsoft.Agents.*`.
Technology Stack table updated. Version bumped 1.0.0 → 1.1.0.

### T121 — Build, Test, Format, Vulnerability Scan ✅
`dotnet build BuildBuddy.slnx` → 0 errors.
`dotnet test BuildBuddy.slnx` → 76 tests, 0 failures (Core.Tests: 29, Manager.Tests: 27,
Developer.Tests: 16, Integration.Tests: 4).
`dotnet format BuildBuddy.slnx --verify-no-changes` → clean.
`dotnet list BuildBuddy.slnx package --vulnerable` → 0 vulnerabilities.
