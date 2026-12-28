using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using Form = Cultiway.Content.Visuals.CultivationVisualProfile.Form;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
    /// <summary>每行对应一个正式境界。骨架保留等级差异，承托可换成个人修法，碎光先随密度裁减。</summary>
    private readonly struct Look
    {
        internal readonly InkPattern Body, Detail;
        internal readonly Pigment Material;

        private Look(Pigment ink, InkPattern shape, InkPattern detail = null)
        {
            Material = ink;
            Body = shape;
            Detail = detail;
        }

        /// <summary>仙道的境界与修法各占一处。预先合成各种组合，不在画面循环里创建委托。</summary>
        private static readonly Look[] Immortal = Lineage(Pigment.Spirit, CloudTrain, Streamers, Streamers, Pigment.Bronze, Pigment.Arc);
        private static readonly Look[] Blood = Lineage(PracticeArt.Restore.Ink, RisingDrops, Streamers);
        private static readonly Look[] Echo = Lineage(PracticeArt.Summon.Ink, Attendants, Drift);
        private static readonly Look[] Sword = Lineage(Pigment.Glass, Scabbard, Streamers);

        private static Look[] Lineage(Pigment ink, InkPattern baseShape, InkPattern detail,
            InkPattern first = null, Pigment? core = null, Pigment? soul = null)
        {
            return new Look[]
            {
                new(ink, first ?? Fit(baseShape, .7f), Drift),
                new(ink, baseShape, detail),
                new(core ?? ink, Stack(SunWheel, Fit(baseShape, .84f)), detail),
                new(soul ?? ink, Stack(Incarnation, Fit(baseShape, .84f)), detail),
                new(ink, Stack(Aureole, Sage, Fit(baseShape, .9f)), detail)
            };
        }

        private static readonly Pigment
            Violet = new("#251445","#4b218d","#8952ee","#c9a2ff","#fff9e7","#66fbff"),
            Astral = new("#181238","#352677","#3957d1","#6be4ff","#ffffff","#eb94ff"),
            Oath = new("#421824","#813326","#e8791a","#ffcb41","#fff8cd","#fff1a8"),
            Wild = new("#321638","#902640","#ef5336","#ffb34c","#fff3cb","#82ffb9");

        /// <summary>法术从晶片到闭合术式，改变顶点、跨点顺序、转轴和星轨层数。</summary>
        private static readonly Look[] Magic =
        {
            new(Violet, Crystals(1, .7f, .42f)),
            new(Violet, Crystals(2, .89f, .58f), Drift),
            new(Violet, StarPolygon(3, 1, .94f, .55f)),
            new(Violet, Stack(StarPolygon(4, 1, 1.04f, .46f), Crystals(2, 1.17f, -.65f))),
            new(Violet, StarPolygon(5, 2, 1.16f, .47f), Drift),
            new(Violet, Stack(StarPolygon(6, 2, 1.2f, -.42f), Ring(.91f)), Satellites),
            new(Astral, Stack(Ring(1.18f), Planes), Drift),
            new(Astral, Stack(StarFrame, Ring(1.3f)), Satellites),
            new(Astral, Stack(StarPolygon(8, 3, 1.37f, .32f), Crystals(4, 1.53f, -.51f), Diadem), Drift),
            new(Violet, Stack(Eclipse, Planes, Ring(1.52f), Crystals(8, 1.59f, .37f)), Drift)
        };

        /// <summary>重甲、披旗、岩铠、展翼和战魂使用同一肩背支点。</summary>
        private static readonly Look[] Knight =
        {
            new(Pigment.Bronze, Bracers),
            new(Pigment.Bronze, Stack(Bracers, Shoulders)),
            new(Pigment.Bronze, Stack(Shoulders, Fit(Buckler, .95f, -.69f))),
            new(Pigment.Flame, Stack(Pennant, Shoulders), Drift),
            new(Pigment.Flame, Stack(Standard, Shoulders, Bracers), Drift),
            new(Pigment.Flame, Stack(Mantle, Fit(Buckler, 1.1f, -.82f)), Drift),
            new(Oath, Stack(Rampart, Shoulders), Drift),
            new(Oath, Stack(Pinions, Shoulders), Drift),
            new(Oath, Stack(Pinions, Scabbard, Diadem), Drift),
            new(Oath, Stack(Aureole, Sentinel, Mantle), Drift)
        };

        /// <summary>妖丹本体、裂纹与丹色仍由角色的实际妖丹提供。尾影与兽首只表示气象。</summary>
        private static readonly Look[] Beast =
        {
            new(Pigment.Spirit, Foxfire),
            new(Wild, Stack(Streamers, Fangs), Drift),
            new(Wild, Stack(Plumes, Fangs), Drift),
            new(Wild, Stack(SunWheel, Tusks, Fit(Plumes, .78f)), Drift),
            new(Wild, Stack(Fan, Ancestor, Fangs), Drift)
        };

        internal static Look Choose(ActorExtend owner, List<RealmMark> marks, out RealmMark main)
        {
            main = marks[0];
            RealmMark immortal = default;
            foreach (var mark in marks)
            {
                if (mark.Definition.RealmLevel > main.Definition.RealmLevel) main = mark;
                if (mark.Profile.Drawing == Form.Xian) immortal = mark;
            }
            Look[] lineage = null;
            if (immortal.Profile != null)
            {
                lineage = Practice(owner);
                if (lineage != null) main = immortal;
            }
            var ranks = main.Profile.Drawing switch
            {
                Form.Xian => lineage ?? Immortal,
                Form.Magic => Magic,
                Form.Knight => Knight,
                Form.Yao => Beast,
                _ => null
            };
            // 未登记的后续境界由原来的通用法印承接。
            return ranks != null && (uint)main.Level < ranks.Length ? ranks[main.Level] : default;
        }

        private static Look[] Practice(ActorExtend owner)
        {
            if (Pledges.Occupied(owner) > 0) return Echo;
            if (GeneralSettings.EnableCultibookSystems && owner.TryGetComponent(out ActorCultibookState state) &&
                state.MainCultibook is { Pattern: { } plan, Clause: { Use: PracticeUse.Vitality } term } &&
                (state.Notes?.Current?.Depth(plan, state.MainMastery) ?? 1) >= term.Chapter) return Blood;
            if (CoreFormationEffectResolver.TryGetFormation(owner, out var source))
                foreach (var atom in source.Snapshot.atoms)
                    if (atom.IsActive(source.Stage) && (atom.atom_id == CoreFormationAtoms.PathSword.id ||
                        atom.atom_id == CoreFormationAtoms.ManifestSwordEmbryo.id)) return Sword;
            return null;
        }
    }
}
