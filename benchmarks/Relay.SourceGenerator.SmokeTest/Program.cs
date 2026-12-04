using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Relay.Authorization;
using Relay.DependencyInjection;
using Relay.Dispatcher;
using Relay.Dispatcher.Contracts;
using Relay.Dispatcher.Contracts.Commands;
using Relay.Dispatcher.Contracts.Events;
using Relay.Dispatcher.Contracts.Notifications;
using Relay.Dispatcher.Contracts.Queries;
using Relay.Mapper;
using Relay.Mapper.Contracts;
using Relay.Validation;

namespace Relay.SourceGenerator.SmokeTest;

public sealed record CreateOrder(string Name) : ICommand<OrderResult>;

public sealed record GetOrder(string Name) : IQuery<OrderResult>;

public sealed record OrderResult(string Name);

public sealed class CreateOrderHandler : ICommandHandler<CreateOrder, OrderResult>
{
    public Task<OrderResult> InvokeAsync(CreateOrder command, CancellationToken cancellationToken)
        => Task.FromResult(new OrderResult(command.Name));
}

public sealed class GetOrderHandler : IQueryHandler<GetOrder, OrderResult>
{
    public Task<OrderResult> InvokeAsync(GetOrder query, CancellationToken cancellationToken)
        => Task.FromResult(new OrderResult(query.Name));
}

public sealed class OrderPlaced : INotification;

public sealed class OrderPlacedHandler : INotificationHandler<OrderPlaced>
{
    public static int Invocations;

    public InvocationMode InvocationMode => InvocationMode.Sequential;

    public Task InvokeAsync(OrderPlaced notification, CancellationToken cancellationToken)
    {
        Invocations++;

        return Task.CompletedTask;
    }
}

public sealed class OrderShipped;

public sealed class OrderShippedListener : IEventListener<OrderShipped>
{
    public static int Invocations;

    public InvocationMode InvocationMode => InvocationMode.Sequential;

    public Task InvokeAsync(OrderShipped raisedEvent, CancellationToken cancellationToken)
    {
        Invocations++;

        return Task.CompletedTask;
    }
}

public sealed class CreateOrderValidator : IValidator<CreateOrder>
{
    public Task<ValidationResult> ValidateAsync(CreateOrder command, CancellationToken cancellationToken)
        => Task.FromResult(string.IsNullOrWhiteSpace(command.Name)
            ? ValidationResult.NotNull(nameof(CreateOrder.Name))
            : ValidationResult.Success());
}

public sealed class CreateOrderAuthorizer : IAuthorizer<CreateOrder>
{
    public Task<AuthorizationResult> AuthorizeAsync(CreateOrder request, CancellationToken cancellationToken)
        => Task.FromResult(AuthorizationResult.Success());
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
    private static readonly Type[] ScannedInterfaces =
    [
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>),
        typeof(INotificationHandler<>),
        typeof(IEventListener<>),
        typeof(IValidator<>),
        typeof(IAuthorizer<>),
        typeof(IMappingProfile<,>)
    ];

    public static async Task<int> Main()
    {
        var failures = new List<string>();

        var services = new ServiceCollection();

        var builder = services
            .AddRelay("Relay.SourceGenerator.SmokeTest")
            .Dispatcher()
            .UseInMemory()
            .Mapper()
            .UseInMemory()
            .Validation()
            .UseInMemory()
            .Authorization()
            .UseInMemory();

        builder.Done();

        if (!builder.SourceGeneratedAssemblies.Contains(typeof(Program).Assembly))
            failures.Add("the assembly did not publish source-generated registrations");

        CheckParity(services, failures);

        await using var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var scopeServices = scope.ServiceProvider;

        var dispatcher = scopeServices.GetRequiredService<IDispatcher>();

        var commandResult = await dispatcher.SendCommandAsync<CreateOrder, OrderResult>(
            new CreateOrder("command"),
            CancellationToken.None);

        if (commandResult.Name != "command")
            failures.Add("the command handler did not run");

        var queryResult = await dispatcher.SendQueryAsync<GetOrder, OrderResult>(
            new GetOrder("query"),
            CancellationToken.None);

        if (queryResult.Name != "query")
            failures.Add("the query handler did not run");

        await dispatcher.PublishNotificationAsync(new OrderPlaced(), CancellationToken.None);

        if (OrderPlacedHandler.Invocations != 1)
            failures.Add("the notification handler did not run exactly once");

        await dispatcher.RaiseEventAsync(new OrderShipped(), CancellationToken.None);

        if (OrderShippedListener.Invocations != 1)
            failures.Add("the event listener did not run exactly once");

        var validator = scopeServices.GetRequiredService<IValidator<CreateOrder>>();

        if (!(await validator.ValidateAsync(new CreateOrder("valid"), CancellationToken.None)).IsValid)
            failures.Add("the validator did not resolve or validate");

        if ((await validator.ValidateAsync(new CreateOrder(string.Empty), CancellationToken.None)).IsValid)
            failures.Add("the validator accepted an invalid command");

        var authorizer = scopeServices.GetRequiredService<IAuthorizer<CreateOrder>>();

        if (!(await authorizer.AuthorizeAsync(new CreateOrder("authorized"), CancellationToken.None)).HasAccess)
            failures.Add("the authorizer did not resolve or authorize");

        var mapper = scopeServices.GetRequiredService<IMapper>();

        if (mapper.Map<OrderDto>(new Order { Name = "mapped" }).Name != "mapped")
            failures.Add("the mapping profile did not resolve or map");

        if (mapper.Map<List<OrderDto>>(new List<Order> { new() { Name = "one" }, new() { Name = "two" } }).Count != 2)
            failures.Add("the mapping profile did not map a list");

        foreach (var failure in failures)
            Console.WriteLine($"FAILED: {failure}");

        if (failures.Count == 0)
            Console.WriteLine("PASSED: source-generated registrations match the reflection scan and resolve every Relay contract");

        return failures.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// Compares the service registrations with the reflection-based discovery the adapters would perform.
    /// </summary>
    private static void CheckParity(IServiceCollection services, List<string> failures)
    {
        var generated = services
            .Where(descriptor => descriptor.ImplementationType is not null &&
                                 descriptor.ServiceType.IsGenericType &&
                                 ScannedInterfaces.Contains(descriptor.ServiceType.GetGenericTypeDefinition()))
            .Select(descriptor => (descriptor.ServiceType, descriptor.ImplementationType!))
            .ToHashSet();

        var scanned = typeof(Program).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && !type.IsGenericTypeDefinition)
            .SelectMany(type => type
                .GetInterfaces()
                .Where(@interface => @interface.IsGenericType && ScannedInterfaces.Contains(@interface.GetGenericTypeDefinition()))
                .Select(@interface => (@interface, type)))
            .ToHashSet();

        foreach (var (service, implementation) in scanned.Except(generated))
            failures.Add($"missing generated registration for {implementation.Name} as {service.Name}");

        foreach (var (service, implementation) in generated.Except(scanned))
            failures.Add($"unexpected generated registration for {implementation.Name} as {service.Name}");
    }
}
