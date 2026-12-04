namespace Relay.Dispatcher.Abstractions;

/// <summary>
/// Provides the core implementation of the Dispatcher responsible for executing commands and queries,
/// publishing notifications, raising events, invoking pipeline behaviors, and pushing messages to the Outbox.
/// </summary>
public abstract class Dispatcher : IDispatcher
{
    /// <summary>
    /// Sends a query to its corresponding handler through the configured pipeline behaviors.
    /// </summary>
    /// <typeparam name="TQuery">The type of the query.</typeparam>
    /// <typeparam name="TResult">The type of the query result.</typeparam>
    /// <param name="query">The query to execute.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The result produced by the query handler.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="HandlerNotFoundException{TQuery,TResult}">Thrown when no handler is found for the query.</exception>
    public Task<TResult> SendQueryAsync<TQuery, TResult>(TQuery query, CancellationToken cancellationToken)
        where TQuery : IQuery<TResult>
        where TResult : notnull
    {
        ArgumentNullException.ThrowIfNull(query, nameof(query));

        var handler = FindQueryHandler<TQuery, TResult>()
            ?? throw new HandlerNotFoundException<TQuery, TResult>();

        var behaviors = FindPipelineBehaviors<TQuery, TResult>();

        // fast path: no behaviors — call the handler without building the pipeline
        if (behaviors.Count == 0)
            return handler.InvokeAsync(query, cancellationToken);

        return InvokePipeline(
            query,
            handler,
            behaviors,
            static (request, handler, cancellationToken) =>
                ((IQueryHandler<TQuery, TResult>)handler).InvokeAsync(request, cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Sends a command to its corresponding handler through the configured pipeline behaviors.
    /// </summary>
    /// <typeparam name="TCommand">The type of the command.</typeparam>
    /// <typeparam name="TResponse">The type of the command response.</typeparam>
    /// <param name="command">The command to execute.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>The response produced by the command handler.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="HandlerNotFoundException{TCommand,TResponse}">Thrown when no handler is found for the command.</exception>
    public Task<TResponse> SendCommandAsync<TCommand, TResponse>(TCommand command, CancellationToken cancellationToken)
        where TCommand : ICommand<TResponse>
        where TResponse : notnull
    {
        ArgumentNullException.ThrowIfNull(command, nameof(command));

        var handler = FindCommandHandler<TCommand, TResponse>()
            ?? throw new HandlerNotFoundException<TCommand, TResponse>();

        var behaviors = FindPipelineBehaviors<TCommand, TResponse>();

        // fast path: no behaviors — call the handler without building the pipeline
        if (behaviors.Count == 0)
            return handler.InvokeAsync(command, cancellationToken);

        return InvokePipeline(
            command,
            handler,
            behaviors,
            static (request, handler, cancellationToken) =>
                ((ICommandHandler<TCommand, TResponse>)handler).InvokeAsync(request, cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Publishes a notification to its registered handlers according to their configured invocation modes.
    /// Sequential handlers are invoked one by one, parallel handlers are invoked concurrently,
    /// and Outbox handlers cause the notification to be pushed to the configured Outbox store.
    /// </summary>
    /// <typeparam name="TNotification">The type of the notification.</typeparam>
    /// <param name="notification">The notification to publish.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="notification"/> is <see langword="null"/>.</exception>
    public async Task PublishNotificationAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
        where TNotification : INotification
    {
        ArgumentNullException.ThrowIfNull(notification, nameof(notification));

        var handlers = FindNotificationHandlers<TNotification>();

        var behaviors = FindPipelineBehaviors<TNotification>();

        // fast path: no behaviors — invoke handlers without building the pipeline
        var hasBehaviors = behaviors.Count > 0;

        var pipeline = hasBehaviors
            ? GetPipeline(
                behaviors,
                static (request, handler, cancellationToken) =>
                    ((INotificationHandler<TNotification>)handler).InvokeAsync(request, cancellationToken))
            : null;

        var sequentialHandlers = handlers
            .Where(l => l.InvocationMode == InvocationMode.Sequential);

        foreach (var handler in sequentialHandlers)
        {
            await (hasBehaviors
                ? pipeline!(notification, handler, cancellationToken)
                : handler.InvokeAsync(notification, cancellationToken));
        }


        var parallelHandlers = handlers
            .Where(l => l.InvocationMode == InvocationMode.Parallel);

        var parallelTasks = parallelHandlers.Select(async handler =>
        {
            try
            {
                await (hasBehaviors
                    ? pipeline!(notification, handler, cancellationToken)
                    : handler.InvokeAsync(notification, cancellationToken));
            }
            // log and rollback will be apply in behaviors
            catch
            { }
        });

        await Task.WhenAll(parallelTasks);


        var hasAnyOutboxHandler = handlers
            .Any(l => l.InvocationMode == InvocationMode.OutBox);

        if (hasAnyOutboxHandler)
        {
            await PushToOutBoxAsync(notification, cancellationToken);
        }
    }

    /// <summary>
    /// Raises an event to its registered listeners according to their configured invocation modes.
    /// Sequential listeners are invoked one by one, parallel listeners are invoked concurrently,
    /// and Outbox listeners cause the event to be pushed to the configured Outbox store.
    /// </summary>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <param name="raisedEvent">The event to raise.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="raisedEvent"/> is <see langword="null"/>.</exception>
    public async Task RaiseEventAsync<TEvent>(TEvent raisedEvent, CancellationToken cancellationToken)
        where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(raisedEvent, nameof(raisedEvent));

        var listeners = FindEventListeners<TEvent>();

        var behaviors = FindPipelineBehaviors<TEvent>();

        // fast path: no behaviors — invoke listeners without building the pipeline
        var hasBehaviors = behaviors.Count > 0;

        var pipeline = hasBehaviors
            ? GetPipeline(
                behaviors,
                static (request, handler, cancellationToken) =>
                    ((IEventListener<TEvent>)handler).InvokeAsync(request, cancellationToken))
            : null;

        var sequentialListeners = listeners
            .Where(l => l.InvocationMode == InvocationMode.Sequential);

        foreach (var listener in sequentialListeners)
        {
            try
            {
                await (hasBehaviors
                    ? pipeline!(raisedEvent, listener, cancellationToken)
                    : listener.InvokeAsync(raisedEvent, cancellationToken));
            }
            catch
            {
                throw;
            }
        }


        var parallelListeners = listeners
            .Where(l => l.InvocationMode == InvocationMode.Parallel);

        var parallelTasks = parallelListeners.Select(async listener =>
        {
            try
            {
                await (hasBehaviors
                    ? pipeline!(raisedEvent, listener, cancellationToken)
                    : listener.InvokeAsync(raisedEvent, cancellationToken));
            }
            // log and rollback will be apply in behaviors
            catch
            { }
        });

        await Task.WhenAll(parallelTasks);


        var hasAnyOutboxListener = listeners
            .Any(l => l.InvocationMode == InvocationMode.OutBox);

        if (hasAnyOutboxListener)
        {
            await PushToOutBoxAsync(raisedEvent, cancellationToken);
        }
    }

    /// <summary>
    /// Resolves the pipeline delegate for the specified request/response behaviors, preferring a cached
    /// composition provided by the implementation and falling back to building the composition per dispatch.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type.</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>A delegate that runs the composed pipeline for a given request and handler.</returns>
    private Task<TResponse> InvokePipeline<TRequest, TResponse>(TRequest request, IHandler handler, IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> behaviors, Func<TRequest, IHandler, CancellationToken, Task<TResponse>> handlerDelegate, CancellationToken cancellationToken)
        where TRequest : notnull
        where TResponse : notnull
    {
        var pipeline = FindCachedPipeline(behaviors, handlerDelegate)
            ?? BuildPipeline(behaviors, handlerDelegate);

        return pipeline(request, handler, cancellationToken);
    }

    /// <summary>
    /// Resolves the pipeline delegate for the specified request-only behaviors, preferring a cached
    /// composition provided by the implementation and falling back to building the composition per publish/raise.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type.</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>A delegate that runs the composed pipeline for a given request and handler.</returns>
    private Func<TRequest, IHandler, CancellationToken, Task> GetPipeline<TRequest>(IReadOnlyList<IPipelineBehavior<TRequest>> behaviors, Func<TRequest, IHandler, CancellationToken, Task> handlerDelegate)
        where TRequest : notnull
    {
        return FindCachedPipeline(behaviors, handlerDelegate)
            ?? BuildPipeline(behaviors, handlerDelegate);
    }

    /// <summary>
    /// Returns a cached pipeline composition for the specified request/response behaviors,
    /// or <see langword="null"/> when the implementation does not cache pipeline compositions.
    /// </summary>
    /// <remarks>
    /// The base implementation always returns <see langword="null"/>, so the pipeline is composed
    /// per dispatch. Implementations may cache the composition once per request type and reuse it,
    /// passing the request and handler as arguments at invocation time. A cached composition captures
    /// the behaviors resolved for the first dispatch of that type, so it is only valid while
    /// <see cref="FindPipelineBehaviors{TRequest,TResponse}"/> keeps returning the same behavior list
    /// for the type.
    /// </remarks>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type.</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>The cached pipeline composition, or <see langword="null"/> when no composition is cached.</returns>
    protected virtual Func<TRequest, IHandler, CancellationToken, Task<TResponse>> FindCachedPipeline<TRequest, TResponse>(IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> behaviors, Func<TRequest, IHandler, CancellationToken, Task<TResponse>> handlerDelegate)
        where TRequest : notnull
        where TResponse : notnull
    {
        return null;
    }

    /// <summary>
    /// Returns a cached pipeline composition for the specified request-only behaviors,
    /// or <see langword="null"/> when the implementation does not cache pipeline compositions.
    /// </summary>
    /// <remarks>
    /// The base implementation always returns <see langword="null"/>, so the pipeline is composed
    /// per publish/raise. Implementations may cache the composition once per request type and reuse it,
    /// passing the request and handler as arguments at invocation time. A cached composition captures
    /// the behaviors resolved for the first publish/raise of that type, so it is only valid while
    /// <see cref="FindPipelineBehaviors{TRequest}"/> keeps returning the same behavior list for the type.
    /// </remarks>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type.</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>The cached pipeline composition, or <see langword="null"/> when no composition is cached.</returns>
    protected virtual Func<TRequest, IHandler, CancellationToken, Task> FindCachedPipeline<TRequest>(IReadOnlyList<IPipelineBehavior<TRequest>> behaviors, Func<TRequest, IHandler, CancellationToken, Task> handlerDelegate)
        where TRequest : notnull
    {
        return null;
    }

    /// <summary>
    /// Composes the request/response pipeline by wrapping the handler delegate in the registered behaviors.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <typeparam name="TResponse">The type of the response.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type, ordered by ascending <see cref="IPipelineBehavior.Order"/> (the lowest Order becomes the outermost behavior).</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>A delegate that runs the composed pipeline for a given request and handler.</returns>
    protected static Func<TRequest, IHandler, CancellationToken, Task<TResponse>> BuildPipeline<TRequest, TResponse>(IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> behaviors, Func<TRequest, IHandler, CancellationToken, Task<TResponse>> handlerDelegate)
        where TRequest : notnull
        where TResponse : notnull
    {
        // the behavior with the highest Order is wrapped first, so the lowest Order ends up outermost
        var next = handlerDelegate;

        for (var i = behaviors.Count - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var nextCopy = next;
            next = (request, handler, cancellationToken) =>
                behavior.Handle(request, ct => nextCopy(request, handler, ct), handler, cancellationToken);
        }

        return next;
    }

    /// <summary>
    /// Composes the request-only pipeline by wrapping the handler delegate in the registered behaviors.
    /// </summary>
    /// <typeparam name="TRequest">The type of the request.</typeparam>
    /// <param name="behaviors">The pipeline behaviors resolved for the request type, ordered by ascending <see cref="IPipelineBehavior.Order"/> (the lowest Order becomes the outermost behavior).</param>
    /// <param name="handlerDelegate">A non-capturing delegate that invokes the underlying handler.</param>
    /// <returns>A delegate that runs the composed pipeline for a given request and handler.</returns>
    protected static Func<TRequest, IHandler, CancellationToken, Task> BuildPipeline<TRequest>(IReadOnlyList<IPipelineBehavior<TRequest>> behaviors, Func<TRequest, IHandler, CancellationToken, Task> handlerDelegate)
        where TRequest : notnull
    {
        // the behavior with the highest Order is wrapped first, so the lowest Order ends up outermost
        var next = handlerDelegate;

        for (var i = behaviors.Count - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var nextCopy = next;
            next = (request, handler, cancellationToken) =>
                behavior.Handle(request, ct => nextCopy(request, handler, ct), handler, cancellationToken);
        }

        return next;
    }

    /// <summary>
    /// Creates an Outbox context for the specified payload and pushes it to the required Outbox store.
    /// </summary>
    /// <typeparam name="T">The type of the Outbox payload.</typeparam>
    /// <param name="payload">The payload to store in the Outbox.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    private Task PushToOutBoxAsync<T>(T payload, CancellationToken cancellationToken)
        where T : notnull
    {
        var context = OutboxContext.Create(payload);

        var outboxStore = FindRequiredOutboxStore();

        return outboxStore?.PushAsync(context, cancellationToken);
    }


    /// <summary>
    /// Resolves the handler responsible for processing the specified query.
    /// </summary>
    protected abstract IQueryHandler<TQuery, TResult> FindQueryHandler<TQuery, TResult>()
        where TQuery : IQuery<TResult>
        where TResult : notnull;

    /// <summary>
    /// Resolves the handler responsible for processing the specified command.
    /// </summary>
    protected abstract ICommandHandler<TCommand, TResponse> FindCommandHandler<TCommand, TResponse>()
        where TCommand : ICommand<TResponse>
        where TResponse : notnull;

    /// <summary>
    /// Resolves all handlers registered for the specified notification.
    /// </summary>
    protected abstract IEnumerable<INotificationHandler<TNotification>> FindNotificationHandlers<TNotification>()
        where TNotification : INotification;

    /// <summary>
    /// Resolves all listeners registered for the specified event.
    /// </summary>
    protected abstract IEnumerable<IEventListener<TEvent>> FindEventListeners<TEvent>()
        where TEvent : class;

    /// <summary>
    /// Resolves all request-only pipeline behaviors registered for the specified request type.
    /// </summary>
    /// <remarks>
    /// The result is resolved once and cached per request type in implementations that cache
    /// their pipeline compositions, so it must return the same behaviors for a given type
    /// within a single dispatcher lifetime.
    /// </remarks>
    protected abstract IReadOnlyList<IPipelineBehavior<TRequest>> FindPipelineBehaviors<TRequest>()
        where TRequest : notnull;

    /// <summary>
    /// Resolves all request/response pipeline behaviors registered for the specified request and response types.
    /// </summary>
    /// <remarks>
    /// The result is resolved once and cached per request and response type in implementations that
    /// cache their pipeline compositions, so it must return the same behaviors for a given type pair
    /// within a single dispatcher lifetime.
    /// </remarks>
    protected abstract IReadOnlyList<IPipelineBehavior<TRequest, TResponse>> FindPipelineBehaviors<TRequest, TResponse>()
        where TRequest : notnull
        where TResponse : notnull;

    /// <summary>
    /// Resolves the required Outbox store used to persist Outbox contexts.
    /// </summary>
    protected abstract IOutboxStore FindRequiredOutboxStore();
}
