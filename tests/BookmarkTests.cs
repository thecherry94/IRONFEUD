using System.Collections.Generic;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using Xunit;

namespace IronFeud.Tests;

/// <summary>A bookmark must bring back the battle it was written in: the replay diagnostics depend on it.</summary>
public class BookmarkTests
{
    [Fact]
    public void ABookmark_SurvivesItsTextForm()
    {
        var mark = new Bookmark(WatchKind.Lance, "nml", 7, 3, 42.25f, "Alpha-1", -12.5f, 88.1f, new Dictionary<string, Personality> { ["Bravo-4"] = Personality.Brawler });
        var back = Bookmark.Parse("4 2026-12-13_10:00 " + mark.Format());
        Assert.Equal(mark.Format(), back.Format());
        Assert.Equal(Personality.Brawler, back.Personalities["Bravo-4"]);
        Assert.Contains("--seed=7 --round=3 --select=Alpha-1 --at=32", back.Command);
    }

    [Fact]
    public void TheSameBookmark_PlaysTheSameBattle()
    {
        var mark = new Bookmark(WatchKind.Lance, "nml", 5, 2, 20f, "Bravo-1", 0f, 0f, new Dictionary<string, Personality> { ["Alpha-2"] = Personality.Sniper });
        BattleSim a = mark.Battle(), b = mark.Battle();
        for (int i = 0; i < 20 * 120; i++) { a.Step(1f / 120f); b.Step(1f / 120f); }
        for (int i = 0; i < a.Units.Count; i++)
        {
            Assert.Equal(a.Units[i].Name, b.Units[i].Name);
            Assert.Equal(a.Units[i].Position, b.Units[i].Position);
        }
        Assert.Equal(Personality.Sniper, a.Units[1].Ai!.Personality);
    }
}
