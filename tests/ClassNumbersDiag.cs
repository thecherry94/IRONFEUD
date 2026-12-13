using System;
using System.Linq;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;
using Xunit.Abstractions;
namespace IronFeud.Tests;
public class ClassNumbersDiag
{
    private readonly ITestOutputHelper _o;
    public ClassNumbersDiag(ITestOutputHelper o) => _o = o;
    [Fact]
    public void Print()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        foreach (var m in Enum.GetValues<MechModel>())
        {
            var c = MechChassis.Design(m);
            var d = new MechSim(c, 1).Damage;
            float total = Enum.GetValues<MechSection>().Sum(s => d.Max(s));
            float dps = c.Loadout.Sum(l => l.Weapon.Damage / MathF.Max(0.1f, l.Weapon.Cooldown)), alpha = c.Loadout.Sum(l => l.Weapon.Damage);
            float heatPerSec = c.Loadout.Sum(l => l.Weapon.Heat / MathF.Max(0.1f, l.Weapon.Cooldown));
            _o.WriteLine($"{c.Name,-22} v {c.VMax,4:0.0} | CT {d.Max(MechSection.Torso),4:0} (rear {d.MaxRearArmor[(int)MechSection.Torso]:0}) ST {d.Max(MechSection.TorsoLeft),3:0} leg {d.Max(MechSection.LegLeft),3:0} total {total,4:0} | alpha {alpha,4:0} dps {dps,5:0.0} heat/s {heatPerSec:0.000} cools {c.HeatDissipation:0.000} sustained dps {dps * MathF.Min(1f, c.HeatDissipation / MathF.Max(1e-4f, heatPerSec)),5:0.0} | {string.Join(", ", c.Loadout.Select(l => l.Weapon.Name))}");
        }
    }
}
