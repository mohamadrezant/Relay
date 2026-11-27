# Relay Repository Instructions

These instructions apply to the entire Relay repository unless a more specific `AGENTS.md` in a subdirectory overrides them.

## Project Overview

Relay is a lightweight, extensible .NET application-infrastructure library. Its capabilities include CQRS, command/query dispatching, notifications, application/domain events, pipeline behaviors, Outbox support, object mapping, expression-based projection, validation, authorization, and dependency-injection integration.

The solution is organized into feature abstractions, core libraries, infrastructure adapters, and a consumer-facing dependency-injection package. Known project areas include:

- `Relay.FeatureBuilder.Abstractions`
- `Relay.Dispatcher`
- `Relay.Dispatcher.Adapters.InMemory`
- `Relay.Mapper`
- `Relay.Mapper.Adapters.InMemory`
- `Relay.Validation`
- `Relay.Validation.Adapters.InMemory`
- `Relay.Authorization`
- `Relay.Authorization.Adapters.InMemory`
- `Relay.DependencyInjection`

Treat the checked-in solution and project files as the source of truth. Do not assume that every capability has a separate project, or infer project responsibilities and dependency directions from names alone.

## Framework and Build Configuration

- The repository's root `Directory.Build.props` is the central location for shared build and NuGet package properties.
- The configured target frameworks are `net10.0;net11.0`. Preserve both unless the user explicitly requests a framework change.
- Preserve the repository's existing `Nullable` and `ImplicitUsings` settings. The current source-project convention is `Nullable` disabled and `ImplicitUsings` enabled.
- Do not reintroduce duplicated target-framework or package metadata into individual source `.csproj` files when it belongs in the root `Directory.Build.props`.
- Do not change package version, authors, license, repository metadata, README/icon packaging, package ID, or tags unless the task requires it.

## Scope and Token-Efficient Workflow

Keep every task narrowly scoped. Minimize repository exploration, file reads, tool calls, and generated output.

1. Identify the exact requested outcome and the target file(s).
2. If the user names a file, start with that file. Do not scan the whole repository just to establish general context.
3. If the task names a project but not a file, inspect that project's `.csproj` and only the directly relevant source files.
4. Inspect referenced abstractions or implementations only when the requested change depends on their contracts or behavior.
5. Do not recursively enumerate the repository, read every project, or inspect unrelated layers by default.
6. Do not reread files whose relevant contents are already available in the current task context unless they may have changed.
7. Do not produce a broad plan for a small, unambiguous change. Make the change directly.
8. Ask a question only when a missing decision blocks a correct implementation. Otherwise follow established repository conventions.
9. Do not modify files outside the requested scope. Do not perform opportunistic cleanup, renaming, formatting, refactoring, or dependency upgrades.
10. Prefer the smallest correct diff. Preserve public API compatibility unless the user explicitly requests a breaking change.

## Architecture and Design Rules

- Preserve the separation between abstractions/contracts, core feature implementations, adapters, and dependency-injection composition.
- Keep core libraries independent of concrete infrastructure adapters wherever the existing architecture permits.
- Put framework- or provider-specific behavior in the appropriate adapter project, not in a general abstraction merely for convenience.
- Follow existing project-reference direction. Do not add a project reference until you have checked whether it creates an architectural dependency in the wrong direction.
- Prefer dependency inversion and interfaces at genuine boundaries; do not introduce abstractions or layers without a concrete need.
- Keep dependency-injection registration in the appropriate registration/composition project and follow the existing lifetime conventions.
- Preserve the library's existing naming, namespace, accessibility, and folder conventions. Inspect a nearby comparable type before introducing a new pattern.
- Treat public types, interfaces, method signatures, generic constraints, and package dependencies as public API. Avoid changing them unnecessarily.

## C# and .NET Conventions

- Use the language and framework features supported by the repository's target frameworks.
- Follow the formatting and coding style of adjacent code; do not reformat unrelated files.
- Keep types focused and methods cohesive. Avoid speculative generalization and unnecessary allocations or abstractions.
- Use asynchronous APIs consistently with nearby code. Do not introduce sync-over-async.
- Propagate cancellation tokens through asynchronous call chains when the surrounding API supports them.
- Preserve existing exception types and validation conventions unless the task explicitly changes behavior.
- Do not add a NuGet dependency for functionality that can reasonably be implemented using existing project dependencies or the .NET platform.
- Do not add comments that merely restate the code. Add XML documentation when changing or introducing public API, consistent with the surrounding public surface.

## Tests and Verification

- For documentation-only changes, do not run a build or tests unless requested or needed to validate generated documentation.
- For a focused code change, run the narrowest relevant test project or verification command available.
- Do not run every test project or build the entire repository for a localized change unless the change has cross-project impact or the user requests it.
- If project references, shared build properties, package metadata, or public contracts change, broaden verification only as far as those changes require.
- The solution file may not include every artifact or test project. Check the relevant project file or solution membership before claiming that a solution build/test covers all projects.
- Report exactly what was verified. Never claim tests or builds passed if they were not run.

## NuGet and Release Safety

- Do not publish packages, create releases, push commits, or change remote Git state unless the user explicitly asks.
- Before changing package metadata, inspect the root `Directory.Build.props` and the relevant project file; avoid duplicating centrally managed properties.
- Keep README and package metadata consistent when a package capability or public API is intentionally added or removed.
- Do not change package versions merely because code or documentation changed unless the user asks for a version update.

## Documentation

- Use English for repository-facing documentation unless the user requests another language.
- Keep README and XML documentation aligned with the actual public API and current project structure. Verify claims against the relevant source instead of guessing.
- Do not invent usage examples, registration methods, interfaces, package names, or supported behaviors. Inspect the implementation or existing tests when an example depends on exact API signatures.
- Prefer concise, task-relevant documentation updates over rewriting entire documents.

## Git and File Safety

- Do not discard, overwrite, or revert user changes.
- Before editing a file that may contain uncommitted work, inspect only that file's relevant current content and preserve unrelated edits.
- Do not run destructive Git commands or mass-format the repository.
- Do not create additional files unless they are necessary for the requested task.

## Final Response

After completing a task, provide a concise report containing:

- The files changed.
- What changed, in concrete terms.
- The build/tests/checks actually run and their outcomes, or state that none were run.
- Any blocker that prevented completion.

Do not include a long explanation of the investigation or repeat the full task prompt.
