using StrataCore.Domain.Common;

namespace StrataCore.Tests.Domain;

public sealed class ResultTests
{
    [Fact]
    public void Success_WithValue_ExposesValue()
    {
        var result = Result.Success(42);

        Assert.True(result.Succeeded);
        Assert.Equal(42, result.Value);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Value_OnFailure_Throws()
    {
        Result<int> result = Error.NotFound("Thing.NotFound", "Not found.");

        Assert.True(result.Failed);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void FirstError_OnSuccess_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Result.Success().FirstError);
    }

    [Fact]
    public void Failure_WithNoErrors_Throws()
    {
        Assert.Throws<ArgumentException>(() => Result.Failure([]));
    }

    [Fact]
    public void From_FailedResult_KeepsErrors()
    {
        var failed = Result.Failure([Error.Validation("A", "a"), Error.Validation("B", "b")]);

        var converted = Result<string>.From(failed);

        Assert.Equal(["A", "B"], converted.Errors.Select(e => e.Code));
    }

    [Fact]
    public void From_SuccessfulResult_Throws()
    {
        Assert.Throws<ArgumentException>(() => Result<string>.From(Result.Success()));
    }
}
