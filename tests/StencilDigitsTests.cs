using System.Linq;
using IronFeud.Logic.Core;
using Xunit;

namespace IronFeud.Tests;

/// <summary>Unit numbers on the hull: a block font, so a number reads the same on every chassis.</summary>
public class StencilDigitsTests
{
    private static string Row(string text, int row) =>
        new(Enumerable.Range(0, StencilDigits.Columns(text.Length)).Select(c => StencilDigits.On(text, c, row) ? '#' : '.').ToArray());

    [Fact]
    public void EveryDigit_IsDistinct_AndFillsItsCell()
    {
        var shapes = Enumerable.Range(0, 10).Select(d =>
            string.Concat(from y in Enumerable.Range(0, StencilDigits.Height) from x in Enumerable.Range(0, StencilDigits.Width) select StencilDigits.On(d, x, y) ? '#' : '.')).ToList();
        Assert.Equal(10, shapes.Distinct().Count());
        foreach (string s in shapes) Assert.InRange(s.Count(c => c == '#'), 9, 22);
        for (int d = 0; d < 10; d++)
        {
            Assert.Contains(Enumerable.Range(0, StencilDigits.Width), x => StencilDigits.On(d, x, 0));
            Assert.Contains(Enumerable.Range(0, StencilDigits.Width), x => StencilDigits.On(d, x, StencilDigits.Height - 1));
        }
    }

    [Fact]
    public void ANumber_ReadsLeftToRight_WithMarginsAndAGap()
    {
        // "17": the 1's stem at the left, the 7's bar across the top right.
        Assert.Equal(13, StencilDigits.Columns(2));
        Assert.Equal(".............", Row("17", 0));
        Assert.Equal("...#...#####.", Row("17", 1));
        Assert.Equal("..###...#....", Row("17", StencilDigits.Rows - 2));
        Assert.Equal(".............", Row("17", StencilDigits.Rows - 1));
        Assert.False(StencilDigits.On(4, 9, 0));
        Assert.False(StencilDigits.On(12, 0, 0));
    }
}
