---
name: architecture-analysis
description: Analyze .NET solution architecture, module boundaries, dependency direction, DDD boundaries, CQRS, and design alternatives before significant changes.
---

# Architecture Analysis

Use for architectural questions or changes crossing layers/modules. Keep the analysis proportional to risk.

## Required investigation

- Locate solution, projects, namespaces, composition roots, and relevant tests.
- Trace the concrete call path and dependency direction.
- Identify ownership of business rules and data.
- Find existing abstractions and analogous implementations.
- Separate observed facts from assumptions.

## Review dimensions

1. Dependency direction and layer boundaries.
2. Module ownership and cross-module communication.
3. Domain invariants and aggregate boundaries.
4. Transaction boundaries, consistency, and event delivery.
5. Persistence/query responsibility.
6. Public contracts and backward compatibility.
7. Testability and operational complexity.

## Decision method

For non-trivial choices, compare at most two or three viable options. Explain:
- where the rule belongs;
- who owns the data;
- compile-time/runtime dependency implications;
- transaction and consistency implications;
- testability and complexity;
- why the recommended option is the simplest safe choice.

Do not blindly apply DDD/Clean Architecture patterns. Avoid repository interfaces that merely forward to another module's repository unless they establish a meaningful module-owned contract or boundary.

## Deliverable

Provide a concise dependency/flow sketch and decision summary. Do not write code until the user asked for implementation or approves a proposed high-risk design.
