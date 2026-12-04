using System.Linq.Expressions;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Relay.DependencyInjection;
using Relay.Dispatcher;
using Relay.Dispatcher.Contracts;
using Relay.Dispatcher.Contracts.Commands;
using Relay.Dispatcher.Contracts.Queries;
using Relay.Mapper;
using Relay.Mapper.Contracts;
using Relay.Validation;

namespace Relay.PackageSmokeTest;

public sealed record PlaceOrder(string Name) : ICommand<PlacedOrder>;

public sealed record GetOrder(string Name) : IQuery<PlacedOrder>;

public sealed record PlacedOrder(string Name);

public sealed class PlaceOrderHandler : ICommandHandler<PlaceOrder, PlacedOrder>
{
    public Task<PlacedOrder> InvokeAsync(PlaceOrder command, CancellationToken cancellationToken)
        => Task.FromResult(new PlacedOrder(command.Name));
}

public sealed class GetOrderHandler : IQueryHandler<GetOrder, PlacedOrder>
{
    public Task<PlacedOrder> InvokeAsync(GetOrder query, CancellationToken cancellationToken)
        => Task.FromResult(new PlacedOrder(query.Name));
}

public sealed class PlaceOrderValidator : IValidator<PlaceOrder>
{
    public Task<ValidationResult> ValidateAsync(PlaceOrder command, CancellationToken cancellationToken)
        => Task.FromResult(string.IsNullOrWhiteSpace(command.Name)
            ? ValidationResult.NotNull(nameof(PlaceOrder.Name))
            : ValidationResult.Success());
}

public sealed class Order
{
    public string Name { get; set; } = string.Empty;
}

public sealed class OrderDto
{
    public string Name { get; set; } = string.Empty;
}

public sealed class OrderMappingProfile : IMappingProfile<Order, OrderDto>
{
    public Expression<Func<Order, OrderDto>> CreateProfile()
        => order => new OrderDto { Name = order.Name };
}

public static class Program
{
    public static async Task<int> Main()
    {
        var failures = new List<string>();

        var assembly = typeof(Program).Assembly;

        // proof the analyzer shipped in the package ran against this compilation
        var generated = assembly.GetType("Relay.Generated.RelayRegistrations", throwOnError: false);

        if (generated is null)
            failures.Add("the analyzer from the package did not generate Relay.Generated.RelayRegistrations");

        if (generated is not null && generated.GetMethod("Initialize", BindingFlags.Static | BindingFlags.NonPublic) is null)
            failures.Add("the generated RelayRegistrations type has no module initializer");

        // the version comes from Directory.Build.props through the build metadata, so a bump does not break this check
        var packageVersion = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "RelayPackageVersion")?.Value;

        if (string.IsNullOrWhiteSpace(packageVersion))
            failures.Add("the build did not record the Relay package version");

        packageVersion ??= "0.0.0";

        // AssemblyVersion has no pre-release part, so compare the numeric version (1.2.0-preview becomes 1.2.0)
        var numericParts = packageVersion.Split('-', '+')[0].Split('.').Concat(Enumerable.Repeat("0", 3)).Take(3);
        var expectedAssemblyVersion = string.Join('.', numericParts);

        // NuGet copies package assemblies into bin for an application, so prove the origin through the restore folder
        var packageCache = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "artifacts", "package-cache", "relay.dependencyinjection", packageVersion));

        var nupkgPath = Path.Combine(packageCache, $"relay.dependencyinjection.{packageVersion}.nupkg");

        var analyzerPath = Path.Combine(packageCache, "analyzers", "dotnet", "cs", "Relay.SourceGenerator.dll");

        if (!File.Exists(nupkgPath))
            failures.Add($"Relay.DependencyInjection was not installed from the packed .nupkg: {nupkgPath}");

        if (!File.Exists(analyzerPath))
            failures.Add($"the packed .nupkg does not carry the analyzer: {analyzerPath}");

        if (typeof(RelayBuilder).Assembly.GetName().Version is not { } version ||
            version.ToString(3) != expectedAssemblyVersion)
            failures.Add($"Relay.DependencyInjection loaded version {typeof(RelayBuilder).Assembly.GetName().Version}, not {packageVersion}");

        var services = new ServiceCollection();

        var builder = services.AddRelay("Relay.PackageSmokeTest");

        if (!builder.SourceGeneratedAssemblies.Contains(assembly))
            failures.Add("the assembly did not publish source-generated registrations");

        var generatedRegistrations = services.Count;

        if (generatedRegistrations == 0)
            failures.Add("AddRelay applied no generated registrations");

        builder
            .Dispatcher()
            .UseInMemory()
            .Mapper()
            .UseInMemory()
            .Validation()
            .UseInMemory()
            .Done();

        await using var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var scopeServices = scope.ServiceProvider;

        var dispatcher = scopeServices.GetRequiredService<IDispatcher>();

        var placed = await dispatcher.SendCommandAsync<PlaceOrder, PlacedOrder>(
            new PlaceOrder("command"),
            CancellationToken.None);

        if (placed.Name != "command")
            failures.Add("the command handler did not run");

        var fetched = await dispatcher.SendQueryAsync<GetOrder, PlacedOrder>(
            new GetOrder("query"),
            CancellationToken.None);

        if (fetched.Name != "query")
            failures.Add("the query handler did not run");

        var validator = scopeServices.GetRequiredService<IValidator<PlaceOrder>>();

        if ((await validator.ValidateAsync(new PlaceOrder(string.Empty), CancellationToken.None)).IsValid)
            failures.Add("the validator did not resolve or validate");

        var mapper = scopeServices.GetRequiredService<IMapper>();

        if (mapper.Map<OrderDto>(new Order { Name = "mapped" }).Name != "mapped")
            failures.Add("the mapping profile did not resolve or map");

        if (mapper.Map<List<OrderDto>>(new List<Order> { new() { Name = "one" }, new() { Name = "two" } }).Count != 2)
            failures.Add("the mapping profile did not map a collection");

        foreach (var failure in failures)
            Console.WriteLine($"FAILED: {failure}");

        if (failures.Count == 0)
        {
            Console.WriteLine($"Relay.DependencyInjection {packageVersion} · packages: {packageCache}");

            Console.WriteLine($"Relay.SourceGenerator analyzer: {analyzerPath}");

            Console.WriteLine(
                $"PASSED: Relay {packageVersion} restored from the packed .nupkg, the analyzer generated RelayRegistrations, " +
                $"and AddRelay applied {generatedRegistrations} generated registrations");
        }

        return failures.Count == 0 ? 0 : 1;
    }
}
