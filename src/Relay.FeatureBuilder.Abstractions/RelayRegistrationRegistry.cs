using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Relay.FeatureBuilder.Abstractions;

/// <summary>
/// Collects source-generated Relay registrations published by assemblies compiled with
/// <c>Relay.SourceGenerator</c>, so registration can happen without scanning types at runtime.
/// </summary>
/// <remarks>
/// Assemblies that carry source-generated registrations publish them from a module initializer,
/// which runs when the assembly is loaded. Discovery therefore only sees assemblies that have
/// already been loaded, exactly like the reflection-based assembly scanning.
/// </remarks>
public static class RelayRegistrationRegistry
{
    private static readonly ConcurrentDictionary<Assembly, Action<IServiceCollection>> Registrations = [];

    /// <summary>
    /// Publishes the source-generated registrations of the specified assembly.
    /// </summary>
    /// <param name="assembly">The assembly that owns the generated registrations.</param>
    /// <param name="registrations">The generated registrations to apply to the service collection.</param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="assembly"/> or <paramref name="registrations"/> is <see langword="null"/>.
    /// </exception>
    public static void Register(Assembly assembly, Action<IServiceCollection> registrations)
    {
        ArgumentNullException.ThrowIfNull(assembly, nameof(assembly));
        ArgumentNullException.ThrowIfNull(registrations, nameof(registrations));

        Registrations[assembly] = registrations;
    }

    /// <summary>
    /// Applies the published source-generated registrations of the specified assemblies.
    /// </summary>
    /// <param name="services">The service collection receiving the generated registrations.</param>
    /// <param name="assemblies">The assemblies selected for implementation discovery.</param>
    /// <returns>The assemblies that published generated registrations and were applied.</returns>
    internal static IReadOnlySet<Assembly> Apply(IServiceCollection services, IEnumerable<Assembly> assemblies)
    {
        var applied = new HashSet<Assembly>();

        foreach (var assembly in assemblies)
        {
            if (!Registrations.TryGetValue(assembly, out var registrations))
                continue;

            registrations(services);

            applied.Add(assembly);
        }

        return applied;
    }
}
