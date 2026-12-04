---
name: implementation
description: Implement production-quality code changes in an existing repository while following local conventions, preserving compatibility, and minimizing scope.
---

# Implementation

1. Read repository guidance and the closest analogous code.
2. Confirm acceptance criteria and affected projects.
3. Make the smallest cohesive change.
4. Follow local naming, formatting, DI, error-handling, and async conventions.
5. Keep domain rules in the domain/application layer that owns them.
6. Do not introduce a new package or public abstraction without explaining its need.
7. Add tests at the layer that best verifies observable behavior.
8. Inspect the final diff and remove accidental changes.

For public libraries:
- Treat public types, constructors, method signatures, nullability, package metadata, target frameworks, and XML docs as compatibility surface.
- Avoid breaking changes without explicit approval.
- Consider multi-targeting and package consumer compatibility.
- Verify pack/restore/build when package behavior changes.

For generated or repetitive code, prefer existing generators/conventions over manual duplication.
