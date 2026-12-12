using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Spells;
using PixelFx;

namespace Cultiway.Content.Visuals;

internal static partial class TalismanVfxManager
{
    // 只用可见差异作缓存键。字头标施法源，中段表示投送与阵位，分叉表示后招。
    private static readonly Dictionary<(int, bool), PixelImage[]> papers = new();

    internal static int Signature(string id)
    {
        var recipe = SpellV4Catalog.RecipeFor(id);
        if (recipe == null || !SpellV4Catalog.TryGet(id, out var spell)) return 0;
        int head = recipe.Source == null ? 0 : 1 + (int)recipe.Source.Kind;
        int delivery = (int)SpellV4Catalog.DeliveryFor(spell, recipe);
        int pattern = recipe.Arrangement == null ? 0 : 1 + (int)recipe.Arrangement.Mode;
        var design = SpellV4Creations.Find(id)?.Design;
        int paths = design?.Follow == null ? 0 : 1 + (int)design.DamageFrequency;
        return head | delivery << 4 | pattern << 8 | paths << 12;
    }

    private static PixelImage[] Paper(string id, bool scroll)
    {
        int key = Signature(id);
        if (key == 0) return scroll ? ScrollFrames : SealFrames;
        if (papers.TryGetValue((key, scroll), out var frames)) return frames;
        var ink = Strokes(key);
        frames = scroll ? BuildScroll(ink) : BuildSeal(ink);
        if (papers.Count >= 32) papers.Clear();
        papers.Add((key, scroll), frames);
        return frames;
    }

    internal static bool[,] Strokes(int key)
    {
        int head = key & 15, delivery = (key >> 4) & 15, pattern = (key >> 8) & 15, paths = key >> 12;
        var ink = new bool[10, 14];
        for (int y = 0; y < 14; y++) ink[4, y] = true;
        for (int x = 1; x < 9; x++)
        {
            ink[x, 2] = true;
            ink[x, 0] = (head & (1 << ((x - 1) / 2))) != 0;
            ink[x, 5 + (x < 5 ? 0 : 1)] = true;
        }
        for (int i = 0; i < 3; i++)
        {
            int x = 2 + i * 3;
            if ((delivery & (1 << i)) != 0) ink[x, 3] = ink[x, 4] = true;
            if ((pattern & (1 << i)) != 0) ink[x, 7] = ink[x, 8] = ink[x, 9] = true;
            if (i < paths) ink[5 + i, 10 + i] = ink[3 - i, 10 + i] = true;
        }
        ink[3, 13] = ink[5, 13] = true;
        return ink;
    }
}
