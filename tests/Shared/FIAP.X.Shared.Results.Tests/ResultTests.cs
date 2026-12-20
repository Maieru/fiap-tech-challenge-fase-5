using System.Text.Json;
using Xunit;

namespace FIAP.X.Shared.Results.Tests;

public sealed class ResultTests
{
    [Fact]
    public void Successful_result_round_trips_with_web_json_options()
    {
        var json = JsonSerializer.Serialize(Result<int>.Success(0), JsonSerializerOptions.Web);

        var result = JsonSerializer.Deserialize<Result<int>>(json, JsonSerializerOptions.Web);

        Assert.NotNull(result);
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_round_trips_with_a_null_json_value_even_for_value_types()
    {
        var error = Error.Conflict("An archive already exists.");
        var json = JsonSerializer.Serialize(Result<int>.Failure(error));

        using var document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("Value").ValueKind);

        var result = JsonSerializer.Deserialize<Result<int>>(json);
        Assert.NotNull(result);
        Assert.False(result.IsSuccess);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Factories_reject_invalid_results()
    {
        Assert.Throws<ArgumentNullException>(() => Result<string>.Success(null!));
        Assert.Throws<ArgumentException>(() => Result<string>.Failure(Error.None));
    }

    [Theory]
    [InlineData("""{"IsSuccess":true,"Value":"video","Error":{"Code":2,"Description":"Missing"}}""")]
    [InlineData("""{"IsSuccess":true,"Value":null,"Error":{"Code":0,"Description":"None"}}""")]
    [InlineData("""{"IsSuccess":false,"Value":"video","Error":{"Code":2,"Description":"Missing"}}""")]
    [InlineData("""{"IsSuccess":false,"Value":null,"Error":{"Code":0,"Description":"None"}}""")]
    [InlineData("""{"IsSuccess":false,"Value":null,"Error":{"Code":99,"Description":"Unknown"}}""")]
    public void Deserialization_rejects_inconsistent_results(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Result<string>>(json));
    }
}
