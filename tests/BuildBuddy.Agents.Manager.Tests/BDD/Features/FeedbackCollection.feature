Feature: Manager Agent - Client Feedback Collection
  As a product owner
  I want the Manager Agent to identify and categorize feedback emails from clients
  So that I have structured insights about client sentiment and priorities

  Background:
    Given the Manager Agent is running with confidence threshold 0.80

  Scenario: Feedback email is categorized within the poll interval
    Given a feedback email arrives with subject "[Feedback] Service quality concern" from "client@example.com"
    When the feedback categorizer processes the email
    Then the email is categorized with a category, sentiment, and urgency
    And the feedback item is persisted to the feedback log

  Scenario: Feedback summary by category is returned on demand
    Given the following feedback items have been logged:
      | Category    | Count |
      | Complaint   | 3     |
      | Praise      | 2     |
      | BugReport   | 1     |
    When a feedback summary is requested for the last 7 days
    Then the summary contains counts by category
    And the summary is formatted as markdown

  Scenario: High-priority feedback triggers an operator alert
    Given a feedback email arrives with subject "[Feedback] URGENT: System completely down" from "client@example.com"
    When the feedback categorizer processes the email
    Then the feedback is categorized as high priority
    And an operator alert is raised for the urgent feedback
