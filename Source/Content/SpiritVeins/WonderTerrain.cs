using UnityEngine;
using static Cultiway.Content.TopTileTypes;

namespace Cultiway.Content.SpiritVeins;

/// <summary>主图和内景使用同一份俯视地貌，按各自的半径采样。坐标原点是地貌中心。</summary>
internal readonly struct WonderTerrain
{
    private readonly float phase, cosine, sine;
    private readonly SiteBenefit kind;

    private readonly float turn, width;
    private readonly int branches;
    private readonly Vector2[] lobes;
    internal readonly SiteBenefit Companion;
    internal readonly int CompanionIndex;
    internal const int BranchCount = 5;

    /// <summary>内外景共用地形骨架，伴生地貌只占一支。版本零沿用旧档的地表轮廓。</summary>
    internal WonderTerrain(SiteBenefit kind, int seed, int version = 1)
    {
        this.kind = kind;
        phase = (seed & 1023) * (.002f * Mathf.PI);
        cosine = Mathf.Cos(phase);
        sine = Mathf.Sin(phase);
        var random = new System.Random(seed ^ 0x7965);
        turn = version == 0 ? 1 : random.Next(2) == 0 ? -1 : 1;
        branches = version == 0 ? 5 : random.Next(4, 8);
        width = version == 0 ? 1 : .85f + .37f * (float)random.NextDouble();
        Companion = (SiteBenefit)(((int)kind + random.Next(1, WonderField.Profiles.Length)) % WonderField.Profiles.Length);
        CompanionIndex = version == 0 ? -1 : random.Next(BranchCount);
        lobes = new Vector2[BranchCount];
        for (int i = 0; i < lobes.Length; i++)
        {
            float bearing = i * 1.257f + phase + .16f * Mathf.Cos(i * 4);
            if (version > 0) bearing += (float)random.NextDouble() * .26f - .13f;
            float distance = version == 0 ? .80f : kind == SiteBenefit.Mountain ? .77f : .60f;
            lobes[i] = new Vector2(Mathf.Cos(bearing), Mathf.Sin(bearing)) * distance;
        }
    }

    /// <summary>将旋转前的支点还原为实际地面方向，支路、材料和伴生物共享位置。</summary>
    internal Vector2 Branch(int index)
    {
        var v = lobes[index];
        return new Vector2(v.x * cosine - v.y * sine, v.x * sine + v.y * cosine);
    }

    /// <summary>仅内景能生成不可行走的深壑，外景只替换已有土壤的表层。</summary>
    internal TopTileType Sample(float x, float y, out string barrier, out SiteBenefit surface)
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
        switch (kind)
        {
            case SiteBenefit.Mountain:
                // 主台和数块离峰。下缘露出黛色石壁，上缘留白，台地内部有泉眼。
                float ridge = .50f - r + .105f * Mathf.Cos(angle * 3 + turn * r * 2) + .08f * grain;
                for (int i = 0; i < lobes.Length; i++)
                {
                    float bearing = i * 1.257f + phase + .16f * Mathf.Cos(i * 4);
                    float dx = a - lobes[i].x, dy = b - lobes[i].y;
                    ridge = Mathf.Max(ridge, .18f * width + .046f * Mathf.Sin(3 * bearing) - Mathf.Sqrt(dx * dx + dy * dy));
                }
                if (ridge < -.025f) barrier = "sky";
                if (ridge < -.09f) return null;
                if (ridge < -.02f) return MistSlope;
                if (ridge < .035f) return CloudRim;
                if (ridge < .094f - .076f * y) return CloudShadow;
                if (ridge > .31f && b > .015f) barrier = "shallow_waters";
                return ridge > .19f + grain * .18f ? JadeTerrace : MistSlope;
            case SiteBenefit.Growth:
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
                float branch = Mathf.Abs(a + .3f * Mathf.Sin(4 * b) - .39f) + .12f * Mathf.Abs(b);
                float spur = Mathf.Abs(a - .68f * b + .36f) + .14f * Mathf.Abs(b);
                gap = Mathf.Min(gap, Mathf.Min(branch, spur)) + grain * .048f + r * r * .093f;
                if (r > .98f || gap > .49f - r * .19f) return null;
                if (gap < .046f) barrier = "lava2";
                if (gap < .062f) return Ember;
                if (gap < .12f) return FireVein;
                return gap < .26f ? Obsidian : Cinder;
        }
    }
}
