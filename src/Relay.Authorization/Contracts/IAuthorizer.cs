#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Relay.Authorization;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// Defines an authorizer for a specific request type.
/// </summary>
/// <typeparam name="TRequest">
/// The type of request for which authorization is performed.
/// </typeparam>
/// <remarks>
/// Implementations of this interface contain the authorization logic for
/// <typeparamref name="TRequest"/> and return the result of the authorization
/// operation.
///
/// An authorizer is responsible only for evaluating the request and determining
/// whether the requested operation is authorized. The discovery and resolution
/// of authorizers are handled separately by <see cref="IAuthorizationResolver"/>.
/// </remarks>
public interface IAuthorizer<TRequest>
    where TRequest : notnull
{
    /// <summary>
    /// Determines whether the specified request is authorized.
    /// </summary>
    /// <param name="request">
    /// The request to authorize.
    /// </param>
    /// <param name="cancellationToken">
    /// A token that can be used to cancel the authorization operation.
    /// </param>
    /// <returns>
    /// An <see cref="AuthorizationResult"/> indicating whether the request
    /// is authorized.
    /// </returns>
    Task<AuthorizationResult> AuthorizeAsync(TRequest request, CancellationToken cancellationToken);
}
