using Cultiway.Content.Visuals.PixelFx;
using static Cultiway.Content.Visuals.PixelFx.ArtMotion;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using Cue = Cultiway.Content.ResultArt.Cue;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content;

/// <summary>手艺按本命物、同修的辅件和工序编排。没有实作回执时只能练手。</summary>
internal static partial class PracticeArt
{
    /// <summary>旧约、工坊和旧篇按原修法查印，不能借用人物后来改修的行当。</summary>
    internal static Hand ByMethod(string key) => !string.IsNullOrEmpty(key) &&
        Libraries.Manager.CultivateMethodLibrary.get(key)?.Course is ArtCourse course ? course.Gesture : null;

    /// <summary>常驻、运功、完工、使用、修复各自取同一门手艺的材料。</summary>
    internal sealed class Hand(string name, string action, Pigment ink, ArtSeal seal, InkReel tool,
        ArtPart aid, float size, InkPattern shape, ArtPart product, InkPattern practice,
        float seconds = 1.8f)
        : Cue(action, seconds, ink, shape, Breath, usesTool: true)
    {
        internal readonly string School = name;
        internal readonly InkPattern Sign = tool.Carry;
        /// <summary>同一件分件原画也能缩到同修的肩侧位置。</summary>
        internal readonly InkReel Tool = tool;
        /// <summary>从初悟到显相的笔形，筑基时取完整随身物。</summary>
        internal readonly InkPattern Seed = seal.Sprout, Core = seal.Core, Soul = seal.Spirit, Aspect = seal.Domain;
        /// <summary>授法只传篇章，旁学缺半印，交坊传印信。师门归属仍由各门正式结算。</summary>
        internal readonly Cue Teach = new(name + "传法", 1.76f, ink, seal.Relay(T.Book,.74f));
        internal readonly Cue Copy = new(name + "旁学", 1.52f, ink, seal.Relay(T.Book,.54f,true));
        internal readonly Cue Handover = new(name + "交印", 1.67f, ink, seal.Relay(T.Stamp,.73f));
        /// <summary>动的是照料权或余护时不搬动物件。</summary>
        internal readonly Cue Trust = new(name + "托付", 1.72f, ink, seal.Relay(null,.61f));
        /// <summary>工课失手与事后应验使用本门原印。</summary>
        internal readonly Cue Lost = new(name + "失手", 1.46f, ink, seal.Break);
        internal readonly Cue Proven = new(name + "应验", 1.45f, ink, seal.Confirm);
        /// <summary>本人交给继承人的，是这一门留下的实物或凭信。</summary>
        internal readonly Cue Pass = new(name + "交托", 1.68f, ink, seal.Relay(product, .81f));
        internal readonly Cue Study = new(name + "运功", 1.45f, ink, practice, exercise: true);
        internal readonly Cue Use = new(name + "行用", 1.45f, ink, Exchange(product, .63f), usesTool: true);
        internal readonly Cue Repair = new(name + "修补", 1.6f, ink, Stack(Rest(product, 1.13f),
            Move(aid, size, -.74f, 1.63f, .65f, 1.04f, arc: .25f, turn: -.63f),
            Trace(.22f, .94f, new(-.39f,1.52f), new(.04f,1.3f), new(-.12f,1.19f), new(.36f,1))), usesTool: true);
    }

