using Relay.Authorization;
using Relay.FeatureBuilder.Abstractions;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Relay.DependencyInjection;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// Provides dependency injection extension methods for configuring
/// the Relay Authorization feature.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Creates an Authorization feature builder from the current Relay feature builder.
    /// </summary>
    /// <typeparam name="TFeatureBuilder">
    /// The type of the current Relay feature builder.
    /// </typeparam>
    /// <param name="featureBuilder">
    /// The current Relay feature builder used as the source of the shared
    /// service collection and configured assemblies.
    /// </param>
    /// <returns>
    /// An <see cref="AuthorizationRelayFeatureBuilder"/> that can be used
    /// to configure the Authorization feature.
    /// </returns>
    /// <remarks>
    /// The returned builder preserves the service collection and assembly
    /// configuration of the current feature builder, allowing Authorization
    /// configuration to be composed with other Relay features through
    /// the fluent API.
    /// </remarks>
    /// <example>
    /// <code>
    /// services
    ///     .AddRelay("MyApp")
    ///     .Authorization()
    ///     .UseInMemory()
    ///     .Done();
    /// </code>
    /// </example>
    public static AuthorizationRelayFeatureBuilder Authorization<TFeatureBuilder>(this TFeatureBuilder featureBuilder)
        where TFeatureBuilder : RelayFeatureBuilder
    {
        return new(featureBuilder);
    }
}