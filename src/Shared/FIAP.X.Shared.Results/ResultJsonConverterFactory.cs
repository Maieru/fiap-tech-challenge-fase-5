using System.Text.Json;
using System.Text.Json.Serialization;

namespace FIAP.X.Shared.Results;

internal sealed class ResultJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(Result<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(
            typeof(ResultJsonConverter<>).MakeGenericType(typeToConvert.GetGenericArguments()))!;

    private sealed class ResultJsonConverter<T> : JsonConverter<Result<T>> where T : notnull
    {
        public override Result<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var payload = JsonSerializer.Deserialize<ResultPayload>(ref reader, options);
            if (payload?.IsSuccess is null || payload.Error is null)
            {
                throw new JsonException("A result requires IsSuccess and Error.");
            }

            if (payload.IsSuccess.Value)
            {
                if (payload.Error.Code != ErrorCode.None ||
                    payload.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                {
                    throw new JsonException("A successful result requires a value and ErrorCode.None.");
                }

                var value = payload.Value.Deserialize<T>(options);
                return value is null
                    ? throw new JsonException("A successful result requires a non-null value.")
                    : Result<T>.Success(value);
            }

            if (payload.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
            {
                throw new JsonException("A failed result cannot contain a value.");
            }

            try
            {
                return Result<T>.Failure(payload.Error);
            }
            catch (ArgumentException error)
            {
                throw new JsonException("A failed result requires a valid error.", error);
            }
        }

        public override void Write(Utf8JsonWriter writer, Result<T> value, JsonSerializerOptions options)
        {
            var payload = new ResultPayload
            {
                IsSuccess = value.IsSuccess,
                Value = value.IsSuccess
                    ? JsonSerializer.SerializeToElement(value.Value, options)
                    : JsonSerializer.SerializeToElement<object?>(null, options),
                Error = value.Error
            };

            JsonSerializer.Serialize(writer, payload, options);
        }

        private sealed class ResultPayload
        {
            public bool? IsSuccess { get; init; }
            public JsonElement Value { get; init; }
            public Error? Error { get; init; }
        }
    }
}