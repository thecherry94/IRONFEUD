using Godot;
using IronFeud.Logic.Core;

namespace IronFeud.Core;

/// <summary>Placeholder textures generated at startup, ported from the prototype's canvas textures.</summary>
public static class ProceduralTextures
{
    public static ImageTexture Ground(uint seed)
    {
        const int s = 512;
        var rng = new DeterministicRng(seed);
        var img = Image.CreateEmpty(s, s, false, Image.Format.Rgba8);
        img.Fill(new Color("5d564c"));
        for (int i = 0; i < 5000; i++)
        {
            int v = 70 + (int)(rng.NextFloat() * 40);
            var c = Color.Color8((byte)v, (byte)(v - 6), (byte)(v - 14));
            int w = 2 + (int)(rng.NextFloat() * 3), h = 2 + (int)(rng.NextFloat() * 3);
            Blend(img, (int)(rng.NextFloat() * s), (int)(rng.NextFloat() * s), w, h, c, 0.35f);
        }
        var seam = Color.Color8(30, 28, 24);
        Outline(img, 0, 0, s, s, 3, seam, 0.55f);
        Blend(img, s / 2 - 1, 0, 2, s, seam, 0.22f);
        Blend(img, 0, s / 2 - 1, s, 2, seam, 0.22f);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    public static ImageTexture ArmorPanel(uint seed)
    {
        const int s = 256;
        var rng = new DeterministicRng(seed);
        var img = Image.CreateEmpty(s, s, false, Image.Format.Rgba8);
        img.Fill(new Color("b8bcc0"));
        for (int i = 0; i < 1500; i++)
        {
            byte v = (byte)(165 + (int)(rng.NextFloat() * 35));
            Blend(img, (int)(rng.NextFloat() * s), (int)(rng.NextFloat() * s), 2, 2, Color.Color8(v, v, v), 0.3f);
        }
        var line = Color.Color8(40, 40, 40);
        Outline(img, 6, 6, s - 12, s - 12, 2, line, 0.7f);
        Blend(img, 6, (int)(s * 0.55f) - 1, s - 12, 2, line, 0.7f);
        foreach (var (x, y) in new[] { (16, 16), (s - 16, 16), (16, s - 16), (s - 16, s - 16) })
            Disc(img, x, y, 3.5f, Color.Color8(50, 50, 50), 0.8f);
        for (int i = 0; i < 6; i++)
            Blend(img, (int)(rng.NextFloat() * s), (int)(s * 0.55f + rng.NextFloat() * 40), 30 + (int)(rng.NextFloat() * 40), 3, Color.Color8(90, 60, 40), 0.25f);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Tileable fractal noise (grey, 256²) for material breakup.</summary>
    public static ImageTexture Noise(int seed)
    {
        var noise = new FastNoiseLite
        {
            Seed = seed,
            NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
            Frequency = 0.02f,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 5,
        };
        var img = noise.GetSeamlessImage(256, 256);
        img.Convert(Image.Format.Rgba8);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>
    /// Scratches for the mech paint: thin bright lines on black, mostly along one direction (things drag past a
    /// machine the same way), a few across; tileable.
    /// </summary>
    public static ImageTexture Scratches(uint seed)
    {
        const int n = 512;
        var rng = new DeterministicRng(seed);
        var img = Image.CreateEmpty(n, n, true, Image.Format.L8);
        img.Fill(Colors.Black);
        for (int k = 0; k < 150; k++)
        {
            float x = rng.NextFloat() * n, y = rng.NextFloat() * n;
            float angle = rng.NextFloat() < 0.8f ? (rng.NextFloat() - 0.5f) * 0.7f : rng.NextFloat() * Mathf.Tau;
            float length = 12f + 120f * rng.NextFloat() * rng.NextFloat(), strength = 0.35f + 0.65f * rng.NextFloat();
            float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle), bend = (rng.NextFloat() - 0.5f) * 0.004f;
            for (float t = 0f; t < length; t += 0.5f)
            {
                // Faint at both ends, a slight curve.
                float a = strength * Mathf.Sin(Mathf.Pi * t / length);
                int px = Mathf.PosMod(Mathf.RoundToInt(x + dx * t - dy * bend * t * t), n), py = Mathf.PosMod(Mathf.RoundToInt(y + dy * t + dx * bend * t * t), n);
                if (img.GetPixel(px, py).R < a) img.SetPixel(px, py, new Color(a, a, a));
            }
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    public static GradientTexture2D RadialPuff(Color inner, Color outer)
    {
        var g = new Gradient();
        g.SetColor(0, inner);
        g.SetColor(1, outer);
        return new GradientTexture2D
        {
            Gradient = g,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Width = 64,
            Height = 64,
        };
    }

    /// <summary>Soft-edged footprint mask for decals (white; tint via Decal.Modulate).</summary>
    public static ImageTexture Footprint()
    {
        const int w = 64, h = 128;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float ex = Mathf.Min(x, w - 1 - x) / 8f, ey = Mathf.Min(y, h - 1 - y) / 8f;
            img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(Mathf.Min(ex, ey), 0f, 1f)));
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>
    /// A scar for a hit-mark decal, as an albedo texture (alpha = how much it covers the paint) and an emission
    /// texture (the hot core; scaled by the decal's emission energy as it cools). The outline wobbles by the seed.
    /// </summary>
    public static (ImageTexture Albedo, ImageTexture Emission) Scar(IronFeud.Logic.Battle.MarkKind kind, uint seed)
    {
        const int n = 128;
        var rng = new DeterministicRng(seed);
        float p1 = rng.NextFloat() * Mathf.Tau, p2 = rng.NextFloat() * Mathf.Tau, p3 = rng.NextFloat() * Mathf.Tau;
        var cracks = new (float Angle, float Length)[5];
        for (int k = 0; k < cracks.Length; k++) cracks[k] = (rng.NextFloat() * Mathf.Tau, 0.45f + 0.4f * rng.NextFloat());
        var albedo = Image.CreateEmpty(n, n, true, Image.Format.Rgba8);
        var emission = Image.CreateEmpty(n, n, true, Image.Format.Rgba8);
        var soot = new Color(0.035f, 0.033f, 0.03f);
        var bare = new Color(0.62f, 0.61f, 0.58f);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v), th = Mathf.Atan2(v, u);
            float wobble = 1f + 0.12f * Mathf.Sin(3f * th + p1) + 0.08f * Mathf.Sin(7f * th + p2) + 0.05f * Mathf.Sin(13f * th + p3);
            float rr = r / (0.9f * wobble);
            float grain = 0.85f + 0.15f * Mathf.Sin(41f * u + p1) * Mathf.Sin(37f * v + p2);
            Color c = soot;
            float a = 0f, hot = 0f;
            switch (kind)
            {
                case IronFeud.Logic.Battle.MarkKind.Melt:
                    // Slag in the middle, a heat-tinted halo, a wide hot core.
                    a = 0.95f * (1f - Mathf.SmoothStep(0.3f, 1f, rr));
                    c = rr < 0.4f ? new Color(0.09f, 0.08f, 0.08f) * grain : soot.Lerp(new Color(0.12f, 0.1f, 0.16f), Mathf.SmoothStep(0.4f, 0.8f, rr));
                    hot = 1f - Mathf.SmoothStep(0.05f, 0.75f, rr);
                    break;
                case IronFeud.Logic.Battle.MarkKind.Soot:
                    a = 0.7f * Mathf.Pow(Mathf.Max(0f, 1f - rr), 1.4f) * grain;
                    break;
                case IronFeud.Logic.Battle.MarkKind.Hole:
                case IronFeud.Logic.Battle.MarkKind.Blast:
                    bool blast = kind == IronFeud.Logic.Battle.MarkKind.Blast;
                    float hole = blast ? 0.13f : 0.24f, rim = blast ? 0.22f : 0.38f;
                    if (rr < hole) { c = new Color(0.01f, 0.01f, 0.01f); a = 1f; }
                    else if (rr < rim) { c = bare * (0.75f + 0.25f * Mathf.Sin(23f * th + p3)) * grain; a = 1f; }
                    else
                    {
                        float rays = blast ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(5f * th + p1)) : 1f;
                        a = (blast ? 0.9f : 0.75f) * Mathf.Pow(Mathf.Max(0f, 1f - (rr - rim) / (1f - rim)), blast ? 1.1f : 1.8f) * rays;
                    }
                    foreach (var (angle, length) in cracks)
                    {
                        float d = Mathf.Abs(Mathf.Wrap(th - angle, -Mathf.Pi, Mathf.Pi)) * r;
                        if (rr >= rim && rr < length && d < 0.018f) { c = new Color(0.01f, 0.01f, 0.01f); a = Mathf.Max(a, 0.9f); }
                    }
                    hot = 1f - Mathf.SmoothStep(0f, blast ? 0.5f : rim, rr);
                    break;
            }
            albedo.SetPixel(x, y, new Color(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f)));
            // White-yellow in the core through orange to a dull red at the edge.
            var glow = new Color(1f, 0.25f + 0.65f * hot * hot, 0.02f + 0.5f * hot * hot * hot) * hot;
            emission.SetPixel(x, y, new Color(glow.R, glow.G, glow.B, 1f));
        }
        albedo.GenerateMipmaps();
        emission.GenerateMipmaps();
        return (ImageTexture.CreateFromImage(albedo), ImageTexture.CreateFromImage(emission));
    }

    /// <summary>
    /// A unit number as painted on the hull: block digits (<see cref="StencilDigits"/>), white on transparent with
    /// chipped paint, two digits ("07"). Tint it with Decal.Modulate.
    /// </summary>
    public static ImageTexture Number(int number)
    {
        string text = Mathf.Clamp(number, 0, 99).ToString("00");
        const int cell = 12;
        int w = StencilDigits.Columns(text.Length) * cell, h = StencilDigits.Rows * cell;
        var rng = new DeterministicRng((uint)(977 + number));
        var chips = new (int X, int Y, int R)[14];
        for (int k = 0; k < chips.Length; k++) chips[k] = ((int)(rng.NextFloat() * w), (int)(rng.NextFloat() * h), 2 + (int)(rng.NextFloat() * 5f));
        var img = Image.CreateEmpty(w, h, true, Image.Format.Rgba8);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float a = StencilDigits.On(text, x / cell, y / cell) ? 0.92f : 0f;
            foreach (var (cx, cy, r) in chips)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r) a *= 0.15f;
            img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static void Blend(Image img, int x0, int y0, int w, int h, Color c, float a)
    {
        int s = img.GetWidth(), t = img.GetHeight();
        for (int y = y0; y < y0 + h; y++)
        for (int x = x0; x < x0 + w; x++)
        {
            if (x < 0 || y < 0 || x >= s || y >= t) continue;
            img.SetPixel(x, y, img.GetPixel(x, y).Lerp(c, a));
        }
    }

    private static void Outline(Image img, int x, int y, int w, int h, int thick, Color c, float a)
    {
        Blend(img, x, y, w, thick, c, a);
        Blend(img, x, y + h - thick, w, thick, c, a);
        Blend(img, x, y + thick, thick, h - 2 * thick, c, a);
        Blend(img, x + w - thick, y + thick, thick, h - 2 * thick, c, a);
    }

    private static void Disc(Image img, int cx, int cy, float r, Color c, float a)
    {
        int ri = Mathf.CeilToInt(r);
        for (int y = -ri; y <= ri; y++)
        for (int x = -ri; x <= ri; x++)
            if (x * x + y * y <= r * r) Blend(img, cx + x, cy + y, 1, 1, c, a);
    }
}
