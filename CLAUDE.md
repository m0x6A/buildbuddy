# buildbuddy Development Guidelines

Auto-generated from all feature plans. Last updated: 2026-02-20

## Active Technologies

- C# latest (`<LangVersion>latest</LangVersion>`), .NET 10 (LTS), ASP.NET Core Minimal API
- Microsoft Semantic Kernel 1.72.0 for tool registration via `[KernelFunction]`
- Reqnroll (xUnit) for BDD tests — feature files map 1-to-1 to spec acceptance scenarios
- OpenTelemetry (traces + metrics) via `AgentTelemetry` static class

## Project Structure

```text
src/
  BuildBuddy.Agents.Core/          # Shared: heartbeat, skills, alerting, processing, OTel
  BuildBuddy.Agents.Manager/       # Manager Agent: email + feedback (Microsoft Graph + SK)
  BuildBuddy.Agents.Developer/     # Developer Agent: issues + PRs (GitHub + SK)
  BuildBuddy.Agents.Host/          # ASP.NET Core Minimal API host (Program.cs)
tests/
  BuildBuddy.Agents.Core.Tests/    # Unit + BDD tests for Core
  BuildBuddy.Agents.Manager.Tests/ # Unit + BDD tests for Manager Agent
  BuildBuddy.Agents.Developer.Tests/ # Unit + BDD tests for Developer Agent
  BuildBuddy.Agents.Integration.Tests/ # Integration tests (WebApplicationFactory)
specs/
  001-autonomous-agent-mvp/        # SpecKit design artifacts (spec.md, plan.md, tasks.md, etc.)
```

## Key Architecture Decisions

- **Minimal API only** — `app.MapGet(...)` in Program.cs, NO `AddControllers/MapControllers`
- **`Microsoft.AspNetCore.Mvc.Testing`** is the standard test harness for Minimal API (despite the "Mvc" name)
- **Direct orchestration** in agents (not `AgentGroupChat` which is experimental/SKEXP0110)
- **`AgentWorkerBase`** extends `BackgroundService` — both agents extend it
- **`ProcessedMessageLog`** deduplicates emails/issues using `ConcurrentDictionary` + JSON persistence
- **`SkillWatcher`** uses `FileSystemWatcher` with 500ms debounce for hot-reload of SKILL.md files
- **`JsonStringEnumConverter`** required in ALL `JsonSerializerOptions` to serialize enums as strings
- **`SkillLoader`** validates `name` in YAML frontmatter matches parent directory name exactly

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

- 001-autonomous-agent-mvp: Complete implementation — all 11 phases, 80 tests passing

<!-- MANUAL ADDITIONS START -->
<!-- MANUAL ADDITIONS END -->
