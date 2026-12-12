using SpaceMMO.Shared.Social;

namespace SpaceMMO.Tests;

public class SocialRulesTests
{
    [Theory]
    [InlineData("Demir Kartallar", true)]
    [InlineData("Işık_Filosu-2", true)]
    [InlineData("ab", false)]
    [InlineData(" Boşluk", false)]
    [InlineData("İki  boşluk", false)]
    [InlineData("Yirmi karakteri aşan klan", false)]
    [InlineData("Klan!", false)]
    public void Clan_names(string name, bool valid) => Assert.Equal(valid, SocialRules.IsValidClanName(name));

    [Theory]
    [InlineData("DK", true)]
    [InlineData("NOX1", true)]
    [InlineData("D", false)]
    [InlineData("NOXIA", false)]
    [InlineData("dk", false)]
    [InlineData("Ş2", false)]
    public void Clan_tags(string tag, bool valid) => Assert.Equal(valid, SocialRules.IsValidClanTag(tag));

    [Fact]
    public void Chat_is_cleaned_and_cut()
    {
        Assert.Equal("", SocialRules.CleanChat("   \n\t "));
        Assert.Equal("selam dünya", SocialRules.CleanChat("  selam\u0007 dünya\n"));
        Assert.Equal(SocialRules.MaxChatLength, SocialRules.CleanChat(new string('a', 500)).Length);
    }
}
