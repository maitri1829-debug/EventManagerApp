namespace EventManagement.Application.Common;

public class NotFoundException(string message) : Exception(message);

public class ForbiddenException(string message = "You do not have permission to perform this action.") : Exception(message);

public class UnauthorizedException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

/// <summary>Raised by the unit of work when optimistic concurrency or a unique index rejects a write.</summary>
public class ConcurrencyConflictException() : Exception("The data was changed by another request. Please try again.");

public class ValidationException : Exception
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationException(string field, string message) : base(message)
        => Errors = new Dictionary<string, string[]> { [field] = new[] { message } };

    public ValidationException(IDictionary<string, string[]> errors) : base("One or more validation errors occurred.")
        => Errors = errors;
}
