using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.YaoBeasts;
using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Progression;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using Form = Cultiway.Content.Visuals.CultivationVisualProfile.Form;

namespace Cultiway.Content.Systems.Render;

internal sealed partial class RealmDisplayRenderSystem
{
    /// <summary>每行对应一个正式境界。骨架保留等级差异，承托可换成个人修法，碎光先随密度裁减。</summary>
    private readonly partial struct Look
    {
        internal readonly InkPattern Body, Detail, Idle;
        internal readonly Pigment Material;
        /// <summary>配对形体只佩戴对方凭据，不复制第二副躯体。</summary>
        private readonly Visuals.AspectStyle partner;

        private Look(Pigment ink, InkPattern shape, InkPattern detail = null, InkPattern idle = null,
            Visuals.AspectStyle paired = null)
        {
            partner = paired;
            Material = ink;
            Body = shape;
            Detail = detail;
            Idle = idle;
        }

        internal static float RealmScale(RealmMark mark) => .89f + .042f * mark.Definition.RealmLevel;

        /// <summary>主形、寄念与纹样按同一次序交给地图或卷册。</summary>
        internal static WaySign Aside(ActorExtend owner, List<RealmMark> marks) =>
            marks[0].Aspect.Style != null ? default : WaySign.Read(owner, ProgressionService.GetRegistered(marks[0].SystemId),
                marks.Count > 1 ? ProgressionService.GetRegistered(marks[1].SystemId) : null);

        /// <summary>先交主形和辨认身份的旁形，碎光最后随密度收束。</summary>
        internal bool Submit(SpellInkBatch batch, IInkTarget layer, in InkPose pose, bool echo, in WaySign sign, out string shown, in Bearing held = default)
        {
            shown = null;
            if (!batch.Add(layer, Body, pose, Material, pose.Aspect.Step >= 5 ? 7 : 3, false)) return false;
            if (partner != null) batch.Add(layer, partner.Sign, pose, partner.Color, 5, false);
            if (Idle != null)
                batch.Add(layer, held.Form ?? Idle, held.Place(pose), Material, 5, false);
            if (sign.Submit(batch, layer, pose)) shown = sign.Source;
            if (echo) batch.Add(layer, Wisp, pose, PracticeArt.Summon.Ink, 3, true);
            if (Detail != null) batch.Add(layer, Detail, pose, Material, 3, true);
            return true;
        }

        /// <summary>修法只登记一次。五境沿用同一组初现、成形、丹轮、离体、显相规则。</summary>
        private sealed class Lineage
        {
            internal readonly string Name;
            internal readonly Look[] Ranks;

            internal Lineage(string name, Pigment ink, InkPattern sign, InkPattern detail, InkPattern aspect,
                InkPattern seed = null, Pigment? core = null, Pigment? soul = null,
                InkPattern wheel = null, InkPattern infant = null, bool halo = true)
            {
                Name = name;
                Ranks = new Look[]
                {
                    new(ink, seed ?? Fit(sign, .68f), Drift),
                    new(ink, sign, detail),
                    new(core ?? ink, Stack(wheel ?? SunWheel, Fit(sign, .85f)), detail),
                    new(soul ?? ink, Stack(infant ?? Incarnation, Fit(sign, .88f)), detail),
                    new(ink, halo ? Stack(Aureole, aspect, Fit(sign, .94f)) : Stack(aspect, Fit(sign, .94f)), detail)
                };
            }
        }

        /// <summary>三段声音共用一个琴身，筑基后多出环绕的松风。</summary>
        private static readonly Lineage[] Strings = { StringForm(0), StringForm(1), StringForm(2), StringForm(3) };

        /// <summary>各境界仍由常驻形体表组合。</summary>
        private static Lineage StringForm(int phase)
        {
            var ink = new Pigment("#211933", "#753729", "#2aa692", "#77ffe4", "#ffffdf", "#ffcd70");
            var body = Soundboard(phase);
            return new Lineage("琴修", ink, body, Streamers, Stack(Sage, SkyStrings, body), body);
        }

        /// <summary>一门工课只组合一次五境外观。茶和酒、蜂和果可共用修炼规则而有不同本命物。</summary>
        private static readonly Dictionary<PracticeArt.Hand, Lineage> workshops = new();

        /// <summary>只缓存不可变的画稿，不保留人物、世界或工坊。</summary>
        private static Lineage Workshop(PracticeArt.Hand hand)
        {
            if (!workshops.TryGetValue(hand, out var school))
            {
                school = new Lineage(hand.School, hand.Ink, hand.Sign, null, hand.Aspect, hand.Seed,
                    wheel: hand.Core, infant: hand.Soul, halo: false);
                workshops.Add(hand, school);
            }
            return school;
        }

        private static readonly Lineage
            Brush = new("书修",PracticeArt.Script.Ink,ArtTiles.Inkstone.Carry,null,
                ArtMotion.Canopy(ArtTiles.Paper)),
            Scroll = new("画修",PracticeArt.View.Ink,ArtTiles.Scroll.Carry,null,
                ArtMotion.Canopy(ArtTiles.Scroll)),
            Board = new("棋修",Pigment.Glass,ArtTiles.Board.Carry,null,Stack(Sage,BoardStudy)),
            Road = new("行脚", Pigment.Spirit, ArtTiles.Staff.Carry, Streamers, Stack(Sage, Cairns)),
            Choice = new("观势", Pigment.Bronze, ArtTiles.Bar.Carry, Drift, ArtMotion.Canopy(ArtTiles.Bar)),
            Immortal = new("仙修", Pigment.Spirit, CloudTrain, Streamers, Sage, Streamers, Pigment.Bronze, Pigment.Arc),
            Sword = new("剑修", Pigment.Glass, Scabbard, Streamers, Sage),
            Blood = new("血道", PracticeArt.Restore.Ink, Stack(Bloom(5), RisingDrops), Streamers,
                Stack(Bloom(9, 1.41f), Sage), RisingDrops),
            Echo = new("魂道", PracticeArt.Summon.Ink, Stack(SoulFlags, Attendants), Drift,
                Stack(UnderworldGate, Choir(2, 1.47f)), Choir(1, .85f)),
            Ossuary = new("尸道", PracticeArt.Raise.Ink, Stack(Ribs, Scriptures(2)), Drift,
                DeathMask, Scriptures(1)),
            Nest = new("蛊道", PracticeArt.Hatch.Ink, Stack(Silk, Flight(7)), Drift,
                Moth, Flight(2)),
            Battle = new("煞道", PracticeArt.Guard.Ink, Armory(5), Drift,
                Stack(Armory(7, 1.62f), Warlord), Armory(3)),
            Hunger = new("吞天道", PracticeArt.Graft.Ink, Whirlpool, Starfall,
                BlackSun, Fit(Whirlpool, .72f)),
            Dream = new("天魔道", PracticeArt.Seed.Ink, Stack(Reflections, Gaze), Silk,
                Stack(Sage, Veil), Gaze),
            Fate = new("劫运道", PracticeArt.Pay.Ink, Stack(Stars, FortuneCoins(2)), Drift,
                Stack(HeavenDial, FortuneCoins(3, 2.21f)), FortuneCoins(1));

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
            new(Oath, Aureole, Drift, KnightInk.AtRest)
        };

