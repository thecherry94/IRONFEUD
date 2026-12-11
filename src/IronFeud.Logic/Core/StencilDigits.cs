namespace IronFeud.Logic.Core;

/// <summary>A 5 x 7 block font for unit numbers painted on the hull (digits only), row 0 at the top.</summary>
public static class StencilDigits
{
    public const int Width = 5, Height = 7;

    private static readonly string[] Glyphs =
    {
        "01110 10001 10011 10101 11001 10001 01110",
        "00100 01100 00100 00100 00100 00100 01110",
        "01110 10001 00001 00010 00100 01000 11111",
        "11110 00001 00001 01110 00001 00001 11110",
        "00010 00110 01010 10010 11111 00010 00010",
        "11111 10000 11110 00001 00001 10001 01110",
        "00110 01000 10000 11110 10001 10001 01110",
        "11111 00001 00010 00100 01000 01000 01000",
        "01110 10001 10001 01110 10001 10001 01110",
        "01110 10001 10001 01111 00001 00010 01100",
    };

    /// <summary>Whether the cell (x from the left, y from the top) of a digit 0-9 is painted.</summary>
    public static bool On(int digit, int x, int y) =>
        digit is >= 0 and <= 9 && x is >= 0 and < Width && y is >= 0 and < Height && Glyphs[digit][y * (Width + 1) + x] == '1';

    /// <summary>Cells across for a number of that many digits: the digits, a column between them, a margin each side.</summary>
    public static int Columns(int digits) => digits * Width + (digits - 1) + 2;

    public const int Rows = Height + 2;

    /// <summary>Whether a cell of the whole marking (margins included) is painted, for <paramref name="text"/> of digits.</summary>
    public static bool On(string text, int column, int row)
    {
        int x = column - 1, y = row - 1;
        if (x < 0 || y < 0) return false;
        int index = x / (Width + 1);
        return index < text.Length && On(text[index] - '0', x % (Width + 1), y);
    }
}
