using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.Mech;

/// <summary>
/// Hit volumes derived from a chassis' model by the Blender build (art/mechkit/hitdata.py, files art/hitdata/*.json,
/// compiled in): a box for every armoured block on the joint it follows, and section spheres shrunk to cores inside the
/// biggest blocks. A reshaped mech is hit where it is seen as soon as its model is rebuilt; nobody types boxes in.
/// A chassis without a file keeps the values of its body definition.
/// </summary>
public static class HitData
{
    private static readonly Dictionary<MechModel, JsonDocument?> Cache = new();

    private static JsonDocument? Load(MechModel model)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(model, out var doc)) return doc;
            using var stream = typeof(HitData).Assembly.GetManifestResourceStream($"hitdata/{model.ToString().ToLowerInvariant()}.json");
            return Cache[model] = stream == null ? null : JsonDocument.Parse(stream);
        }
    }

    public static bool Has(MechModel model) => Load(model) != null;

    /// <summary>Overwrites the body's hit volumes (reference size) with the model's, where the model has them.</summary>
    public static void Apply(MechChassis c, MechModel model)
    {
        if (Load(model) is not { } doc) return;
        var root = doc.RootElement;
        if (root.TryGetProperty("torsoHitOffset", out var v)) c.TorsoHitOffset = Vec(v);
        if (root.TryGetProperty("torsoHitRadius", out v)) c.TorsoHitRadius = v.GetSingle();
        if (root.TryGetProperty("armHitOffset", out v)) c.ArmHitOffset = Vec(v);
        if (root.TryGetProperty("armHitRadius", out v)) c.ArmHitRadius = v.GetSingle();
        if (root.TryGetProperty("legsHitRadius", out v)) c.LegsHitRadius = v.GetSingle();
        if (root.TryGetProperty("cockpitHitOffset", out v)) c.CockpitHitOffset = Vec(v);
        var boxes = new List<BodyBox>();
        foreach (var b in root.GetProperty("boxes").EnumerateArray())
        {
            boxes.Add(new BodyBox
            {
                Joint = Enum.Parse<BodyJoint>(b.GetProperty("joint").GetString()!),
                Side = b.GetProperty("side").GetInt32(),
                Section = Enum.Parse<MechSection>(b.GetProperty("section").GetString()!),
                Center = Vec(b.GetProperty("center")),
                Size = Vec(b.GetProperty("size")),
                Explicit = true,
            });
        }
        c.BodyBoxes = boxes.ToArray();
        c.ShoulderCover = Array.Empty<ShoulderPlate>(); // the model's own blocks replace hand-placed cover plates
    }

    private static Vector3 Vec(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
}