    internal static readonly Hand
        Kindle = new("丹修","候火",Pigment.Bronze,T.Cauldron,T.Furnace,T.Fire,.43f,
            Stack(Rest(T.Furnace,1.55f),Move(T.Fire,.58f,0,.42f,0,.49f,sway:.09f,cycles:4),
                Orbitals(T.Herb,3,.43f,1.42f,3,.08f,.43f,1.75f,0,.73f),
                Move(T.Lid,1.25f,0,2.45f,0,1.83f,.37f)),T.Pill,
            Stack(Rest(T.Fire,.59f),Wisps(0,1.41f,.71f))),
        ListenPulse = new("医修","内观",Pigment.Spirit,T.Remedy,T.Gourd,T.Herb,.42f,
            Stack(PulseLine,Rest(T.Gourd,.7f,-.91f,1.11f)),T.Pill,
            Stack(Move(T.Needle,.24f,-.62f,1.47f,.62f,1.17f,turn:.5f),Wisps(0,1,.54f))),
        ForgeWay = new("器修","百炼开锋",Pigment.Flame,T.Blade,T.Anvil,T.Hammer,.63f,
            Stack(Rest(T.Anvil,1.78f,0,.88f,0,.72f),
                Move(T.Hammer,.82f,-.55f,2.12f,0,1.37f,0,.48f,.28f,.73f,-1.12f),
                Move(T.Sword,.38f,0,1.11f,.13f,1.59f,.28f,1,.4f,-1.54f,1.76f,1.83f),
                Wisps(0,1.24f,.85f,.47f,5,.28f,.62f)),T.Sword,
            Move(T.Hammer,.65f,-.38f,1.73f,.11f,1.12f,arc:.35f,turn:-1.5f)),
        SealWay = new("符修","敕墨封符",Pigment.Bronze,T.Sigil,T.Seal,T.Stamp,.41f,
            Stack(Rest(T.Blank,1.05f,0,1.3f,0,.53f),Rest(T.Seal,1.05f,0,1.3f,.36f),
                Move(T.Brush,.63f,-.1f,2.23f,.37f,1.25f,0,.65f,sway:.07f,cycles:3),
                Move(T.Stamp,.55f,.68f,1.97f,.38f,1.04f,.51f,.94f)),T.Seal,
            Move(T.Brush,.72f,-.61f,1.63f,.62f,1.09f,sway:.14f,cycles:3)),
        FieldWay = new("阵修","旗定五方",Pigment.Jade,T.Array,T.Flag,T.Drop,.27f,
            Stack(Orbitals(T.Flag,5,.64f,1.42f,.25f,.88f,.51f),
                Trace(.16f,1,new(1.33f,1.28f),new(-1.04f,1.7f),new(.35f,.6f),new(.35f,1.96f),new(-1.04f,.86f),new(1.33f,1.28f)),
                Rest(T.Compass,.62f,0,1.21f,.55f)),T.Flag,Orbitals(T.Flag,2,.56f,1,3,.72f)),
        ThreadWay = new("傀儡师","牵机点灵",Pigment.Arc,T.PuppetSeal,T.Doll,T.Bar,.72f,
            Suspend(T.Bar,T.Doll,4),T.Doll,Stack(Rest(T.Bar,1.19f),Wisps(0,1.2f,-.61f,.05f,4))),
        Weft = new("灵织师","织云成衣",Pigment.Glass,T.SilkSeal,T.Loom,T.Shuttle,.66f,
            Stack(Rest(T.Loom,1.59f,0,1.25f,0,.64f),
                Move(T.Shuttle,.72f,-1.1f,1.3f,1.12f,1.52f,0,.38f,.13f),
                Move(T.Shuttle,-.72f,1.12f,1.52f,-1,1,.31f,.62f),
                Move(T.Robe,.56f,0,1,0,1.51f,.45f,1,.19f,growth:2.62f)),T.Robe,
            Move(T.Shuttle,.8f,-.91f,1.35f,.91f,1.15f,arc:.22f)),
        Sprout = new("灵植师","催青",Pigment.Spirit,T.Shoot,T.Tree,T.Drop,.29f,
            Stack(Move(T.Tree,.42f,0,.78f,0,1.35f,growth:4.5f),
                Orbitals(T.Flower,4,.32f,.9f,1,.73f,.4f,1.81f,.37f),
                Move(T.Drop,.34f,-.6f,2.37f,0,.82f,0,.48f)),T.Fruit,
            Orbitals(T.Herb,3,.52f,1.16f,2,.33f)),
        Answer = new("御兽师","灵犀应鸣",Pigment.Glass,T.PawSeal,T.Fox,T.Paw,.39f,
            Stack(Exchange(T.Paw,.51f),Move(T.Fox,1.06f,-1,1,1,1.1f,arc:.66f,turn:-.1f)),T.Paw,
            Move(T.Paw,.63f,-.6f,.79f,.68f,1.4f,arc:.37f)),
        Pollinate = new("育蜂师","引蜂授粉",Pigment.Bronze,T.Honey,T.Hive,T.Bee,.51f,
            Stack(Rest(T.Flower,.78f,-.98f,.98f),Rest(T.Flower,.73f,.94f,1.3f,.32f),
                Move(T.Bee,.68f,-.92f,1.33f,.91f,1.65f,arc:.65f,sway:.10f,cycles:3),
                Move(T.Bee,.41f,-1.25f,1.6f,.62f,1.6f,.12f,1,.36f)),T.Bee,
            Orbitals(T.Bee,2,.45f,1.05f,5,.8f)),
        Tea = new("茶修","烹泉点雪",Pigment.Spirit,T.TeaSeal,T.Tea,T.Herb,.48f,
            Stack(Rest(T.Cup,1.01f,-.41f,.88f),Move(T.Tea,1.16f,.74f,1.73f,.46f,1.85f,0,.81f,.16f,0,.56f),
                Move(T.Drop,.25f,-.14f,1.61f,-.41f,1.12f,.21f,.58f),
                Move(T.Herb,.38f,-.91f,1.84f,-.46f,1.1f,.09f,.61f,.23f,0,2),Wisps(-.43f,1.09f,.94f,.13f,2,.48f)),T.Cup,
            Orbitals(T.Herb,2,.51f,.95f,2,.28f)),
        Hearth = new("灵厨","揭甑",Pigment.Bronze,T.Rice,T.Pot,T.Fire,.42f,
            Stack(Rest(T.Pot,1.6f,0,1.2f,0,.57f),Move(T.Fire,.82f,0,.59f,0,.76f,0,.57f,sway:.11f,cycles:3),
                Move(T.Bowl,1,0,1.07f,0,1.41f,.39f,1,growth:1.52f),Wisps(0,1.63f,.84f,.14f,3,.42f)),T.Bowl,
            Move(T.Herb,.63f,-.9f,1.3f,.62f,1.07f,arc:.75f,turn:4)),
        Pour = new("酿酒师","封坛藏月",Pigment.Bronze,T.Jar,T.Wine,T.Fruit,.39f,
            Stack(Orbitals(T.Fruit,4,.39f,1.35f,2,.19f,.42f,1.61f,0,.53f),
                Move(T.Wine,1.36f,0,.88f,0,1.23f,.22f,1,growth:1.18f),
                Move(T.Stamp,.61f,.78f,2.28f,0,1.41f,.41f,.87f)),T.Wine,
            Move(T.Fruit,.56f,-.6f,1.33f,.36f,.96f,arc:.62f,turn:2)),
        CastLots = new("卜筮","摇筒起卦",Pigment.Bronze,T.CoinSeal,T.Lots,T.Coin,.4f,
            Stack(Move(T.Lots,1,0,1.03f,.04f,.83f,0,.65f,.08f,-.3f,.63f,sway:.1f,cycles:3),
                Move(T.Coin,.54f,0,1.35f,-.82f,1.38f,.16f,1,.8f,0,7),
                Move(T.Coin,.54f,0,1.35f,.82f,1.38f,.2f,1,.7f,0,-7),
                Move(T.Coin,.6f,0,1.35f,0,1.67f,.32f,1,.62f,0,6)),T.Coin,
            Move(T.Lots,.83f,-.26f,1.33f,.08f,1.12f,angle:-.32f,turn:.67f,sway:.1f,cycles:3)),
        FindVein = new("堪舆","罗盘寻龙",Pigment.Spirit,T.NeedleSeal,T.Compass,T.Flag,.42f,
            Stack(Rest(T.Compass,1.53f,0,1.28f),Move(T.Needle,.23f,0,1.28f,0,1.35f,0,.94f,turn:4.1f),
                Trace(.26f,1,new(-1.42f,.48f),new(-.74f,.77f),new(-.33f,.69f),new(.48f,1.14f),new(1.16f,1.3f)),
                Rest(T.Flag,.61f,1.21f,1.58f,.58f)),T.Compass,
            Move(T.Compass,.97f,-.15f,1.29f,.15f,1.2f,turn:1.58f)),
        TraceStars = new("观星","步罡踏斗",Pigment.Arc,T.StarSeal,T.Astrolabe,T.Drop,.26f,
            Stack(Move(T.Astrolabe,1.38f,0,1.51f,0,1.51f,growth:2.13f),
                Wisps(0,1.11f,1.05f,.32f,4,.2f,.94f)),T.Astrolabe,
            Orbitals(T.Drop,4,.22f,1.17f,2,.81f)),
        Hammer = new("淬矿","熔砂凝金",Pigment.Flame,T.Crystal,T.Ore,T.Ingot,.62f,
            Stack(Rest(T.Ore,1.45f,0,1.28f,0,.58f),
                Move(T.Fire,.67f,0,.77f,0,1.34f,0,.76f,growth:2.1f,sway:.17f,cycles:4),
                Rest(T.Ingot,1.28f,.04f,1.27f,.53f)),T.Ingot,
            Orbitals(T.Ore,3,.37f,1.22f,2,.55f)),
        Pulp = new("抄纸","捞月成笺",Pigment.Glass,T.Crane,T.Screen,T.Paper,.47f,
            Stack(Move(T.Screen,1.78f,0,.77f,0,1.21f,0,.78f,angle:-.2f,turn:.34f),
                Wisps(0,.9f,-.51f,.06f,5,.18f,.77f),
                Move(T.Paper,1.25f,0,1.04f,.14f,1.69f,.43f,1,.16f,0,.18f)),T.Paper,
            Move(T.Screen,1.29f,-.21f,1.12f,.19f,1.24f,turn:.13f,sway:.14f,cycles:2)),
        Dew = new("炼髓","九转凝露",Pigment.Spirit,T.DewSeal,T.Still,T.Drop,.34f,
            Stack(Rest(T.Still,1.79f,-.2f,1.39f),Rest(T.Cup,.84f,.64f,.76f),
                Move(T.Drop,.32f,.54f,1.54f,.63f,.95f,.16f,.58f),
                Move(T.Drop,.36f,.54f,1.54f,.63f,.95f,.52f,.92f)),T.Drop,
            Wisps(0,1.81f,-1.02f,.12f,3));

