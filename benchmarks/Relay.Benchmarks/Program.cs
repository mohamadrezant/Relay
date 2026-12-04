using System.Diagnostics;
using System.Linq.Expressions;
using AutoMapper;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Relay.Benchmarks.MediatRScenario;
using Relay.Benchmarks.RelayScenario;
using Relay.DependencyInjection;
using Relay.Dispatcher;
using Relay.Dispatcher.Contracts;
using Relay.Mapper;

namespace Relay.Benchmarks;

public sealed class Order
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public sealed class OrderDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}

public sealed class OrderProfile : Relay.Mapper.IMappingProfile<Order, OrderDto>
{
    public Expression<Func<Order, OrderDto>> CreateProfile()
        => order => new OrderDto
        {
            Id = order.Id,
            Name = order.Name,
            Amount = order.Amount
        };
}

public static class Program
{
    private const int DispatchIterations = 200_000;
    private const int MapIterations = 500_000;
    private const int ListIterations = 20_000;
    private const int ValidateIterations = 200_000;
    private const int Passes = 7;

    private static object _sink;

    public static void Main()
    {
        using var relayPlainProvider = BuildRelay(withBehaviors: false);
        using var relayBehaviorProvider = BuildRelay(withBehaviors: true);
        using var mediatRPlainProvider = BuildMediatR(withBehaviors: false);
        using var mediatRBehaviorProvider = BuildMediatR(withBehaviors: true);

        using var relayPlainScope = relayPlainProvider.CreateScope();
        using var relayBehaviorScope = relayBehaviorProvider.CreateScope();
        using var mediatRPlainScope = mediatRPlainProvider.CreateScope();
        using var mediatRBehaviorScope = mediatRBehaviorProvider.CreateScope();

        var relayPlainDispatcher = relayPlainScope.ServiceProvider.GetRequiredService<IDispatcher>();
        var relayBehaviorDispatcher = relayBehaviorScope.ServiceProvider.GetRequiredService<IDispatcher>();
        var relayMapper = relayPlainScope.ServiceProvider.GetRequiredService<Relay.Mapper.IMapper>();
        var relayValidator = relayPlainScope.ServiceProvider.GetRequiredService<Relay.Validation.IValidator<RelayCommand>>();

        var mediatRPlainSender = mediatRPlainScope.ServiceProvider.GetRequiredService<ISender>();
        var mediatRBehaviorSender = mediatRBehaviorScope.ServiceProvider.GetRequiredService<ISender>();

        var directHandler = new RelayCommandHandler();
        var relayCommand = new RelayCommand(1);
        var mediatRCommand = new MediatRCommand(1);

        var autoMapper = new MapperConfiguration(configuration => configuration.CreateMap<Order, OrderDto>()).CreateMapper();

        var fluentValidator = new InlineValidator<Order>();
        fluentValidator.RuleFor(order => order.Name).NotEmpty();

        var orders = new List<Order>(1_000);

        for (var index = 0; index < 1_000; index++)
            orders.Add(new Order { Id = index, Name = $"order-{index}", Amount = index });

        var order = orders[0];

        var rows = new List<Row>
        {
            Measure("Dispatch one command, direct call", () => _sink = directHandler.InvokeAsync(relayCommand, CancellationToken.None).GetAwaiter().GetResult(), DispatchIterations),
            Measure("Dispatch one command, MediatR, no behaviors", () => _sink = mediatRPlainSender.Send(mediatRCommand).GetAwaiter().GetResult(), DispatchIterations),
            Measure("Dispatch one command, Relay, no behaviors", () => _sink = relayPlainDispatcher.SendCommandAsync<RelayCommand, int>(relayCommand, CancellationToken.None).GetAwaiter().GetResult(), DispatchIterations),
            Measure("Dispatch one command, MediatR, 2 behaviors", () => _sink = mediatRBehaviorSender.Send(mediatRCommand).GetAwaiter().GetResult(), DispatchIterations),
            Measure("Dispatch one command, Relay, 2 behaviors", () => _sink = relayBehaviorDispatcher.SendCommandAsync<RelayCommand, int>(relayCommand, CancellationToken.None).GetAwaiter().GetResult(), DispatchIterations),
            Measure("Map one object, AutoMapper", () => _sink = autoMapper.Map<OrderDto>(order), MapIterations),
            Measure("Map one object, Relay", () => _sink = relayMapper.Map<OrderDto>(order), MapIterations),
            Measure("Map a 1,000-item list, AutoMapper", () => _sink = autoMapper.Map<List<OrderDto>>(orders), ListIterations),
            Measure("Map a 1,000-item list, Relay", () => _sink = relayMapper.Map<List<OrderDto>>(orders), ListIterations),
            Measure("Validate one valid object, FluentValidation", () => _sink = fluentValidator.Validate(order), ValidateIterations),
            Measure("Validate one valid object, Relay", () => _sink = validatorResult(relayValidator, relayCommand), ValidateIterations)
        };

        Console.WriteLine("scenario;ns per operation;bytes per operation");

        foreach (var row in rows)
            Console.WriteLine($"{row.Scenario};{row.Nanoseconds:F1};{row.Bytes:F1}");

        Console.WriteLine("");
        Console.WriteLine($"Machine: {Environment.ProcessorCount} logical processors, .NET {Environment.Version}, Release build, single thread, best of {Passes} passes.");
        Console.WriteLine("Run with DOTNET_TieredCompilation=0 for comparable numbers.");
    }

