using Cultiway.Content.Visuals.Nature;
using Cultiway.Content.Crafting;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>先铺实际通路，再画压在线上的阵盘和旗座。只给本次取灵、出手经过的节点亮光。</summary>
    internal static bool DrawDevice(PixelWorldCanvas ground, PixelWorldCanvas air, in InscribedDevice device, double now)
    {
        var ink = NodeInk(device, 0);
        float energy = Clamp01(device.Charge / Max(.01f, device.Capacity));
        float supply = (float)(now - device.LastSupply);
        float release = (float)(now - device.LastRelease);
        ulong inbound = supply is >= 0 and < .72f ? device.SupplyPath : 0;
        ulong outbound = release is >= 0 and < .38f ? device.ReleasePath : 0;
        float time = (float)(now % (PI * 50));
        float opened = device.Unfold(Core.Performance.SimulationTime.Now);
        float extent = device.Field?.Extent ?? 0;
        float placed = !device.Mobile && device.Pattern == null && device.PlacedAt > 0
            ? Clamp01((float)(now - device.PlacedAt) / .5f) : 1;
        bool drew = false;
        if (device.Field != null && SpatialVisualEffects.IsRelevant(device.Field.Points[0], extent + 6f))
        {
            DrawPattern(ground, device, now, energy, opened);
            if (opened >= 1) DrawEchoes(ground, air, device, now);
            if (opened < 1) DrawDeployment(ground, air, device, opened);
            drew = true;
        }
        for (int i = 1; i < device.Nodes.Length && device.Parents != null; i++)
        {
            int flag = 1 << i;
            if ((device.Connected & flag) == 0) continue;
            Vector2 at = InscribedDevices.Center(device.Nodes[i]);
            Vector2 parent = InscribedDevices.Center(device.Nodes[device.Parents[i]]);
            if (!SpatialVisualEffects.IsRelevant((at + parent) * .5f, .5f * (at - parent).magnitude + 1)) continue;
            Vector2 from = ArtifactCombatDrawing.Pixel(parent), to = ArtifactCombatDrawing.Pixel(at);
            ink = NodeInk(device, i);
            float progress = opened < 1 ? LineProgress(device, i, opened) :
                i == device.PlacedNode ? InverseLerp(.32f, 1, placed) : 1;
            if (progress <= 0) continue;
            var head = Vector2.Lerp(from, to, progress);
            Conduit(ground, from, head, ink, energy);
            if (progress < 1) TraceTip(ground, head, (to - from).normalized, ink);
            ulong edge = device.Edge(i);
            if ((inbound & edge) != 0) Flow(ground, to, from, ink, supply / .72f);
            if ((outbound & edge) != 0) Flow(ground, from, to, ink, release / .38f);
            drew = true;
        }
        Vector2? carrier = null;
        if (device.Mobile)
        {
            var actor = World.world.units.get(device.Carrier);
            if (actor == null || actor.isRekt() || !actor.isAlive()) return false;
            carrier = actor.current_position;
        }
        for (int i = 0; i < device.Nodes.Length; i++)
        {
            ink = NodeInk(device, i);
            var mount = device.Mount(i, carrier);
            Vector2 at = mount.World;
            Vector2 tip = ArtifactCombatDrawing.Pixel(mount.Visible);
            if (!SpatialVisualEffects.IsRelevant(at, 3.6f)) continue;
            drew = true;
            Vector2 p = ArtifactCombatDrawing.Pixel(at);
            bool linked = (device.Connected & (1 << i)) != 0;
            float flash = outbound != 0 && device.Outlet == i ? 1 - release / .38f : 0;
            bool broken = !device.Standing(i);
            float raise = i > 0 && opened < 1 ? InverseLerp(1, 1.36f, FlagFlight(i, device.Nodes.Length, opened)) : 1;
            if (i > 0 && i == device.PlacedNode) raise = Min(raise, placed);
            if (raise <= 0) continue;
            if (i == 0 && !device.Mobile)
            {
                float bloom = SmoothStep(0, 1, Min(opened / .14f, placed));
                float size = CoreSize(extent) * (bloom + .12f * Sin(PI * bloom));
                if (size < 1) continue;
                ground.Disc(p + Vector2.up * 3, size + 2, size * .8f, "#191b29", .52f);
                Seal(ground, p, size, .74f, linked ? time + 5 * (bloom - 1) : 0,
                    linked ? .97f : .48f, ink, linked ? Max(energy, 1 - opened) : 0);
            }
            else
            {
                Socket(ground, p, ink, linked);
                if (raise < 1)
                {
                    tip = Vector2.Lerp(p, tip, SmoothStep(0, 1, raise));
                    Discharge(ground, p, ink, 1 - raise);
                }
                if (!device.Mobile)
                    Banner(ground, p, tip, ink, time + at.x * .54f + at.y, device.Colors == null ? device.Inscription : device.Marks[i - 1],
                        (device.FabricWear?[i] ?? 0) / (float)InscribedDevices.FabricLife,
                        linked && device.Emits(i), broken, raise);
            }
            // 阵器的镶材使用实际部件色，术式笔路和放电仍由所封法术决定。
            if (!device.Mobile && linked && !broken && device.Parts != null && i < device.Parts.Length &&
                NaturalModel.SurfaceInk(device.Conductor(i)) is { } pigment)
                Shard(ground, tip, Vector2.down * (i == 0 ? 4 : 2), Vector2.right * (i == 0 ? 3 : 1.6f),
                    pigment, .92f - .58f * flash);
            if (device.Torn(i) && !broken)
                Fracture(ground, tip + new Vector2(7, 16), ink, 7);
            if (device.Broken(i)) Fracture(ground, p, ink, i == 0 && !device.Mobile ? 23 : 10);
            if (flash <= 0) continue;
            if (tip != p)
            {
                Flow(ground, tip, p, ink, 1 - flash);
                Discharge(ground, tip, ink, flash);
            }
            Discharge(ground, p, ink, flash);
            if (device.Contact is { } hit)
            {
                var point = ArtifactCombatDrawing.Pixel(hit);
                Flow(ground, p, point, ink, 1 - flash);
                Discharge(ground, point, ink, flash);
            }
        }
        return drew;
    }

    /// <summary>双边细槽和分段铜扣留出可见的地表，末端被旗座遮住。</summary>
    private static void Conduit(PixelWorldCanvas c, Vector2 a, Vector2 b, Ink ink, float energy)
    {
        Vector2 along = (b - a).normalized;
        Vector2 side = new(-along.y, along.x);
        c.Bar(a, b, 2.4f, ink.Deep, .33f);
        c.Bar(a - side * 1.6f, b - side * 1.6f, .52f, ink.Ridge, .64f);
        c.Bar(a + side * 1.6f, b + side * 1.6f, .52f, ink.Belly, .76f);
        c.Bar(a, b, .68f, ink.Face, .58f + .38f * energy);
        int steps = FloorToInt((b - a).magnitude / 24);
        for (int n = 1; n < steps; n++)
        {
            Vector2 point = Vector2.Lerp(a, b, (float)n / steps);
            Shard(c, point, along * 6, side * 3.8f, ink.Deep, .93f);
            Shard(c, point, along * 4, side * 2.4f, "#dfac62", .96f);
            Shard(c, point, along * 2.3f, side * 1.6f, ink.Wisp, .76f);
        }
    }

    /// <summary>短亮梭带着渐弱的尾光，方向只取实际收付顺序。</summary>
    private static void Flow(PixelWorldCanvas c, Vector2 a, Vector2 b, Ink ink, float progress)
    {
        Vector2 point = Vector2.Lerp(a, b, progress), direction = (b - a).normalized;
        float light = Sin(PI * progress);
        c.Bar(Vector2.Lerp(a, b, progress - .29f), point, 1.4f, ink.Ridge, light);
        c.Disc(point, 6, 5, ink.Wisp, .3f * light);
        Shard(c, point, direction * 6, new Vector2(-direction.y, direction.x) * 2, ink.Flash, light);
    }

    /// <summary>旗座与移动核心共享暗铜底座，失联时熄灭内芯。</summary>
    private static void Socket(PixelWorldCanvas c, Vector2 p, Ink ink, bool linked)
    {
        c.Disc(p + Vector2.up * 2, 13, 7, "#171724", .45f);
        c.Disc(p, 11, 6, "#402833", 1);
        c.Disc(p + Vector2.down, 10, 5, "#d3984e", 1);
        c.Disc(p + Vector2.down, 8, 4, ink.Deep, 1);
        if (linked) Crystal(c, p, 7, .58f, ink, 1);
    }

    /// <summary>旗面的深浅褶、金边和术式笔画共用同一段飘动曲线。布边随磨损缺损，断供时垂下。</summary>
    private static void Banner(PixelWorldCanvas c, Vector2 foot, Vector2 outlet, Ink ink, float time, bool[,] marks,
        float wear, bool linked, bool broken, float raise)
    {
        const string dark = "#2b1e2d", copper = "#ab6334", gilt = "#ffcf78";
        Vector2 rise = Vector2.down;
        Vector2 top = broken ? outlet : outlet - rise * 5;
        c.Bar(foot, top, 1.7f, dark);
        c.Bar(foot - Vector2.right * .35f, top - Vector2.right * .35f, .65f, copper);
        c.Bar(foot + rise * 3, foot + rise * 7, 2.2f, gilt);
        if (broken)
        {
            c.Bar(top, top + new Vector2(12, 9), 1.5f, dark);
            c.Bar(top, top + new Vector2(11, 8), .7f, copper);
            Shard(c, top + new Vector2(9, 6), new Vector2(6, 5), new Vector2(-4, 4), ink.Belly, .95f);
            return;
        }
        c.Bar(top - rise * 3, top + rise, 2.3f, copper);
        c.Bar(top, top + rise * 1.4f, 3, gilt);
        Shard(c, top + rise * 5, rise * 6, Vector2.right * 3.8f, dark, 1);
        Shard(c, top + rise * 5, rise * 5, Vector2.right * 3.2f, gilt, 1);
        if (linked) Crystal(c, top + rise * 5, 2.8f, 1.1f, ink, 1);
        var phase = time * 3.2f;
        float unfurl = SmoothStep(0, 1, InverseLerp(.28f, 1, raise));
        if (unfurl < .02f) return;
        float width = (linked ? 1 : .56f) * unfurl;
        for (int x = 0; x < 24; x++)
        {
            float u = x / 23f;
            float fold = Sin(phase - x * .35f);
            float wave = linked ? u * (fold * 2.8f + 1.5f * Cos(phase * .5f)) : u * 8;
            Vector2 start = top + new Vector2(1.6f + x * width, 3 + wave);
            float notch = wear > .5f && x > 12 ? (x * 7 % 5) * wear : 0;
            float length = (25 - Abs(x - 16) * .22f - notch - Max(0, x - 16) * .88f) * unfurl;
            Vector2 end = start + Vector2.up * length;
            c.Bar(start - Vector2.up, end + Vector2.up, .84f, dark);
            if (x == 23) continue;
            string silk = !linked ? "#54414a" : fold < -.4f ? ink.Belly : fold < .63f ? ink.Face : ink.Ridge;
            c.Bar(start, end, .65f, silk);
            c.Bar(start, start + Vector2.up * 1.5f, .65f, x % 7 < 4 ? gilt : copper);
            c.Bar(end, end - Vector2.up * 1.5f, .65f, copper);
            if (x is 2 or 19) c.Bar(start, end, .54f, gilt);
            if (x < 5 || x > 14 || marks == null || !linked || unfurl < .88f) continue;
            for (int y = 0; y < 14; y++)
            {
                if (!marks[x - 5, y]) continue;
                Vector2 stroke = start + Vector2.up * (4 + y * 1.14f);
                c.Bar(stroke, stroke + Vector2.up * 1.25f, .65f, ink.Flash);
            }
        }
        // 结扣与双穗悬在杆的另一侧，保留出手方向的轮廓。
        for (int i = 0; i < 2; i++)
        {
            Vector2 end = top + new Vector2(-4 - i * 3 + Sin(phase * .5f + i), 12 + i * 5);
            c.Bar(top, end, .7f, copper);
            c.Disc(end, 1.5f, 1.6f, gilt, 1);
            Shard(c, end + Vector2.up * 4, new Vector2(-1, 4), Vector2.right * 2, ink.Face, .96f);
        }
    }

    /// <summary>断纹贯穿盘面，断口两侧只留少量失光的残片。</summary>
    private static void Fracture(PixelWorldCanvas c, Vector2 p, Ink ink, float r)
    {
        Vector2 a = p + new Vector2(-r, -.5f * r), b = p + new Vector2(r, .38f * r);
        c.Bar(a, p + Vector2.up * 2, 1.6f, "#211c2b");
        c.Bar(p + Vector2.down * 2, b, 1.6f, "#211c2b");
        Shard(c, b + Vector2.right * 3, Vector2.right * 3, Vector2.up * 2, ink.Belly, 1);
    }

    /// <summary>实际出手的一拍，光屑从该出口向外散开。</summary>
    private static void Discharge(PixelWorldCanvas c, Vector2 p, Ink ink, float flash)
    {
        c.Disc(p, 13, 9, ink.Wisp, flash * .52f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 ray = Radial(i * PI / 4, .70f);
            Vector2 tip = p + ray * (10 + 17 * (1 - flash));
            Shard(c, tip, ray * (1 + 6 * flash), new Vector2(-ray.y, ray.x) * 1.5f, ink.Flash, flash);
        }
    }
}
