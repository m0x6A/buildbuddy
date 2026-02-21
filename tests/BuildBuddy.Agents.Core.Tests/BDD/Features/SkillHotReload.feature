Feature: Skill Hot Reload
  As an operator
  I want agent skills to reload automatically when updated
  So that skill updates take effect without restarting agents

  Scenario: Registry reloads when a new skill file is added to the watched directory
    Given a skill registry is watching a temporary skills directory
    When a valid SKILL.md is written to the watched directory
    Then the registry contains the new skill within 5 seconds

  Scenario: Skill sync service fetches and writes skills to disk
    Given a skill sync service is configured with a mock remote source returning a valid skill
    When the skill sync runs immediately
    Then the skill file is written to the local skills directory

  Scenario: SkillFetchTool reports the count of synced skills
    Given a skill sync service is configured with a mock remote source returning a valid skill
    When a manual sync is triggered via SkillFetchTool
    Then the tool returns a count of 1 updated skill
