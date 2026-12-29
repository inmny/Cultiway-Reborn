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

        internal static float RealmScale(RealmMark mark) => .89f + .042f * mark.Definition.RealmLevel;

        /// <summary>主形、寄念与纹样按同一次序交给地图或卷册。</summary>
        internal bool Submit(SpellInkBatch batch, IInkTarget layer, in InkPose pose, bool echo)
        {
            if (!batch.Add(layer, Body, pose, Material, 3, false)) return false;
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
                InkPattern seed = null, Pigment? core = null, Pigment? soul = null)
            {
                Name = name;
                Ranks = new Look[]
                {
                    new(ink, seed ?? Fit(sign, .68f), Drift),
                    new(ink, sign, detail),
                    new(core ?? ink, Stack(SunWheel, Fit(sign, .85f)), detail),
                    new(soul ?? ink, Stack(Incarnation, Fit(sign, .88f)), detail),
                    new(ink, Stack(Aureole, aspect, Fit(sign, .94f)), detail)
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

        private static readonly Lineage
            Smelter = new("淬矿",PracticeArt.Hammer.Ink,StrikeAnvil,Sparks,Stack(Sage,StrikeAnvil),StrikeAnvil),
            PaperMaker = new("抄纸",PracticeArt.Pulp.Ink,PaperScreen,Streamers,Stack(Sage,PaperScreen),PaperScreen),
            Distiller = new("炼髓",PracticeArt.Dew.Ink,HerbalDew,RisingDrops,Stack(Sage,HerbalDew),HerbalDew),
            Oracle = new("卜筮",PracticeArt.CastLots.Ink,Trigram,FortuneCoins(3),Stack(Sage,Trigram),Trigram),
            EarthReading = new("堪舆",PracticeArt.FindVein.Ink,Luopan,Drift,Stack(Sage,Luopan),Luopan),
            NightReading = new("观星",PracticeArt.TraceStars.Ink,SevenLights,Drift,Stack(Sage,SevenLights),SevenLights),
            Kitchen = new("灵厨",PracticeArt.Hearth.Ink,SteamBowl,Rising,Stack(Sage,SteamBowl),SteamBowl),
            Cellar = new("酿酒师",PracticeArt.Pour.Ink,Flask,Drift,Stack(Sage,Flask),Flask),
            Weaver = new("灵织师",PracticeArt.Weft.Ink,Shuttle,Streamers,Stack(Sage,Shuttle),Shuttle),
            Grove = new("灵植师",PracticeArt.Sprout.Ink,Sapling,Leaves,Stack(Sage,Sapling),Sapling),
            Herd = new("御兽师",PracticeArt.Answer.Ink,Antlers,Drift,Stack(Sage,Antlers),Antlers),
            ForgeWay = new("器修",PracticeArt.ForgeWay.Ink,Blades,Sparks,Stack(Sage,Blades),Blades),
            SealWay = new("符修",PracticeArt.SealWay.Ink,Talismans,Drift,Stack(Sage,Talismans),Talismans),
            FieldWay = new("阵修",PracticeArt.FieldWay.Ink,Constellation,Pulse,Stack(Sage,Constellation),Constellation),
            ThreadWay = new("傀儡师",PracticeArt.ThreadWay.Ink,Planes,Thread,Stack(Sage,Planes),Planes),
            Tripod = new("丹修",new Pigment("#321e37","#96512b","#ef5222","#ffbc36","#fffbb2","#ffdb78"),Censer,Drift,Stack(Sage,Censer),Censer),
            Bamboo = new("医修",new Pigment("#103339","#448575","#39bca3","#9bfccb","#f5fff1","#ffe09a"),Gourd,RisingDrops,Stack(Sage,Gourd),Gourd),
            Brush = new("书修",new Pigment("#2b1323","#92452d","#c84a30","#ffde84","#fff9d5","#cf4722"),Calligraphy,Drift,Stack(Sage,Calligraphy),Calligraphy),
            Scroll = new("画修",new Pigment("#122f40","#718873","#257776","#c3f5cf","#fcffd7","#ad5830"),Handscroll,RisingDrops,Stack(Sage,Handscroll),Handscroll),
            Board = new("棋修", Pigment.Glass, BoardStudy, Drift, Stack(Sage, BoardStudy), BoardStudy),
            Road = new("行脚", Pigment.Spirit, Cairns, Streamers, Stack(Sage, Cairns), Cairns),
            Choice = new("观势", Pigment.Bronze, Planes, Drift, Sage),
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

        internal static Look Choose(ActorExtend owner, List<RealmMark> marks, out RealmMark main, out string school, out bool echo, out Look[] ranks)
        {
            main = marks[0];
            RealmMark immortal = default;
            foreach (var mark in marks)
            {
                if (mark.Definition.RealmLevel > main.Definition.RealmLevel) main = mark;
                if (mark.Profile.Drawing == Form.Xian) immortal = mark;
            }
            Lineage lineage = null;
            echo = false;
            if (immortal.Profile != null)
            {
                lineage = ImmortalPractice.Select(owner) switch
                {
                    PracticeLine.Smelting => Smelter,
                    PracticeLine.Papermaking => PaperMaker,
                    PracticeLine.Distilling => Distiller,
                    PracticeLine.Oracle => Oracle,
                    PracticeLine.Compass => EarthReading,
                    PracticeLine.Dipper => NightReading,
                    PracticeLine.Kitchen => Kitchen,
                    PracticeLine.Cellar => Cellar,
                    PracticeLine.Loom => Weaver,
                    PracticeLine.Grove => Grove,
                    PracticeLine.Beast => Herd,
                    PracticeLine.Forging => ForgeWay,
                    PracticeLine.Printing => SealWay,
                    PracticeLine.Pattern => FieldWay,
                    PracticeLine.StringsOfFate => ThreadWay,
                    PracticeLine.Elixir => Tripod,
                    PracticeLine.Healing => Bamboo,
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
                if (lineage != null) main = immortal;
            }
            school = main.Profile.Drawing == Form.Xian ? (lineage ?? Immortal).Name : null;
            ranks = main.Profile.Drawing switch
            {
                Form.Xian => (lineage ?? Immortal).Ranks,
                Form.Magic => Magic,
                Form.Knight => Knight,
                Form.Yao => Beast,
                _ => null
            };
            // 未登记的后续境界由原来的通用法印承接。
            return ranks != null && (uint)main.Level < ranks.Length ? ranks[main.Level] : default;
        }

    }
}
