using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Relay.Authorization;
using Relay.DependencyInjection;
using Relay.Dispatcher.Contracts.Commands;
using Relay.Dispatcher.Contracts.Events;
using Relay.Dispatcher.Contracts.Notifications;
using Relay.Dispatcher.Contracts.Queries;
using Relay.FeatureBuilder.Abstractions;
using Relay.Mapper;
using Relay.Mapper.Contracts;
using Relay.Validation;

namespace Relay.SourceGenerator.Cost;

public sealed record Ping(string Value) : ICommand<string>;

public sealed class PingHandler : ICommandHandler<Ping, string>
{
    public Task<string> InvokeAsync(Ping command, CancellationToken cancellationToken)
        => Task.FromResult(command.Value);
}

public sealed record Pong(string Value) : ICommand<string>;

public sealed class PongHandler : ICommandHandler<Pong, string>
{
    public Task<string> InvokeAsync(Pong command, CancellationToken cancellationToken)
        => Task.FromResult(command.Value);
}

public sealed record CreateCost(string Value) : ICommand<CostResult>;

public sealed record CostResult(string Value);

public sealed class CreateCostHandler : ICommandHandler<CreateCost, CostResult>
{
    public Task<CostResult> InvokeAsync(CreateCost command, CancellationToken cancellationToken)
        => Task.FromResult(new CostResult(command.Value));
}

public sealed class PingValidator : IValidator<Ping>
{
    public Task<ValidationResult> ValidateAsync(Ping command, CancellationToken cancellationToken)
        => Task.FromResult(string.IsNullOrWhiteSpace(command.Value)
            ? ValidationResult.NotNull(nameof(Ping.Value))
            : ValidationResult.Success());
}

public sealed class PongValidator : IValidator<Pong>
{
    public Task<ValidationResult> ValidateAsync(Pong command, CancellationToken cancellationToken)
        => Task.FromResult(ValidationResult.Success());
}

public sealed class PingProfile : IMappingProfile<Ping, Pong>
{
    public Expression<Func<Ping, Pong>> CreateProfile()
        => ping => new Pong(ping.Value);
}

public sealed class PongProfile : IMappingProfile<Pong, Ping>
{
    public Expression<Func<Pong, Ping>> CreateProfile()
        => pong => new Ping(pong.Value);
}

public static class Program
{
    private const string AssemblyFragment = "Relay.SourceGenerator.Cost";

    private const int FileCount = 15;

    private const int TypesPerFile = 20;

