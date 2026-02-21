<!--
SYNC IMPACT REPORT
==================
Version Change: 1.0.0 → 1.1.0
Bump Rationale: MINOR — Technology substitution in Section I and Section III. Microsoft Agent
                Framework replaced with Microsoft Orleans 9.x/10.x virtual actor model. No
                principle removed; agent-first SDLC orchestration principle retained with
                updated implementation technology.

Modified Principles:
  - None (first population of template; no prior principles to rename)

Added Sections:
  - I. Agent-First SDLC Orchestration
  - II. Test-First Development (TDD + BDD) — NON-NEGOTIABLE
  - III. Modern Technology Standards
  - IV. Observability & Human-in-the-Loop
  - V. Security & Responsible AI
  - VI. Simplicity & YAGNI
  - Technology Stack (reference table)
  - Development Workflow (quality gates, branch strategy, agent pattern)
  - Governance

Removed Sections:
  - All template placeholder comments (replaced with concrete content)

Templates Reviewed:
  ✅ .specify/templates/plan-template.md    — Constitution Check gate is dynamic; no structural change needed.
  ✅ .specify/templates/spec-template.md    — BDD Given/When/Then format already present; aligned with Principle II.
  ✅ .specify/templates/tasks-template.md   — Test-before-implementation ordering already enforced; aligned with Principle II.
  ✅ .specify/templates/agent-file-template.md — Generic placeholder template; populated per feature; no change needed.

Deferred TODOs:
  - None. All placeholders resolved.
-->

# BuildBuddy Constitution

## Core Principles

### I. Agent-First SDLC Orchestration

BuildBuddy MUST model every SDLC stage — requirements, design, implementation, testing, review,
and deployment — as an agent or workflow within the **Microsoft Orleans virtual actor model**.
Discrete, single-purpose agents MUST be implemented as **grains** — single-threaded, persistent,
and schedule-driven via durable reminders. Multi-step orchestration across stages MUST use
grain-to-grain calls with reminder-based scheduling and persistent state. Ad-hoc scripting that
bypasses the grain abstraction is PROHIBITED for any SDLC-facing functionality.

LLM tool contracts MUST use **Microsoft Semantic Kernel** `[KernelFunction]` attributes on tool
methods. Orleans handles actor lifecycle and state durability; Semantic Kernel handles LLM
invocation and tool dispatch.

When a plain deterministic function fully handles a task without requiring LLM reasoning or tool
use, it MUST be implemented as a function — not a grain. Apply the principle of minimum
necessary complexity.

**Rationale**: The Orleans virtual actor model provides single-threaded safety, automatic state
persistence, and reminder-driven scheduling without manual locking or file-based persistence.
Grains enable transparent scale-out and resilient recovery that BackgroundService poll loops
cannot provide.

### II. Test-First Development — TDD + BDD (NON-NEGOTIABLE)

All feature development MUST follow the Red → Green → Refactor cycle:

- Tests MUST be written and confirmed **failing** before any implementation code is authored.
- Unit tests MUST follow TDD; acceptance criteria in `spec.md` MUST be expressed as BDD scenarios
  (Given / When / Then) and MUST be backed by executable tests.
- No PR may be merged if it introduces untested production code paths.
- BDD feature files (`.feature`) MUST map 1-to-1 to `spec.md` Acceptance Scenarios.
- Coverage gates: unit coverage ≥ 80 %; at least one integration smoke test per user story is REQUIRED.
- Commit history in every PR MUST show failing test commit(s) preceding implementation commit(s).

**Rationale**: TDD reduces defects and clarifies intent upfront. BDD scenarios act as living
documentation and bridge product requirements to executable verification, which is critical when
AI agents produce non-deterministic outputs.

### III. Modern Technology Standards

The following technology choices are MANDATORY and MUST NOT be downgraded without a constitution
amendment.

**Backend**
- Runtime: .NET 10 or higher (LTS preferred).
- Language: C# — latest language version (`<LangVersion>latest</LangVersion>`); nullable reference
  types enabled; implicit usings enabled.
- API style: Minimal APIs or controller-based ASP.NET Core; OpenAPI/Swagger documentation REQUIRED
  on every endpoint.
