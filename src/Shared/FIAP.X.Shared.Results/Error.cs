namespace FIAP.X.Shared.Results;

public sealed record Error(string Description, ErrorCode Code = ErrorCode.BadRequest)
{
    public static Error None { get; } = new("No error occurred.", ErrorCode.None);

    public static Error BadRequest(string description) => new(description, ErrorCode.BadRequest);
    public static Error NotFound(string description) => new(description, ErrorCode.NotFound);
    public static Error Unauthorized(string description) => new(description, ErrorCode.Unauthorized);
    public static Error Forbidden(string description) => new(description, ErrorCode.Forbidden);
    public static Error Conflict(string description) => new(description, ErrorCode.Conflict);
    public static Error UnprocessableEntity(string description) => new(description, ErrorCode.UnprocessableEntity);
    public static Error InternalServerError(string description) => new(description, ErrorCode.InternalServerError);
}