using System;
using System.IO;
using UnityEngine;

namespace Cultiway.Core.Visuals.ActorActions;

/// <summary>整身动作编号。相同动作可以从日常行为、装备或招式使用。</summary>
internal enum ActorActionId
{
    Unarmed, Thrust, Slash, Heavy, Guard, Shoot, Throw, Cast, Channel, Ward, Summon,
    Dash, Leap, Land, Pull, Recoil, Meditate, Study, Work, Carry, Drink, Teleport,
    StraightPunch, PalmPush, FoldedElbow, RisingKnee, LowSweep, LongSpearThrust,
    SpearBreach, SpearWheel, SpearLift, SpearAirThrust, SpearSlam, SpearReturn,
    SpearCharge, SpearCloseSweep, SpearSkyfall, SpearDeflect, SpearWithdraw, SpearBlossom, SpearTrip, SpearSet,
    SwordPress, SwordParry, SwordSide, SwordPass, SwordFlurry, SwordBackhand, SwordFlurryFinish,
    SwordChase, SwordLow, SwordTurn, SwordWithdraw, SwordSplit,
    ShieldBrace, ShieldCover, ShieldParry, ShieldFlip, ShieldDrive, ShieldSweep, ShieldWithdraw, ShieldDrop,
    AxeReturn, AxeHook, AxeCleave, AxeChase, AxeParry, AxeRise, AxeWithdraw, AxeThreeSteps, AxeBackCut, AxeWhirl,
    HammerShove, HammerCrush, HammerQuake, HammerChase, HammerIntercept, HammerLift, HammerSweep, HammerWithdraw,
    HammerDouble, HammerRebound, HammerWhirl, HammerDive,
    BowQuick, BowCharged, BowRetreat, BowVolley, BowSide, BowPursuit, BowThree, BowPierce, BowVault, BowRain
}

/// <summary>执行者确认的动作段落。</summary>
internal enum ActorActionPhase { Prepare, Act, Recover, Contact }

/// <summary>用当前帧、站立帧或步态帧摆出完整轮廓。</summary>
internal enum ActorActionFrame { Current, Stand, Step }

/// <summary>一帧整身姿态和持物转角。位移以当前精灵的高度为单位。</summary>
internal readonly struct ActorActionPose(float lean, float width, float height, float reach = 0f,
    float itemAngle = 0f, ActorActionFrame frame = ActorActionFrame.Current, int beats = 1)
{
    internal float Lean { get; } = lean;
    internal Vector2 Scale { get; } = new(width, height);
    internal float Reach { get; } = reach;
    internal float ItemAngle { get; } = itemAngle;
    internal ActorActionFrame Frame { get; } = frame;
    /// <summary>原地站直的空拍可接回当前步态或对敌姿势。</summary>
    internal bool AtRest => Lean == 0f && Reach == 0f && ItemAngle == 0f && Scale == Vector2.one;
    /// <summary>这张姿态在本段占的拍数，平分时每张一拍。</summary>
    internal int Beats { get; } = beats;
}

/// <summary>同一原版整身帧可出现在不同拍子，兵器转角跟随当前拍。</summary>
internal sealed class ActorActionClip(float preparationSeconds, float actionSeconds, float recoverySeconds,
    ActorActionPose[] prepare, ActorActionPose[] act, ActorActionPose[] recover, bool followsAim = false,
    float missHold = 0f, ActorActionPose? contactPose = null)
{
    internal float Preparation { get; } = preparationSeconds;
    internal float Action { get; } = actionSeconds;
    internal float Recovery { get; } = recoverySeconds;
    internal float Total => Preparation + Action + Recovery;

    /// <summary>重心沿地图上的发力方向偏移，包括向地图前后方出手。</summary>
    internal bool FollowsAim { get; } = followsAim;
    /// <summary>空挥时在收势开头保持伸展的秒数，占用原有收势时间。</summary>
    internal float MissHold { get; } = missHold;
    /// <summary>作用段碰实后顶住的姿态，空挥继续沿原来方向伸展。</summary>
    internal ActorActionPose? ContactPose { get; } = contactPose;
    /// <summary>登记时算好各段总拍数。</summary>
    private readonly int prepareBeats = CountBeats(prepare), actBeats = CountBeats(act), recoverBeats = CountBeats(recover);

    /// <summary>累加本段每张姿态的停留拍数。</summary>
    private static int CountBeats(ActorActionPose[] poses)
    {
        int total = 0;
        foreach (ActorActionPose pose in poses) total += pose.Beats;
        return total;
    }

    /// <summary>按角色时钟将动作时长换成阶段和进度。局部战场使用实际蓄势时长。</summary>
    internal (ActorActionPhase Phase, float Progress) Timing(float age, float prepare, bool looping = false)
    {
        if (age < prepare && prepare > 0) return (ActorActionPhase.Prepare, age / prepare);
        float elapsed = age - prepare;
        if (looping) return (ActorActionPhase.Act, elapsed % Action / Action);
        if (elapsed < Action) return (ActorActionPhase.Act, elapsed / Action);
        return (ActorActionPhase.Recover, Recovery > 0 ? (elapsed - Action) / Recovery : 1);
    }

    /// <summary>按真实进度选择整身帧。分段以外的停留自然保持末帧。</summary>
    internal ActorActionPose Sample(ActorActionPhase phase, float progress)
    {
        if (phase == ActorActionPhase.Contact && ContactPose is { } braced) return braced;
        var (frames, beats) = phase switch
        {
            ActorActionPhase.Prepare => (prepare, prepareBeats),
            ActorActionPhase.Act or ActorActionPhase.Contact => (act, actBeats),
            _ => (recover, recoverBeats)
        };
        float beat = progress * beats;
        for (int i = 0; i < frames.Length - 1; i++)
        {
            if (beat < frames[i].Beats) return frames[i];
            beat -= frames[i].Beats;
        }
        return frames[frames.Length - 1];
    }
}