- Actor Framework: Microsoft Orleans 10.x (`Microsoft.Orleans.*` NuGet packages, latest stable).
- LLM Tools: Microsoft Semantic Kernel 1.x (`[KernelFunction]` tool contracts).

**Frontend**
- Framework: React 19+ with TypeScript (strict mode — `"strict": true` in tsconfig).
- Styling: Tailwind CSS (utility-first; no CSS-in-JS or hand-written global stylesheets except the
  Tailwind base layer).
- Build tooling: Vite (latest stable).
- State management: React built-ins (Context + hooks) MUST be exhausted before introducing external
  state libraries; any addition MUST be documented with justification.

**Infrastructure**
- Containers: Docker-first; every service MUST have a `Dockerfile` and a `docker-compose` entry.
- Source control: Git with conventional commits (`feat:`, `fix:`, `docs:`, `chore:` prefixes)
  REQUIRED on all commits merged to `main`.

**Rationale**: Pinning to .NET 10+ and latest C# ensures the team benefits from the newest
language features, performance improvements, and security patches. React + Tailwind is the
industry-standard pairing for rapid, maintainable UI development.

### IV. Observability & Human-in-the-Loop

Every agent and workflow node MUST:

- Emit structured telemetry via **OpenTelemetry** (traces, metrics, and logs).
- Log all LLM invocations, tool calls, and workflow state transitions at INFO level minimum.
- Accept and propagate `CancellationToken` to support graceful shutdown and timeout enforcement.

SDLC workflows that produce artifacts affecting production environments (e.g., code merges,
environment deployments, dependency updates) MUST include an explicit **human-in-the-loop
checkpoint** before any irrevocable action is executed. These checkpoints MUST be modelled as
first-class workflow graph nodes — not optional callbacks or fire-and-forget notifications.

**Rationale**: AI agents can fail silently or produce subtly incorrect outputs. Structured
telemetry provides an audit trail for compliance and debugging. Human checkpoints are a safety
net for high-impact, irreversible SDLC operations.

### V. Security & Responsible AI

- Agent tool permissions MUST follow **least privilege**: each tool declares only the exact
  scopes and resources it requires.
- Secrets (API keys, credentials, connection strings) MUST be supplied via environment variables
  or Azure Key Vault. Hard-coding or committing secrets is PROHIBITED.
- Third-party MCP servers or external agents MUST be explicitly approved and documented before
  integration. Data shared with third parties MUST be reviewed for compliance with organisational
  data-residency and retention policies.
- User-supplied input passed to agents MUST be treated as **untrusted data**: validate, sanitise,
  and constrain prompts to mitigate prompt-injection attacks.
- Dependency scanning (e.g., `dotnet list package --vulnerable`, `npm audit`) MUST run in CI and
  MUST block merges on HIGH/CRITICAL findings.

**Rationale**: The Microsoft Agent Framework documentation explicitly warns that third-party
integrations carry inherent risk. Proactive security hygiene prevents credential leakage and
adversarial prompt manipulation in automated SDLC pipelines.

### VI. Simplicity & YAGNI

- Every added abstraction, pattern, or dependency MUST solve a **present, documented need**.
- Prefer built-in .NET and Agent Framework primitives over third-party libraries where capability
  is equivalent.
- Complexity violations MUST be documented in the `plan.md` Complexity Tracking table with
  explicit justification before implementation begins.
- Three similar lines of code are preferable to a premature abstraction.
- Do not design for hypothetical future requirements.

**Rationale**: SDLC automation tools accumulate technical debt rapidly when over-engineered.
Keeping the codebase simple reduces onboarding friction, maintenance burden, and the cognitive
load of debugging non-deterministic agent behaviour.

## Technology Stack

