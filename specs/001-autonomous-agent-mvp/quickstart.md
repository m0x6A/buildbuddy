# Quickstart: Autonomous Agent Network MVP

**Branch**: `001-autonomous-agent-mvp` | **Date**: 2026-02-20

## Prerequisites

- .NET 10 SDK (`dotnet --version` should print `10.x.x`)
- Docker Desktop (for `docker-compose` support)
- A Microsoft 365 / Exchange Online mailbox with an Entra ID App Registration (for email access)
- A GitHub account with a Personal Access Token or GitHub App with Issues + PRs + Contents permissions
- An Azure OpenAI or OpenAI API key (for the LLM powering both agents)

---

## 1. Clone and Configure

```bash
git clone <repo-url>
cd buildbuddy
cp appsettings.example.json src/BuildBuddy.Agents.Host/appsettings.json
```

---

## 2. Set Up Secrets

All secrets are supplied via environment variables (or Azure Key Vault for production). Copy `.env.example` to `.env` and fill in values:

```env
# Azure OpenAI / OpenAI
AZURE_OPENAI_ENDPOINT=https://<your-instance>.openai.azure.com/
AZURE_OPENAI_API_KEY=<your-key>
AZURE_OPENAI_DEPLOYMENT=gpt-4o

# Microsoft Graph (email)
GRAPH_TENANT_ID=<your-tenant-id>
GRAPH_CLIENT_ID=<your-app-client-id>
GRAPH_CLIENT_SECRET=<your-app-secret>
MANAGER_MONITORED_MAILBOX=agents@yourcompany.com

# GitHub
GITHUB_PAT=ghp_<your-personal-access-token>
DEVELOPER_TARGET_REPO=org/repository
DEVELOPER_AGENT_LABEL=agent-eligible

# Alerting
ALERT_TYPE=Webhook    # or "Email"
ALERT_DESTINATION=https://hooks.yourservice.com/alerts

# External skill sync (optional)
SKILL_SYNC_ENABLED=false
SKILL_SYNC_REPO_URL=https://api.github.com/repos/org/buildbuddy-skills
SKILL_SYNC_BRANCH=main
```

Never commit `.env` to source control.

---

## 3. Verify Agent Configuration Files

Confirm that both agent configuration files exist:

```
src/BuildBuddy.Agents.Manager/agents/manager/AGENT.md
src/BuildBuddy.Agents.Manager/agents/manager/skills/check-email/SKILL.md
src/BuildBuddy.Agents.Manager/agents/manager/skills/respond-to-client/SKILL.md
src/BuildBuddy.Agents.Manager/agents/manager/skills/categorize-feedback/SKILL.md
src/BuildBuddy.Agents.Manager/agents/manager/skills/flag-urgent/SKILL.md

src/BuildBuddy.Agents.Developer/agents/developer/AGENT.md
src/BuildBuddy.Agents.Developer/agents/developer/skills/claim-issue/SKILL.md
src/BuildBuddy.Agents.Developer/agents/developer/skills/develop-feature/SKILL.md
src/BuildBuddy.Agents.Developer/agents/developer/skills/fix-bug/SKILL.md
src/BuildBuddy.Agents.Developer/agents/developer/skills/review-pr/SKILL.md
```

Edit `AGENT.md` files to customise each agent's persona. Edit `SKILL.md` files in any skill folder to adjust agent behaviour — changes are hot-reloaded within seconds.

---

## 4. Run with Docker Compose

```bash
docker-compose up --build
```

This starts:
- `buildbuddy-agents` — the agent host (Manager + Developer as BackgroundServices)
- Status API available at `http://localhost:8080/agents/status`

To run without Docker:

```bash
cd src/BuildBuddy.Agents.Host
dotnet run
```

---

## 5. Verify Both Agents Are Running

```bash
curl http://localhost:8080/agents/status
```

Expected response (abridged):
```json
{
  "agents": [
    { "agentId": "manager", "status": "Active", "skillsLoaded": 4 },
    { "agentId": "developer", "status": "Active", "skillsLoaded": 4 }
  ]
}
```

Both agents should show `"status": "Active"` within 30 seconds of startup (SC-001).

---

## 6. Test the Manager Agent

1. Send an email to the configured `MANAGER_MONITORED_MAILBOX` address
2. Wait up to 5 minutes (one poll cycle)
3. The Manager Agent should respond autonomously if the confidence score meets the threshold (default: 80%)
4. Check logs: `docker-compose logs buildbuddy-agents | grep "manager"`

To test feedback categorization, send an email with subject starting with `[Feedback]` (configurable label).

---

## 7. Test the Developer Agent

1. Create a GitHub issue in `DEVELOPER_TARGET_REPO` with the label defined in `DEVELOPER_AGENT_LABEL` (default: `agent-eligible`)
2. Add a second label: `feature-request` or `bug` to identify the work type
3. Wait up to 30 minutes (one poll cycle)
4. The Developer Agent should claim the issue (adds `agent-in-progress` label) and open a draft PR

---

## 8. Test Skill Hot Reload

1. Edit any `SKILL.md` file (e.g., update the description or instructions)
2. Save the file — no restart required
3. Within seconds, the agent logs will show: `Skill 'check-email' reloaded (SkillWatcher)`
4. The updated instructions are used on the next agent invocation

---

## 9. Run Tests

```bash
# All unit tests
dotnet test tests/BuildBuddy.Agents.Core.Tests
dotnet test tests/BuildBuddy.Agents.Manager.Tests
dotnet test tests/BuildBuddy.Agents.Developer.Tests

# BDD acceptance scenarios (Reqnroll)
dotnet test tests/BuildBuddy.Agents.Manager.Tests --filter "Category=BDD"

# Integration tests (requires running agents)
dotnet test tests/BuildBuddy.Agents.Integration.Tests
```

---

## 10. Key Configuration Reference

All configuration is in `appsettings.json` (override with environment variables — prefix: none):

```json
{
  "Agents": {
    "Manager": {
      "PollInterval": "00:01:00",
      "HeartbeatInterval": "00:01:00",
      "MissedHeartbeatThreshold": 3,
      "ConfidenceThreshold": 0.80,
      "FeedbackLabelPattern": "^\\[Feedback\\]"
    },
    "Developer": {
      "PollInterval": "00:05:00",
      "HeartbeatInterval": "00:01:00",
      "MissedHeartbeatThreshold": 3,
      "AgentLabel": "agent-eligible",
      "Repository": "org/repo"
    }
  },
  "SkillSync": {
    "Enabled": false,
    "SyncInterval": "00:30:00"
  }
}
```
