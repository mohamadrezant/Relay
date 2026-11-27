using System.Collections;

namespace Relay.Authorization.Exceptions;

/// <summary>
/// Represents an exception that occurs when access to a requested operation is denied.
/// </summary>
/// <remarks>
/// This exception contains the name of the operation for which access was denied
/// and the associated error message.
///
/// The operation-specific error is also exposed through the
/// <see cref="Exception.Data"/> property.
/// </remarks>
public sealed class AccessDeniedException : Exception
{
    /// <summary>
    /// The default error message used when no specific reason is provided.
    /// </summary>
    public const string DefaultMessage = "You do not have access to this resource.";

    private readonly Dictionary<string, string> _operationErrors = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessDeniedException"/> class.
    /// </summary>
    /// <param name="operationName">
    /// The name of the operation for which access was denied.
    /// </param>
    /// <param name="error">
    /// The reason access was denied. Defaults to <see cref="DefaultMessage"/>
    /// when <see langword="null"/> or whitespace.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="operationName"/> is <see langword="null"/>,
    /// empty, or consists only of whitespace characters.
    /// </exception>
    public AccessDeniedException(string operationName, string? error)
        : base("Access to the requested operation was denied.")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName, nameof(operationName));

        _operationErrors.TryAdd(
            operationName,
            string.IsNullOrWhiteSpace(error) ? DefaultMessage : error);
    }

    /// <summary>
    /// Gets the operation-specific errors associated with this exception.
    /// </summary>
    /// <value>
    /// A dictionary containing operation names and their corresponding
    /// authorization error messages.
    /// </value>
    public override IDictionary Data => _operationErrors;

    /// <summary>
    /// Gets the HTTP status code associated with the authorization failure.
    /// </summary>
    /// <value>
    /// The HTTP 403 Forbidden status code.
    /// </value>
    public int Code { get; } = 403;
}
