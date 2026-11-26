using FluentAssertions;
using MicroWeave.Core.Results;

namespace MicroWeave.Core.UnitTests.Results;

public sealed class ResultTests
{
    private static readonly Error InvalidInput = new("input.invalid", "Invalid input.", ErrorKind.Validation);

    [Fact]
    public void Success_WithoutValue_HasNoError()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Failure_WithoutValue_PreservesError()
    {
        var result = Result.Failure(InvalidInput);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeSameAs(InvalidInput);
    }

    [Fact]
    public void Success_WithDefaultValueType_PreservesValue()
    {
        var result = Result<int>.Success(0);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        result.Error.Should().BeNull();
    }

    [Fact]
    public void Failure_WithValueType_PreservesErrorAndRejectsValueAccess()
    {
        var result = Result<int>.Failure(InvalidInput);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().BeSameAs(InvalidInput);
        FluentActions.Invoking(() => result.Value).Should().ThrowExactly<InvalidOperationException>();
    }

    [Fact]
    public void Success_WithNullValue_Throws()
    {
        FluentActions.Invoking(() => Result<string>.Success(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    [Fact]
    public void Failure_WithNullError_Throws()
    {
        FluentActions.Invoking(() => Result.Failure(null!)).Should().ThrowExactly<ArgumentNullException>();
        FluentActions.Invoking(() => Result<int>.Failure(null!)).Should().ThrowExactly<ArgumentNullException>();
    }

    [Theory]
    [InlineData("", "Invalid input.", "code")]
    [InlineData("input.invalid", " ", "message")]
    public void Error_WithBlankField_Throws(string code, string message, string parameter)
    {
        FluentActions.Invoking(() => new Error(code, message, ErrorKind.Validation))
            .Should().ThrowExactly<ArgumentException>().WithParameterName(parameter);
    }
}
