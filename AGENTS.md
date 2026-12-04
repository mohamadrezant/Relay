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

## Non-Obvious Facts (verified against source)

Read these before making changes; each one cost real investigation to establish:

- The solution file is `Relay.slnx`. Its `/src/Authorization|Dispatcher|Mapper|Validation/` entries are solution folders only; physically every project sits directly under `src/<ProjectName>/`.
- There are no test projects. `Relay.slnx` contains only the library projects. `benchmarks/` holds console harnesses that are not in the solution (and `artifacts/` is gitignored, so never put sources there): `Relay.SourceGenerator.SmokeTest` (checks generated registrations against runtime scanning), `Relay.Benchmarks` (produces the README performance table), `Relay.SourceGenerator.Cost` (produces the README source-generator cost table) and `Relay.PackageSmokeTest` (installs the packed `.nupkg` and proves the shipped analyzer runs). Verification for a code change is `dotnet build Relay.slnx`; run `dotnet run --project benchmarks/Relay.SourceGenerator.SmokeTest -c Release` when registration/discovery changes, `dotnet run --project benchmarks/Relay.Benchmarks -c Release` when performance claims change, `dotnet run --project benchmarks/Relay.SourceGenerator.Cost -c Release` when generator cost or the README cost table changes, and `dotnet pack Relay.slnx -c Release -o artifacts/packages` followed by `dotnet run --project benchmarks/Relay.PackageSmokeTest -c Release` when packaging or analyzer shipping changes (the harness clears `artifacts/package-cache` itself; see Verifying a version bump).
- Every feature exposes its builder entry point (`Dispatcher()`, `Mapper()`, `Validation()`, `Authorization()`) in a `DependencyInjection.cs` inside the feature's own project, using namespace `Relay.DependencyInjection` under an explicit `#pragma warning disable IDE0130`.
- Relay never invokes authorizers itself. `Relay.Dispatcher` has no reference to `Relay.Authorization`; authorization happens inside handlers or via a user-written pipeline behavior that resolves `IAuthorizationResolver`.
- `INotificationHandler<T>` and `IEventListener<T>` inherit `IParallelHandler`, so any concrete handler MUST implement `InvocationMode`. Examples without it do not compile.
- Pipeline behaviors are ordered by the adapters, not by the base `Dispatcher`: adapters sort with `.OrderBy(b => b.Order)` and `BuildPipeline` wraps from the highest `Order` down to the lowest, so the LOWEST `Order` is the outermost behavior (runs first before the handler, last after it). `IPipelineBehavior<T, TResponse>` applies to commands/queries; notifications/events use `IPipelineBehavior<T>`.
- In-memory adapters and their `UseInMemory()` extensions: the adapters themselves are `internal sealed`; the `UseInMemory()` extension methods (namespace `Relay.DependencyInjection`) live in the adapter projects and register the adapters, then scan the assemblies (handlers/validators/authorizers → Scoped, mapping profiles → Singleton). Pipeline behaviors are not scanned: they are registered explicitly with `UsePipeline`, which registers a generic behavior against the open interface and a closed behavior against each closed interface it implements.
- The default `InMemory*ResolverAdapter` for Validation and Authorization resolves via `IServiceProvider`; the Authorization one throws on a missing authorizer (`GetRequiredService`), the Validation one returns null (`GetService`). Do not "fix" this asymmetry silently.
- `README.md` is packed into every NuGet package (`Directory.Build.props` sets `PackageReadmeFile` and the icon). README changes are package-visible content.
- `Relay.SourceGenerator` is a Roslyn incremental generator: `netstandard2.0` (a `TargetFrameworks` override, because the shared `TargetFrameworks` in `Directory.Build.props` would otherwise win), `IsRoslynComponent`, and records avoided for that TFM. It is referenced by `Relay.DependencyInjection` both as an in-build analyzer and as a `None`/`PackagePath="analyzers/dotnet/cs"` item, so the `.nupkg` ships it; verify with `dotnet pack` and `unzip -l` before claiming it is shipped.
- Generated registrations are published from a module initializer into `RelayRegistrationRegistry` and applied by the `RelayFeatureBuilder` constructor after `Assembly.Load`, which is what runs those module initializers. The assemblies in `SourceGeneratedAssemblies` are then skipped by every adapter scan; everything else keeps the reflection scan. The generator matches interfaces by namespace + metadata name (`Relay.Validation.IValidator`1`, not `...Contracts.IValidator`) and skips open generics.
- The in-memory Dispatcher adapter caches behavior lists and composed pipelines per request type (keyed by `Type`/`(Type, Type)`, not by the behavior-list instance) in fields created on first use. The pipeline therefore captures the behavior instances resolved on the first dispatch of that type in the scope.
- `ReflectionBasedMapper` compiles one collection mapper per (source element, destination element, destination collection, source shape), caches element types, and short-circuits `Map<TDestination>` with the cached compiled profile before any collection check; profile resolution and its compiled delegate are cached by `InMemoryReflectionBasedMapperAdapter` per (source, destination) type. There is no per-item reflection or boxing on the `List<T>`/array paths.
- The README performance table is only reproducible with tiered compilation disabled: `DOTNET_TieredCompilation=0 dotnet run --project benchmarks/Relay.Benchmarks -c Release`. Report numbers only from at least two agreeing runs, and never claim a speedup without one.
- The README source-generator cost table comes from `benchmarks/Relay.SourceGenerator.Cost`, which runs the generator over a synthetic 300-type compilation and exits non-zero above its budget (1 s cold, 5 ms incremental, 1 µs per assembly publish, 500 µs per `AddRelay`). The generated code is about 0.5 KB per registration and dominates the build cost; the module initializer publishes a delegate and applies descriptors only when `AddRelay` runs.
- Exceptions from parallel notification handlers and parallel event listeners are swallowed (`catch { }`) in `Dispatcher.PublishNotificationAsync`/`RaiseEventAsync`; only sequential handlers propagate.
- `Assembly.Load` + case-insensitive `Contains` matching on `DependencyContext.Default.RuntimeLibraries` drives all assembly discovery; the strings passed to `AddRelay(...)` are name fragments, not prefixes.
- Local `bin/`/`obj/` folders exist and are gitignored; do not treat their contents as source of truth for anything.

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

- There are no test projects. For a focused code change, verify with `dotnet build` of the affected projects (or the whole solution when the change is cross-cutting); `Directory.Build.props` targets `net10.0;net11.0`, so builds must pass for both. The console harnesses under `benchmarks/` are the only executable checks: run the smoke test for registration/discovery changes and the benchmarks for performance claims.
- For a focused code change, run the narrowest relevant test project or verification command available.
- Do not run every test project or build the entire repository for a localized change unless the change has cross-project impact or the user requests it.
- Do not search for hidden test infrastructure; there is none.
- If project references, shared build properties, package metadata, or public contracts change, broaden verification only as far as those changes require.
- The solution file may not include every artifact or test project. Check the relevant project file or solution membership before claiming that a solution build/test covers all projects.
- Report exactly what was verified. Never claim tests or builds passed if they were not run.

## NuGet and Release Safety

- Do not publish packages, create releases, push commits, or change remote Git state unless the user explicitly asks.
- Before changing package metadata, inspect the root `Directory.Build.props` and the relevant project file; avoid duplicating centrally managed properties.
- Keep README and package metadata consistent when a package capability or public API is intentionally added or removed.
- Do not change package versions merely because code or documentation changed unless the user asks for a version update.
- `scripts/publish.sh` packs and pushes the Relay packages to nuget.org in dependency order; it reads the version from `Directory.Build.props` (or its first argument) and requires `NUGET_API_KEY`, so it pushes nothing without that variable. Publishing changes remote state, so run it only when the user asks to publish.

### Verifying a version bump

NuGet reuses an already-extracted package for a version it restored before, so re-running the smoke test for a version that is already in `artifacts/package-cache` would pass without installing the freshly repacked `.nupkg`. `Relay.PackageSmokeTest` avoids that by clearing `artifacts/package-cache` in its own `ClearRelayPackageCache` target before restore (hooked to the public `Restore` target), so every run installs the version sitting in `artifacts/packages`. For every version change:

1. Edit `<Version>` in the root `Directory.Build.props`; it is the only source of the package version, and `Relay.PackageSmokeTest.csproj` consumes it as `$(Version)` and compiles it into `AssemblyMetadata` for the harness.
2. `dotnet pack Relay.slnx -c Release -o artifacts/packages`.
3. `dotnet run --project benchmarks/Relay.PackageSmokeTest -c Release`. The target clears the cache during restore, so the run installs the freshly packed feed and proves the version that actually shipped in the `.nupkg` plus the analyzer it carries. Because the cache is cleared, the restore also re-downloads the third-party packages, so it needs network access.
4. Unless the version bump is the requested end state, set the version back and repeat steps 2-3, so the committed tree is verified at the version being committed.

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
