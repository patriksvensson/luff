using Luff.Server.Features;
using Shouldly;
using Xunit;

namespace Luff.Server.Tests.Deployments;

public sealed class DeploymentNotesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\n")]
    public void Should_Treat_Nothing_Worth_Keeping_As_Null(string? value)
    {
        // Given, When
        var result = DeploymentNotes.Title(value);

        // Then
        result.ShouldBeNull();
    }

    [Fact]
    public void Should_Normalize_Carriage_Returns_To_Line_Feeds()
    {
        // Given, When
        var result = DeploymentNotes.Description("first\r\nsecond\rthird");

        // Then
        result.ShouldBe("first\nsecond\nthird");
    }

    [Fact]
    public void Should_Keep_Text_That_Fits_Untouched()
    {
        // Given, When
        var result = DeploymentNotes.Title("Fix checkout race condition");

        // Then
        result.ShouldBe("Fix checkout race condition");
    }

    [Fact]
    public void Should_Truncate_To_Exactly_The_Limit()
    {
        // Given
        var value = new string('t', DeploymentNotes.TitleLimit + 1);

        // When
        var result = DeploymentNotes.Title(value);

        // Then
        result.ShouldSatisfyAllConditions(
            title => title!.Length.ShouldBe(DeploymentNotes.TitleLimit),
            title => title!.ShouldEndWith("..."),
            title => title!.ShouldStartWith(new string('t', DeploymentNotes.TitleLimit - 3)));
    }

    [Fact]
    public void Should_Not_Split_An_Astral_Character_When_Truncating()
    {
        // Given
        var value = new string('t', DeploymentNotes.TitleLimit - 4) + "\U0001F680" + new string('t', 10);

        // When
        var result = DeploymentNotes.Title(value);

        // Then
        result.ShouldSatisfyAllConditions(
            title => title.ShouldBe(new string('t', DeploymentNotes.TitleLimit - 4) + "..."),
            title => title!.Any(char.IsSurrogate).ShouldBeFalse());
    }
}
