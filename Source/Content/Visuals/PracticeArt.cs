using Cultiway.Content.Libraries;
using Cultiway.Content.Visuals.PixelFx;
using static Cultiway.Content.Visuals.PixelFx.InkPatterns;
using Cue = Cultiway.Content.ResultArt.Cue;

namespace Cultiway.Content;

/// <summary>按发生的事配色、选笔。书版、物种、境界与绘制无关。</summary>
internal static class PracticeArt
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
        Hammer = new("落星锤",1.48f,Iron,StrikeAnvil,Sparks),
        Pulp = new("捞月帘",1.66f,Pale,PaperScreen,Streamers),
        Dew = new("凝露",1.8f,Venom,HerbalDew,RisingDrops),
        Contract = new("落契",1.32f,Paper,Handscroll,Thread),
        Receipt = new("交金",1.5f,Sun,FortuneCoins(3),Thread),
        CastLots = new("掷爻",1.52f,Paper,Trigram,FortuneCoins(3)),
        FindVein = new("定穴",1.66f,Venom,Luopan,Thread),
        TraceStars = new("步斗",1.88f,Night,SevenLights,Drift),
        Fulfilled = new("应验",1.25f,Sun,Constellation,Rising),
        Disproved = new("失算",1.12f,Iron,Severance,Scatter),
        Pledge = new("借命",1.72f,Cinnabar,Thread,Ring(1.14f)),
        ReturnLife = new("灯续",1.95f,Sun,SevenLights,Infall),
        Hearth = new("揭甑",1.6f,Iron,SteamBowl,Rising),
        Pour = new("倾盏",1.8f,Sun,Flask,Streamers),
        Weft = new("引梭",1.5f,Orchid,Shuttle,Thread),
        Feast = new("分甘",1.36f,Sun,Thread,RisingDrops),
        Sprout = new("春息",1.6f,Venom,Thread,Leaves),
        YieldFruit = new("分果",1.3f,Sun,Leaves,Rising),
        Answer = new("应鸣",1.52f,Paper,Thread,Pulse),
        Shelter = new("衔露",1.35f,Pale,Thread,RisingDrops),
        ForgeWay = new("叩铁",1.52f,Iron,Blades,Sparks),
        SealWay = new("落印",1.52f,Paper,Talismans,Drift),
        FieldWay = new("还灵",1.52f,Pale,Constellation,Pulse),
        ThreadWay = new("牵丝",1.52f,Orchid,Planes,Thread),
        Mend = new("补纹",1.3f,Sun,Thread,Sparks),
        Kindle = new("候火",1.4f,Sun,Censer,Rising),
        Pearl = new("收丹",1.7f,Sun,Gather,Pulse),
        ListenPulse = new("内观",1.45f,Venom,PulseLine,Rising),
        PulseReading = new("悬丝诊脉",1.55f,Venom,Thread,PulseLine),
        DoseGiven = new("施药",1.52f,Sun,Thread,Gather),
        Recovered = new("回春",1.7f,Venom,PulseLine,Pulse),
        Script = new("永字八法",1.6f,Sun,Tablet,Rising),
        View = new("咫尺千里",1.8f,Venom,Panorama,Rising),
        Dip = new("留笔",1.5f,Paper,Thread,Gather),
        SealWork = new("合印",1.8f,Sun,Thread,Pulse),
        Gambit = new("弃角",1.8f,Paper,StonePlay(true),Scatter),
        Match = new("双活",2.2f,Paper,StonePlay(true),Thread),
        Passage = new("留生",1.8f,Pale,StonePlay(true),Rising),
        Setback = new("绝路",1.6f,Cinnabar,StonePlay(false),Scatter),
        Blossom = new("疏花",1.65f,Orchid,Thread,Lotus),
        RetreatFlag = new("撤旗",1.7f,Iron,Thread,Severance),
        Waypoint = new("过岭",1.42f,Pale,Footprint,Rising),
        TeachWay = new("问道",1.45f,Paper,Thread,Gather),
        KeepWay = new("舍气",1.32f,Sun,Pulse,Planes),
        Startle = new("惊弦", .82f, Sun, Severance, Scatter),
        Break = new("弦断", 1.2f, Cinnabar, Severance, Sparks),
        Retune = new("复拍", 1.4f, Pale, Gather, Pulse),
        Duet = new("同声相应", 1.65f, Pale, Thread, Rising),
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
