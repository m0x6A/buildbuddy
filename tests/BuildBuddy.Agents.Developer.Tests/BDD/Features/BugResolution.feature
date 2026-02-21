Feature: Developer Agent - Bug Resolution
  As a developer
  I want the Developer Agent to pick up bug issues and produce targeted fixes
  So that straightforward bugs are resolved without manual intervention

  Background:
    Given the Developer Agent is running with agent label "agent-eligible"

  Scenario: Bug is claimed and fix PR is opened with root cause description
    Given a bug issue labelled "agent-eligible" and "bug" with title "Login button unresponsive on mobile" exists
    When the Developer Agent runs its bug-fix cycle
    Then the bug is claimed with the "agent-in-progress" label
    And a draft PR is opened with a root cause description in the body

  Scenario: Agent comments on issue when bug cannot be resolved
    Given a bug issue labelled "agent-eligible" and "bug" with title "Intermittent 500 error on checkout" exists
    And the bug is too complex for autonomous resolution
    When the Developer Agent attempts to fix the bug
    Then no bug-fix PR is opened
    And a comment is posted with bug analysis findings
