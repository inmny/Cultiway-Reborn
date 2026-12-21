using UnityEngine;
using Cultiway.Core.SubWorlds.Generation;
using static Cultiway.Content.TopTileTypes;

namespace Cultiway.Content.SpiritVeins;

/// <summary>主图和内景使用同一份俯视地貌，按各自的半径采样。坐标原点是地貌中心。</summary>
internal readonly struct WonderTerrain
{
    private readonly float phase, cosine, sine;
    private readonly SiteBenefit kind;
    private readonly Landform shape;

    private readonly float turn, width;
    private readonly int branches;
    private readonly Vector2[] lobes;
    private readonly SiteBenefit Companion;
    private readonly int CompanionIndex;
    /// <summary>原版存档的地貌轮廓从旧种子恢复。</summary>
    private const int LegacyBranches = 5;
    private readonly RegionLayout layout;

    /// <summary>内外景共用地形骨架，伴生地貌只占一支。版本零沿用旧档的地表轮廓。</summary>
    internal WonderTerrain(SiteBenefit kind, int seed, int version, RegionLayout plan)
    {
        this.kind = kind;
        shape = plan?.Composition is { } structure ? (Landform)structure.Outline : WonderField.Profiles[(int)kind].Shape;
        layout = plan;
        phase = plan?.Heading ?? (seed & 1023) * (.002f * Mathf.PI);
        cosine = Mathf.Cos(phase);
        sine = Mathf.Sin(phase);
        var random = new System.Random(seed ^ 0x7965);
        turn = version == 0 ? 1 : random.Next(2) == 0 ? -1 : 1;
        branches = version == 0 ? 5 : random.Next(4, 8);
        width = version == 0 ? 1 : .85f + .37f * (float)random.NextDouble();
        if (plan != null)
        {
            lobes = new Vector2[plan.Parts.Length];
            for (int i = 0; i < lobes.Length; i++)
            {
                var p = plan.Parts[i];
                lobes[i] = new Vector2(p.X * cosine + p.Y * sine, p.Y * cosine - p.X * sine);
            }
            branches = lobes.Length;
            CompanionIndex = -1;
            return;
        }
        Companion = (SiteBenefit)(((int)kind + random.Next(1, WonderField.Profiles.Length)) % WonderField.Profiles.Length);
        CompanionIndex = version == 0 ? -1 : random.Next(LegacyBranches);
        lobes = new Vector2[LegacyBranches];
        for (int i = 0; i < lobes.Length; i++)
        {
            float bearing = i * 1.257f + phase + .16f * Mathf.Cos(i * 4);
            if (version > 0) bearing += (float)random.NextDouble() * .26f - .13f;
            float distance = version == 0 ? .80f : shape == Landform.Terraces ? .77f : .60f;
            lobes[i] = new Vector2(Mathf.Cos(bearing), Mathf.Sin(bearing)) * distance;
        }
    }

    /// <summary>找出实际覆盖此处的分区。重叠时取归一化距离最近的一片。</summary>
    internal int Region(float u, float v, out float distance)
    {
        int found = -1;
        distance = 1;
        if (layout == null) return found;
        for (int i = 0; i < layout.Parts.Length; i++)
        {
            var part = layout.Parts[i];
            float dx = u - part.X, dy = v - part.Y;
            float d = (dx * dx + dy * dy) / (part.Radius * part.Radius);
            if (d >= distance) continue;
            found = i;
            distance = d;
        }
        distance = Mathf.Sqrt(distance);
        return found;
    }

    /// <summary>仅内景能生成不可行走的深壑，外景只替换已有土壤的表层。</summary>
    internal TopTileType Sample(float x, float y, out string barrier, out SiteBenefit surface)
    {
        TopTileType cover = BaseCover(x, y, out barrier, out surface);
        if (layout?.Composition is not { } plan) return cover;
        float noise = Mathf.PerlinNoise(phase + x * 7 + 11, y * 7 + 11) - .5f;
        float r = Mathf.Sqrt(x * x + y * y) + noise * .13f;
        if (layout.Pattern != RegionPattern.Legacy)
        {
            float border = layout.Boundary(new Vector2(x, y), noise, out int owner);
            if (border > .018f)
            {
                barrier = plan.Space switch
                {
                    RegionSpace.Floating => "sky",
                    RegionSpace.Cavern or RegionSpace.Living or RegionSpace.Rift => "mountains",
                    _ => "shallow_waters"
                };
                return border > .075f ? null : plan.Space == RegionSpace.Floating ? CloudShadow :
                    plan.Space == RegionSpace.Submerged ? Reef : MistSlope;
            }
            if (owner >= 0) surface = (SiteBenefit)layout.Parts[owner].Surface;
            if (border > -.025f && barrier != "lava2")
            {
                barrier = null;
                return WonderField.Profiles[(int)surface].Band(.86f + border * 2);
            }
            if (barrier == "sky") barrier = null;
            cover ??= WonderField.Profiles[(int)surface].Band(Mathf.Clamp01(.77f + border * 3 + noise * .35f));
        }
        int index = Region(x, y, out _);
        if (index >= 0)
        {
            var p = layout.Parts[index];
            var piece = plan.Features[index];
            float d = piece.Distance((x - p.X) / p.Radius, (y - p.Y) / p.Radius, noise);
            if (d < 0)
            {
                barrier = plan.Space == RegionSpace.Floating ? "sky" : "shallow_waters";
                return plan.Space == RegionSpace.Floating ? CloudShadow : Reef;
            }
            if (d < 1)
            {
                barrier = null;
                surface = (SiteBenefit)p.Surface;
                var material = WonderField.Profiles[p.Surface].Band(d);
                // 中心的材质受局部核心支配，边缘沿用选中的地层。
                return d > .78f ? material : plan.Nodes[piece.Source].Kind switch
                {
                    RegionSource.Frost => d < .6f ? FrostBed : CloudRim,
                    RegionSource.Storm => noise < -.12f ? Prism : ThunderSlate,
                    RegionSource.Wind => d < .46f ? JadeTerrace : MistSlope,
                    RegionSource.Furnace => d < .32f ? Ember : d < .54f ? FireVein : Obsidian,
                    RegionSource.Spring => d < .4f ? Reef : MossFloor,
                    RegionSource.Blight => noise > .17f ? CanopyShade : Mire,
                    RegionSource.Crystal => noise > -.06f ? Prism : CloudShadow,
                    RegionSource.Heart => d < .3f ? GoldenShoots : SpringLeaves,
                    RegionSource.Passage => d < .45f ? NightBed : ThunderSlate,
                    _ => d < .4f ? BoneBed : material
                };
            }
        }
        if (layout.Pattern != RegionPattern.Legacy) return cover;
        if (plan.Space != RegionSpace.Floating && barrier == "sky") barrier = null;
        if (plan.Space == RegionSpace.Floating && r > .76f + .12f * Mathf.Cos(Mathf.Atan2(y, x) * branches))
        {
            barrier = "sky";
            return r > .88f ? null : CloudShadow;
        }
        if (r < .28f && shape == Landform.Branches) return cover;
        if (plan.Space == RegionSpace.Submerged && (cover == null || r > .76f))
        {
            barrier = r > .88f ? "shallow_waters" : null;
            return r < .96f ? Reef : null;
        }
        if (cover == null && r < .94f && plan.Space != RegionSpace.Floating)
        {
            barrier = null;
            return plan.Space switch
            {
                RegionSpace.Living => noise < 0 ? SunkenRoot : TreeRoot,
                RegionSpace.Cavern => noise < -.09f ? Obsidian : CloudShadow,
                RegionSpace.Rift => noise < .11f ? NightBed : ThunderSlate,
                _ => noise < 0 ? MistSlope : MossFloor
            };
        }
        if (plan.Space == RegionSpace.Floating && cover == null) barrier = "sky";
        return cover;
    }

    /// <summary>保留原有山体、年轮、根脉与裂隙的细节。</summary>
    private TopTileType BaseCover(float x, float y, out string barrier, out SiteBenefit surface)
    {
        barrier = null;
        float u = x * cosine + y * sine;
        float v = y * cosine - x * sine;
        float a = u + .06f * Mathf.Sin(9 * v + phase) + .025f * Mathf.Sin(23 * v - u * 8);
        float b = v + .05f * Mathf.Sin(11 * u + phase) + .023f * Mathf.Sin(26 * u + v * 11);
        float r = Mathf.Sqrt(a * a + b * b);
        float angle = Mathf.Atan2(b, a);
        float grain = Mathf.PerlinNoise(phase + 12 + x * 8, 12 + y * 8) - .5f;
        surface = kind;
        int region = Region(x, y, out float radial);
        if (region >= 0)
        {
            var part = layout.Parts[region];
            var local = (SiteBenefit)part.Surface;
            float scallop = Mathf.Sin((x + y) * 21 + phase) * Mathf.Cos((y - x) * 18);
            float depth = radial + .46f * grain + .12f * scallop;
            // 保留主体的地貌纹理。各个伴生地带从边材向核心逐层过渡。
            if (depth < .96f && (local != kind || shape == Landform.Faults && depth < .7f))
            {
                surface = local;
                return WonderField.Profiles[part.Surface].Band(depth);
            }
        }
        if (CompanionIndex >= 0)
        {
            float d = (new Vector2(a, b) - lobes[CompanionIndex]).magnitude + grain * .055f;
            if (d < .21f)
            {
                surface = Companion;
                return Companion switch
                {
                    SiteBenefit.Mountain => d > .16f ? CloudShadow : d > .125f ? CloudRim : JadeTerrace,
                    SiteBenefit.Growth => d > .156f ? MossFloor : d + grain * .10f > .085f ? SpringLeaves : GoldenShoots,
                    _ => d > .125f ? Obsidian : d > .062f ? FireVein : Ember
                };
            }
        }
        switch (shape)
        {
            case Landform.Terraces:
                // 主台和数块离峰。下缘露出黛色石壁，上缘留白，台地内部有泉眼。
                float ridge = (layout?.Core ?? .50f) - r + .105f * Mathf.Cos(angle * 3 + turn * r * 2) + .08f * grain;
                for (int i = 0; i < lobes.Length; i++)
                {
                    float bearing = i * 1.257f + phase + .16f * Mathf.Cos(i * 4);
                    float dx = a - lobes[i].x, dy = b - lobes[i].y;
                    ridge = Mathf.Max(ridge, (layout?.Parts[i].Radius ?? .18f * width) + .046f * Mathf.Sin(3 * bearing) - Mathf.Sqrt(dx * dx + dy * dy));
                }
                if (ridge < -.025f) barrier = "sky";
                if (ridge < -.09f) return null;
                if (ridge < -.02f) return MistSlope;
                if (ridge < .035f) return CloudRim;
                if (ridge < .094f - .076f * y) return CloudShadow;
                if (ridge > .31f && b > .015f) barrier = "shallow_waters";
                return ridge > .19f + grain * .18f ? JadeTerrace : MistSlope;
            case Landform.Branches:
                // 树根向外分叉，叶团沿枝脉明暗相间。外缘低洼处积水。
                float crown = branches * angle - turn * 2.4f * r;
                float edge = .85f + .105f * Mathf.Sin(crown) + .075f * Mathf.Cos(9 * angle) + grain * .17f;
                if (r > edge) return null;
                float heart = Mathf.Sqrt(x * x + y * y) + grain * .035f + .012f * Mathf.Sin(6 * angle);
                if (heart < .08f) return GoldenShoots;
                if (heart < .25f * width) return Mathf.Cos(heart * 84 / width) > .1f ? Heartwood : TreeRoot;
                float root = Mathf.Abs(Mathf.Sin(crown * .5f + .3f * Mathf.Sin(8 * r))) * r;
                float twig = Mathf.Abs(Mathf.Sin(crown + r * 6)) * r;
                if (root < .14f * (1 - r) || r < .59f && twig < .06f) return TreeRoot;
                if (root > .41f && r > .55f && grain < .09f) barrier = "shallow_waters";
                float leaves = .18f * Mathf.Sin(8 * angle + 9 * r) + .17f * Mathf.Cos(16 * r) + grain;
                if (leaves < -.18f || edge - r < .075f) return MossFloor;
                return leaves > .24f ? GoldenShoots : SpringLeaves;
            default:
                // 断层两侧的热量沿支缝衰减，只有最深的缝隙在内景露出岩浆。
                float gap = Mathf.Abs(b + turn * .14f * Mathf.Sin(a * 5)) * .84f / width;
                if (layout != null)
                {
                    var pt = new Vector2(a, b);
                    for (int i = 0; i < lobes.Length; i++)
                    {
                        int parent = layout.Parts[i].Parent;
                        var from = parent == 0 ? Vector2.zero : lobes[parent - 1];
                        var line = lobes[i] - from;
                        var delta = pt - from;
                        float t = Mathf.Clamp01(Vector2.Dot(delta, line) / Mathf.Max(.001f, line.sqrMagnitude));
                        gap = Mathf.Min(gap, (delta - line * t).magnitude);
                    }
                }
                float branch = Mathf.Abs(a + .3f * Mathf.Sin(4 * b) - .39f) + .12f * Mathf.Abs(b);
                float spur = Mathf.Abs(a - .68f * b + .36f) + .14f * Mathf.Abs(b);
                if (layout == null) gap = Mathf.Min(gap, Mathf.Min(branch, spur));
                gap += grain * .048f + r * r * .093f;
                if (r > .98f || gap > .49f - r * .19f) return null;
                if (gap < .046f) barrier = "lava2";
                if (gap < .062f) return Ember;
                if (gap < .12f) return FireVein;
                return gap < .26f ? Obsidian : Cinder;
        }
    }
}
