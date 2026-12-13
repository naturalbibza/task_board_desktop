namespace TaskBoard.Core.Tests;

public sealed class ApiVersionPolicyTests
{
    [Theory]
    [InlineData("2.0", true)]
    [InlineData("2.1", true)]
    [InlineData("1.0", false)]
    [InlineData("3.0", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not-a-version", false)]
    public void IsCompatible_ChecksMajorVersion(string? version, bool expected)
    {
        Assert.Equal(expected, ApiVersionPolicy.IsCompatible(version));
    }
}
