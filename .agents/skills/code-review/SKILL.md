---
name: code-review
description: Review code changes for correctness, regressions, architecture, security, performance, maintainability, and API compatibility. Prioritize actionable findings.
---

# Code Review

Review the actual diff and relevant surrounding code. Do not rewrite code unless asked.

## Finding priority

- **Critical**: exploitable security issue, data loss, severe corruption, or outage.
- **High**: likely incorrect behavior, broken authorization, race condition, breaking API, or major regression.
- **Medium**: edge-case defect, maintainability issue with concrete impact, missing validation/test.
- **Low**: style or minor improvement; omit unless requested.

For every finding include:
- severity;
- file and exact location;
- concrete failure scenario;
- why it is a defect;
- minimal recommended fix.

Check:
- requirements and edge cases;
- nullability and exception paths;
- authorization and trust boundaries;
- transaction/concurrency behavior;
- resource lifetime and async disposal;
- DI lifetime mismatches;
- N+1 queries and avoidable allocations;
- module/layer dependency violations;
- public API compatibility;
- tests that fail to assert meaningful behavior.

Do not report speculative concerns as confirmed bugs. If no findings, state review scope and remaining test limitations.
