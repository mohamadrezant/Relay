# Relay

A lightweight and extensible application infrastructure library for .NET.

**Relay** provides a set of reusable abstractions and infrastructure adapters for building applications around:

* CQRS
* Command and Query dispatching
* Notifications
* Application / Domain Events
* Pipeline Behaviors
* Outbox
* Object Mapping
* Expression-based Projection
* Validation
* Authorization
* Dependency Injection
* Assembly-based registration

Relay is designed around a simple idea:

> **Define the abstraction once, then plug in the implementation you need.**

---

# Table of Contents

* [Overview](#overview)
* [Features](#features)
* [Architecture](#architecture)
* [Project Structure](#project-structure)
* [Getting Started](#getting-started)
* [Relay Builder](#relay-builder)
* [Feature Builder Flow](#feature-builder-flow)
* [Assembly Discovery](#assembly-discovery)
* [Dispatcher](#dispatcher)

  * [Commands](#commands)
  * [Queries](#queries)
  * [Notifications](#notifications)
  * [Events](#events)
  * [Invocation Modes](#invocation-modes)
  * [Pipeline Behaviors](#pipeline-behaviors)
  * [Pipeline Execution](#pipeline-execution)
  * [Pipeline Ordering](#pipeline-ordering)
  * [Outbox](#outbox)
  * [Outbox Store](#outbox-store)
  * [OutboxContext](#outboxcontext)
* [Mapper](#mapper)

  * [Mapping Profiles](#mapping-profiles)
  * [Object Mapping](#object-mapping)
  * [Collection Mapping](#collection-mapping)
  * [Reflection-Based Mapper](#reflection-based-mapper)
  * [Collection Mapping with Reflection](#collection-mapping-with-reflection)
  * [IQueryable Projection](#iqueryable-projection)
* [Validation](#validation)

  * [Validation Resolver](#validation-resolver)
  * [Validators](#validators)
  * [ValidationResult](#validationresult)
  * [ThrowOnFailure](#throwonfailure)
  * [ValidationException](#validationexception)
  * [Validation Extensions](#validation-extensions)
* [Authorization](#authorization)

  * [Authorization Resolver](#authorization-resolver)
  * [Authorizers](#authorizers)
  * [AuthorizationResult](#authorizationresult)
  * [AccessDeniedException](#accessdeniedexception)
  * [Authorization Pipeline Behavior](#authorization-pipeline-behavior)
* [Pagination](#pagination)

  * [Keyset Pagination](#keyset-pagination)
* [Dependency Injection](#dependency-injection)

  * [Dispatcher Registration](#dispatcher-registration)
  * [Mapper Registration](#mapper-registration)
  * [Validation Registration](#validation-registration)
  * [Authorization Registration](#authorization-registration)
* [In-Memory Adapters](#in-memory-adapters)

  * [Dispatcher In-Memory Adapter](#dispatcher-in-memory-adapter)
  * [Handler Assembly Scanning](#handler-assembly-scanning)
  * [Source-Generated Registrations](#source-generated-registrations)
  * [Source Generator Cost](#source-generator-cost)
  * [Mapper In-Memory Adapter](#mapper-in-memory-adapter)
  * [Validation In-Memory Adapter](#validation-in-memory-adapter)
  * [Authorization In-Memory Adapter](#authorization-in-memory-adapter)
  * [Typical Configuration](#typical-configuration)
* [Extending Relay](#extending-relay)

  * [Custom Dispatcher](#custom-dispatcher)
  * [Custom Outbox](#custom-outbox)
  * [Custom Mapper](#custom-mapper)
  * [Custom Validation](#custom-validation)
  * [Custom Authorization](#custom-authorization)
* [Error Handling](#error-handling)
* [CQRS Model](#cqrs-model)
* [Design Principles](#design-principles)
* [Comparison](#comparison)
* [Package Structure](#package-structure)
* [Current Status](#current-status)
* [Roadmap](#roadmap)
* [Important Implementation Notes](#important-implementation-notes)
* [Example Application Structure](#example-application-structure)
* [License](#license)
* [Summary](#summary)

---

# Overview

Relay is an application infrastructure library for .NET applications that need reusable abstractions around common application-layer concerns.

Instead of coupling application code directly to a specific implementation, Relay separates:

```text
Application
     │
     ▼
Relay Abstraction
     │
     ▼
Adapter
     │
     ▼
Infrastructure
```

For example, the application depends on:

```csharp
IDispatcher
```

while the current implementation can use:

```text
InMemoryDispatcherAdapter
```

The same approach is used for mapping, validation and authorization.

---

# Features

## Dispatcher Feature

Relay Dispatcher supports:

* Commands
* Queries
* Notifications
* Events
* Sequential invocation
* Parallel invocation
* Outbox invocation
* Pipeline behaviors
* Handler discovery
* Dependency Injection-based handler resolution

## Mapper Feature

Relay Mapper supports:

* Generic mapping
* Reflection-based mapping
* Mapping profiles
* Collection mapping, compiled once per profile and type pair
* `IQueryable` projection
* Expression-based mapping

## Validation Feature

Relay Validation supports:

* Generic validators
* Validation resolver
* Validation results
* Property-level errors
* Validation exceptions
* Common `NotNull` and `NotFound` helpers

## Authorization Feature

Relay Authorization supports:

* Request authorizers
* Authorization resolver
* Authorization results
* Operation-level errors
* Access denied exceptions
* `ThrowOnFailure` helper

## Infrastructure

Relay provides:

* Feature builders
* Assembly discovery
* Microsoft DI integration
* In-memory adapters
* Source-generated registrations (compile-time, AOT friendly)

---

# Architecture

Relay is divided into independent features.

```text
                                        Relay
                                          │
          ┌────────────────────┬──────────┼─────────┬────────────────────┐
          │                    │                    │                    │
          ▼                    ▼                    ▼                    ▼
     Dispatcher             Mapper             Validation          Authorization
          │                    │                    │                    │
          ▼                    ▼                    ▼                    ▼
       Adapter              Adapter              Adapter              Adapter
          │                    │                    │                    │
          └────────────────────┴──────────┼─────────┴────────────────────┘
                                          │
                                          ▼
                                  Application / DI
```

Each feature exposes its own abstractions and builder.

This allows the features to evolve independently.

---

# Project Structure

The current solution contains:

```text
Relay
│
├── src/
│
├── Relay.DependencyInjection
├── Relay.FeatureBuilder.Abstractions
├── Relay.SourceGenerator
│
├── Authorization/
│   ├── Relay.Authorization
│   └── Relay.Authorization.Adapters.InMemory
│
├── Dispatcher/
│   ├── Relay.Dispatcher
│   └── Relay.Dispatcher.Adapters.InMemory
│
├── Mapper/
│   ├── Relay.Mapper
│   └── Relay.Mapper.Adapters.InMemory
│
└── Validation/
    ├── Relay.Validation
    └── Relay.Validation.Adapters.InMemory
```

More explicitly:

```text
src/
│
├── Relay.DependencyInjection/
│
├── Relay.FeatureBuilder.Abstractions/
│
├── Relay.SourceGenerator/
│
├── Authorization/
│   ├── Relay.Authorization/
│   └── Relay.Authorization.Adapters.InMemory/
│
├── Dispatcher/
│   ├── Relay.Dispatcher/
│   └── Relay.Dispatcher.Adapters.InMemory/
│
├── Mapper/
│   ├── Relay.Mapper/
│   └── Relay.Mapper.Adapters.InMemory/
│
└── Validation/
    ├── Relay.Validation/
    └── Relay.Validation.Adapters.InMemory/
```

`Authorization/`, `Dispatcher/`, `Mapper/` and `Validation/` are solution folders in `Relay.slnx`. On disk every project is located directly under `src/`.

All current projects target:

```text
.NET 10
.NET 11
```

The `Relay.SourceGenerator` analyzer targets `netstandard2.0`, as Roslyn analyzers must. It is built by the solution and shipped inside the `Relay.DependencyInjection` package.

---

# Getting Started

## Installation

For most applications, install the main `Relay.DependencyInjection` package. It provides the `AddRelay(...)` entry point and automatically brings in the default in-memory implementations of Dispatcher, Mapper, Validation, and Authorization through transitive dependencies.

```bash
dotnet add package Relay.DependencyInjection
```

You do not need to install the other Relay packages separately when using the main package.

If you prefer to use individual Relay components without the main dependency injection package, install only the packages you need:

| Package                                 | Purpose                                           |
| --------------------------------------- | ------------------------------------------------- |
| `Relay.Dispatcher`                      | Dispatcher abstractions and core functionality    |
| `Relay.Dispatcher.Adapters.InMemory`    | In-memory Dispatcher implementation               |
| `Relay.Mapper`                          | Mapper abstractions and core functionality        |
| `Relay.Mapper.Adapters.InMemory`        | In-memory Mapper implementation                   |
| `Relay.Validation`                      | Validation abstractions and core functionality    |
| `Relay.Validation.Adapters.InMemory`    | In-memory Validation implementation               |
| `Relay.Authorization`                   | Authorization abstractions and core functionality |
| `Relay.Authorization.Adapters.InMemory` | In-memory Authorization implementation            |
| `Relay.FeatureBuilder.Abstractions`     | Shared feature-builder abstractions               |

## Usage

Relay integrates with `IServiceCollection`.

The root entry point is:

```csharp
services.AddRelay(...)
```

For example:

```csharp
builder.Services
    .AddRelay("MyApplication");
```

The argument specifies assembly name fragments used by Relay for assembly discovery.

Features can then be configured from the returned builder.

See [Typical Configuration](#typical-configuration) for a complete example.

---

# Relay Builder

The central abstraction is:

```csharp
RelayFeatureBuilder
```

It contains:

```csharp
public IServiceCollection Services { get; }

public IReadOnlyList<Assembly> Assemblies { get; }
```

The builder also provides:

```csharp
public IServiceCollection Done()
    => Services;
```

This allows returning to the underlying `IServiceCollection` after configuring Relay.

For example:

```csharp
var services = new ServiceCollection();

var serviceCollection = services
    .AddRelay("MyApplication")
    .Done();
```

Feature builders inherit from `RelayFeatureBuilder`.

Current feature builders include:

```text
DispatcherRelayFeatureBuilder
MapperRelayFeatureBuilder
ValidationRelayFeatureBuilder
AuthorizationRelayFeatureBuilder
```

---

# Feature Builder Flow

The Relay builder follows this model:

```text
IServiceCollection
       │
       ▼
   AddRelay()
       │
       ▼
 RelayBuilder
       │
       ├──────────────►  Dispatcher()
       │
       ├──────────────►  Mapper()
       │
       ├──────────────►  Validation()
       │
       └──────────────►  Authorization()
```

Each feature returns its own builder so that feature-specific configuration can be added.

Every feature builder shares the same `IServiceCollection` and the same discovered assemblies, so the features can be chained in any order:

```csharp
services
    .AddRelay("MyApplication")
    .Dispatcher()
    .UseInMemory()
    .Mapper()
    .UseInMemory()
    .Validation()
    .UseInMemory()
    .Authorization()
    .UseInMemory()
    .Done();
```

---

# Assembly Discovery

Relay uses:

```csharp
DependencyContext.Default.RuntimeLibraries
```

to discover runtime libraries.

The assemblies are selected using the values passed to:

```csharp
AddRelay(params string[] assemblyNameFragments)
```

For example:

```csharp
services.AddRelay(
    "MyCompany.Application",
    "MyCompany.Domain");
```

Relay searches the runtime libraries and loads matching assemblies.

The currently used matching strategy is case-insensitive `Contains`.

The discovered assemblies are stored in:

```csharp
IReadOnlyList<Assembly>
```

and shared between the feature builders.

This allows Dispatcher, Mapper, Validation and Authorization to scan the same application assemblies.

---

# Dispatcher

The Dispatcher is responsible for dispatching application messages to their handlers.

The main abstraction is:

```csharp
public interface IDispatcher
{
    Task<TResult> SendQueryAsync<TQuery, TResult>(
        TQuery query,
        CancellationToken cancellationToken)
        where TQuery : IQuery<TResult>
        where TResult : notnull;

    Task<TResponse> SendCommandAsync<TCommand, TResponse>(
        TCommand command,
        CancellationToken cancellationToken)
        where TCommand : ICommand<TResponse>
        where TResponse : notnull;

    Task PublishNotificationAsync<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken)
        where TNotification : INotification;

    Task RaiseEventAsync<TEvent>(
        TEvent raisedEvent,
        CancellationToken cancellationToken)
        where TEvent : class;
}
```

The Dispatcher supports four types of messages:

```text
Command
Query
Notification
Event
```

---

# Commands

A command represents an operation that produces a response and normally changes application state.

Define a command:

```csharp
public sealed record CreateOrderCommand(
    Guid CustomerId,
    decimal Amount)
    : ICommand<Guid>;
```

Create its handler:

```csharp
public sealed class CreateOrderCommandHandler
    : ICommandHandler<CreateOrderCommand, Guid>
{
    public Task<Guid> InvokeAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        var orderId = Guid.CreateVersion7();

        // Application logic

        return Task.FromResult(orderId);
    }
}
```

Dispatch it:

```csharp
var orderId =
    await dispatcher.SendCommandAsync<
        CreateOrderCommand,
        Guid>(
            new CreateOrderCommand(
                customerId,
                100),
            cancellationToken);
```

A command has a single handler.

---

# Queries

Queries represent read operations.

Define a query:

```csharp
public sealed record GetOrderQuery(
    Guid OrderId)
    : IQuery<OrderDto>;
```

Create its handler:

```csharp
public sealed class GetOrderQueryHandler
    : IQueryHandler<GetOrderQuery, OrderDto>
{
    public async Task<OrderDto> InvokeAsync(
        GetOrderQuery query,
        CancellationToken cancellationToken)
    {
        // Query data

        return ...;
    }
}
```

Dispatch it:

```csharp
var order =
    await dispatcher.SendQueryAsync<
        GetOrderQuery,
        OrderDto>(
            new GetOrderQuery(orderId),
            cancellationToken);
```

Like commands, a query resolves a single handler.

---

# Notifications

Notifications represent messages that can have multiple handlers.

Define a notification:

```csharp
public sealed record OrderCreatedNotification(
    Guid OrderId)
    : INotification;
```

Create handlers:

```csharp
public sealed class SendOrderNotificationHandler
    : INotificationHandler<OrderCreatedNotification>
{
    public InvocationMode InvocationMode
        => InvocationMode.Sequential;

    public Task InvokeAsync(
        OrderCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        // Handle notification

        return Task.CompletedTask;
    }
}
```

Another handler can independently subscribe:

```csharp
public sealed class UpdateStatisticsHandler
    : INotificationHandler<OrderCreatedNotification>
{
    public InvocationMode InvocationMode
        => InvocationMode.Sequential;

    public Task InvokeAsync(
        OrderCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        // Update statistics

        return Task.CompletedTask;
    }
}
```

Publish the notification:

```csharp
await dispatcher.PublishNotificationAsync(
    new OrderCreatedNotification(orderId),
    cancellationToken);
```

All registered notification handlers are discovered and invoked according to their `InvocationMode`.

---

# Events

Relay provides a separate abstraction for events:

```csharp
IEventListener<TEvent>
```

Example:

```csharp
public sealed record OrderCompletedEvent(
    Guid OrderId);
```

Listener:

```csharp
public sealed class OrderCompletedListener
    : IEventListener<OrderCompletedEvent>
{
    public InvocationMode InvocationMode
        => InvocationMode.Sequential;

    public Task InvokeAsync(
        OrderCompletedEvent raisedEvent,
        CancellationToken cancellationToken)
    {
        // Handle event

        return Task.CompletedTask;
    }
}
```

Raise the event:

```csharp
await dispatcher.RaiseEventAsync(
    new OrderCompletedEvent(orderId),
    cancellationToken);
```

Events support:

* Sequential invocation
* Parallel invocation
* Outbox invocation

---

# Invocation Modes

Relay defines:

```csharp
public enum InvocationMode
{
    Sequential = 0,
    Parallel = 1,
    OutBox = 2
}
```

Handlers that support invocation modes implement:

```csharp
IParallelHandler
```

which exposes:

```csharp
InvocationMode InvocationMode { get; }
```

---

## Sequential

Sequential handlers execute one after another.

```text
Handler A
    │
    ▼
Handler B
    │
    ▼
Handler C
```

Use this when the operations should execute sequentially.

Example:

```csharp
public sealed class MyNotificationHandler
    : INotificationHandler<MyNotification>
{
    public InvocationMode InvocationMode
        => InvocationMode.Sequential;

    public Task InvokeAsync(
        MyNotification notification,
        CancellationToken cancellationToken)
    {
        // ...

        return Task.CompletedTask;
    }
}
```

---

# Parallel

Parallel handlers are invoked concurrently.

```text
             ┌── Handler A
             │
Notification ├── Handler B
             │
             └── Handler C
```

Example:

```csharp
public sealed class MyNotificationHandler
    : INotificationHandler<MyNotification>
{
    public InvocationMode InvocationMode
        => InvocationMode.Parallel;

    public Task InvokeAsync(
        MyNotification notification,
        CancellationToken cancellationToken)
    {
        // ...

        return Task.CompletedTask;
    }
}
```

Parallel invocation should only be used when the handlers can safely execute concurrently.

In particular, shared non-thread-safe resources such as the same `DbContext` instance should not be accessed concurrently.

---

# OutBox

The third invocation mode is:

```csharp
InvocationMode.OutBox
```

An OutBox handler causes the payload to be persisted through an `IOutboxStore`.

The Dispatcher creates:

```csharp
OutboxContext
```

and sends it to:

```csharp
IOutboxStore.PushAsync(...)
```

This allows the actual processing to be performed asynchronously by an external worker or infrastructure implementation.

---

# Outbox Store

The abstraction is:

```csharp
public interface IOutboxStore
{
    Task PushAsync(
        OutboxContext context,
        CancellationToken cancellationToken);

    Task<OutboxContext> PopAsync(
        CancellationToken cancellationToken);
}
```

The storage technology is deliberately not specified.

An implementation can store the message in:

* SQL Server
* PostgreSQL
* another relational database
* NoSQL
* another durable storage mechanism

Relay only defines the contract.

---

# OutboxContext

The current Outbox context contains:

```csharp
public record OutboxContext
{
    public Guid Id { get; }

    public DateTime CreatedAtUtc { get; private set; }

    public object Event { get; private set; }

    public INotification Notification { get; private set; }

    public DateTime? ProcessedAtUtc { get; private set; }
}
```

It can be created using:

```csharp
var context = OutboxContext.Create(payload);
```

The ID is generated using:

```csharp
Guid.CreateVersion7()
```

The payload is stored as either:

```text
Notification
```

or:

```text
Event
```

depending on the payload type.

---

# Pipeline Behaviors

Relay supports pipeline behaviors for cross-cutting concerns.

There are two pipeline contracts.

For operations without a response:

```csharp
public interface IPipelineBehavior<in TRequest>
    where TRequest : notnull
{
    int Order { get; }

    Task Handle(
        TRequest request,
        Func<CancellationToken, Task> next,
        IHandler handler,
        CancellationToken cancellationToken);
}
```

For operations with a response:

```csharp
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
    where TResponse : notnull
{
    int Order { get; }

    Task<TResponse> Handle(
        TRequest request,
        Func<CancellationToken, Task<TResponse>> next,
        IHandler handler,
        CancellationToken cancellationToken);
}
```

---

# Pipeline Execution

Pipeline behaviors wrap the actual handler.

Conceptually:

```text
Request
   │
   ▼
Behavior
   │
   ▼
Behavior
   │
   ▼
Behavior
   │
   ▼
Handler
```

A behavior can execute logic before and after the next component:

```csharp
public sealed class LoggingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : notnull
{
    public int Order => 100;

    public async Task<TResponse> Handle(
        TRequest request,
        Func<CancellationToken, Task<TResponse>> next,
        IHandler handler,
        CancellationToken cancellationToken)
    {
        // Before

        var response = await next(cancellationToken);

        // After

        return response;
    }
}
```

Typical use cases include:

* Logging
* Validation
* Authorization
* Transactions
* Metrics
* Error handling
* Performance measurement

Relay provides a dedicated [Authorization](#authorization) feature for authorizing requests. It can be plugged into the pipeline; see [Authorization Pipeline Behavior](#authorization-pipeline-behavior).

---

# Pipeline Ordering

Each pipeline behavior defines:

```csharp
int Order
```

Relay orders the behaviors before constructing the pipeline.

The in-memory Dispatcher adapter resolves and sorts the behaviors once per request type:

```csharp
.OrderBy(b => b.Order)
```

and then composes the pipeline from the highest `Order` down to the lowest, so the lowest `Order` ends up outermost.

Therefore, the effective nesting should be considered when assigning `Order`.

For example:

```text
Order 300
Order 200
Order 100
Handler
```

becomes a nested execution pipeline.

The behaviors are wrapped in descending `Order`, so the behavior with the lowest `Order` is the outermost one. It runs first before the handler and last after it:

```text
Order 100   before
Order 200   before
Order 300   before
Handler
Order 300   after
Order 200   after
Order 100   after
```

The same call order as a diagram:

```mermaid
flowchart TB
    Send["SendCommandAsync / SendQueryAsync / PublishNotificationAsync"] --> B100["Order 100 · before"]
    B100 --> B200["Order 200 · before"]
    B200 --> B300["Order 300 · before"]
    B300 --> H["Handler.InvokeAsync"]
    H --> A300["Order 300 · after"]
    A300 --> A200["Order 200 · after"]
    A200 --> A100["Order 100 · after"]
    A100 --> Done["Response / completion"]
```

Registration order is the reverse of call order: behaviors are sorted ascending by `Order` and composed from the highest `Order` down, so the first registered behavior (`Order 100`) wraps last and therefore runs first.

Applications should define a consistent ordering convention for their behaviors.

---

# Mapper

Relay Mapper provides two mapping abstractions:

```csharp
IMapper<TSource, TDestination>
```

and:

```csharp
IMapper
```

The generic mapper is useful when the source and destination types are known at compile time.

The reflection-based mapper is useful when the types are determined at runtime.

---

# Generic Mapper

The generic mapper contract is:

```csharp
public interface IMapper<TSource, TDestination>
    where TSource : class
    where TDestination : class
{
    TDestination Map(TSource source);

    IEnumerable<TDestination> Map(
        IEnumerable<TSource> sources);

    IQueryable<TDestination> ProjectTo(
        IQueryable<TSource> query);
}
```

---

# Mapping Profiles

Mapping rules are represented by:

```csharp
IMappingProfile<TSource, TDestination>
```

Example:

```csharp
public sealed class OrderMappingProfile
    : IMappingProfile<Order, OrderDto>
{
    public Expression<Func<Order, OrderDto>>
        CreateProfile()
    {
        return order => new OrderDto
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            Amount = order.Amount
        };
    }
}
```

The important part is that the mapping is an expression:

```csharp
Expression<Func<TSource, TDestination>>
```

rather than only a delegate.

This allows the same mapping definition to be used for LINQ projection.

---

# Object Mapping

With a generic mapper:

```csharp
var dto = mapper.Map(order);
```

The mapper:

1. Resolves the mapping profile.
2. Creates the mapping expression.
3. Compiles the expression once per mapping profile instance and caches the compiled delegate.
4. Executes it against the source.

---

# Collection Mapping

Collections can also be mapped:

```csharp
IEnumerable<OrderDto> dtos =
    mapper.Map(orders);
```

The generic mapper maps each source item using the same mapping profile.

---

# Reflection-Based Mapper

Relay also contains:

```csharp
ReflectionBasedMapper
```

which implements:

```csharp
IMapper
```

It can determine source and destination types at runtime.

For example:

```csharp
IMapper mapper = ...;

var dto =
    mapper.Map<OrderDto>(order);
```

The reflection-based mapper resolves the corresponding:

```text
IMappingProfile<Order, OrderDto>
```

and executes its expression.

The mapping expression is compiled once per source and destination pair and cached; the compiled delegate is reused for subsequent mappings.

---

# Collection Mapping with Reflection

The reflection-based mapper supports common collection targets including:

```text
IEnumerable<T>
ICollection<T>
IReadOnlyCollection<T>
IReadOnlyList<T>
List<T>
HashSet<T>
T[]
```

For example:

```csharp
var orders =
    mapper.Map<List<OrderDto>>(sourceOrders);
```

The mapper determines:

```text
Source element type
        +
Destination element type
        │
        ▼
Mapping Profile
        │
        ▼
Mapped Collection
```

---

# IQueryable Projection

Relay's expression-based profiles also support projection.

Example:

```csharp
var query =
    dbContext.Orders
        .Where(x => x.CustomerId == customerId)
        .ProjectTo<Order, OrderDto>(mapper);
```

The extension method:

```csharp
ProjectTo(...)
```

uses the mapping expression inside `Queryable.Select`.

Conceptually:

```text
IQueryable<Order>
       │
       ▼
Mapping Expression
       │
       ▼
Queryable<OrderDto>
```

This allows LINQ providers such as Entity Framework Core to translate the projection.

---

# Validation

Relay provides a lightweight validation abstraction.

The validator contract is:

```csharp
public interface IValidator<TCommand>
    where TCommand : notnull
{
    Task<ValidationResult> ValidateAsync(
        TCommand command,
        CancellationToken cancellationToken);
}
```

A validator can therefore be implemented without coupling Relay to a specific validation framework.

---

# Validation Resolver

Relay resolves validators through:

```csharp
IValidationResolver
```

The contract is:

```csharp
public interface IValidationResolver
{
    IValidator<TCommand> Resolve<TCommand>(
        TCommand command)
        where TCommand : notnull;
}
```

The current in-memory adapter resolves validators through `IServiceProvider`.

---

# Validators

Example:

```csharp
public sealed class CreateOrderValidator
    : IValidator<CreateOrderCommand>
{
    public Task<ValidationResult> ValidateAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        if (command.CustomerId == Guid.Empty)
            return Task.FromResult(
                ValidationResult.NotNull(
                    nameof(command.CustomerId)));

        return Task.FromResult(
            ValidationResult.Success());
    }
}
```

---

# ValidationResult

The result is represented by:

```csharp
ValidationResult
```

A successful result:

```csharp
var result = ValidationResult.Success();
```

A required property:

```csharp
var result =
    ValidationResult.NotNull(
        nameof(command.CustomerId));
```

A not-found result:

```csharp
var result =
    ValidationResult.NotFound(
        nameof(command.CustomerId));
```

The result exposes:

```csharp
bool IsFailure
bool IsValid
string PropertyName
string[] Errors
ValidationException Exception
```

---

# ThrowOnFailure

Validation results can be converted into exceptions:

```csharp
result.ThrowOnFailure();
```

If the result is valid, nothing happens.

If validation failed, the associated `ValidationException` is thrown.

---

# ValidationException

Relay defines:

```csharp
ValidationException
```

which stores property-level errors in its `Data` collection.

For example, a validation error can contain:

```text
CustomerId
    └── Is Required.
```

The exception also supports common factory methods:

```csharp
ValidationException.NotNull(...)
```

and:

```csharp
ValidationException.NotFound(...)
```

---

# Validation Extensions

Relay provides an extension for property-based `NotFound` validation.

Example:

```csharp
var result =
    entity.NotFound(x => x.Id);
```

The property name is extracted from the expression.

For example:

```csharp
x => x.Id
```

produces:

```text
Id
```

---

# Authorization

Relay provides a lightweight authorization abstraction.

The authorizer contract is:

```csharp
public interface IAuthorizer<TRequest>
    where TRequest : notnull
{
    Task<AuthorizationResult> AuthorizeAsync(
        TRequest request,
        CancellationToken cancellationToken);
}
```

An authorizer contains the authorization logic for a single request type, such as a command or a query.

It can therefore be implemented without coupling Relay to a specific authorization framework.

The Authorization types live in:

```text
Relay.Authorization                     IAuthorizer<TRequest>
                                        AuthorizationResult
Relay.Authorization.Contracts           IAuthorizationResolver
Relay.Authorization.Exceptions          AccessDeniedException
```

`Authorization()` and `UseInMemory()` are provided by `Relay.DependencyInjection`.

Relay does not invoke authorizers automatically.

The Dispatcher has no dependency on the Authorization feature, so the application decides where authorization runs:

* Inside a handler
* Inside an endpoint
* Inside a pipeline behavior

---

# Authorization Resolver

Relay resolves authorizers through:

```csharp
IAuthorizationResolver
```

The contract is:

```csharp
public interface IAuthorizationResolver
{
    IAuthorizer<TRequest> Resolve<TRequest>(
        TRequest request)
        where TRequest : notnull;
}
```

The current in-memory adapter resolves authorizers through `IServiceProvider`.

The request instance is only used to infer the generic request type.

---

# Authorizers

Example:

```csharp
public sealed class CreateOrderAuthorizer
    : IAuthorizer<CreateOrderCommand>
{
    private readonly IAccessChecker _accessChecker;

    public CreateOrderAuthorizer(
        IAccessChecker accessChecker)
    {
        _accessChecker = accessChecker;
    }

    public async Task<AuthorizationResult> AuthorizeAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        var hasAccess = await _accessChecker
            .CanCreateOrderAsync(
                command.CustomerId,
                cancellationToken);

        if (!hasAccess)
        {
            return AuthorizationResult.Failed(
                nameof(CreateOrderCommand),
                "You can only create orders for your own customer account.");
        }

        return AuthorizationResult.Success();
    }
}
```

`IAccessChecker` stands for any application service that knows about the current user, roles or permissions.

Authorizers are registered as:

```csharp
ServiceLifetime.Scoped
```

so they can depend on scoped services.

An authorizer can be resolved wherever it is needed, for example inside a handler:

```csharp
public sealed class CreateOrderCommandHandler
    : ICommandHandler<CreateOrderCommand, Guid>
{
    private readonly IAuthorizationResolver _authorizationResolver;

    public CreateOrderCommandHandler(
        IAuthorizationResolver authorizationResolver)
    {
        _authorizationResolver = authorizationResolver;
    }

    public async Task<Guid> InvokeAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken)
    {
        var authorizer = _authorizationResolver.Resolve(command);

        var authorizationResult = await authorizer.AuthorizeAsync(
            command,
            cancellationToken);

        authorizationResult.ThrowOnFailure();

        // Application logic

        return Guid.CreateVersion7();
    }
}
```

---

# AuthorizationResult

The result is represented by:

```csharp
AuthorizationResult
```

A successful result:

```csharp
var result = AuthorizationResult.Success();
```

A failed result:

```csharp
var result = AuthorizationResult.Failed(
    nameof(CreateOrderCommand),
    "You can only create orders for your own customer account.");
```

The operation name is required.

The error is optional. When it is `null` or empty, `AccessDeniedException.DefaultMessage` is used instead.

The result exposes:

```csharp
bool HasAccess
string OperationName
AccessDeniedException Exception
```

`Exception` is `null` when access is granted.

Authorization results can be converted into exceptions:

```csharp
result.ThrowOnFailure();
```

If access is granted, nothing happens.

If access is denied, the associated `AccessDeniedException` is thrown.

---

# AccessDeniedException

Relay defines:

```csharp
AccessDeniedException
```

which is thrown when access to a requested operation is denied.

The exception message is:

```text
Access to the requested operation was denied.
```

The operation-specific error is stored in the exception's `Data` collection.

For example:

```text
CreateOrderCommand
    └── You can only create orders for your own customer account.
```

When no reason is provided, the default error is used:

```text
You do not have access to this resource.
```

The exception also exposes:

```csharp
int Code
```

which is the HTTP status code associated with the failure:

```text
403 Forbidden
```

It can be used by the presentation layer to map the failure to an HTTP response.

---

# Authorization Pipeline Behavior

Authorization is a cross-cutting concern, so it fits naturally into the pipeline.

A pipeline behavior can authorize a request before its handler is invoked:

```csharp
public sealed class AuthorizationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : notnull
{
    private readonly IAuthorizationResolver _authorizationResolver;

    public AuthorizationBehavior(
        IAuthorizationResolver authorizationResolver)
    {
        _authorizationResolver = authorizationResolver;
    }

    public int Order => 200;

    public async Task<TResponse> Handle(
        TRequest request,
        Func<CancellationToken, Task<TResponse>> next,
        IHandler handler,
        CancellationToken cancellationToken)
    {
        var authorizer = _authorizationResolver.Resolve(request);

        var authorizationResult = await authorizer.AuthorizeAsync(
            request,
            cancellationToken);

        authorizationResult.ThrowOnFailure();

        return await next(cancellationToken);
    }
}
```

The behavior is registered through `UsePipeline(...)` and depends on `IAuthorizationResolver`, so the Authorization feature must be configured as well:

```csharp
services
    .AddRelay("MyApplication")
    .Dispatcher()
    .UseInMemory()
    .UsePipeline(
        typeof(AuthorizationBehavior<,>),
        ServiceLifetime.Scoped)
    .Authorization()
    .UseInMemory()
    .Done();
```

Choose `Order` relative to the other behaviors; see [Pipeline Ordering](#pipeline-ordering).

Two details should be considered with the in-memory resolver:

* It throws an `InvalidOperationException` when no authorizer is registered for the request type, so every dispatched request needs an authorizer. Requests without an authorizer need a custom `IAuthorizationResolver`; see [Custom Authorization](#custom-authorization).
* `IPipelineBehavior<TRequest, TResponse>` applies to commands and queries. Notifications and events use `IPipelineBehavior<TRequest>`.

---

# Pagination

Relay Dispatcher contracts include reusable pagination types.

Offset pagination:

```csharp
public record PagedQuery<TResult>
    : IQuery<PagedQueryResult<TResult>>
    where TResult : class
{
    public int PageSize { get; set; }

    public int CurrentPage { get; set; }
}
```

`CurrentPage` is documented as starting from `1`.

The result is:

```csharp
public record PagedQueryResult<TResult>
    where TResult : class
{
    public IEnumerable<TResult> Results { get; set; }

    public int TotalCount { get; set; }
}
```

---

# Keyset Pagination

Relay also provides:

```csharp
KeysetPagedQuery<TKey, TResult>
```

Example:

```csharp
public record KeysetPagedQuery<TKey, TResult>
    : IQuery<PagedQueryResult<TResult>>
    where TKey : IComparable<TKey>
    where TResult : class
{
    public int PageSize { get; set; }

    public TKey LastSeenKey { get; set; }
}
```

This is intended for keyset/cursor-style pagination.

Example conceptual query:

```sql
WHERE Id > @LastSeenId
ORDER BY Id
```

instead of relying on large offsets.

---

# Dependency Injection

Relay uses:

```csharp
Microsoft.Extensions.DependencyInjection
```

and exposes feature-specific registration methods.

The root registration is:

```csharp
services.AddRelay(...)
```

The current feature methods are:

```csharp
.Dispatcher()
.Mapper()
.Validation()
.Authorization()
```

---

# Dispatcher Registration

The Dispatcher builder provides:

```csharp
Use<T>(ServiceLifetime lifetime)
```

for registering an `IDispatcher`.

It also provides:

```csharp
UsePipeline(...)
```

and:

```csharp
UseOutbox<T>(...)
```

Example:

```csharp
services
    .AddRelay("MyApplication")
    .Dispatcher()
    .UseOutbox<MyOutboxStore>(
        ServiceLifetime.Scoped);
```

---

# Mapper Registration

The Mapper builder supports two implementations:

```text
Generic-based Mapper
Reflection-based Mapper
```

They are configured using:

```csharp
Use(
    (Type Type, ServiceLifetime Lifetime) genericBasedMapper,
    (Type Type, ServiceLifetime Lifetime) reflectionBasedMapper)
```

The builder verifies that the supplied types implement the expected mapper abstractions before registering them.

---

# Validation Registration

The Validation builder provides:

```csharp
Use<T>(ServiceLifetime lifetime)
```

where `T` implements:

```csharp
IValidationResolver
```

Example:

```csharp
services
    .AddRelay("MyApplication")
    .Validation()
    .Use<MyValidationResolver>(
        ServiceLifetime.Scoped);
```

---

# Authorization Registration

The Authorization builder provides:

```csharp
Use<T>(ServiceLifetime lifetime)
```

where `T` implements:

```csharp
IAuthorizationResolver
```

Example:

```csharp
services
    .AddRelay("MyApplication")
    .Authorization()
    .Use<MyAuthorizationResolver>(
        ServiceLifetime.Scoped);
```

When `Use<T>()` is called after `.Authorization().UseInMemory()`, it takes precedence as the resolved `IAuthorizationResolver`, while the authorizers discovered by `UseInMemory()` stay registered.

---

# In-Memory Adapters

Relay currently provides in-memory adapters for:

```text
Dispatcher
Mapper
Validation
Authorization
```

These adapters use:

```csharp
IServiceProvider
```

for runtime resolution.

---

# Dispatcher In-Memory Adapter

The in-memory Dispatcher adapter:

```text
InMemoryDispatcherAdapter
```

resolves:

```text
ICommandHandler<TCommand,TResponse>
IQueryHandler<TQuery,TResult>
INotificationHandler<TNotification>
IEventListener<TEvent>
IPipelineBehavior<TRequest>
IPipelineBehavior<TRequest,TResponse>
IOutboxStore
```

from the Microsoft DI container.

---

# Handler Assembly Scanning

The in-memory Dispatcher adapter scans the configured assemblies for:

```text
ICommandHandler<,>
IQueryHandler<,>
INotificationHandler<>
IEventListener<>
```

Concrete, non-abstract classes are discovered and registered as:

```csharp
ServiceLifetime.Scoped
```

This means an application normally does not need to register every handler manually.

Assemblies that were built with `Relay.SourceGenerator` are skipped, because their handlers are already registered by the generated code. See [Source-Generated Registrations](#source-generated-registrations).

---

# Source-Generated Registrations

`Relay.SourceGenerator` is a Roslyn source generator. It is shipped inside `Relay.DependencyInjection` as an analyzer (`analyzers/dotnet/cs`), and it runs in every project that references Relay.

At compile time it discovers concrete implementations of:

```text
ICommandHandler<,>
IQueryHandler<,>
INotificationHandler<>
IEventListener<>
IValidator<>
IAuthorizer<>
IMappingProfile<,>
```

and generates their registrations. The generated assembly publishes them from a module initializer, so they are applied when `AddRelay(...)` loads the assembly:

```csharp
var builder = services
    .AddRelay("MyCompany.Application")
    .Dispatcher()
    .UseInMemory();

builder.SourceGeneratedAssemblies.Contains(typeof(OrderCreatedHandler).Assembly); // true
```

The generated registrations use the same lifetimes as runtime discovery: scoped for handlers, validators, and authorizers, singleton for mapping profiles. The adapters then skip generated assemblies and keep scanning only the assemblies that were not built with the generator, so an assembly is never registered twice and generated assemblies never pay for `GetTypes`/`GetInterfaces` scanning.

Because the registrations are generated instructions instead of reflection over type metadata, this path is AOT- and trimming-friendly.

Pipeline behaviors are not generated; register them explicitly with `UsePipeline`.

Limits worth knowing:

* The generated code only sees types of its own compilation. A project that implements Relay contracts must reference `Relay.DependencyInjection` (directly or transitively) to receive the analyzer.
* An assembly that implements Relay contracts without the analyzer keeps using runtime scanning; both paths produce the same registrations.
* Assembly discovery itself still uses `DependencyContext` and `Assembly.Load`.

The packed analyzer is verified from the outside by `benchmarks/Relay.PackageSmokeTest`. That project has no project reference: it restores `Relay.DependencyInjection` at the version from `Directory.Build.props` from `artifacts/packages` into a dedicated folder, cleared before every restore and fails unless the analyzer shipped in the `.nupkg` generated `Relay.Generated.RelayRegistrations` in the consuming assembly, `AddRelay` applied the generated descriptors, and the dispatcher, validator, and mapper resolve through them:

```bash
dotnet pack Relay.slnx -c Release -o artifacts/packages
dotnet run --project benchmarks/Relay.PackageSmokeTest -c Release
```

See [Source Generator Cost](#source-generator-cost) for what the generator costs a build and a startup.

---

# Source Generator Cost

`benchmarks/Relay.SourceGenerator.Cost` measures what the generator adds to a build and to application startup, so the compile-time claim stays checkable. It runs the generator over a synthetic project with 300 Relay types (900 registrations in 15 files), then measures publishing and applying those registrations plus the runtime scan that generated assemblies skip.

Measured on .NET 10.0.10, 16 cores, Release build, over five separate runs; the table shows the last one, and the incremental phase is the best of five runs inside it (`dotnet run --project benchmarks/Relay.SourceGenerator.Cost -c Release`):

| Phase                                       | Elapsed  | Allocated | Notes                                                                  |
| ------------------------------------------- | -------- | --------- | ---------------------------------------------------------------------- |
| Generator cold run (900 registrations)      | 155 ms   | 11.3 MB   | 464 KB generated source                                                |
| Generator incremental run (no changes)      | 0.38 ms  | 7.7 KB    | the first run after the cold run takes 6.2 ms                           |
| Generator run after adding one file        | 118 ms   | 6.1 MB    | 960 registrations                                                      |
| Registration publish (module initializer)   | 49 ns    | 0 B       | per assembly                                                           |
| Descriptor apply (`services.Add`)            | 16 ns    | 21 B      | per registration                                                       |
| `AddRelay` startup (7 descriptors)          | 4.1 µs   | 2.8 KB    | mostly the dependency-context walk, which every `AddRelay` pays           |
| Reflection scan of the same assembly        | 2.0 µs   | 0.7 KB    | the fallback path, not paid by assemblies with generated registrations   |

The generator adds roughly **0.5 ms of build time per Relay type** and **about 50 ns per assembly at startup**; each registration then costs **16 ns** to add, so startup cost does not scale with reflection. The largest single cost is the generated source (about 0.5 KB per registration), which is parsed like any other source file.

The five runs stayed within a few percent of each other: the cold run moved between 145 ms and 155 ms, the incremental run between 0.38 ms and 0.41 ms, the run after an edit between 111 ms and 118 ms, and publishing between 43 ns and 49 ns per assembly, so the verdict does not depend on a lucky run.

The incremental numbers matter most in an IDE: an unchanged compilation regenerates in under a millisecond, so typing does not re-run the semantic analysis of every handler. The harness exits non-zero when the cold run exceeds 1 s for 300 types, the incremental run exceeds 5 ms, the publish exceeds 1 µs per assembly, or `AddRelay` exceeds 500 µs, so a regression in these numbers fails the check.

---

# Mapper In-Memory Adapter

The in-memory Mapper adapter provides:

```text
InMemoryGenericBasedMapperAdapter<TSource, TDestination>
```

and:

```text
InMemoryReflectionBasedMapperAdapter
```

Mapping profiles are discovered from the configured assemblies and registered as:

```csharp
ServiceLifetime.Singleton
```

---

# Validation In-Memory Adapter

The in-memory Validation adapter provides:

```text
InMemoryValidationResolverAdapter
```

Validators are discovered from the configured assemblies and registered as:

```csharp
ServiceLifetime.Scoped
```

---

# Authorization In-Memory Adapter

The in-memory Authorization adapter provides:

```text
InMemoryAuthorizationResolverAdapter
```

Authorizers are discovered from the configured assemblies and registered as:

```csharp
ServiceLifetime.Scoped
```

---

# Typical Configuration

A typical application can configure the available in-memory adapters through their feature extensions.

Conceptually:

```csharp
services
    .AddRelay(
        "MyApplication",
        "MyDomain")
    .Dispatcher()
    .UseInMemory();
```

Mapper:

```csharp
services
    .AddRelay(
        "MyApplication",
        "MyDomain")
    .Mapper()
    .UseInMemory();
```

Validation:

```csharp
services
    .AddRelay(
        "MyApplication",
        "MyDomain")
    .Validation()
    .UseInMemory();
```

Authorization:

```csharp
services
    .AddRelay(
        "MyApplication",
        "MyDomain")
    .Authorization()
    .UseInMemory();
```

After configuring a feature, `Done()` can be used to return to `IServiceCollection`:

```csharp
services
    .AddRelay("MyApplication")
    .Dispatcher()
    .UseInMemory()
    .Done()
    .AddScoped<SomeService>();
```

---

# Extending Relay

Relay is designed so that adapters can be implemented without modifying the core feature.

For example, a custom Dispatcher can inherit:

```csharp
Dispatcher
```

and implement the handler resolution methods.

A custom Outbox only needs:

```csharp
IOutboxStore
```

A custom validation implementation can provide:

```csharp
IValidationResolver
```

A custom authorization implementation can provide:

```csharp
IAuthorizationResolver
```

A custom mapper can implement:

```csharp
IMapper<TSource, TDestination>
```

or:

```csharp
IMapper
```

This keeps infrastructure-specific concerns outside the Relay contracts.

---

# Custom Dispatcher

A custom Dispatcher can inherit:

```csharp
public abstract class Dispatcher
```

and implement:

```csharp
FindQueryHandler(...)
FindCommandHandler(...)
FindNotificationHandlers(...)
FindEventListeners(...)
FindPipelineBehaviors(...)
FindRequiredOutboxStore(...)
```

The base Dispatcher is responsible for the common dispatching and pipeline behavior.

The adapter is responsible for resolving dependencies.

---

# Custom Outbox

A custom Outbox implementation:

```csharp
public sealed class MyOutboxStore : IOutboxStore
{
    public Task PushAsync(
        OutboxContext context,
        CancellationToken cancellationToken)
    {
        // Persist the message

        return Task.CompletedTask;
    }

    public Task<OutboxContext> PopAsync(
        CancellationToken cancellationToken)
    {
        // Retrieve the next message

        throw new NotImplementedException();
    }
}
```

Register it through:

```csharp
.UseOutbox<MyOutboxStore>(
    ServiceLifetime.Scoped)
```

---

# Custom Mapper

A custom generic mapper can implement:

```csharp
IMapper<TSource, TDestination>
```

while a runtime mapper can implement:

```csharp
IMapper
```

The mapping infrastructure does not require a particular third-party mapping library.

---

# Custom Validation

A custom validation resolver can implement:

```csharp
IValidationResolver
```

and resolve validators however the application requires.

This makes it possible to integrate another validation system while keeping application code dependent on Relay's abstraction.

---

# Custom Authorization

A custom authorization resolver can implement:

```csharp
IAuthorizationResolver
```

For example, a resolver can treat requests without a registered authorizer as authorized instead of failing:

```csharp
public sealed class OptionalAuthorizationResolver
    : IAuthorizationResolver
{
    private readonly IServiceProvider _serviceProvider;

    public OptionalAuthorizationResolver(
        IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public IAuthorizer<TRequest>? Resolve<TRequest>(
        TRequest request)
        where TRequest : notnull
    {
        // Returns null when no authorizer is registered
        // for the request type.

        return _serviceProvider.GetService<IAuthorizer<TRequest>>();
    }
}
```

Register it through:

```csharp
.Authorization()
.Use<OptionalAuthorizationResolver>(
    ServiceLifetime.Scoped)
```

This makes it possible to integrate another authorization system while keeping application code dependent on Relay's abstraction.

---

# Error Handling

Relay defines dedicated exceptions for infrastructure-level failures.

## HandlerNotFoundException

Thrown when a command or query handler cannot be resolved.

```text
HandlerNotFoundException<TRequest,TResponse>
```

## OutboxStoreNotFoundException

Thrown when an OutBox invocation is requested but no `IOutboxStore` is available.

## AccessDeniedException

Thrown when an authorization result failed and `ThrowOnFailure()` was called.

Applications can handle these exceptions at their own boundary.

---

# CQRS Model

Relay fits naturally into a CQRS-based architecture.

```text
                 Application
                     │
             ┌───────┴───────┐
             │               │
             ▼               ▼
          Commands         Queries
             │               │
             ▼               ▼
          Handler          Handler
             │               │
             ▼               ▼
        Write Model       Read Model
```

Notifications and events can be used alongside commands:

```text
Command
   │
   ▼
Command Handler
   │
   ├──────────► Notification
   │
   └──────────► Event
```

Pipeline behaviors can then wrap the execution:

```text
Request
   │
   ▼
Pipeline
   │
   ▼
Handler
```

---

# Design Principles

Relay is built around several principles.

## 1. Abstraction First

The core packages define contracts rather than infrastructure implementations.

## 2. Adapter-Based Architecture

Infrastructure implementations live in adapter packages.

## 3. Feature Isolation

Dispatcher, Mapper, Validation and Authorization are independent features.

## 4. Dependency Injection

Microsoft DI is used as the default integration mechanism.

## 5. Assembly Discovery

Common application registrations can be discovered automatically.

## 6. Expression-Based Mapping

Mapping profiles are expressions so they can be used for LINQ projection.

## 7. Async First

Application operations use asynchronous APIs and accept `CancellationToken`.

## 8. Extensibility

The main infrastructure components can be replaced with custom implementations.

---

# Comparison

Relay compared with calling handlers, validators, and mappers directly (without any dispatcher), and with the common `MediatR` + `FluentValidation` + `AutoMapper` stack.

## Direct calls (no dispatcher)

Handlers, validators, and mappers can be invoked directly as plain methods:

* The compiler verifies every call; wiring mistakes surface at compile time, not at runtime.
* No abstraction, resolution, or pipeline overhead at call time; this is the fastest option.
* Debugging steps straight into the handler.

The cost shows up in structure, not performance:

* Cross-cutting concerns such as validation, authorization, logging, and transactions must be invoked manually at every call site and can be forgotten.
* Callers must reference concrete handler types, which couples the presentation layer to application-layer internals.
* Adding a shared concern (for example logging for every command) means touching every caller.

## MediatR + FluentValidation + AutoMapper

The widely used combination:

* `ISender`/`IPublisher` decouple callers from handlers; notifications, events, and pipeline behaviors are mature and battle-tested.
* FluentValidation offers a rich rule DSL with cascade modes and localized messages.
* AutoMapper offers convention-based mapping with extensive member configuration.
* The largest community, documentation, and third-party integrations.

The costs:

* Three packages with different APIs, release cycles, and version alignment to keep in sync.
* MediatR and AutoMapper have adopted a commercial licensing model for commercial use; FluentValidation remains open source.
* Handler resolution, validator discovery, and profile construction run through reflection at runtime, and wiring mistakes surface at runtime. Relay still resolves implementations through the DI container at runtime; only its registration can be generated at compile time.

## Relay

* One entry point: `Relay.DependencyInjection` brings Dispatcher, Mapper, Validation, and Authorization with the default in-memory implementations through transitive dependencies.
* Cross-cutting concerns are pipeline behaviors with an explicit `Order`; notifications and events support sequential, parallel, and OutBox invocation modes; Outbox and pagination contracts are included.
* Mapping profiles are expression trees compiled once per source/destination pair and cached, one compiled collection mapper is cached per element-type pair, and the same expression drives `ProjectTo` for `IQueryable` projection.
* The dispatcher returns the pipeline task directly with no extra async layer.
* MIT licensed.

The trade-offs:

* A much smaller community and ecosystem than the MediatR stack.
* The validation and mapping contracts are deliberately minimal; FluentValidation's rule DSL and AutoMapper's member configuration are more expressive.
* Like the MediatR stack, handler resolution runs through the DI container at runtime, so a resolved service can still be missing. Registrations themselves can be generated at compile time (`Relay.SourceGenerator`), which removes runtime type scanning for generated assemblies.

## Performance

Measured with [`benchmarks/Relay.Benchmarks`](benchmarks/Relay.Benchmarks): a console harness that builds every scenario in its own container, warms it up, and keeps the best of seven passes of 200,000 dispatches, 500,000 single-object maps, 20,000 list maps, and 200,000 validations. Environment: .NET 10.0.10, Release build, `DOTNET_TieredCompilation=0`, single thread, 16 logical processors; three consecutive runs agreed within roughly 10%. Treat the numbers as orders of magnitude on one machine, not certified microbenchmarks. The competitor numbers use the last open-source releases: MediatR 12.5.0, AutoMapper 14.0.0, and FluentValidation 12.2.0.

| Scenario (happy path)              | Direct call   | MediatR / AutoMapper / FluentValidation | Relay             |
| ---------------------------------- | ------------- | --------------------------------------- | ----------------- |
| Dispatch one command (no behaviors) | 7 ns / 24 B   | 167 ns / 216 B (MediatR)                 | 123 ns / 24 B     |
| Dispatch one command (2 behaviors)  | –             | 351 ns / 512 B (MediatR)                 | 229 ns / 232 B    |
| Map one object                      | –             | 65 ns / 48 B (AutoMapper)                | 65 ns / 48 B      |
| Map a 1,000-item list               | –             | ~11 µs / 64.6 KB (AutoMapper)            | ~7.8 µs / 56.1 KB |
| Validate one valid object           | –             | ~200 ns / 632 B (FluentValidation)       | ~14 ns / 96 B     |

What the numbers say:

* A direct call is always the fastest option; any mediator adds a per-call constant on top.
* With no behaviors configured, Relay skips pipeline construction entirely and invokes the handler directly: 123 ns against 167 ns, with 24 B against MediatR's 216 B, because nothing is allocated per dispatch.
* With behaviors configured, Relay composes the pipeline once per request type for the scope and reuses it; the same behavior instances serve later dispatches. It stays ahead of MediatR in time and allocations (229 ns / 232 B against 351 ns / 512 B).
* Mapping a single object is a compiled-and-cached expression on both sides, so the two are now at parity (65 ns and 48 B each).
* Mapping a 1,000-item list is where the compiled collection mapper pays off: Relay iterates the typed list into a pre-sized destination without boxing and allocates less than AutoMapper (~7.8 µs / 56.1 KB against ~11 µs / 64.6 KB). Earlier releases used a boxed, reflection-driven per-item path and measured roughly 73 µs here.
* FluentValidation's rule engine costs more per validation than Relay's minimal validator contract, in exchange for a far more expressive DSL.

## Summary

|                                        | Direct calls             | MediatR + FluentValidation + AutoMapper                        | Relay                                     |
| -------------------------------------- | ------------------------ | -------------------------------------------------------------- | ----------------------------------------- |
| Packages to reference                  | none                     | three                                                          | one (`Relay.DependencyInjection`)         |
| Wiring checked                         | at compile time          | at runtime                                                     | registrations at compile time, resolution at runtime |
| Cross-cutting pipeline                 | manual, per call site    | pipeline behaviors                                             | pipeline behaviors with `Order`           |
| Validation                             | manual method calls      | FluentValidation rule DSL                                      | `IValidator<T>` + resolver                |
| Object mapping                         | manual method calls      | AutoMapper profiles                                            | expression profiles, compiled once        |
| `IQueryable` projection                | manual                   | `ProjectTo` (AutoMapper)                                       | `ProjectTo` from the same profile         |
| Notifications / events                 | manual                   | built in                                                       | built in (sequential / parallel / OutBox) |
| Outbox                                 | manual                   | requires an external solution                                  | built in contract                         |
| License                                | –                        | MediatR and AutoMapper commercial for commercial use           | MIT                                       |

---

# Package Structure

The current source structure naturally maps to these packages:

```text
Relay.FeatureBuilder.Abstractions
Relay.DependencyInjection

Relay.SourceGenerator (analyzer, shipped inside Relay.DependencyInjection)

Relay.Authorization
Relay.Authorization.Adapters.InMemory

Relay.Dispatcher
Relay.Dispatcher.Adapters.InMemory

Relay.Mapper
Relay.Mapper.Adapters.InMemory

Relay.Validation
Relay.Validation.Adapters.InMemory
```

The dependency direction is:

```text
                             FeatureBuilder.Abstractions
                                          ▲
                                          │
          ┌────────────────────┬──────────┼─────────┬────────────────────┐
          │                    │                    │                    │
          │                    │                    │                    │
     Dispatcher             Mapper             Validation          Authorization
          ▲                    ▲                    ▲                    ▲
          │                    │                    │                    │
       Adapter              Adapter              Adapter              Adapter
```

The adapters depend on their corresponding feature package.

`Relay.SourceGenerator` is not a package of its own: it is packed into `Relay.DependencyInjection` under `analyzers/dotnet/cs` and has no runtime assembly reference.

---

# Current Status

The current implementation contains:

### Dispatcher

* `IDispatcher`
* Commands
* Queries
* Notifications
* Events
* Pipeline behaviors
* Sequential invocation
* Parallel invocation
* Outbox invocation
* Handler discovery
* In-memory handler resolution
* Outbox abstraction
* Pagination contracts
* Keyset pagination contracts

### Mapper

* `IMapper<TSource, TDestination>`
* `IMapper`
* `IMappingProfile<TSource, TDestination>`
* Generic-based mapper
* Reflection-based mapper
* Collection mapping
* Expression-based mapping
* `IQueryable` projection
* Mapping profile discovery
* Compiled collection mapping
* In-memory mapper adapter

### Validation

* `IValidator<TCommand>`
* `IValidationResolver`
* `ValidationResult`
* `ValidationException`
* `NotNull`
* `NotFound`
* Expression-based property name extraction
* Validator discovery
* In-memory validation resolver

### Authorization

* `IAuthorizer<TRequest>`
* `IAuthorizationResolver`
* `AuthorizationResult`
* `AccessDeniedException`
* `ThrowOnFailure`
* `403` status code mapping
* Authorizer discovery
* In-memory authorization resolver

### Infrastructure

* Feature builders
* Shared assembly discovery
* Microsoft DI integration
* `Done()` builder completion
* Source-generated registrations (`Relay.SourceGenerator`)

---

# Roadmap

Potential future Relay packages and integrations include:

```text
Relay.Outbox
Relay.Outbox.EntityFrameworkCore
Relay.Outbox.SqlServer
Relay.Outbox.PostgreSql

Relay.Validation.FluentValidation

Relay.Mapper.Mapster
Relay.Mapper.AutoMapper
```

Other infrastructure integrations can be implemented as separate adapters without changing the core contracts.

---

# Important Implementation Notes

Relay is intentionally lightweight, but several infrastructure decisions belong to the consuming application.

## Parallel handlers

Parallel execution should only be used when handlers are safe to run concurrently.

For example, the same scoped `DbContext` should not be used concurrently by multiple parallel handlers.

Exceptions thrown by parallel notification handlers and parallel event listeners are swallowed by the Dispatcher; only sequential handlers let exceptions reach the caller.

## Pipeline caching

The in-memory Dispatcher adapter caches the resolved behaviors and the composed pipeline per request type, for the lifetime of the dispatcher. The adapter is registered with scoped lifetime, so the cache lives as long as the scope and a new scope resolves and composes again.

As a consequence, the behavior instances captured on the first dispatch of a request type in a scope are reused for the following dispatches of that type in the same scope. A custom Dispatcher that does not cache composites the pipeline per dispatch and resolves the behaviors again each time.

## Outbox

Relay defines the Outbox contract but does not prescribe:

* Database schema
* Serialization format
* Retry strategy
* Locking strategy
* Worker implementation
* Dead-letter handling

Those concerns belong to the Outbox implementation.

## Pipeline

Pipeline behavior ordering is controlled by `Order`.

Applications should establish a consistent convention for assigning order values.

## Dispatcher execution

`SendQueryAsync` and `SendCommandAsync` return the pipeline task directly without wrapping it in an extra async layer.

Failures that occur before the pipeline starts, such as a null request or a missing handler, are therefore thrown synchronously at the call site rather than deferred to the returned Task.

## Request mutation

The request travels through the pipeline by reference, so in-place changes made by one component are visible to later behaviors and the handler.

To keep the original request intact when calling a validator or a mapper, pass a copy instead of the request itself. Inside a generic pipeline behavior, `with` does not compile because `TRequest` is not statically known to be a record or struct — define an app-level copy contract and pattern-match on it:

```csharp
// app-level contract (not part of Relay)
public interface ICopyable<T>
{
    T Copy();
}

public sealed class ValidationPipelineBehavior<TRequest, TResponse>(IValidator<TRequest> validator = null)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IValidator<TRequest> _validator = validator;

    public int Order => 100;

    public async Task<TResponse> Handle(TRequest request, Func<CancellationToken, Task<TResponse>> next, IHandler handler, CancellationToken cancellationToken)
    {
        if (_validator is not null)
        {
            // the validator only ever sees a copy, so the pipeline keeps the original
            var target = request is ICopyable<TRequest> copyable ? copyable.Copy() : request;

            var validationResult = await _validator.ValidateAsync(target, cancellationToken);
            validationResult.ThrowOnFailure();
        }

        return await next(cancellationToken);
    }
}
```

Request types opt in by implementing the contract — a record is a one-liner:

```csharp
public sealed record CreateOrderCommand(string Name)
    : ICopyable<CreateOrderCommand>, ICommand<CreateOrderResponse>
{
    public CreateOrderCommand Copy() => this with { };
}
```

Requests that do not implement the contract keep the by-reference behavior. Structs cannot be mutated through the pipeline by design; for mutable class requests without the contract, Relay cannot clone types it does not know.

## Assembly scanning

The current assembly discovery mechanism uses runtime library names and case-insensitive substring matching.

Applications should therefore choose sufficiently specific assembly names when configuring `AddRelay`.

---

# Example Application Structure

Relay can be used alongside a Clean Architecture / CQRS application such as:

```text
MyApplication
│
├── Domain
│   ├── Entities
│   ├── ValueObjects
│   └── Events
│
├── Application
│   ├── Commands
│   │   ├── CreateOrder
│   │   └── UpdateOrder
│   │
│   ├── Queries
│   │   ├── GetOrder
│   │   └── GetOrders
│   │
│   ├── Notifications
│   ├── Validators
│   └── Mapping
│
├── Infrastructure
│   ├── Persistence
│   └── Outbox
│
└── Presentation
    └── API
```

Relay sits primarily in the Application/Infrastructure boundary:

```text
Application
     │
     ├── Relay.Dispatcher
     ├── Relay.Mapper
     └── Relay.Validation
             │
             ▼
      Infrastructure
```

---

# License

Relay is intended to be distributed under the MIT License.

The repository license file is the authoritative source for the license terms.

---

# Summary

Relay is a modular .NET application infrastructure library focused on reusable abstractions for application-layer development.

Its current architecture is:

```text
                                        Relay
                                          │
          ┌────────────────────┬──────────┼─────────┬────────────────────┐
          │                    │                    │                    │
          ▼                    ▼                    ▼                    ▼
     Dispatcher             Mapper             Validation          Authorization
          │                    │                    │                    │
          ▼                    ▼                    ▼                    ▼
      Commands              Mapping            Validators          Authorizers
      Queries               Profiles
      Notifications         Projection
      Events
      Pipelines
      Outbox
```

The infrastructure is adapter-oriented:

```text
Application
     │
     ▼
Relay Contracts
     │
     ▼
Relay Feature
     │
     ▼
Adapter
     │
     ▼
Infrastructure
```

This makes Relay suitable as a reusable foundation for .NET applications that need CQRS, dispatching, mapping, validation, authorization and infrastructure abstractions without tightly coupling application code to a particular implementation.
