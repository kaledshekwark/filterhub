namespace FilterHub.Application.Common;

/// <summary>Base type for expected failures. The API's global handler maps each subtype to a status code.</summary>
public abstract class AppException(string message) : Exception(message);

public sealed class NotFoundException(string message) : AppException(message);

public sealed class ConflictException(string message) : AppException(message);

public sealed class InvalidCredentialsException() : AppException("The email or password is incorrect.");

public sealed class AccountLockedException(DateTimeOffset lockedUntil)
    : AppException("The account is locked after too many failed logins. Try again later.")
{
    public DateTimeOffset LockedUntil { get; } = lockedUntil;
}

public sealed class InvalidRefreshTokenException() : AppException("The refresh token is missing, expired or revoked.");

/// <summary>The request is well formed but its content cannot be accepted (400).</summary>
public sealed class InvalidInputException(string message) : AppException(message);
