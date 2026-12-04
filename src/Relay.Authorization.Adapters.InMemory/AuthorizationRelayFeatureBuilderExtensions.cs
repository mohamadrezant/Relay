using Microsoft.Extensions.DependencyInjection;
using Relay.Authorization;
using Relay.Authorization.Adapters.InMemory;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Relay.DependencyInjection;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// Provides extension methods for configuring the Relay Authorization feature.
/// </summary>
public static class AuthorizationRelayFeatureBuilderExtensions
{
    /// <summary>
    /// Configures the Authorization feature to use the built-in
    /// dependency injection-based implementation.
    /// </summary>
    /// <param name="featureBuilder">
    /// The Authorization feature builder used to configure authorization services.
    /// </param>
    /// <returns>
    /// The configured <see cref="AuthorizationRelayFeatureBuilder"/> instance,
    /// enabling further fluent configuration.
    /// </returns>
    /// <remarks>
    /// This method registers the authorization resolver with a scoped lifetime
    /// and discovers and registers authorizers from the configured assemblies
    /// with scoped lifetimes.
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
    public static AuthorizationRelayFeatureBuilder UseInMemory(this AuthorizationRelayFeatureBuilder featureBuilder)
    {
        ArgumentNullException.ThrowIfNull(featureBuilder);

        return featureBuilder
            .Use<InMemoryAuthorizationResolverAdapter>(ServiceLifetime.Scoped)
            .AddAuthorizersWithScopedLifetime();
    }

    /// <summary>
    /// Discovers and registers authorizers from the configured assemblies
    /// using a scoped service lifetime.
    /// </summary>
    /// <param name="featureBuilder">
    /// The Authorization feature builder containing the assemblies to scan
    /// and the service collection used for registration.
    /// </param>
    /// <returns>
    /// The same <see cref="AuthorizationRelayFeatureBuilder"/> instance
    /// after authorizer registration is completed.
    /// </returns>
    /// <remarks>
    /// This method scans the configured assemblies for concrete, non-abstract,
    /// non-generic-type-definition classes that implement
    /// <see cref="IAuthorizer{TRequest}"/>.
    ///
    /// Each discovered authorizer is registered using its corresponding
    /// closed generic authorizer interface and its implementation type.
    /// Assemblies that published source-generated registrations are skipped, because their
    /// authorizers are already registered by the generated code.
    /// </remarks>
    private static AuthorizationRelayFeatureBuilder AddAuthorizersWithScopedLifetime(this AuthorizationRelayFeatureBuilder featureBuilder)
    {
        var authorizerInterface = typeof(IAuthorizer<>);

        var registrations = featureBuilder.Assemblies
            .Where(assembly => !featureBuilder.SourceGeneratedAssemblies.Contains(assembly))
            .SelectMany(static assembly => assembly.GetTypes())
            .Where(static type =>
                type is { IsClass: true, IsAbstract: false } &&
                !type.IsGenericTypeDefinition)
            .SelectMany(type => type
                .GetInterfaces()
                .Where(@interface =>
                    @interface.IsGenericType &&
                    @interface.GetGenericTypeDefinition() == authorizerInterface)
                .Select(@interface => new
                {
                    Authorizer = @interface,
                    Implementation = type
                }));

        foreach (var registration in registrations)
        {
            featureBuilder.Services
                .AddScoped(registration.Authorizer, registration.Implementation);
        }

        return featureBuilder;
    }
}
