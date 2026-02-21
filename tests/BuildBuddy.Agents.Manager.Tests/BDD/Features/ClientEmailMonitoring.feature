Feature: Manager Agent - Client Email Monitoring
  As a business operator
  I want the Manager Agent to autonomously monitor the client inbox and handle routine emails
  So that clients receive timely responses without manual developer intervention

  Background:
    Given the Manager Agent is running with confidence threshold 0.80

  Scenario: Email is logged and processed within the poll interval
    When a new email arrives in the monitored inbox
    Then within the poll interval the email ID is recorded in the processed message log
    And the email metadata is audit-logged without the email body

  Scenario: High-confidence email receives an autonomous response within 5 minutes
    Given a new email with subject "Project status update request" arrives from "client@example.com"
    When the Manager Agent completes its poll cycle
    Then the email confidence score is 0.80 or higher
    And a reply is sent to "client@example.com" within 5 minutes
    And the email is recorded with disposition "Responded"

  Scenario: Low-confidence email is flagged for human review
    Given a new email with subject "Contract amendment - legal review required" arrives
    When the Manager Agent completes its poll cycle
    Then the email confidence score is below 0.80
    And the email is flagged for human review with no reply sent
    And an operator alert is raised with type "HumanReviewRequired"
    And the email is recorded with disposition "Flagged"

  Scenario: Audit log contains metadata only - no email body
    Given a new email arrives with body "Confidential: please review the attached NDA"
    When the Manager Agent processes the email
    Then the audit log for this email contains the sender and subject
    But the audit log does not contain the email body text
