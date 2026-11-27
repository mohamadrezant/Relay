using Relay.Authorization.Exceptions;

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Relay.Authorization;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// Represents the outcome of an authorization operation.
/// </summary>
/// <remarks>
/// An authorization result indicates whether an operation is permitted.
/// A failed result contains the operation name and an associated
/// <see cref="AccessDeniedException"/>.
/// Use <see cref="Success"/> to create a successful result and
/// <see cref="Failed"/> to create a failed result.
/// </remarks>
public sealed record AuthorizationResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AuthorizationResult"/> class
    /// representing a successful authorization.
    /// </summary>
    private AuthorizationResult() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthorizationResult"/> class
    /// representing a failed authorization.
    /// </summary>
    /// <param name="operationName">
    /// The name of the operation for which access was denied.
    /// </param>
    /// <param name="error">
    /// The reason access was denied.
    /// </param>
    public AuthorizationResult(string operationName, string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName, nameof(operationName));

        OperationName = operationName;
        Exception = new AccessDeniedException(operationName, error);
    }

    /// <summary>
    /// Gets a value indicating whether access to the requested operation is granted.
    /// </summary>
    /// <value>
    /// <see langword="true"/> if access is granted; otherwise,
    /// <see langword="false"/>.
    /// </value>
    public bool HasAccess { get; private set; }

    /// <summary>
    /// Gets the name of the operation associated with the authorization result.
    /// </summary>
    public string OperationName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the exception associated with the authorization failure.
    /// </summary>
    /// <value>
    /// The associated <see cref="AccessDeniedException"/>,
    /// or <see langword="null"/> if authorization succeeded.
    /// </value>
    public AccessDeniedException Exception { get; private set; }

    /// <summary>
    /// Throws the associated exception if authorization failed.
    /// </summary>
    /// <exception cref="AccessDeniedException">
    /// Thrown when access to the requested operation is denied.
    /// </exception>
    [System.Diagnostics.DebuggerNonUserCode]
    public void ThrowOnFailure()
    {
        if (HasAccess)
            return;

        if (Exception is not null)
            throw Exception;

        throw new InvalidOperationException(
            "The authorization result represents a failure but contains no associated exception.");
    }

    /// <summary>
    /// Creates a successful authorization result.
    /// </summary>
    /// <returns>
    /// An <see cref="AuthorizationResult"/> indicating that access is granted.
    /// </returns>
    public static AuthorizationResult Success()
        => new()
        {
            HasAccess = true,
        };

    /// <summary>
    /// Creates a failed authorization result.
    /// </summary>
    /// <param name="operationName">
    /// The name of the operation for which access is denied.
    /// </param>
    /// <param name="error">
    /// The reason access is denied. Defaults to <see langword="null"/>.
    /// </param>
    /// <returns>
    /// An <see cref="AuthorizationResult"/> indicating that access is denied.
    /// </returns>
    public static AuthorizationResult Failed(string operationName, string error = null)
    {
        return new()
        {
            HasAccess = false,
            OperationName = operationName,
            Exception = new AccessDeniedException(operationName, error),
        };
    }
}
