using System;
using System.Linq;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.Crafting;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.Nature;
using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>门类只交付中央纹样。取自术式、阵路和造物的资料，书名不参与选图。</summary>
internal sealed partial class BookArt
{
    /// <summary>物种、法器和术式共用像素取样。保留实心的轮廓和细长的剑刃。</summary>
    private void Inset(Color32[] source, int x = 6, int y = 6, int side = 12)
    {
        if (source == null) return;
        int width = Mathf.RoundToInt(Mathf.Sqrt(source.Length));
        int left = width, top = width, right = -1, bottom = -1;
        for (int j = 0; j < width; j++)
            for (int i = 0; i < width; i++)
            {
                if (source[(width - 1 - j) * width + i].a < 96) continue;
                left = Math.Min(left, i);
                right = Math.Max(right, i);
                top = Math.Min(top, j);
                bottom = Math.Max(bottom, j);
            }
        if (right < left) return;
        if (!scroll) Fill(5, 6, 13, 14, At(7, 5));
        int span = Math.Max(right - left, bottom - top) + 1;
        int startX = (left + right + 1 - span) / 2, startY = (top + bottom + 1 - span) / 2;
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
            {
                Color32 chosen = default;
                int weight = -1;
                for (int row = startY + j * span / side; row < startY + ((j + 1) * span + side - 1) / side; row++)
                    for (int col = startX + i * span / side; col < startX + ((i + 1) * span + side - 1) / side; col++)
                    {
                        if (row < 0 || col < 0 || row >= width || col >= width) continue;
                        var color = source[(width - 1 - row) * width + col];
                        if (color.a < 96) continue;
                        // 先选中心附近的实色。整块取最大亮度会把细边和器身都洗白。
                        int dx = (2 * (col - startX) + 1) * side - (2 * i + 1) * span;
                        int dy = (2 * (row - startY) + 1) * side - (2 * j + 1) * span;
                        int score = 100000 + color.a - dx * dx - dy * dy;
                        if (score <= weight) continue;
                        chosen = color;
                        weight = score;
                    }
                if (chosen.a >= 96)
                {
                    // 小图保留明暗层次，避免暗部同深色书皮连在一起。
                    if (chosen.r + chosen.g + chosen.b > 120) chosen = Color32.Lerp(chosen, Paper, .12f);
                    Dot(x + i, y + j, chosen);
                }
            }
    }

    /// <summary>两道墨线各有起笔和收笔，在书心交错。后人改换本领时图样也会变化。</summary>
    internal void Braided(WayGift first,WayGift second)
    {
        Color32 Tone(WayGift gift)=>gift switch{
            WayGift.Blood=>Cinnabar,WayGift.Guard=>Ink(0xf0cb79),WayGift.Mend=>Jade,
            WayGift.Chorus=>Ink(0xd194fc),WayGift.Edge=>Ink(0xc0ebfd),
            WayGift.Insight=>Ink(0xfab5be),_=>Ink(0x5995ff)};
        for(int i=0;i<=10;i++)
        {
            int bend=Mathf.RoundToInt(3*Mathf.Cos(i*.62f));
            Dot(11+bend,i+6,Tone(first)); Dot(11-bend,i+6,Tone(second));
        }
        Gem(11,11,Ink(0xffebc7));
    }

    internal void Spell(string id) => Inset(SkillIcons.Imprint(id, 16));

    internal void Forge(string shape, string[] atoms)
    {
        if (ModClass.L.ItemShapeLibrary.get(shape) is not ArtifactShapeAsset asset) return;
        var parts = atoms.Select(id => Libraries.Manager.ArtifactAtomLibrary.get(id)).Where(atom => atom != null)
            .Select(atom => new ArtifactAtomSelection(atom, 1)).ToArray();
        var form = ArtifactComposer.ComposeAppearance(asset, parts, shape + "/" + string.Join("/", atoms), null);
        Inset(ArtifactAppearanceRenderer.Imprint(form));
    }

    internal void Plant(int code, MaterialStructure structure)
    {
        var form = new NaturalForm(code);
        if (form.Valid) Inset(new NaturalModel(form, NaturalView.Whole, true).Imprint(20));
        else if ((structure & MaterialStructure.Cold) != 0) Gem(11, 7, Ink(0x76dcff));
        else if ((structure & MaterialStructure.Heat) != 0) Gem(11, 7, Ink(0xff973f));
    }

    /// <summary>莲心与两瓣取主要灵根要求，沿用战斗的材质色。</summary>
    internal void Method(CultibookAsset method)
    {
        if (method == null) return;
        var strong = Knowledge.Scholarship.Roots(method).Take(2).ToArray();
        if (strong.Length == 0) return;
        Gem(11, 9, Hue(strong[0]));
        var tint = Hue(strong.Last());
        Dot(8, 11, tint);
        Dot(14, 11, tint);
        Fill(10, 14, 3, 1, tint);
    }