/// <summary>以原版完整贴图制作常用动作。各招决定何时跨段。</summary>
internal static class ActorActionClips
{
    /// <summary>战斗空隙沿用人物自己的原版步态，长杆保持斜持，其他持物沿用自然握姿。</summary>
    internal static ActorActionPose Ready(bool polearm) => polearm
        ? Frame(7, 1.02f, .94f, .025f, 36) : Frame(5, 1.03f, .93f, .015f);
    private static readonly ActorActionPose upright = Frame(0, 1, 1);
    private static readonly ActorActionPose drawBack = Frame(-12, .91f, .92f, -.06f, 32);
    private static readonly ActorActionPose crouch = Frame(-3, 1.1f, .77f, -.03f, 11, ActorActionFrame.Stand);
    private static readonly ActorActionPose step = Frame(11, .95f, .96f, .04f, 0, ActorActionFrame.Step);
    private static readonly ActorActionPose forward = Frame(22, 1.14f, .89f, .14f, -16, ActorActionFrame.Step);
    private static readonly ActorActionPose stand = Frame(0, 1, 1, frame: ActorActionFrame.Stand);
    private static readonly ActorActionPose brace = Frame(-8, 1.12f, .84f, -.05f, 64);
    private static readonly ActorActionPose lift = Frame(-9, .91f, 1.13f, -.02f, 57, ActorActionFrame.Stand);
    private static readonly ActorActionPose settle = Frame(6, 1.04f, .94f, .025f, -4);
    private static readonly ActorActionPose[] recover = [settle, upright];
    private static readonly ActorActionPose[] recoverBraced = [crouch, settle, upright];

