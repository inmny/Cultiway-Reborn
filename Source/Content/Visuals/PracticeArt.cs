using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using static Cultiway.Content.Visuals.PixelFx.ArtMotion;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;
using Cue = Cultiway.Content.ResultArt.Cue;

namespace Cultiway.Content;

/// <summary>按发生的事配色、选笔。书版、物种、境界与绘制无关。</summary>
internal static partial class PracticeArt
{
    private static readonly Pigment
        Cinnabar = new("#390c22", "#7c0e2a", "#c91339", "#ff4851", "#fff1c5", "#ffa68c"),
        Pale = new("#10182f", "#153063", "#337dab", "#65edf3", "#e8ffff", "#88ffdd"),
        Paper = new("#291d38", "#543968", "#a66fcc", "#ffbd50", "#fff1a9", "#ef4533"),
        Venom = new("#101e30", "#135444", "#1faf64", "#a3f73e", "#faffe2", "#ff6867"),
        Iron = new("#1f1428", "#412335", "#87272a", "#f75b21", "#ffdf86", "#ff9d38"),
        Night = new("#140e30", "#332266", "#613ad0", "#a387ff", "#ffffff", "#58dbff"),
        Orchid = new("#351141", "#681057", "#bb2d99", "#ff7bd1", "#fff0ef", "#fa425a"),
        Sun = new("#522637", "#934021", "#dd821f", "#ffd02e", "#fffbd4", "#fff178");

    /// <summary>初次收取只现来路，炼成后才显出完整形体。</summary>
    private static readonly Cue
        Collect = new("收煞", .86f, Iron, Infall),
        Blood = new("纳血", 1.1f, Cinnabar, Thread, Infall),
        Vessel = new("封骨", 1.1f, Paper, Thread, Gather),
        Nest = new("养巢", 1.1f, Venom, Thread, Gather),
        Star = new("采根", 1.1f, Night, Thread, Infall);