    public static void Main(string[] args)
    {
        var typeCount = args.Length > 0 ? int.Parse(args[0]) : 300;

        Console.WriteLine(
            $"Relay.SourceGenerator cost · {typeCount} Relay types · .NET {Environment.Version} · {Environment.ProcessorCount} cores");
        Console.WriteLine();

        var references = CreateReferences();

        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Disable);

        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);

        WarmUpRoslyn(references, options, parseOptions);

        var files = CreateFixture(typeCount);

        var compilation = CSharpCompilation.Create(
            "Relay.Cost.Fixture",
            files.Select(text => CSharpSyntaxTree.ParseText(text, parseOptions)),
            references,
            options);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new RelaySourceGenerator());

        var cold = Run(ref driver, compilation);

        var incrementalRuns = new List<Measurement>();

        for (var index = 0; index < 5; index++)
            incrementalRuns.Add(Run(ref driver, compilation));

        var incremental = incrementalRuns.OrderBy(run => run.ElapsedMs).First();

        var editedCompilation = compilation.AddSyntaxTrees(
            CSharpSyntaxTree.ParseText(
                CreateFixtureFile(typeCount, TypesPerFile),
                parseOptions));

        var edit = Run(ref driver, editedCompilation);

        Console.WriteLine($"Build-time · generator run over {typeCount} Relay types in {files.Count} files");
        Row("phase", "elapsed", "allocated", "details");
        Row("cold (first build)", Ms(cold.ElapsedMs), Mb(cold.AllocatedBytes),
            $"{cold.Registrations} descriptors, {Kb(cold.SourceChars * sizeof(char))} generated source");
        Row("incremental (same compilation)", Ms(incremental.ElapsedMs), Mb(incremental.AllocatedBytes),
            $"{incremental.Registrations} descriptors, cached, best of {incrementalRuns.Count} " +
            $"({string.Join(" ", incrementalRuns.Select(run => run.ElapsedMs.ToString("F2")))}) ms");
        Row("after adding one file", Ms(edit.ElapsedMs), Mb(edit.AllocatedBytes),
            $"{edit.Registrations} descriptors, {Kb(edit.SourceChars * sizeof(char))} generated source");
        Row("per Relay type (cold)", $"{(cold.ElapsedMs / typeCount) * 1000:F1} µs", Mb(cold.AllocatedBytes / typeCount), "");

        Console.WriteLine();
        Console.WriteLine("Runtime · registration publish and apply");

        var publish = MeasurePublish();

        var apply = MeasureApply();

        var scan = MeasureReflectionScan();

        var descriptor = MeasureDescriptor();

        Row("phase", "elapsed", "allocated", "details");
        Row("publish per assembly (module init)", $"{publish.NanosecondsPerCall:F0} ns", $"{publish.BytesPerCall:F0} B",
            $"n = {publish.Iterations:N0}");
        Row("apply per startup (AddRelay)", $"{apply.MicrosecondsPerCall:F1} µs", $"{apply.BytesPerCall / 1024:F1} KB",
            $"n = {apply.Iterations}, {apply.Registrations} descriptors");
        Row("reflection scan of one assembly", $"{scan.MicrosecondsPerCall:F1} µs", $"{scan.BytesPerCall / 1024:F1} KB",
            $"n = {scan.Iterations}, {scan.Registrations} descriptors (the path generated assemblies skip)");
        Row("descriptor (apply per registration)", $"{descriptor.NanosecondsPerCall:F0} ns", $"{descriptor.BytesPerCall:F0} B",
            $"n = {descriptor.Iterations:N0}");

        var acceptable =
            cold.ElapsedMs <= 1000 &&
            incremental.ElapsedMs <= 5 &&
            publish.NanosecondsPerCall <= 1000 &&
            apply.MicrosecondsPerCall <= 500;

        Console.WriteLine();
        Console.WriteLine(acceptable
            ? "VERDICT: acceptable — the generator does not add measurable startup cost; no simplification needed."
            : "VERDICT: not acceptable — the overhead is above the budget in README (Source Generator Cost).");

        Environment.ExitCode = acceptable ? 0 : 1;
    }

    private static void WarmUpRoslyn(
        MetadataReference[] references,
        CSharpCompilationOptions options,
        CSharpParseOptions parseOptions)
    {
        // one tiny run so the numbers measure the generator, not Roslyn's one-time static initialization
        var compilation = CSharpCompilation.Create(
            "Relay.Cost.Warmup",
            [CSharpSyntaxTree.ParseText(
                "using Relay.Dispatcher.Contracts.Commands; namespace Warmup; public sealed record Noop : ICommand<int>; public sealed class NoopHandler : ICommandHandler<Noop, int> { public System.Threading.Tasks.Task<int> InvokeAsync(Noop request, System.Threading.CancellationToken cancellationToken) => System.Threading.Tasks.Task.FromResult(0); }",
                parseOptions)],
            references,
            options);

        CSharpGeneratorDriver.Create(new RelaySourceGenerator()).RunGenerators(compilation);
    }

    private static MetadataReference[] CreateReferences()
    {
        var trustedAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;

        return trustedAssemblies
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    }

    private static IReadOnlyList<string> CreateFixture(int typeCount)
    {
        var files = new List<string>();

        for (var file = 0; file * TypesPerFile < typeCount; file++)
        {
            var remaining = Math.Min(TypesPerFile, typeCount - (file * TypesPerFile));

            files.Add(CreateFixtureFile(file * TypesPerFile, remaining));
        }

        return files;
    }

    private static string CreateFixtureFile(int firstIndex, int count)
    {
        var source = new StringBuilder();

        source.AppendLine("using System.Linq.Expressions;");
        source.AppendLine("using Relay.Validation;");
        source.AppendLine("using Relay.Mapper;");
        source.AppendLine("using Relay.Mapper.Contracts;");
        source.AppendLine("using Relay.Dispatcher.Contracts.Commands;");
        source.AppendLine();
        source.AppendLine($"namespace CostFixture.N{firstIndex};");
        source.AppendLine();

        for (var index = firstIndex; index < firstIndex + count; index++)
        {
            source.AppendLine($$"""
public sealed record Command{{index}}(string Value) : ICommand<string>;

public sealed class Command{{index}}Handler : ICommandHandler<Command{{index}}, string>
{
    public System.Threading.Tasks.Task<string> InvokeAsync(Command{{index}} command, System.Threading.CancellationToken cancellationToken)
        => System.Threading.Tasks.Task.FromResult(command.Value);
}

public sealed class Command{{index}}Validator : IValidator<Command{{index}}>
{
    public System.Threading.Tasks.Task<ValidationResult> ValidateAsync(Command{{index}} command, System.Threading.CancellationToken cancellationToken)
        => System.Threading.Tasks.Task.FromResult(ValidationResult.Success());
}

public sealed class Command{{index}}Profile : IMappingProfile<Command{{index}}, Command{{index}}>
{
    public Expression<System.Func<Command{{index}}, Command{{index}}>> CreateProfile()
        => source => source;
}
""");
        }

        return source.ToString();
    }

    private static Measurement Run(ref GeneratorDriver driver, Compilation compilation)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocated = GC.GetAllocatedBytesForCurrentThread();

        var stopwatch = Stopwatch.StartNew();

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);

        stopwatch.Stop();

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        var errors = diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();

        if (errors.Length > 0)
            throw new InvalidOperationException(
                $"the generator reported errors: {string.Join("; ", errors.Select(diagnostic => diagnostic.ToString()))}");

        var registrations = 0;

        var sourceChars = 0;

        foreach (var tree in driver.GetRunResult().GeneratedTrees)
        {
            var text = tree.GetText().ToString();

            sourceChars += text.Length;

            registrations += Count(text, "ServiceDescriptor.");
        }

        if (registrations == 0)
            throw new InvalidOperationException("the generator produced no registrations");

        return new Measurement(stopwatch.Elapsed.TotalMilliseconds, allocated, registrations, sourceChars);
    }

    private static int Count(string text, string value)
    {
        var count = 0;

        var index = 0;

        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;

            index += value.Length;
        }

        return count;
    }

    private static (double NanosecondsPerCall, double BytesPerCall, int Iterations) MeasurePublish()
    {
        const int iterations = 100_000;

        var probe = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("Relay.Cost.PublishProbe"),
            AssemblyBuilderAccess.Run);

        // warm up the dictionary and the static lambda path
        for (var index = 0; index < 1_000; index++)
            RelayRegistrationRegistry.Register(probe, static _ => { });

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocated = GC.GetAllocatedBytesForCurrentThread();

        var stopwatch = Stopwatch.StartNew();

        for (var index = 0; index < iterations; index++)
            RelayRegistrationRegistry.Register(probe, static _ => { });

        stopwatch.Stop();

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        return (
            stopwatch.Elapsed.TotalMilliseconds * 1_000_000 / iterations,
            allocated / (double)iterations,
            iterations);
    }

    private static (double MicrosecondsPerCall, double BytesPerCall, int Iterations, int Registrations) MeasureApply()
    {
        const int iterations = 200;

        var registrations = 0;

        // warm up the dependency context walk and the assembly load
        for (var index = 0; index < 20; index++)
        {
            var services = new ServiceCollection();

            services.AddRelay(AssemblyFragment);
        }

        var descriptorCount = new ServiceCollection()
            .AddRelay(AssemblyFragment)
            .Services
            .Count;

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocated = GC.GetAllocatedBytesForCurrentThread();

        var stopwatch = Stopwatch.StartNew();

        for (var index = 0; index < iterations; index++)
        {
            var services = new ServiceCollection();

            services.AddRelay(AssemblyFragment);

            registrations = descriptorCount;
        }

        stopwatch.Stop();

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        return (
            stopwatch.Elapsed.TotalMilliseconds * 1000 / iterations,
            allocated / (double)iterations,
            iterations,
            registrations);
    }

    private static (double NanosecondsPerCall, double BytesPerCall, int Iterations) MeasureDescriptor()
    {
        const int iterations = 100_000;

        var descriptor = ServiceDescriptor.Scoped(
            typeof(ICommandHandler<Ping, string>),
            typeof(PingHandler));

        IServiceCollection collection = new ServiceCollection();

        for (var index = 0; index < 1_000; index++)
            collection.Add(descriptor);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocated = GC.GetAllocatedBytesForCurrentThread();

        var stopwatch = Stopwatch.StartNew();

        for (var index = 0; index < iterations; index++)
            collection.Add(descriptor);

        stopwatch.Stop();

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        return (
            stopwatch.Elapsed.TotalMilliseconds * 1_000_000 / iterations,
            allocated / (double)iterations,
            iterations);
    }

    private static (double MicrosecondsPerCall, double BytesPerCall, int Iterations, int Registrations) MeasureReflectionScan()
    {
        const int iterations = 200;

        var assembly = typeof(Program).Assembly;

        var registrations = Scan(assembly);

        for (var index = 0; index < 10; index++)
            Scan(assembly);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var allocated = GC.GetAllocatedBytesForCurrentThread();

        var stopwatch = Stopwatch.StartNew();

        for (var index = 0; index < iterations; index++)
            Scan(assembly);

        stopwatch.Stop();

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

        return (
            stopwatch.Elapsed.TotalMilliseconds * 1000 / iterations,
            allocated / (double)iterations,
            iterations,
            registrations);
    }

    /// <summary>
    /// Emulates the runtime discovery the adapters still perform for assemblies without generated registrations.
    /// </summary>
    private static int Scan(Assembly assembly)
    {
        var registrations = 0;

        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract || type.IsGenericTypeDefinition)
                continue;

            foreach (var @interface in type.GetInterfaces())
            {
                if (!@interface.IsGenericType)
                    continue;

                var definition = @interface.GetGenericTypeDefinition();

                if (definition != typeof(ICommandHandler<,>) &&
                    definition != typeof(IQueryHandler<,>) &&
                    definition != typeof(INotificationHandler<>) &&
                    definition != typeof(IEventListener<>) &&
                    definition != typeof(IValidator<>) &&
                    definition != typeof(IAuthorizer<>) &&
                    definition != typeof(IMappingProfile<,>))
                    continue;

                registrations++;

                break;
            }
        }

        return registrations;
    }

    private static void Row(string label, string elapsed, string allocated, string details)
        => Console.WriteLine($"  {label,-40}{elapsed,12}{allocated,12}  {details}");

    private static string Ms(double milliseconds)
        => milliseconds >= 10 ? $"{milliseconds:F0} ms" : $"{milliseconds:F2} ms";

    private static string Mb(double bytes)
        => bytes >= 1024 * 1024 ? $"{bytes / (1024 * 1024):F1} MB" : $"{bytes / 1024:F1} KB";

    private static string Kb(int bytes)
        => $"{bytes / 1024:F0} KB";

    private sealed record Measurement(double ElapsedMs, long AllocatedBytes, int Registrations, int SourceChars);
}
