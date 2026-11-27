using Microsoft.Extensions.DependencyInjection;
using Relay.Authorization.Contracts;

namespace Relay.Authorization.Adapters.InMemory;

/// <summary>
/// Resolves authorizers from the application's dependency injection container.
/// </summary>
/// <param name="serviceProvider">
/// The service provider used to resolve authorizers.
/// </param>
/// <remarks>
/// This implementation uses the built-in dependency injection container
/// to locate an <see cref="IAuthorizer{TRequest}"/> for the specified request.
///
/// Authorizers must be registered in the dependency injection container
/// before they can be resolved.
/// </remarks>
internal sealed class InMemoryAuthorizationResolverAdapter(IServiceProvider serviceProvider)
    : IAuthorizationResolver
{
    private readonly IServiceProvider _serviceProvider = serviceProvider;

    /// <summary>
    /// Resolves the authorizer associated with the specified request.
    /// </summary>
    /// <typeparam name="TRequest">
    /// The type of request for which the authorizer should be resolved.
    /// </typeparam>
    /// <param name="request">
    /// The request for which the authorizer is being resolved.
    /// </param>
    /// <returns>
    /// The registered authorizer for <typeparamref name="TRequest"/>.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when no authorizer is registered for
    /// <typeparamref name="TRequest"/>.
    /// </exception>
    /// <remarks>
    /// The request parameter is used to infer the generic request type.
    /// The current implementation does not use the request instance itself
    /// during resolution.
    /// </remarks>
    public IAuthorizer<TRequest> Resolve<TRequest>(TRequest request)
        where TRequest : notnull
    {
        return _serviceProvider.GetRequiredService<IAuthorizer<TRequest>>();
    }
}