    internal static readonly Cue
        Protected = new("器物护主",1.16f,Pale,Stack(Orbitals(T.Seal,3,.53f,.65f,2,1.81f,.56f,.39f),Wisps(0,.14f,.8f))),
        TransferShop = new("传印交坊",1.67f,Sun,Exchange(T.Stamp,.71f,.82f),Breath),
        Contract = new("落契",1.55f,Paper,Stack(Rest(T.Paper,1.53f),Move(T.Stamp,.62f,.66f,2.19f,.33f,1.15f,.18f,.94f))),
        Receipt = new("交金",1.5f,Sun,Exchange(T.Coin,.51f)),
        Fulfilled = new("应验",1.45f,Sun,Stack(Rest(T.Coin,.91f),Orbitals(T.Drop,6,.18f,1.27f,2,.49f))),
        Disproved = new("失算",1.36f,Night,Stack(Move(T.Coin,.62f,0,1.57f,-.81f,.78f,turn:4),Severance)),
        Pledge = new("借命",1.72f,Cinnabar,Stack(Exchange(T.Fire,.45f),Rest(T.Coin,.73f,.14f,1.39f))),
        ReturnLife = new("灯续",1.95f,Sun,Stack(Orbitals(T.Fire,7,.34f,1.56f,3,.22f),Rest(T.Fire,.72f,0,1.27f,.55f))),
        YieldFruit = new("分果",1.3f,Sun,Exchange(T.Fruit,.65f)),
        Shelter = new("衔露",1.35f,Pale,Exchange(T.Drop,.46f)),
        Pearl = new("收丹",1.89f,Sun,Stack(Rest(T.Furnace,1.38f,0,.96f,0,.77f),
            Move(T.Lid,1.03f,0,1.47f,-.94f,2.04f,.02f,.72f,.31f,0,.42f),
            Move(T.Pill,.33f,0,1.22f,0,1.79f,.25f,1,.54f,growth:2.4f),Wisps(0,1.21f,.75f,.31f,3,.16f,.82f)),Breath,usesTool: true),
        PulseReading = new("悬丝诊脉",1.7f,Pale,Stack(Exchange(T.Herb,.42f,.47f,true),
            Move(T.Needle,.27f,-.43f,1.91f,-.26f,.86f,turn:-.22f),Move(T.Needle,.27f,.49f,1.87f,.27f,.93f,.16f,1,turn:.23f)),usesTool: true),
        DoseGiven = new("施药",1.52f,Sun,Exchange(T.Pill,.47f)),
        Recovered = new("回春",1.7f,Venom,Stack(Exchange(T.Herb,.55f),Wisps(0,.79f,1.04f))),
        Script = new("永字八法",1.94f,Sun,Tablet,Breath,usesTool: true),
        View = new("咫尺千里",1.95f,Pale,Stack(Move(T.Scroll,.91f,0,1,0,1.31f,growth:2.76f),
            Move(T.Brush,.68f,-1.2f,1.66f,1.24f,1.79f,.12f,.83f,.21f,0,-.36f)),Breath,usesTool: true),
        Dip = new("留笔",1.5f,Paper,Stack(Exchange(T.Brush,.51f),Rest(T.Inkstone,.81f,-.1f,.78f))),
        SealWork = new("合印",1.8f,Sun,Stack(Rest(T.Scroll,1.86f),Move(T.Stamp,.58f,.7f,2.37f,.54f,1.17f,.12f,.86f))),
        Gambit = new("弃角",1.8f,Paper,StonePlay(true),Breath,usesTool: true),
        Match = new("双活",2.2f,Paper,StonePlay(true),Thread,usesTool: true),
        Passage = new("留生",1.8f,Pale,StonePlay(true),Rising,usesTool: true),
        Setback = new("绝路",1.6f,Cinnabar,StonePlay(false),Scatter,usesTool: true),
        Blossom = new("疏花",1.65f,Orchid,Stack(Exchange(T.Flower,.54f),Move(T.Flower,.51f,.13f,1.39f,-.86f,.25f,turn:3))),
        RetreatFlag = new("撤旗",1.7f,Iron,Exchange(T.Flag,.74f)),
        Waypoint = new("过岭",1.62f,Pale,Move(T.Staff,.86f,.79f,.88f,.36f,1.22f,arc:.15f,angle:-.23f,turn:.36f),usesTool: true),
        TeachWay = new("问道",1.56f,Paper,Exchange(T.Book,.72f)),
        KeepWay = new("舍气",1.35f,Sun,Move(T.Book,1.02f,0,1.36f,.3f,1.95f,growth:.45f)),
        Startle = new("惊弦",.82f,Sun,Resound(1.14f,.75f)),
        Break = new("弦断",1.2f,Cinnabar,Resound(1.5f,1.84f),Severance),
        Retune = new("复拍",1.65f,Pale,Resound(.49f,0),Breath),
        Duet = new("同声相应",1.65f,Pale,Stack(Exchange(T.Zither,.77f,.55f,true),SkyStrings)),
        Escape = new("血遁", .88f, Cinnabar, RetreatTrail, Scatter),
        Restore = new("滴血重生", 1.84f, Cinnabar, Lotus, Infall),
        Attach = new("寄念", 1.45f, Pale, Wraiths, Thread),
        Summon = new("借念", 1.55f, Pale, Wraiths, Scatter),
        Recoil = new("怨魂反噬", 1.62f, Pale, Returning, Severance),
        Raise = new("起骨", 1.86f, Paper, Talismans, Rising),
        Hatch = new("出蛊", 1.58f, Venom, Swarm, Rising),
        Share = new("同命", 1.18f, Venom, Thread, Swarm),
        Guard = new("煞兵护体", 1.48f, Iron, Blades, Rising),
        Graft = new("吞星", 1.88f, Night, Vortex, Infall),
        Reject = new("排异", 1.33f, Night, Eruption, Severance),
        Seed = new("种念", 1.65f, Orchid, Lotus, Thread),
        Tithe = new("抽悟", 1.44f, Orchid, Thread, Infall),
        Sever = new("逆练断念", 1.22f, Orchid, Severance, Scatter),
        Vow = new("担运", 1.54f, Sun, Thread, Constellation),
        Pay = new("移运", 1.88f, Sun, Constellation, Thread);

    /// <summary>同命契决定养成时显示哪一类印记。</summary>
    internal static Cue Birth(PracticeClause clause) => clause.SharedHarm > 0 ? Hatch : Raise;

    internal static Cue Intake(PracticeClause clause) => clause.Use switch
    {
        PracticeUse.Guard => Collect,
        PracticeUse.Vitality => Blood,
        PracticeUse.Incubate => clause.SharedHarm > 0 ? Nest : Vessel,
        PracticeUse.Digest => Star,
        _ => null
    };
}
