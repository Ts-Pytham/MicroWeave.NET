using BlueprintService.Application.PutEntry;
using FluentAssertions;

namespace BlueprintService.UnitTests;

public sealed class PutEntryRequestTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("Example", true)]
    public async Task Entry_RequiresValue(string value, bool valid)
    {
        var result = await new PutEntryRequestValidator().ValidateAsync(
            new PutEntryRequest(Guid.NewGuid(), value), TestContext.Current.CancellationToken);
        result.IsValid.Should().Be(valid);
    }
}
