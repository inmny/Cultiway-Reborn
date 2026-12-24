using Cultiway.Content.Crafting;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>阵盘以刻槽所在平面为基准。旗座按实际相对方位缩进观察范围。</summary>
    internal NaturalModel(InscribedDevice device, bool small)
    {
        this.small = small;
        var ink = device.Material switch
        {
            "fire" => Ruby, "water" or "ice" => Snow, "lightning" => Violet, _ => Emerald
        };
        var shell = MaterialRamp(device.Parts[0]) ?? WorkerBronze;
        var hub = Vector3.zero;
        WorkerShell(hub, 1.03f, .19f, 1.03f, shell);
        WorkerRing(hub, 1, .067f, Gold);
        WorkerRing(Vector3.up * .08f, .92f, .041f, Gold);
        part = 2;
        separation = Vector3.up * .24f;
        WorkerShell(Vector3.up * .115f, .88f, .105f, .88f, Ink);
        WorkerRing(Vector3.up * .19f, .76f, .023f, Gold);
        WorkerRing(Vector3.up * .215f, .38f, .027f, Gold);
        for (int i = 0; i < 8; i++)
        {
            float a = i * PI / 4;
            var joint = Radial(a, .94f, .12f);
            Crystal(joint, joint + Vector3.up * .21f, .101f, ink, 0);
            Stem(Radial(a, .28f, .235f), Radial(a, .93f, .18f), .02f, Gold);
            Stem(Radial(a, .38f, .23f), Radial(a + PI / 4, .69f, .208f), .014f, ink);
            for (int j = 0; j < 3; j++)
            {
                float r = .49f + .075f * j;
                var start = Radial(a + PI / 8, r, .227f, -.088f);
                var end = Radial(a + PI / 8, r, .227f, .088f);
                if ((i & 1 << j) == 0) Stem(start, end, .014f, Gold);
                else
                {
                    Stem(start, Vector3.Lerp(start, end, .38f), .014f, Gold);
                    Stem(Vector3.Lerp(start, end, .62f), end, .014f, Gold);
                }
            }
        }
        part = 3;
        separation = Vector3.up * .61f;
        var core = device.Conductor(0);
        var gem = MaterialRamp(core) ?? ink;
        if (core.Form != "Whole" || core.NaturalSide || !Insert(core.NaturalCode, Vector3.up * .55f, .78f))
            Crystal(Vector3.up * .22f, Vector3.up * .91f, .285f, gem, 1);
        for (int node = 1; node < device.Nodes.Length; node++)
        {
            Vector2 delta = InscribedDevices.Center(device.Nodes[node]) - InscribedDevices.Center(device.Nodes[0]);
            float angle = Atan2(delta.x, -delta.y);
            var foot = Radial(angle, 1.26f + .023f * Min(12, delta.magnitude), 0);
            part = 4 + (node - 1) * 3;
            separation = foot * .28f;
            var plate = MaterialRamp(device.Parts[node]) ?? shell;
            WorkerShell(foot, .244f, .106f, .244f, plate);
            WorkerRing(foot + Vector3.up * .06f, .216f, .031f, Gold);
            if (device.Standing(node)) Stem(hub + Vector3.up * .07f, foot, .02f, ink);
            part++;
            separation += Vector3.up * .19f;
            var tip = foot + Vector3.up * (device.Standing(node) ? 1.64f : .33f);
            Stem(foot, tip, .044f, Gold);
            if (!device.Standing(node)) continue;
            Crystal(tip, tip + Vector3.up * .27f, .105f, gem, 0);
            part++;
            separation += Vector3.right * .26f;
            var color = device.Emits(node) ? ink : Ink;
            Vector3 Cloth(float u, float v)
            {
                float width = device.Emits(node) ? .65f : .19f;
                float tear = device.Torn(node) ? .22f * Abs(Sin(17 * u)) : 0;
                return tip + new Vector3(width * u, -.08f - (.78f - tear) * v - .13f * u,
                    .095f * Sin(9 * u + v) + .07f * u * u);
            }
            Surface(24, 12, Cloth, color);
            for (int j = 0; j < 12; j++)
            {
                float u = j / 12f, next = (j + 1) / 12f;
                Stem(Cloth(u, 0), Cloth(next, 0), .022f, Gold);
                Stem(Cloth(u, 1), Cloth(next, 1), .019f, Gold);
            }
            if (device.Inscription == null || !device.Emits(node) || small) continue;
            for (int x = 0; x < 10; x++)
            for (int y = 0; y < 14; y++)
                if (device.Inscription[x, y])
                {
                    var point = Cloth(.18f + x * .066f, .1f + y * .055f) + Vector3.forward * .01f;
                    Stem(point, point + Vector3.down * .045f, .021f, Gold);
                }
        }
        Fit(32, -27);
    }
}