    private static readonly ActorActionClip[] clips =
    [
        new(.09f, .12f, .15f, [drawBack], [forward, settle], recover), // 拳掌
        new(.16f, .12f, .19f, [step, drawBack], [Frame(27, 1.16f, .86f, .19f, -24, ActorActionFrame.Step), forward], recover), // 刺
        new(.14f, .16f, .19f, [drawBack, lift], [Frame(24, 1.08f, .94f, .11f, -72), Frame(15, 1.12f, .86f, .105f, -35)], recover), // 横斩
        new(.28f, .15f, .27f, [drawBack, lift, Frame(-19, .91f, 1.15f, -.04f, 96)], [Frame(34, 1.22f, .79f, .17f, -87), crouch], recoverBraced), // 重击
        new(.1f, .24f, .15f, [crouch, brace], [brace, Frame(-13, 1.16f, .79f, -.075f, 68)], recoverBraced), // 架挡
        new(.13f, .09f, .17f, [stand, drawBack], [Frame(-12, .94f, 1.07f, -.025f, -19), Frame(5, 1, 1, .035f, -6)], recover), // 射击
        new(.19f, .11f, .19f, [drawBack, lift], [forward, Frame(18, 1.08f, .97f, .097f, -52)], recover), // 投掷
        new(.17f, .12f, .18f, [stand, drawBack, lift], [Frame(17, 1.10f, 1.04f, .095f, 12), forward], recover), // 引诀
        new(.23f, .32f, .21f, [crouch, lift], [Frame(10, .98f, 1.05f, .045f, 20), forward, Frame(8, 1.04f, 1.03f, .06f, 15)], recover), // 持续施法
        new(.22f, .18f, .19f, [stand, brace], [Frame(-5, 1.13f, 1.04f, .025f, 72), brace], recoverBraced), // 护体
        new(.27f, .22f, .25f, [crouch, drawBack, lift], [Frame(-18, .93f, 1.19f, -.045f, 94), lift, stand], recover), // 召唤
        new(.11f, .21f, .16f, [crouch, step], [Frame(28, 1.08f, .78f, .105f, 22, ActorActionFrame.Step), forward, step], recoverBraced), // 步法
        new(.12f, .23f, .18f, [crouch, step], [Frame(18, .87f, 1.21f, .055f, 14, ActorActionFrame.Step), lift, step], recoverBraced), // 腾跃
        new(0f, .085f, .16f, [crouch], [Frame(9, 1.21f, .69f, .022f, -9), crouch], recoverBraced), // 落地
        new(.18f, .22f, .21f, [forward, step], [Frame(-29, 1.04f, .88f, -.085f, 42), drawBack], recover), // 牵拉
        new(0f, .085f, .17f, [upright], [Frame(-28, 1.14f, .82f, -.13f, 21), drawBack], recover), // 受击
        new(.18f, .48f, .18f, [stand, crouch], [Frame(0, 1.06f, .77f, frame: ActorActionFrame.Stand), Frame(0, 1.02f, .81f, frame: ActorActionFrame.Stand)], [crouch, stand]), // 修炼
        new(.16f, .32f, .16f, [stand, step], [Frame(12, 1, .89f, .025f, 54, ActorActionFrame.Stand), Frame(6, 1, .93f, 0, 48, ActorActionFrame.Stand)], recover), // 研读
        new(.10f, .12f, .19f, [lift, drawBack], [Frame(28, 1.09f, .84f, .075f, -58), crouch], recover), // 劳作
        new(.13f, .25f, .15f, [crouch, lift], [Frame(-6, 1.02f, .90f, -.01f, 69, ActorActionFrame.Step), step], recover), // 搬运
        new(.12f, .19f, .18f, [stand, lift], [Frame(-8, .97f, 1.04f, 0, 83, ActorActionFrame.Stand), lift], recover), // 服用
        new(.21f, .16f, .20f, [crouch, lift], [Frame(0, .78f, 1.15f, frame: ActorActionFrame.Stand), lift], recoverBraced), // 传送

        // 贯锋直拳：肩线先回扣，再沿一条直线送出；命中后迅速立稳。
        new(.20f, .14f, .34f,
            [stand, Frame(-16, .88f, .97f, -.07f, frame: ActorActionFrame.Stand, beats: 2)],
            [step, Frame(24, 1.10f, .93f, .095f, frame: ActorActionFrame.Step, beats: 3)],
            [settle, Frame(0, 1, 1, frame: ActorActionFrame.Stand, beats: 4)], followsAim: true, missHold: .065f),
        // 拦门推掌：宽站沉腰，保持前压到作用窗口闭合，再分两拍卸力。
        new(.23f, .22f, .34f,
            [stand, Frame(-5, 1.22f, .72f, -.035f, frame: ActorActionFrame.Stand, beats: 3)],
            [Frame(10, 1.22f, .78f, .04f), Frame(20, 1.26f, .82f, .085f, frame: ActorActionFrame.Stand, beats: 4)],
            [Frame(12, 1.15f, .83f, .045f, frame: ActorActionFrame.Stand, beats: 2), settle, stand], followsAim: true),
        // 贴身折肘：收窄轮廓蓄住，近身短转，急停时仍收着肘。
        new(.20f, .23f, .35f,
            [Frame(4, .84f, 1.02f), Frame(-19, .73f, .96f, -.02f, frame: ActorActionFrame.Stand, beats: 2)],
            [Frame(28, .93f, .88f, .025f, frame: ActorActionFrame.Step, beats: 2), Frame(11, .77f, .95f, .015f, beats: 3)],
            [Frame(-6, .82f, .98f, frame: ActorActionFrame.Stand), stand], followsAim: true),
        // 托山提膝：脚下压低再拔高，保持单步剪影，落回宽站。
        new(.24f, .28f, .49f,
            [settle, Frame(8, 1.18f, .64f, .018f, frame: ActorActionFrame.Stand, beats: 3)],
            [Frame(2, 1.04f, .86f), Frame(-12, .79f, 1.23f, .025f, frame: ActorActionFrame.Step, beats: 3)],
            [Frame(-4, .89f, 1.08f, frame: ActorActionFrame.Step), crouch, stand], followsAim: true),
        // 贴地扫足：先折低，随地图上的扫角横压，再从低处逐拍起身。
        new(.24f, .31f, .49f,
            [crouch, Frame(-22, 1.09f, .62f, -.045f, frame: ActorActionFrame.Step, beats: 2)],
            [Frame(12, 1.21f, .60f, .045f, frame: ActorActionFrame.Step),
             Frame(31, 1.34f, .58f, .105f, frame: ActorActionFrame.Step, beats: 3)],
            [Frame(16, 1.18f, .68f, .04f, frame: ActorActionFrame.Step, beats: 2), crouch, stand], followsAim: true),
        // 引杆送锋：沉身蓄住，随枪尖开放踏出；刺空多留半拍，随后抽杆回正。
        new(.29f, .21f, .56f,
            [Frame(-5, 1.03f, .94f, -.03f, 48, ActorActionFrame.Stand),
             Frame(-19, 1.09f, .77f, -.16f, 62, ActorActionFrame.Stand, beats: 3)],
            [Frame(8, 1.09f, .81f, .03f, 78, ActorActionFrame.Step),
             Frame(32, 1.11f, .86f, .24f, 58, ActorActionFrame.Step, beats: 3)],
            [Frame(20, 1.11f, .85f, .13f, 65, ActorActionFrame.Step),
             Frame(7, 1.05f, .89f, .04f, 66, ActorActionFrame.Step),
             Frame(-6, .98f, .96f, -.035f, 36, ActorActionFrame.Stand), stand],
            followsAim: true, missHold: .09f,
            contactPose: Frame(24, 1.20f, .75f, .15f, 66, ActorActionFrame.Step)),
        // 长枪贯阵时整个人伏在连续跑步的脚点上。
        new(.10f, .48f, .14f, [crouch, drawBack],
            [Frame(37, 1.21f, .73f, .17f, 68, ActorActionFrame.Step), Frame(32, 1.14f, .78f, .21f, 65, ActorActionFrame.Step)], recover,
            followsAim: true),
        // 旋身从低处发力，枪挥到另一侧后身体继续带出半步。
        new(.12f, .21f, .22f, [Frame(-26, 1.1f, .72f, -.11f, 16, ActorActionFrame.Stand)],
            [Frame(9, 1.25f, .68f, .14f, -78), Frame(32, 1.19f, .88f, .20f, -57), Frame(-8, 1.09f, 1f, .02f, 19)],
            recover, followsAim: true),
        // 挑飞先沉腰，沿着枪杆抬高人身。
        new(.095f, .15f, .10f, [crouch], [Frame(16, 1.09f, .73f, .17f, -23), lift], [lift, crouch], followsAim: true),
        // 追刺的整身姿态跟随实际腾跃高度。
        new(.08f, .14f, .22f, [lift], [Frame(29, 1.14f, .83f, .21f, 63, ActorActionFrame.Step), forward],
            [Frame(19, .89f, .95f, .02f, 22), crouch, stand], followsAim: true),
        // 枪尾在下落前举高，接地时压住全身。
        new(.095f, .42f, .10f, [crouch, drawBack],
            [lift, Frame(-22, .89f, 1.13f, -.10f, 108), Frame(26, 1.24f, .68f, .11f, -85, beats: 2), crouch],
            recoverBraced, followsAim: true),
        // 回马枪先后转，再把重心甩进新的前冲方向。
        new(.17f, .14f, .18f, [Frame(-25, .92f, .80f, -.13f, 134, ActorActionFrame.Step), drawBack],
            [Frame(34, 1.16f, .75f, .22f, 68, ActorActionFrame.Step), forward], recover, followsAim: true),
        // 冲锋先伏身，触人立刻宽站刹住。
        new(.12f, .61f, .17f, [drawBack, crouch],
            [Frame(34, 1.17f, .68f, .14f, 53, ActorActionFrame.Step), Frame(16, 1.2f, .64f, .06f, 68, ActorActionFrame.Step)],
            recoverBraced, followsAim: true, contactPose: Frame(14, 1.25f, .63f, .04f, 81, ActorActionFrame.Stand)),
        // 贴身横摆保持枪杆收短，近敌撞开后马上收回。
        new(.12f, .17f, .16f, [Frame(-13, 1.13f, .76f, -.06f, -36)],
            [Frame(8, 1.21f, .70f, .06f, -68, ActorActionFrame.Step), Frame(17, 1.16f, .78f, .09f, -61)],
            [crouch, settle], followsAim: true),
        // 高坠在顶点尽量收窄，冲下以后落成宽站。
        new(.16f, .49f, .19f, [crouch, drawBack],
            [Frame(-7, .81f, 1.23f, -.08f, 116), Frame(-18, .76f, 1.17f, -.075f, 135),
             Frame(24, .93f, 1.08f, .17f, -79), Frame(19, 1.30f, .63f, .11f, -87)],
            recoverBraced, followsAim: true),
        // 拨挡侧移，枪杆稳一拍再卸力。
        new(.16f, .29f, .22f, [Frame(-9, .99f, .86f, -.05f, 45, ActorActionFrame.Step)],
            [Frame(-12, 1.19f, .80f, -.08f, 105, ActorActionFrame.Step), brace], recover,
            followsAim: true, contactPose: Frame(-19, 1.24f, .76f, -.11f, 108, ActorActionFrame.Stand)),
        // 撤枪时脚步向外，持枪方向还朝近敌。
        new(.10f, .22f, .13f, [crouch], [Frame(-30, .94f, .78f, -.13f, 64, ActorActionFrame.Step),
            Frame(-16, 1.17f, .76f, -.06f, 77, ActorActionFrame.Step)], [brace, settle], followsAim: true),
        // 连点三次短伸，最后一枪的整身前压最明显。
        new(.14f, .51f, .17f, [drawBack], [step, forward, drawBack, forward, drawBack,
            Frame(32, 1.17f, .81f, .16f, 62, ActorActionFrame.Step)], recover, followsAim: true),
        // 绊步不拔高，收势从低重心站起。
        new(.16f, .13f, .15f, [Frame(-10, 1.17f, .68f, -.04f, 17), crouch],
            [Frame(12, 1.31f, .65f, .1f, -37, ActorActionFrame.Step)], recoverBraced, followsAim: true),
        // 拒阵钉住脚下，枪尖迎住来人以后再卸力。
        new(.22f, .53f, .18f, [step, crouch], [Frame(-6, 1.24f, .71f, -.055f, 75, ActorActionFrame.Stand)],
            recoverBraced, followsAim: true, contactPose: Frame(19, 1.29f, .67f, .1f, 63, ActorActionFrame.Stand)),
        // 蓄势重击举到肩上，一脚踏稳再压下去。
        new(.22f, .13f, .12f, [drawBack, Frame(-20, .9f, 1.13f, -.07f, 94, beats: 3)],
            [Frame(29, 1.19f, .74f, .13f, -72, ActorActionFrame.Step), crouch], recoverBraced, followsAim: true,
            contactPose: Frame(22, 1.22f, .72f, .10f, -61, ActorActionFrame.Stand)),
        // 半步架剑，挡实时身体收紧。
        new(.08f, .26f, .15f, [Frame(-8, .92f, .95f, -.02f, 41, ActorActionFrame.Step)],
            [Frame(-9, 1.14f, .81f, -.02f, -62, ActorActionFrame.Step), brace], recover, followsAim: true,
            contactPose: Frame(-16, 1.22f, .75f, -.06f, -45, ActorActionFrame.Stand)),
        // 先向旁边落脚，刺出去时保持短促前倾。
        new(.15f, .14f, .17f, [step, Frame(-17, .80f, .87f, -.04f, 24, ActorActionFrame.Step, 2)],
            [Frame(24, .97f, .91f, .15f, -16, ActorActionFrame.Step), settle], recover, followsAim: true),
        // 穿身斩保留走步轮廓直到从人群侧面落脚。
        new(.14f, .23f, .15f, [crouch, step],
            [Frame(27, .90f, .78f, .15f, -72, ActorActionFrame.Step), Frame(24, 1.21f, .85f, .13f, -35, ActorActionFrame.Step)],
            [step, settle, stand], followsAim: true),
        // 三拍各自收放，反手侧重另一侧，末拍压低落稳。
        new(.066f, .09f, .09f, [drawBack], [Frame(15, .89f, 1.01f, .075f, -61, ActorActionFrame.Step)], [step, drawBack],
            followsAim: true),
        new(.05f, .13f, .09f, [step], [Frame(-13, 1.12f, .82f, .025f, 62, ActorActionFrame.Step),
            Frame(14, 1.15f, .78f, .09f, 48, ActorActionFrame.Step)], [settle, lift], followsAim: true),
        new(.08f, .11f, .17f, [lift], [Frame(38, 1.23f, .76f, .15f, -88, ActorActionFrame.Step)], recoverBraced, followsAim: true,
            contactPose: Frame(23, 1.25f, .71f, .1f, -70, ActorActionFrame.Stand)),
        // 踏隙刺先跑一步，然后用更长的整身前倾送锋。
        new(.17f, .13f, .16f, [crouch, Frame(29, .96f, .80f, .12f, 19, ActorActionFrame.Step, 2)],
            [Frame(36, 1.13f, .76f, .22f, -16, ActorActionFrame.Step), forward], recover, followsAim: true),
        // 低锋截步把整身轮廓压在贴地刃路上。
        new(.13f, .15f, .15f, [settle, crouch], [Frame(13, 1.28f, .58f, .085f, -50, ActorActionFrame.Step)],
            recoverBraced, followsAim: true),
        // 回身削转过去先缩身，打完从自己的新面向立直。
        new(.12f, .17f, .16f, [Frame(-21, .83f, .86f, -.07f, 106, ActorActionFrame.Step)],
            [Frame(14, 1.24f, .84f, .08f, 65, ActorActionFrame.Step), settle], recover, followsAim: true),
        // 撤步时留一拍横剑护住面前，脚点继续侧退。
        new(.12f, .17f, .16f, [brace], [Frame(-28, .94f, .77f, -.115f, -61, ActorActionFrame.Step),
            Frame(-15, 1.1f, .83f, -.06f, -58, ActorActionFrame.Step)], [step, stand], followsAim: true),
        // 折步的第一斩短而快，后一斩沿另一个脚点用反手。
        new(.106f, .143f, .126f, [step, drawBack], [Frame(26, .91f, .86f, .11f, -63, ActorActionFrame.Step)],
            [step, brace], followsAim: true),
        // 沉肩先压低，脚站定以后用宽身姿硬吃来力。
        new(.13f, .48f, .23f, [stand, Frame(-3, 1.22f, .68f, frame: ActorActionFrame.Stand)],
            [Frame(-9, 1.25f, .81f, -.05f, frame: ActorActionFrame.Stand)], recoverBraced, followsAim: true,
            contactPose: Frame(-24, 1.31f, .68f, -.10f, frame: ActorActionFrame.Stand)),
        // 横跨时依次抬脚和压稳，盾面随真实持物姿态正对来路。
        new(.09f, .32f, .21f, [brace], [Frame(-2, .82f, 1.06f, frame: ActorActionFrame.Step),
            Frame(4, 1.15f, .77f, frame: ActorActionFrame.Step)], [brace, stand], followsAim: true),
        // 短拍挡来势，翻盾前的间隙重新沉下。
        new(.077f, .105f, .07f, [settle], [Frame(5, 1.15f, .86f, .07f), brace],
            [crouch], followsAim: true, contactPose: Frame(-17, 1.14f, .80f, -.09f)),
        // 第二拍以窄长的上扬身形接出盾缘上挑。
        new(.063f, .134f, .23f, [crouch], [Frame(19, 1.02f, 1.15f, .12f, frame: ActorActionFrame.Step), lift],
            [settle, stand], followsAim: true),
        // 直顶在第二步加速，撞实后宽站顿住。
        new(.20f, .35f, .26f, [stand, Frame(-14, 1.1f, .66f, -.12f, frame: ActorActionFrame.Stand)],
            [Frame(37, 1.22f, .66f, .20f, frame: ActorActionFrame.Step), Frame(28, 1.2f, .77f, .17f, frame: ActorActionFrame.Step)],
            recoverBraced, followsAim: true, contactPose: Frame(11, 1.32f, .61f, .11f, frame: ActorActionFrame.Stand)),
        // 脚下小转，盾先收满一侧，再甩过前方。
        new(.178f, .29f, .21f, [Frame(-25, .90f, .74f, -.09f, frame: ActorActionFrame.Stand)],
            [Frame(-9, 1.07f, .79f, -.04f), Frame(21, 1.26f, .76f, .13f, frame: ActorActionFrame.Step),
             Frame(-7, 1.08f, .94f, .02f)], recover, followsAim: true),
        // 后撤的躯干朝后倾，最后用后脚稳住。
        new(.05f, .32f, .17f, [brace], [Frame(-28, .96f, .85f, -.10f, frame: ActorActionFrame.Step),
            Frame(-16, 1.18f, .72f, -.08f, frame: ActorActionFrame.Step)], [crouch, stand], followsAim: true),
        // 先缩身离地，抬盾时伸直，盾触地后整个人压低。
        new(.207f, .42f, .24f, [crouch, step],
            [Frame(-11, .80f, 1.19f, -.07f, frame: ActorActionFrame.Stand),
             Frame(17, .90f, 1.07f, .07f), Frame(31, 1.23f, .63f, .15f, frame: ActorActionFrame.Step, beats: 2)],
            recoverBraced, followsAim: true, contactPose: Frame(25, 1.29f, .61f, .095f, frame: ActorActionFrame.Stand)),
        // 回身从侧边跨到外侧，刃到对面时人还在压低重心。
        new(.16f, .29f, .20f, [drawBack, step], [Frame(-23, 1.06f, .82f, -.05f, frame: ActorActionFrame.Step),
            Frame(26, 1.26f, .76f, .17f, frame: ActorActionFrame.Step)], [step, stand], followsAim: true),
        // 探出后用后脚收力，整身姿态跟真实退步一起反向。
        new(.17f, .24f, .31f, [step, forward], [forward, Frame(-31, 1.18f, .79f, -.12f, frame: ActorActionFrame.Step)],
            [Frame(-24, 1.07f, .81f, -.11f, frame: ActorActionFrame.Step), brace, stand], followsAim: true),
        // 抬高时窄，踏定后压成宽站，斧头停在真实接触一侧。
        new(.398f, .161f, .22f, [drawBack, Frame(-20, .83f, 1.2f, -.05f, frame: ActorActionFrame.Stand, beats: 3)],
            [Frame(34, 1.26f, .70f, .17f, frame: ActorActionFrame.Stand), crouch], recoverBraced, followsAim: true,
            contactPose: Frame(23, 1.32f, .66f, .12f, frame: ActorActionFrame.Stand)),
        // 追斧前段低身疾走，最后一步才把力送到手上。
        new(.095f, .58f, .22f, [drawBack, crouch], [Frame(36, 1.12f, .73f, .11f, frame: ActorActionFrame.Step, beats: 3),
            forward, Frame(16, 1.24f, .71f, .05f, frame: ActorActionFrame.Stand)], recoverBraced,
            followsAim: true, contactPose: Frame(17, 1.32f, .68f, .09f, frame: ActorActionFrame.Stand)),
        // 横柄稳一拍，挡实后肩和脚先后卸力。
        new(.078f, .30f, .20f, [step], [Frame(6, 1.11f, .88f, .025f, frame: ActorActionFrame.Step), brace], recover,
            followsAim: true, contactPose: Frame(-23, 1.20f, .75f, -.11f, frame: ActorActionFrame.Stand)),
        // 上撩先贴低，再拔成窄长的身形。
        new(.155f, .24f, .18f, [Frame(-10, 1.12f, .67f, -.035f, frame: ActorActionFrame.Step), crouch],
            [step, Frame(12, .85f, 1.21f, .09f, frame: ActorActionFrame.Step), lift], recover, followsAim: true),
        // 急退时脚在向外走，手仍在正面低处扫过。
        new(.097f, .29f, .25f, [crouch], [Frame(-30, 1.09f, .67f, -.14f, frame: ActorActionFrame.Step),
            Frame(-18, 1.19f, .71f, -.065f, frame: ActorActionFrame.Step)], [step, crouch, stand], followsAim: true),
        // 连斧的前两拍分别短削和向另一侧反手。
        new(.135f, .14f, .14f, [step, drawBack], [Frame(26, 1.08f, .84f, .12f, frame: ActorActionFrame.Step)],
            [crouch, step], followsAim: true),
        new(.1f, .134f, .14f, [crouch], [Frame(-20, 1.19f, .83f, .06f, frame: ActorActionFrame.Step), forward],
            [step, lift], followsAim: true),
        // 每圈交替压身和换脚，转向读对应时刻的实际身体朝向。
        new(.156f, .994f, .24f, [drawBack, crouch],
            [Frame(16, 1.22f, .78f, .037f, frame: ActorActionFrame.Step),
             Frame(6, .96f, .97f, .027f, frame: ActorActionFrame.Step),
             Frame(20, 1.26f, .74f, .048f, frame: ActorActionFrame.Step),
             Frame(8, 1.05f, .92f, .025f, frame: ActorActionFrame.Step)],
            [Frame(-14, 1.13f, .72f, -.055f, frame: ActorActionFrame.Stand), settle, stand], followsAim: true),
        // 顶锤短促平推，随后胸前回握。
        new(.117f, .16f, .20f, [brace, crouch],
            [Frame(31, 1.24f, .72f, .15f, frame: ActorActionFrame.Step), forward], recoverBraced, followsAim: true),
        // 原地蓄锤举过头顶，停住再从高处压低。
        new(.402f, .198f, .26f, [drawBack, Frame(-21, .83f, 1.22f, -.07f, frame: ActorActionFrame.Stand, beats: 3)],
            [Frame(34, 1.30f, .65f, .12f, frame: ActorActionFrame.Stand), crouch],
            [crouch, settle, stand], followsAim: true),
        // 震地重锤拖着走，锤印形成时脚已经踏稳。
        new(.132f, .584f, .264f, [crouch, step],
            [Frame(22, 1.17f, .75f, .04f, frame: ActorActionFrame.Step, beats: 2),
             Frame(30, 1.24f, .62f, .11f, frame: ActorActionFrame.Stand)], recoverBraced, followsAim: true),
        // 奔步时伏身，前脚刹住后才送肩。
        new(.084f, .630f, .206f, [crouch, step],
            [Frame(32, 1.09f, .70f, .14f, frame: ActorActionFrame.Step, beats: 3),
             Frame(27, 1.29f, .71f, .13f, frame: ActorActionFrame.Stand)], recoverBraced, followsAim: true),
        // 架柄先立在低处，拨开来势后才拔身。
        new(.078f, .12f, .09f, [step, crouch],
            [Frame(-12, 1.20f, .74f, -.035f, frame: ActorActionFrame.Stand)],
            [crouch, step], followsAim: true),
        new(.07f, .205f, .18f, [crouch],
            [Frame(16, 1.13f, .75f, .07f, frame: ActorActionFrame.Step),
             Frame(-16, .82f, 1.20f, .02f, frame: ActorActionFrame.Step)], recover, followsAim: true),
        // 横移比锤光更早启动，扫出时宽身压低。
        new(.156f, .374f, .20f, [crouch, step],
            [Frame(-13, .95f, .81f, -.05f, frame: ActorActionFrame.Step),
             Frame(22, 1.35f, .66f, .13f, frame: ActorActionFrame.Step, beats: 2)], [step, stand], followsAim: true),
        // 斜退的身势与向前伸出的柄尾相对。
        new(.073f, .292f, .325f, [settle],
            [Frame(-28, 1.08f, .77f, -.12f, frame: ActorActionFrame.Step)], [step, brace, stand], followsAim: true),
        // 第一锤短撞，下一拍反向折步，收在低位。
        new(.126f, .179f, .25f, [step, brace],
            [Frame(25, 1.12f, .84f, .12f, frame: ActorActionFrame.Step)], [step, lift], followsAim: true),
        new(.095f, .155f, .20f, [lift],
            [Frame(-14, .97f, .87f, .04f, frame: ActorActionFrame.Step),
             Frame(30, 1.27f, .67f, .12f, frame: ActorActionFrame.Step)], recoverBraced, followsAim: true),
        // 旋身连续换脚，斧与锤共用实际朝向，各有自己的重心。
        new(.151f, 1.171f, .268f, [drawBack, crouch],
            [Frame(14, 1.13f, .85f, .032f, frame: ActorActionFrame.Step),
             Frame(24, 1.27f, .73f, .07f, frame: ActorActionFrame.Step),
             Frame(9, 1.01f, .89f, .03f, frame: ActorActionFrame.Step)],
            [Frame(-18, 1.21f, .70f, -.06f, frame: ActorActionFrame.Stand), crouch, stand], followsAim: true),
        // 上升缩腿，顶点立直，急坠时整个人向下压。
        new(.19f, .665f, .335f, [crouch, step],
            [Frame(-12, .84f, 1.17f, -.045f, frame: ActorActionFrame.Step, beats: 2),
             Frame(-8, .84f, 1.23f, -.02f, frame: ActorActionFrame.Stand),
             Frame(30, 1.22f, .71f, .12f, frame: ActorActionFrame.Step)],
            [crouch, crouch, settle, stand], followsAim: true),

        // 点射探身，蓄射用扎定的脚和沉肩拉开。
        new(.14f, .08f, .18f, [settle, step],
            [Frame(14, 1.11f, .97f, .09f, -5, ActorActionFrame.Step)], recover, followsAim: true),
        new(.67f, .08f, .35f, [stand, Frame(-20, 1.10f, .79f, -.075f, -21, ActorActionFrame.Stand, 3)],
            [Frame(20, 1.18f, .79f, .09f, 11, ActorActionFrame.Stand)], recoverBraced, followsAim: true),
        // 回射始终朝来路，扇射把身形和弓都横展。
        new(.48f, .08f, .20f, [Frame(-29, 1.05f, .75f, -.12f, 31, ActorActionFrame.Step, 3), brace],
            [Frame(-17, 1.12f, .80f, -.01f, -11, ActorActionFrame.Stand)], [crouch, step, stand], followsAim: true),
        new(.43f, .08f, .26f, [step, Frame(-7, 1.18f, .84f, -.04f, 45, ActorActionFrame.Stand)],
            [Frame(11, 1.31f, .90f, .095f, 17, ActorActionFrame.Stand)], recover, followsAim: true),
        new(.33f, .08f, .27f, [crouch, Frame(4, .91f, .91f, .01f, 46, ActorActionFrame.Step)],
            [Frame(7, 1.17f, .97f, .06f, 0, ActorActionFrame.Step)],
            [Frame(2, .92f, .91f, 0, -34, ActorActionFrame.Step), step, stand], followsAim: true),
        new(.49f, .08f, .22f, [Frame(34, 1.18f, .71f, .105f, 69, ActorActionFrame.Step, 3), crouch],
            [Frame(20, 1.29f, .72f, .10f, 1, ActorActionFrame.Stand)], recoverBraced, followsAim: true),
        // 连射每一次收手都为下一次松弦预留回拉。
        new(.20f, .08f, .15f, [stand, drawBack],
            [Frame(12, 1.13f, .93f, .065f, 0, ActorActionFrame.Stand)],
            [settle, Frame(-12, 1.05f, .86f, -.05f, -30, ActorActionFrame.Stand)], followsAim: true),
        new(.51f, .08f, .26f, [step, Frame(-18, 1.18f, .70f, -.04f, -12, ActorActionFrame.Stand, 3)],
            [Frame(30, 1.22f, .72f, .13f, -13, ActorActionFrame.Stand)], recoverBraced, followsAim: true),
        new(.42f, .08f, .44f, [crouch, step, Frame(-9, .77f, 1.15f, -.03f, 28, ActorActionFrame.Step, 2)],
            [Frame(22, 1.01f, .93f, .12f, -41, ActorActionFrame.Step)],
            [Frame(16, .93f, 1.05f, .04f, -33), crouch, stand], followsAim: true),
        new(.49f, .08f, .25f, [settle, Frame(-26, .86f, 1.17f, -.08f, 72, ActorActionFrame.Stand, 3)],
            [Frame(-21, .91f, 1.21f, -.045f, 83, ActorActionFrame.Stand)], [lift, stand], followsAim: true)
    ];

    /// <summary>读取共享的动作资料。</summary>
    internal static ActorActionClip Get(ActorActionId id) => clips[(int)id];

    /// <summary>在编译招式时按固定名称查动作。省略时由上一层决定。</summary>
    /// <param name="name">随招式保存的动作名。</param><param name="path">填写动作名的位置。</param>
    internal static ActorActionId? Resolve(string name, string path)
    {
        if (name == null) return null;
        if (Enum.IsDefined(typeof(ActorActionId), name)) return (ActorActionId)Enum.Parse(typeof(ActorActionId), name);
        throw new InvalidDataException(path + "：未知整身动作 " + name);
    }

    /// <summary>登记一帧完整姿态。</summary>
    private static ActorActionPose Frame(float tilt, float width, float height, float reach = 0f,
        float item = 0f, ActorActionFrame frame = ActorActionFrame.Current, int beats = 1) =>
        new(tilt, width, height, reach, item, frame, beats);
}
