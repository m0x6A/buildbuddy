---
name: claim-issue
description: Claim an open GitHub issue tagged for agent action by adding the in-progress label and recording it in the processed-message log. Must be called before any work begins. Use when polling finds eligible unclaimed issues.
tools:
  - claim_issue
user-invokable: false
version: 1.0.0
---
# Claim Issue

## Purpose
Atomically claim an eligible GitHub issue to prevent duplicate processing by
other agent instances or rapid poll cycles.

## Instructions
1. Before calling this skill, verify the issue ID is NOT in the processed-message log
2. Call `claim_issue` with the repository and issue number
3. If the claim succeeds (returns true):
   - Add the issue number to the processed-message log with disposition "Claimed"
   - Log: "Claimed issue #<number>: <title>"
   - Proceed to the appropriate development skill (develop-feature or fix-bug)
4. If the claim fails (returns false — race condition, already labelled):
   - Do not process the issue further
   - Log: "Issue #<number> already claimed by another process"

## Claim Rules
- Only claim issues with the `agent-eligible` label (or configured equivalent)
- Only claim issues NOT already labelled `agent-in-progress` or `agent-complete`
- Only claim issues NOT already recorded in the processed-message log

## Expected Output
Boolean: true if claimed successfully, false if already taken.
