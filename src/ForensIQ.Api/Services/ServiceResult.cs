namespace ForensIQ.Api.Services;

/// <summary>An expected failure that a controller maps to an RFC 7807 response.</summary>
public sealed record ServiceError(int StatusCode, string Title, string Detail);

/// <summary>Result of an application-service operation. Expected failures are values, not exceptions.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification = "Strongly typed factories keep every call site explicit about the success value type.")]
public sealed class ServiceResult<T>
{
    private ServiceResult(T? value, ServiceError? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public ServiceError? Error { get; }

    public bool Succeeded => Error is null;

    public static ServiceResult<T> Ok(T value) => new(value, null);

    public static ServiceResult<T> Fail(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ServiceResult<T>(default, error);
    }

    public static ServiceResult<T> Fail(int statusCode, string title, string detail) =>
        Fail(new ServiceError(statusCode, title, detail));
}
