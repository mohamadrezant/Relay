---
name: test-engineering
description: Design and run focused .NET tests, including unit, integration, architecture, regression, and package compatibility tests.
---

# Test Engineering

## Test strategy

- Test observable behavior, not private implementation details.
- Cover happy path, boundary values, invalid input, and relevant failure paths.
- Use unit tests for isolated domain/application logic.
- Use integration tests for persistence, serialization, DI wiring, and external adapter behavior.
- Use architecture tests for dependency rules that must remain enforced.
- Avoid brittle mocks of implementation details.

## Execution

1. Discover the repository's test framework and existing conventions.
2. Select the narrowest relevant test project/filter.
3. Run targeted tests first.
4. Build affected projects.
5. Expand test scope when risk or shared contracts justify it.
6. Report exact commands and actual outcomes.

Do not fabricate tests or claim coverage without evidence. If external services are unavailable, distinguish skipped integration tests from passing tests.
