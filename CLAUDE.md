# buildbuddy Development Guidelines

Auto-generated from all feature plans. Last updated: 2026-02-21

## Active Technologies

- C# latest (`<LangVersion>latest</LangVersion>`), .NET 10 (LTS), ASP.NET Core Minimal API
- **Microsoft Orleans 10.0.1** for virtual actor (grain) model — replaces BackgroundService workers
- Microsoft Semantic Kernel 1.72.0 for tool registration via `[KernelFunction]`
- Reqnroll (xUnit) for BDD tests — feature files map 1-to-1 to spec acceptance scenarios
- OpenTelemetry (traces + metrics) via `AgentTelemetry` static class

## Project Structure

```text
src/
  BuildBuddy.Agents.Core/          # Shared: grains, heartbeat, skills, alerting, OTel
  BuildBuddy.Agents.Manager/       # Manager Agent grain (email + feedback, Microsoft Graph + SK)
  BuildBuddy.Agents.Developer/     # Developer Agent grain (issues + PRs, GitHub + SK)
  BuildBuddy.Agents.Host/          # ASP.NET Core Minimal API host + Orleans silo (Program.cs)
tests/
  BuildBuddy.Agents.Core.Tests/    # Unit + BDD + grain tests for Core
  BuildBuddy.Agents.Manager.Tests/ # Unit + BDD + grain tests for Manager Agent
  BuildBuddy.Agents.Developer.Tests/ # Unit + BDD + grain tests for Developer Agent
  BuildBuddy.Agents.Integration.Tests/ # Integration tests (WebApplicationFactory)
specs/
  001-autonomous-agent-mvp/        # SpecKit design artifacts (spec.md, plan.md, tasks.md, etc.)
```

## Key Architecture Decisions

- **Minimal API only** — `app.MapGet(...)` in Program.cs, NO `AddControllers/MapControllers`
- **`Microsoft.AspNetCore.Mvc.Testing`** is the standard test harness for Minimal API (despite the "Mvc" name)
- **Orleans virtual actor model** — `IManagerAgentGrain`, `IDeveloperAgentGrain`, `IHeartbeatGrain`, `ISkillRegistryGrain`, `ISkillSyncGrain` replace BackgroundService workers
- **Orleans minimum reminder period is 60 seconds** — use `TimeSpan.FromMinutes(1)` or greater for reminder periods
- **Grains record initial heartbeat on `OnActivateAsync`** so status API returns `Active` immediately without waiting for first reminder tick
- **`Func<string, Task<bool>>` for deduplication read** — replaces `ProcessedMessageLog.IsProcessedAsync`; tools accept lambda delegates
- **`Func<string, MessageDisposition, CancellationToken, Task>` for deduplication write** — replaces `ProcessedMessageLog.AddAsync`
- **`SkillWatcherService`** is a `BackgroundService` wrapper (not a grain) — calls `ISkillRegistryGrain.ReloadAsync()` on file change
- **`JsonStringEnumConverter`** required in ALL `JsonSerializerOptions` to serialize enums as strings
- **`SkillLoader`** validates `name` in YAML frontmatter matches parent directory name exactly
- **`[GenerateSerializer]` + `[Id(N)]`** required on all types stored in Orleans grain persistent state

## Commands

```bash
# Run all tests
dotnet test BuildBuddy.slnx

# Build
dotnet build BuildBuddy.slnx

# Format check
dotnet format BuildBuddy.slnx --verify-no-changes

# Vulnerability scan
dotnet list BuildBuddy.slnx package --vulnerable

# Run host locally
dotnet run --project src/BuildBuddy.Agents.Host

# Docker
docker-compose up --build
```

## BDD Step Definition Rules

- Each step binding pattern must be **unique across the entire test assembly**
- Use regex format `@"^step text$"` for steps containing `/` (Cucumber expression parses `/` as OR)
- `GitHubIssue` is `sealed class` (not record) — use full object construction, NOT `with` expressions
- Step classes from different feature files can share the Background step via IssueToFeatureSteps

## OTel Instrumentation

All counters and the histogram are in `AgentTelemetry` (static, `BuildBuddy.Agents.Core`):
- `agent.heartbeat.emitted`, `agent.issue.claimed`, `agent.pr.opened`
- `agent.email.processed`, `agent.email.confidence_score` (histogram)
- `agent.skill.synced`, `agent.skill.reloaded`, `agent.alert.sent`
- Activity source: `BuildBuddy.Agents` — span name: `agent.poll_cycle`

## Skill File Format (SKILL.md)

```yaml
---
name: skill-name          # MUST match parent directory name exactly
description: One-line description of what the skill does.
tools: [tool1, tool2]    # optional
user-invokable: true      # optional, defaults to true
version: "1.0"            # optional
---
# Skill instructions in markdown
```

## Agent Persona Files (AGENT.md)

Located at `agents/<agent-id>/AGENT.md` — defines role, responsibilities, and constraints.

## Recent Changes

- 001-autonomous-agent-mvp: Phase 12 (Orleans refactor) complete — all 12 phases, 76 tests passing
- Orleans 10.0.1 virtual actor model replaces BackgroundService workers (T099–T121)

<!-- MANUAL ADDITIONS START -->
<!-- MANUAL ADDITIONS END -->
