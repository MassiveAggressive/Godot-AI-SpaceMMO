using SpaceMMO.Shared.Validation;

namespace SpaceMMO.Tests;

public class PlayerNameTests
{
    [Theory]
    [InlineData("Abc", true)]
    [InlineData("Pilot_42", true)]
    [InlineData("Ömer-1", true)]
    [InlineData("ab", false)]
    [InlineData("seventeen_chars_x", false)]
    [InlineData("has space", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Player_name_validation(string? name, bool valid)
    {
        Assert.Equal(valid, PlayerName.IsValid(name));
    }
}
