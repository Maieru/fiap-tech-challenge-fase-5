using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace FIAP.X.Shared.Results;

[JsonConverter(typeof(ResultJsonConverterFactory))]
public sealed class Result<T> where T : notnull
{
    private Result(bool isSuccess, T? value, Error error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess { get; }

    public T? Value { get; }

    public Error Error { get; }

    public static Result<T> Success(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Result<T>(true, value, Error.None);
    }

    public static Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (error.Code == ErrorCode.None || !Enum.IsDefined(error.Code))
        {
            throw new ArgumentException("A failed result requires a valid error code other than None.", nameof(error));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(error.Description, nameof(error));
        return new Result<T>(false, default, error);
    }
}