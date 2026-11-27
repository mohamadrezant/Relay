using Microsoft.Extensions.DependencyInjection;
using Relay.Authorization.Contracts;
using Relay.FeatureBuilder.Abstractions;

namespace Relay.Authorization;

/// <summary>
/// Provides fluent configuration for the Relay Authorization feature.
/// </summary>
/// <param name="featureBuilder">
/// The parent Relay feature builder whose service collection and configured
/// assemblies are shared with the Authorization feature.
/// </param>
/// <remarks>
/// This builder provides Authorization-specific configuration while preserving
/// the shared dependency injection services and assembly discovery settings
/// established by the parent <see cref="RelayFeatureBuilder"/>.
/// </remarks>
public sealed class AuthorizationRelayFeatureBuilder(RelayFeatureBuilder featureBuilder)
    : RelayFeatureBuilder(featureBuilder)
{
    /// <summary>
    /// Registers an authorization resolver implementation with the specified
    /// dependency injection lifetime.
    /// </summary>
    /// <typeparam name="T">
    /// The type of the <see cref="IAuthorizationResolver"/> implementation
    /// to register.
    /// </typeparam>
    /// <param name="lifetime">
    /// The lifetime with which the authorization resolver should be registered.
    /// </param>
    /// <returns>
    /// The current <see cref="AuthorizationRelayFeatureBuilder"/> instance,
    /// enabling further fluent configuration.
    /// </returns>
    /// <remarks>
    /// The implementation is registered against
    /// <see cref="IAuthorizationResolver"/>.
    ///
    /// This method allows Relay to remain independent of a specific
    /// authorization resolution mechanism. For example, the In-Memory adapter
    /// can provide an implementation based on the application's
    /// <see cref="IServiceProvider"/>.
    /// </remarks>
    public AuthorizationRelayFeatureBuilder Use<T>(ServiceLifetime lifetime)
        where T : class, IAuthorizationResolver
    {
        Services.Add(new(typeof(IAuthorizationResolver), typeof(T), lifetime));

        return this;
    }
}