    /// <summary>非制作结果单独登记。结果借用笔触与实物，不借用其它行业的整段动作。</summary>
    internal static readonly Cue
        StillIll = new("余毒未尽",1.56f,Pigment.Spirit,Stack(PulseLine,Move(T.Needle,.23f,.4f,1.63f,-.27f,1.06f,turn:1.55f))),
        Awaken = new("开灵",1.66f,Pigment.Glass,Stack(Rest(T.Fox,1.44f),Orbitals(T.Paw,4,.38f,.64f,2,2.37f))),
        ReturnHive = new("归巢",1.4f,Pigment.Bronze,Exchange(T.Bee,.57f)),
        Pollen = new("传粉",1.56f,Pigment.Bronze,Stack(Exchange(T.Bee,.52f),Rest(T.Flower,.82f,.11f,1.11f,.35f))),
        Rework = new("去浊返工",1.52f,Pigment.Glass,Stack(Exchange(T.Drop,.41f),Wisps(0,1,.91f))),
        Reread = new("旧法难续",1.36f,Pigment.Bronze,Move(T.Book,1.14f,0,1.37f,0,.71f,turn:-.51f,growth:.3f)),
        Renew = new("转修",1.7f,Pigment.Arc,Stack(Rest(T.Book,1.34f),Move(T.Brush,.66f,-.55f,1.73f,.71f,1.45f,arc:.32f)));
}
