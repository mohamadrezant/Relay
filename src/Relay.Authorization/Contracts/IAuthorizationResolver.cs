namespace Relay.Authorization.Contracts;

/// <summary>
/// Resolves the authorizer associated with a request.
/// </summary>
/// <remarks>
/// An authorization resolver is responsible for locating the appropriate
/// <see cref="IAuthorizer{TRequest}"/> for a given request.
///
/// The resolver does not perform authorization itself; it only provides
/// the authorizer responsible for determining whether the request is authorized.
/// </remarks>
public interface IAuthorizationResolver
{
    /// <summary>
    /// Resolves the authorizer associated with the specified request.
    /// </summary>
    /// <typeparam name="TRequest">
    /// The type of request for which the authorizer should be resolved.
    /// </typeparam>
    /// <param name="request">
    /// The request whose corresponding authorizer should be resolved.
    /// </param>
    /// <returns>
    /// The authorizer associated with <typeparamref name="TRequest"/>.
    /// </returns>
    /// <remarks>
    /// Implementations may use different mechanisms to resolve authorizers,
    /// such as dependency injection, reflection, or an external service.
    ///
    /// The request instance is provided to allow custom implementations
    /// to make resolution decisions based on the request when necessary.
    /// </remarks>
    IAuthorizer<TRequest> Resolve<TRequest>(TRequest request)
        where TRequest : notnull;
}
