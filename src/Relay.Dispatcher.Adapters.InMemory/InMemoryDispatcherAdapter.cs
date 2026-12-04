using System.Collections.Concurrent;
using DispatcherBase = Relay.Dispatcher.Abstractions.Dispatcher;

namespace Relay.Dispatcher.Adapters.InMemory;

/// <summary>
/// Provides an in-memory implementation of the Dispatcher that resolves handlers,
/// pipeline behaviors, and the Outbox store from the application's dependency injection container.
/// </summary>
/// <remarks>
/// The resolved behaviors and the composed pipelines are cached per request type for the lifetime
/// of the adapter, so repeated dispatches do not resolve services or compose the pipeline again.
/// Because the adapter is registered with scoped lifetime, the cached behaviors keep the scope's
/// instances; a new scope resolves and composes them again.
/// The caches are created on first use, so a scope that never dispatches with behaviors does not pay for them.
/// </remarks>
internal sealed class InMemoryDispatcherAdapter(IServiceProvider serviceProvider)
    : DispatcherBase, IDispatcher
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;
    private ConcurrentDictionary<Type, IReadOnlyList<IPipelineBehavior>> _requestOnlyBehaviorCache;
    private ConcurrentDictionary<(Type Request, Type Response), IReadOnlyList<IPipelineBehavior>> _requestResponseBehaviorCache;
    private ConcurrentDictionary<(Type Request, Type Response), Delegate> _requestResponsePipelineCache;
    private ConcurrentDictionary<Type, Delegate> _requestOnlyPipelineCache;

    /// <summary>
    /// Resolves the registered query handler for the specified query and result types.
    /// </summary>
    /// <returns>The resolved query handler.</returns>
    /// <exception cref="HandlerNotFoundException{TQuery,TResult}">
    /// Thrown when no query handler is registered for the specified query and result types.
    /// </exception>
    protected override IQueryHandler<TQuery, TResult> FindQueryHandler<TQuery, TResult>()
    {
        var handler = _serviceProvider.GetService<IQueryHandler<TQuery, TResult>>()
            ?? throw new HandlerNotFoundException<TQuery, TResult>();

        return handler;
    }

    /// <summary>
    /// Resolves the registered command handler for the specified command and response types.
    /// </summary>
    /// <returns>The resolved command handler.</returns>
    /// <exception cref="HandlerNotFoundException{TCommand,TResponse}">
    /// Thrown when no command handler is registered for the specified command and response types.
    /// </exception>
    protected override ICommandHandler<TCommand, TResponse> FindCommandHandler<TCommand, TResponse>()
    {
        var handler = _serviceProvider.GetService<ICommandHandler<TCommand, TResponse>>()
            ?? throw new HandlerNotFoundException<TCommand, TResponse>();

        return handler;
    }

    /// <summary>
    /// Resolves all registered notification handlers for the specified notification type.
    /// </summary>
    /// <returns>The registered notification handlers.</returns>
    protected override IEnumerable<INotificationHandler<TNotification>> FindNotificationHandlers<TNotification>()
    {
        var handlers = _serviceProvider.GetServices<INotificationHandler<TNotification>>() ?? [];

        return handlers;
    }

    /// <summary>
    /// Resolves all registered event listeners for the specified event type.
    /// </summary>
    /// <returns>The registered event listeners.</returns>
    protected override IEnumerable<IEventListener<TEvent>> FindEventListeners<TEvent>()
    {
        var listeners = _serviceProvider.GetServices<IEventListener<TEvent>>() ?? [];

        return listeners;
    }

    /// <summary>
    /// Resolves all registered request-only pipeline behaviors for the specified request type.
    /// </summary>
    /// <returns>The registered pipeline behaviors, sorted by ascending <see cref="IPipelineBehavior.Order"/> (the lowest Order becomes the outermost behavior).</returns>
    protected override IReadOnlyList<IPipelineBehavior<TRequest>> FindPipelineBehaviors<TRequest>()
    {
        var behaviors = _requestOnlyBehaviorCache ??= new();

        if (behaviors.TryGetValue(typeof(TRequest), out var cached))
            return (IReadOnlyList<IPipelineBehavior<TRequest>>)cached;

        return (IReadOnlyList<IPipelineBehavior<TRequest>>)behaviors.GetOrAdd(
            typeof(TRequest),
            static (_, serviceProvider) => serviceProvider.GetServices<IPipelineBehavior<TRequest>>()
                .OrderBy(b => b.Order)
                .ToList(),
            _serviceProvider);
    }

    /// <summary>
    /// Resolves all registered request/response pipeline behaviors for the specified request and response types.
    /// </summary>
    /// <returns>The registered pipeline behaviors, sorted by ascending <see cref="IPipelineBehavior.Order"/> (the lowest Order becomes the outermost behavior).</returns>
    protected override IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> FindPipelineBehaviors<TRequest, TResponse>()
    {
        var behaviors = _requestResponseBehaviorCache ??= new();
        var key = (typeof(TRequest), typeof(TResponse));

        if (behaviors.TryGetValue(key, out var cached))
            return (IReadOnlyList<IPipelineBehavior<TRequest, TResponse>>)cached;

        return (IReadOnlyList<IPipelineBehavior<TRequest, TResponse>>)behaviors.GetOrAdd(
            key,
            static (_, serviceProvider) => serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>()
                .OrderBy(b => b.Order)
                .ToList(),
            _serviceProvider);
    }

    /// <summary>
    /// Returns the pipeline composition cached per request and response type, composing it on the first
    /// dispatch of that type and reusing it for subsequent dispatches in this scope.
    /// </summary>
    /// <returns>The cached pipeline composition.</returns>
    protected override Func<TRequest, IHandler, CancellationToken, Task<TResponse>> FindCachedPipeline<TRequest, TResponse>(IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> behaviors, Func<TRequest, IHandler, CancellationToken, Task<TResponse>> handlerDelegate)
    {
        var pipelines = _requestResponsePipelineCache ??= new();

        if (pipelines.TryGetValue((typeof(TRequest), typeof(TResponse)), out var cached))
            return (Func<TRequest, IHandler, CancellationToken, Task<TResponse>>)cached;

        return (Func<TRequest, IHandler, CancellationToken, Task<TResponse>>)pipelines.GetOrAdd(
            (typeof(TRequest), typeof(TResponse)),
            static (_, state) => BuildPipeline(state.Behaviors, state.HandlerDelegate),
            (Behaviors: behaviors, HandlerDelegate: handlerDelegate));
    }

    /// <summary>
    /// Returns the pipeline composition cached per request type, composing it on the first publish
    /// or raise of that type and reusing it for subsequent publishes and raises in this scope.
    /// </summary>
    /// <returns>The cached pipeline composition.</returns>
    protected override Func<TRequest, IHandler, CancellationToken, Task> FindCachedPipeline<TRequest>(IReadOnlyList<IPipelineBehavior<TRequest>> behaviors, Func<TRequest, IHandler, CancellationToken, Task> handlerDelegate)
    {
        var pipelines = _requestOnlyPipelineCache ??= new();

        if (pipelines.TryGetValue(typeof(TRequest), out var cached))
            return (Func<TRequest, IHandler, CancellationToken, Task>)cached;

        return (Func<TRequest, IHandler, CancellationToken, Task>)pipelines.GetOrAdd(
            typeof(TRequest),
            static (_, state) => BuildPipeline(state.Behaviors, state.HandlerDelegate),
            (Behaviors: behaviors, HandlerDelegate: handlerDelegate));
    }

    /// <summary>
    /// Resolves the registered Outbox store from the dependency injection container.
    /// </summary>
    /// <returns>The resolved Outbox store.</returns>
    /// <exception cref="OutboxStoreNotFoundException">
    /// Thrown when no Outbox store is registered.
    /// </exception>
    protected override IOutboxStore FindRequiredOutboxStore()
    {
        var outboxStore = _serviceProvider.GetService<IOutboxStore>()
            ?? throw new OutboxStoreNotFoundException();

        return outboxStore;
    }
}
