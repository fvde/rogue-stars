using RogueStars.Rules.Core;

namespace RogueStars.Rules.Tests.Run;

/// <summary>Out-of-run skill texts: the numbers level-ups change are marked (the client colours them).</summary>
public class SkillTextMarkTests
{
    [Fact]
    public void MarkChanged_MarksOnlyTheNumbersThatDiffer()
    {
        string a = "On hit: 30% chance to apply 2 Bleed.", b = "On hit: 45% chance to apply 2 Bleed.";
        Assert.Equal("On hit: " + SkillText.LevelStart + "30%" + SkillText.LevelEnd + " chance to apply 2 Bleed.", SkillText.MarkChanged(a, b));
        Assert.Equal(a, SkillText.MarkChanged(a, a));
        Assert.Equal(a, SkillText.MarkChanged(a, null));
        Assert.Equal(a, SkillText.MarkChanged(a, "Something else entirely 5."));
    }
}