    internal void Medicine(ElixirAsset recipe)
    {
        if (recipe == null) return;
        var tint = recipe.ExtendsLife ? Jade : recipe.effect_type switch
        {
            ElixirEffectType.Restore => Ink(0x5aebff),
            ElixirEffectType.StatusGain => Ink(0xe792fa),
            _ => Scarlet
        };
        Gem(11, 13, tint);
        int n = Mathf.Min(5, recipe.ingredients.Length);
        for (int i = 0; i < n; i++) Dot(12 - n + i * 2, 18, Paper);
    }

    /// <summary>封存术式与战场写符采用同一套字头、投送与分叉。</summary>
    internal void Seal(string id)
    {
        if (string.IsNullOrEmpty(id) || !SpellV4Catalog.TryGet(id, out _)) return;
        var strokes = TalismanVfxManager.Strokes(TalismanVfxManager.Signature(id));
        // 底版保留符头和收笔，投送方式及分叉落在符胆。
        Fill(9, 9, 10, 8, Gold);
        for (int j = 0; j < 14; j++)
            for (int i = 0; i < 10; i++)
                if (strokes[i, j]) Dot(i + 9, j + 7, i == 4 || j == 2 ? Cinnabar : Scarlet);
        Dot(13, 6, Hue(SpellV4Catalog.RecipeFor(id)?.Material));
    }

    /// <summary>锤砧旁标出成品形态，合料时用一对铜扣。</summary>
    internal void Process(string form, int inputs)
    {
        var tint = form switch
        {
            "Extract" or "Refined" or "Blend" => Ink(0x76dcff),
            "Thread" or "Cloth" or "Paper" or "Petals" => Jade,
            "Ingot" or "Tempered" or "Alloy" => Ink(0xff8b39),
            _ => Gold
        };
        for (int i = 0; i < inputs; i++) Gem(9 + 3 * i, 10, tint);
    }

    private static Color32 Hue(string material) =>
        !string.IsNullOrEmpty(material) && ColorUtility.TryParseHtmlString(SpellSourceRuntime.Palette(material).Ridge, out var c)
            ? c : Gold;

    /// <summary>按原阵图相对位置缩入卷心，阵旗展示各自材质，守护和附加术式各占一层。</summary>
    internal void Diagram(ArrayDrawing drawing)
    {
        var plan = drawing.Plan;
        bool ward = plan.Guard || drawing.Work == DeviceWork.Ward;
        Fill(7, 8, 15, 13, At(7, 9));
        var dots = drawing.Points();
        float scale = 5f / Mathf.Max(1, dots.Max(p => p.magnitude));
        var pins = dots.Select(p => new Vector2Int(14 + Mathf.RoundToInt(p.x * scale * 1.2f),
            14 - Mathf.RoundToInt(p.y * scale))).ToArray();
        void Path(int a, int b)
        {
            var from = pins[a];
            var to = pins[b];
            int count = Math.Max(Math.Abs(to.x - from.x), Math.Abs(to.y - from.y));
            for (int i = 0; i < count; i++)
            {
                var p = Vector2.Lerp(from, to, (float)i / count);
                Dot(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Ink(0xbd925a));
            }
        }
        bool plainGuard = drawing.Work == DeviceWork.Ward && plan.Spells == null;
        if (!plainGuard)
        {
            drawing.Lines(Path);
            for (int i = 1; i < pins.Length; i++)
            {
                var point = pins[i];
                var tint = plan.Spells == null ? Gold : Hue(SpellV4Catalog.RecipeFor(plan.Spells[i - 1])?.Material);
                if (drawing.Flags <= 7) Gem(point.x, point.y, tint);
                else Dot(point.x, point.y, tint);
            }
        }
        int radius = plainGuard ? 5 : 2;
        if (ward)
        {
            for (int i = -radius; i <= radius; i++)
            {
                int top = 14 - radius + Math.Abs(i) / 3;
                int end = 14 + radius - Math.Abs(i) * 2 / 3;
                for (int j = top; j <= end; j++)
                    Dot(14 + i, j, j == top || j == end || Math.Abs(i) == radius ? Gold : Ink(0x132f45));
            }
        }
        if (plan.Responses is { Length: > 0 })
        {
            var spell = plan.Responses[0].Spell;
            var stamp = SkillIcons.Imprint(spell, 16);
            if (stamp != null) Inset(stamp, 14 - radius + 1, 14 - radius + 1, radius * 2 - 1);
            else Gem(14, 14, Hue(SpellV4Catalog.RecipeFor(spell)?.Material));
        }
        else if (ward)
        {
            // 护面在上沿打开两角，下沿收尖。阵心保持低于旗位的尺度。
            Dot(14, 14 + radius + 1, Gold);
            Fill(13, 14, 3, 1, Jade);
            Dot(14, 13, Paper);
            if (plainGuard)
            {
                for (int i = 1; i <= 3; i++)
                {
                    Dot(14 - i, 11 + i, Jade);
                    Dot(14 + i, 11 + i, Paper);
                }
            }
        }
        else Gem(14, 14, plan.Pool || drawing.Work == DeviceWork.Gather ? Jade : Paper);
    }
}