        internal static Look Choose(ActorExtend owner, List<RealmMark> marks, out RealmMark main, out string school, out bool echo, out Look[] ranks)
        {
            main = marks[0];
            Lineage lineage = null;
            echo = false;
            if (main.Aspect.Style is { } style)
            {
                school = style.Id;
                ranks = null;
                return new Look(style.Color, style.Body, paired: main.Aspect.Partner);
            }
            if (main.Profile.Drawing == Form.Xian)
            {
                lineage = owner.Base.asset.civ && CultivateMethods.Active(owner)?.Course is ArtCourse course
                    ? Workshop(course.Gesture)
                    : ImmortalPractice.Select(owner) switch
                {
                    PracticeLine.Script => Brush,
                    PracticeLine.Landscape => Scroll,
                    PracticeLine.Stones => Board,
                    PracticeLine.Footpath => Road,
                    PracticeLine.Balance => Choice,
                    PracticeLine.Blood => Blood,
                    PracticeLine.Echo => Echo,
                    PracticeLine.Ossuary => Ossuary,
                    PracticeLine.Nest => Nest,
                    PracticeLine.Battle => Battle,
                    PracticeLine.Hunger => Hunger,
                    PracticeLine.Dream => Dream,
                    PracticeLine.Fate => Fate,
                    PracticeLine.Sword => Sword,
                    PracticeLine.Strings => Strings[owner.TryGetComponent(out CultivationPracticeState played)
                        ? played.rhythm?.Section ?? 0 : 0],
                    _ => null
                };
                echo = lineage != Echo && Pledges.Occupied(owner) > 0;
            }
            if(main.Profile.Drawing==Form.Yao && YaoAspect.Visible(owner) is { } aspect &&
               Totems.TryGetValue(aspect,out var totem))
            {
                school=totem.Name;
                ranks=totem.Ranks;
                return (uint)main.Level<ranks.Length?ranks[main.Level]:default;
            }
            school = main.Profile.Drawing == Form.Xian ? (lineage ?? Immortal).Name : null;
            ranks = main.Profile.Drawing switch
            {
                Form.Xian => (lineage ?? Immortal).Ranks,
                Form.Magic => Magic,
                Form.Knight => Knight,
                Form.Yao => Unmarked,
                _ => null
            };
            // 未登记的后续境界由原来的通用法印承接。
            return ranks != null && (uint)main.Level < ranks.Length ? ranks[main.Level] : default;
        }

    }
}
