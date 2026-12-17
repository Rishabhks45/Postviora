namespace Postviora.Api.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);

public class UnauthorizedException(string message = "Unauthorized access.") : Exception(message);

public class ForbiddenException(string message = "You do not have permission to access this resource.") : Exception(message);

public class ValidationException : Exception
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(string message) : base(message)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationException(IReadOnlyDictionary<string, string[]> errors) : base("One or more validation failures have occurred.")
    {
        Errors = errors;
    }
}
