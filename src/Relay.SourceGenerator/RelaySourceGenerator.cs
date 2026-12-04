using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Relay.SourceGenerator;

/// <summary>
/// Source generator that discovers Relay handlers, validators, authorizers, and mapping profiles
/// and generates compile-time registrations for dependency injection and AOT support.
/// </summary>
/// <remarks>
/// The generated assembly module publishes its registrations through
/// <c>Relay.FeatureBuilder.Abstractions.RelayRegistrationRegistry</c> from a module initializer,
/// so Relay applies them when the assembly is loaded, without scanning types at runtime.
/// Implementations are registered exactly like the reflection-based discovery: handlers,
/// validators, and authorizers with scoped lifetime, mapping profiles with singleton lifetime.
/// Pipeline behaviors are not generated because they are registered explicitly with <c>UsePipeline</c>.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public class RelaySourceGenerator : IIncrementalGenerator
{
    private const string GeneratedFileName = "Relay.GeneratedRegistrations.g.cs";

    // Interface identities (namespace + metadata name, matching the declared contract namespaces)
    // to detect with their registration lifetime
    private const string CommandHandler = "Relay.Dispatcher.Contracts.Commands.ICommandHandler`2";
    private const string QueryHandler = "Relay.Dispatcher.Contracts.Queries.IQueryHandler`2";
    private const string NotificationHandler = "Relay.Dispatcher.Contracts.Notifications.INotificationHandler`1";
    private const string EventListener = "Relay.Dispatcher.Contracts.Events.IEventListener`1";
    private const string Validator = "Relay.Validation.IValidator`1";
    private const string Authorizer = "Relay.Authorization.IAuthorizer`1";
    private const string MappingProfile = "Relay.Mapper.IMappingProfile`2";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var registrations = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsCandidateClass(node),
                transform: static (ctx, _) => GetRegistrations(ctx))
            .Where(static registrations => registrations is not null)
            .SelectMany(static (registrations, _) => registrations!.Value)
            .WithComparer(RegistrationComparer.Instance)
            .Collect();

        context.RegisterSourceOutput(registrations, static (spc, items) => GenerateRegistrations(spc, items));
    }

    private static bool IsCandidateClass(SyntaxNode node)
    {
        return node is ClassDeclarationSyntax classDeclaration &&
               classDeclaration.BaseList?.Types.Count > 0;
    }

    /// <summary>
    /// Returns the registrations declared by the candidate class: one entry per Relay interface
    /// it implements, or <see langword="null"/> when the class implements none of them.
    /// </summary>
    private static ImmutableArray<Registration>? GetRegistrations(GeneratorSyntaxContext context)
    {
        var classDeclaration = (ClassDeclarationSyntax)context.Node;

        if (context.SemanticModel.GetDeclaredSymbol(classDeclaration) is not INamedTypeSymbol type)
            return null;

        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic)
            return null;

        // open generic implementations cannot be registered against closed interfaces
        if (type.IsGenericType && type.TypeParameters.Length > 0)
            return null;

        var typeDisplay = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

        var builder = ImmutableArray.CreateBuilder<Registration>();

        foreach (var @interface in type.AllInterfaces)
        {
            if (GetInterfaceIdentity(@interface) is not { } identity)
                continue;

            var lifetime = identity switch
            {
                CommandHandler or QueryHandler or NotificationHandler or EventListener => "Scoped",
                Validator or Authorizer => "Scoped",
                MappingProfile => "Singleton",
                _ => null
            };

            if (lifetime is null)
                continue;

            // interfaces with type parameters cannot be registered from a non-generic context
            if (@interface.TypeArguments.Any(static argument => argument.TypeKind == TypeKind.TypeParameter))
                continue;

            builder.Add(new Registration(
                lifetime,
                @interface.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                typeDisplay));
        }

        return builder.Count == 0 ? null : builder.ToImmutable();
    }

    /// <summary>
    /// Returns the identity of the original interface definition as its namespace and metadata name,
    /// which matches the metadata names used by runtime discovery.
    /// </summary>
    private static string GetInterfaceIdentity(INamedTypeSymbol @interface)
    {
        var definition = @interface.OriginalDefinition;

        if (definition.ContainingType is not null)
            return null;

        var @namespace = definition.ContainingNamespace;

        // global namespace types cannot be Relay contracts
        if (@namespace is null || @namespace.IsGlobalNamespace)
            return null;

        return $"{@namespace.ToDisplayString()}.{definition.MetadataName}";
    }

    private static void GenerateRegistrations(SourceProductionContext context, ImmutableArray<Registration> registrations)
    {
        if (registrations.IsDefaultOrEmpty)
            return;

        var calls = new StringBuilder();

        foreach (var registration in registrations
            .Distinct(RegistrationComparer.Instance)
            .OrderBy(static registration => registration.Lifetime, StringComparer.Ordinal)
            .ThenBy(static registration => registration.ImplementationType, StringComparer.Ordinal)
            .ThenBy(static registration => registration.ServiceType, StringComparer.Ordinal))
        {
            // the descriptor API lives in Microsoft.Extensions.DependencyInjection.Abstractions,
            // so generated code compiles without the container implementation package
            calls.Append("                services.Add(global::Microsoft.Extensions.DependencyInjection.ServiceDescriptor.")
                .Append(registration.Lifetime)
                .Append("(typeof(").Append(registration.ServiceType).Append("), typeof(")
                .Append(registration.ImplementationType)
                .AppendLine(")));");
        }

        var sourceText = $$"""
// <auto-generated />
#pragma warning disable
namespace Relay.Generated
{
    /// <summary>
    /// Generated Relay registrations for this assembly.
    /// </summary>
    /// <remarks>
    /// This type is generated by Relay.SourceGenerator and is published to Relay through a module initializer.
    /// </remarks>
    internal static class RelayRegistrations
    {
        [global::System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Initialize()
        {
            global::Relay.FeatureBuilder.Abstractions.RelayRegistrationRegistry.Register(
                typeof(RelayRegistrations).Assembly,
                static services =>
                {
{{calls}}
                });
        }
    }
}
""";

        context.AddSource(GeneratedFileName, sourceText);
    }

    private sealed class Registration : IEquatable<Registration>
    {
        public Registration(string lifetime, string serviceType, string implementationType)
        {
            Lifetime = lifetime;
            ServiceType = serviceType;
            ImplementationType = implementationType;
        }

        public string Lifetime { get; }

        public string ServiceType { get; }

        public string ImplementationType { get; }

        public bool Equals(Registration other)
            => other is not null &&
               Lifetime == other.Lifetime &&
               ServiceType == other.ServiceType &&
               ImplementationType == other.ImplementationType;

        public override bool Equals(object obj)
            => Equals(obj as Registration);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + (Lifetime?.GetHashCode() ?? 0);
                hash = (hash * 31) + (ServiceType?.GetHashCode() ?? 0);
                hash = (hash * 31) + (ImplementationType?.GetHashCode() ?? 0);
                return hash;
            }
        }
    }

    private sealed class RegistrationComparer : IEqualityComparer<Registration>
    {
        public static readonly RegistrationComparer Instance = new();

        public bool Equals(Registration x, Registration y)
            => x is not null && y is not null &&
               x.Lifetime == y.Lifetime &&
               x.ServiceType == y.ServiceType &&
               x.ImplementationType == y.ImplementationType;

        public int GetHashCode(Registration obj)
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + (obj.Lifetime?.GetHashCode() ?? 0);
                hash = (hash * 31) + (obj.ServiceType?.GetHashCode() ?? 0);
                hash = (hash * 31) + (obj.ImplementationType?.GetHashCode() ?? 0);
                return hash;
            }
        }
    }
}
