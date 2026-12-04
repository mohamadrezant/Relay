---
name: relay-library
description: Work on Relay as a reusable .NET library and NuGet package, emphasizing stable public contracts, modular features, adapters, DI, multi-targeting, and consumer compatibility.
---

# Relay Library Context

This skill applies only when the current repository is Relay or the task explicitly concerns Relay. Verify current source before relying on this context.

## Known design context to verify

- Relay is a reusable .NET library with dispatcher, mapper, validation, and authorization feature areas.
- Feature areas have contracts/abstractions and adapters; dependency injection and feature builders compose implementations.
- The repository has used shared `Directory.Build.props` for target frameworks and package metadata.
- Multi-targeting has been considered through central `TargetFrameworks` configuration.
- Package consumers and NuGet metadata are part of the product, not an afterthought.

## Rules

- Keep core contracts independent from adapter implementations.
- Avoid forcing consumers to reference infrastructure/adapters they do not use.
- Preserve package boundaries and avoid accidental dependency cycles.
- Treat public APIs as semver-sensitive.
- Verify all target frameworks, not only the default one.
- Check package contents/metadata when changing packaging.
- Do not move shared target framework settings into individual project files if the repository's central props convention is still in force.
- Check README examples against actual public APIs and DI registration names.
- Ensure exceptions, result types, handler contracts, and feature builders are consistent across features.

## Verification

Discover the current solution and package test projects. Run restore/build/test for the relevant target frameworks and package smoke tests where available. Never assume historical package versions or project names remain current.