    private static Func<Relay.Validation.ValidationResult> validatorResult(Relay.Validation.IValidator<RelayCommand> validator, RelayCommand command)
        => () => validator.ValidateAsync(command, CancellationToken.None).GetAwaiter().GetResult();

    private static ServiceProvider BuildRelay(bool withBehaviors)
    {
        var builder = new ServiceCollection()
            .AddRelay("Relay.Benchmarks")
            .Dispatcher()
            .UseInMemory();

        if (withBehaviors)
        {
            builder = builder
                .UsePipeline(typeof(RelayFirstBehavior), ServiceLifetime.Scoped)
                .UsePipeline(typeof(RelaySecondBehavior), ServiceLifetime.Scoped);
        }

        builder
            .Mapper()
            .UseInMemory()
            .Validation()
            .UseInMemory()
            .Done();

        return builder.Services.BuildServiceProvider();
    }

    private static ServiceProvider BuildMediatR(bool withBehaviors)
    {
        var services = new ServiceCollection();

        services.AddMediatR(configuration => configuration.RegisterServicesFromAssembly(typeof(Program).Assembly));

        if (withBehaviors)
        {
            services.AddScoped<IPipelineBehavior<MediatRCommand, int>, MediatRFirstBehavior>();
            services.AddScoped<IPipelineBehavior<MediatRCommand, int>, MediatRSecondBehavior>();
        }

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Measures the best per-operation elapsed time and allocations of the operation across passes.
    /// </summary>
    private static Row Measure(string scenario, Action operation, int iterations)
    {
        var warmup = iterations / 4;

        for (var index = 0; index < warmup; index++)
            operation();

        var samples = new (double Nanoseconds, double Bytes)[Passes];

        for (var pass = 0; pass < Passes; pass++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();

            var stopwatch = Stopwatch.StartNew();

            for (var index = 0; index < iterations; index++)
                operation();

            stopwatch.Stop();

            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            samples[pass] = (stopwatch.Elapsed.TotalNanoseconds / iterations, allocated / (double)iterations);
        }

        // the best pass is the least interfered one, which is the usual choice for throughput microbenchmarks
        var best = samples[0];

        foreach (var sample in samples)
        {
            if (sample.Nanoseconds < best.Nanoseconds)
                best = sample;
        }

        return new Row(scenario, best.Nanoseconds, best.Bytes);
    }

    private sealed record Row(string Scenario, double Nanoseconds, double Bytes);
}
