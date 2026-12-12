using SpaceMMO.Shared.Account;
using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class AccountRulesTests
{
    [Theory]
    [InlineData("abc", true)]
    [InlineData("Pilot_42", true)]
    [InlineData("a-b-c", true)]
    [InlineData("ab", false)]
    [InlineData("abcdefghijklmnopqrstu", false)] // 21
    [InlineData("şule", false)]                  // usernames are ASCII only
    [InlineData("with space", false)]
    [InlineData(null, false)]
    public void Usernames(string? username, bool valid) => Assert.Equal(valid, AccountRules.IsValidUsername(username));

    [Theory]
    [InlineData("12345678", true)]
    [InlineData("1234567", false)]
    [InlineData(null, false)]
    public void Passwords(string? password, bool valid) => Assert.Equal(valid, AccountRules.IsValidPassword(password));

    [Fact]
    public void Names_compare_case_insensitively() =>
        Assert.Equal(AccountRules.Normalize(" Ali "), AccountRules.Normalize("ALI"));

    [Fact]
    public void Factions_are_valid_and_named()
    {
        Assert.Equal(3, Factions.All.Count);
        Assert.All(Factions.All, f => Assert.True(Factions.IsValid(f)));
        Assert.All(Factions.All, f => Assert.NotEqual("?", Factions.Name(f)));
        Assert.False(Factions.IsValid((Faction)0));
        Assert.False(Factions.IsValid((Faction)9));
    }
}
