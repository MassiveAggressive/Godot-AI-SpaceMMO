using SpaceMMO.Shared.Gameplay;

namespace SpaceMMO.Tests;

public class PilotLevelsTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(299, 2)]
    [InlineData(300, 3)]
    [InlineData(700, 4)]
    [InlineData(long.MaxValue, PilotLevels.MaxLevel)]
    public void Level_follows_experience(long xp, int level) => Assert.Equal(level, PilotLevels.LevelOf(xp));

    [Fact]
    public void Thresholds_grow()
    {
        Assert.Equal(0, PilotLevels.XpFor(1));
        for (var level = 2; level <= PilotLevels.MaxLevel; level++)
            Assert.True(PilotLevels.XpFor(level) > PilotLevels.XpFor(level - 1));
    }
}