| Layer | Technology | Minimum Version |
|-------|-----------|----------------|
| Runtime | .NET | 10 (LTS) |
| Language | C# | Latest (`<LangVersion>latest</LangVersion>`) |
| Actor Framework | Microsoft.Orleans.* | 10.x (latest stable) |
| LLM Tools | Microsoft.SemanticKernel | 1.x (latest stable) |
| Frontend Framework | React + TypeScript | 19+ / 5+ (strict) |
| Styling | Tailwind CSS | 4+ |
| Frontend Build | Vite | Latest stable |
| API Documentation | OpenAPI (Swashbuckle or NSwag) | Latest |
| Observability | OpenTelemetry (.NET SDK) | Latest stable |
| Containers | Docker + docker-compose | Latest stable |
| CI/CD | GitHub Actions (or equivalent) | Latest |
| Unit Testing (.NET) | xUnit + FluentAssertions | Latest |
| BDD (.NET) | Reqnroll (SpecFlow successor) | Latest |
| Unit Testing (Frontend) | Vitest + React Testing Library | Latest |
| E2E Testing | Playwright | Latest |
| Security Scanning | `dotnet` vulnerability audit + `npm audit` | Built-in / CI step |

## Development Workflow

### Quality Gates (every PR)

1. All existing tests MUST pass (`dotnet test`, `npm test` / `vitest run`).
2. New production code MUST have corresponding failing tests committed **before** implementation
   (evidence: failing-test commit precedes implementation commit in PR history).
3. BDD scenario coverage MUST include at least one passing scenario per `spec.md` Acceptance
   Scenario.
4. Code review MUST include a **Constitution Check** section confirming compliance with all six
   Core Principles, or documenting justified exceptions in `plan.md` Complexity Tracking.
5. Static analysis MUST pass: `dotnet format --verify-no-changes` and ESLint with zero errors.
6. OpenTelemetry instrumentation MUST be present for every new agent or workflow node added.
7. Dependency vulnerability scan MUST pass with no HIGH/CRITICAL findings unmitigated.

### Branch Strategy

- `main` — production-ready; branch-protected; REQUIRES PR + peer review + passing CI.
- `feat/###-<name>` — feature branches following the speckit workflow (one branch per spec).
- Conventional commit messages (`feat:`, `fix:`, `docs:`, `chore:`) are REQUIRED on all commits
  merged to `main`.

### Agent Development Pattern

When adding a new SDLC agent or workflow, follow this ordered sequence:

1. Define the agent's tools and their input/output contracts (OpenAPI schema or typed C# DTOs).
2. Write BDD scenarios (`.feature` files) for the agent's expected behaviour.
3. Write failing unit tests for each tool and agent action.
4. Implement tool logic (Red → Green → Refactor).
5. Wire the agent into the relevant workflow graph node with type-safe routing.
6. Add OpenTelemetry instrumentation (trace spans, log statements, metric counters).
7. Define any human-in-the-loop checkpoints required by the workflow stage.
8. Run `docker-compose up` to validate the full stack integration locally.

## Governance

This constitution supersedes all other practices, coding standards, or informal agreements within
the BuildBuddy project. Any practice not explicitly covered here defaults to official .NET /
Microsoft best practices and React community conventions.

**Amendment procedure**:
1. Open a PR with the proposed change to `.specify/memory/constitution.md`.
2. Include a rationale comment explaining the change and the version bump type (MAJOR / MINOR / PATCH).
3. At least one other team member MUST review and approve.
4. Update `LAST_AMENDED_DATE` and `CONSTITUTION_VERSION` in the same PR.
5. Update any dependent templates (`plan-template.md`, `spec-template.md`, `tasks-template.md`)
   in the same PR if the amendment affects them.

**Versioning policy** (semantic versioning):
- MAJOR: A principle is removed, renamed, or redefined in a backward-incompatible way.
- MINOR: A new principle or mandatory section is added, or existing guidance is materially expanded.
- PATCH: Clarifications, wording improvements, or typo fixes with no semantic change.

**Compliance review**: Every PR description MUST include a "Constitution Check" section confirming
compliance with all six Core Principles. Justified exceptions MUST be recorded in the relevant
`plan.md` Complexity Tracking table before the PR is opened.

**Guidance file**: Use `.claude/CLAUDE.md` (if present) for session-level runtime development
guidance. This constitution governs durable architectural decisions only.

**Version**: 1.1.0 | **Ratified**: 2026-02-20 | **Last Amended**: 2026-02-21
