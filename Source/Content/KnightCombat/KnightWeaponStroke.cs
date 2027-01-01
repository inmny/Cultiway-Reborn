using Cultiway.Utils.Extension;
using Cultiway.Core.Skills;
using Cultiway.Core.SubWorlds.Runtime;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Libraries;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Combat;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;

namespace Cultiway.Content.KnightCombat;

/// <summary>兵器、脚步和落点各按已提交的实际位置绘制。</summary>
internal sealed partial class KnightWeaponStroke(long cast, string weaponName, KnightManeuver motion, int level, WeaponAccent accent) : PixelWorldCast
{
    /// <summary>旧招的余势淡出时，新招的触点交给自己的画层。</summary>
    private static readonly Dictionary<long, KnightWeaponStroke> active = new();
    private readonly long castId = cast;
    private readonly int grade=level;
    private readonly InkPattern echo=WeaponCombatProfile.For(weaponName).Echo;
    internal static int Tier(Actor actor) => actor!=null&&actor.TryGetExtend(out var owner)&&owner.TryGetComponent(out Components.Knight knight)
        ? knight.CurrLevel : 0;
    private const float Density = 16f;
    private const int Size = 192;
    /// <summary>盾缘和飞屑用更密的像素。同样覆盖起点附近十二格。</summary>
    private float CanvasDensity => weapon == "shield" ? 24f : HasEdge ? WorldSpellBrush.Density : Density;
    private int CanvasSize => weapon == "shield" ? 288 : HasEdge ? (int)(12 * WorldSpellBrush.Density) : Size;
    private const string Edge = "#FFF1D4";
    private readonly (string Dark, string Body, string Light) colors = weaponName switch
    {
        "sword" => ("#263751", "#9BB9ED", "#F0F7FF"),
        "axe" => ("#713B27", "#F5A857", "#FFE4AC"),
        "hammer" => ("#594135", "#E4A962", "#FFE8B8"),
        "shield" => ("#9A3C1B", "#FF8B2E", "#FFCB75"),
        "bow" => ("#5C503C", "#C8B08A", "#F6E4A8"),
        _ => ("#18475D", "#75D9FA", "#DDF9FF"),
    };
    private readonly List<(Vector3 Point, Vector2 Forward, double At, bool Guard, bool Armor, int Stage,
        bool Exhausted, long Dragged, Vector2 DragStart)> sparks = new(5);
    /// <summary>保留实际握点、锋尖和作用拍，余势只连同一拍走过的地方。</summary>
    private readonly struct StrokeSample(Vector3 hand, Vector3 tip, Vector2 forward, float at, int stage,
        Vector2 rimSide, Vector2 rimUp)
    {
        internal readonly Vector3 Hand = hand, Tip = tip;
        internal readonly Vector2 Forward = forward, RimSide = rimSide, RimUp = rimUp;
        internal readonly float At = at;
        internal readonly int Stage = stage;
    }
    /// <summary>最近一小段真实兵器轨迹。</summary>
    private readonly List<StrokeSample> path = new(15);
    private bool airborne;
    private Vector2 foot;
    private readonly Vector2[] fan = new Vector2[4];
    private Vector2 origin;
    private PixelWorldCanvas air, ground;
    /// <summary>仅保存本拍实际兵器的两端。挥动余光不继续投影。</summary>
    private StrokeSample? currentWeapon;
    private bool readEnd;

    /// <summary>这层只显示，不取得动作控制；真正的能力仍按原入口完整执行。</summary>
    protected override bool HoldsCaster => false;
    protected override bool SurvivesSource => true;

    /// <summary>已受理的武器动作在可见时沿真实握点及锋面绘制。</summary>
    internal static void Start(Actor source, ConstructedCastStarted fact, KnightTechniqueAsset technique)
    {
        string group = WeaponCombatProfile.For(source.getWeaponAsset()?.group_id).Art;
        if (group == null ||
            !SpatialVisualEffects.IsRelevant(source.current_position, 7f)) return;
        var stroke = (KnightWeaponStroke)Start(technique.id + ".Stroke", new PixelWorldCastInput(source, source.current_position),
            _ => new KnightWeaponStroke(fact.CastId, group, technique.ActiveUse.Maneuver.Motion,Tier(source),technique.Accent), ownsCaster: false);
        if (stroke != null) active[fact.CastId] = stroke;
    }

    /// <summary>旧招归还人物时只停止采样，已经出现的余势继续散开。</summary>
    internal static void StopTracking(long id)
    {
        if (active.TryGetValue(id, out var stroke)) stroke.readEnd = true;
    }

    protected override void OnCancel()
    {
        if (!local) active.Remove(castId);
    }

    /// <summary>锋面和盾面只在实际扣血或承力的位置闪亮。</summary>
    internal static void Contact(Actor source, long cast, Vector3 point, Vector2 forward, double at, bool guard,
        int stage = -1, long target = 0, bool opposed = false, bool exhausted = false, Vector3 velocity = default)
    {
        if (!active.TryGetValue(cast, out var stroke) || stroke.Source != source || stroke.sparks.Count >= 8) return;
        bool armor = !guard && (stroke.weapon == "spear" && stroke.maneuver == KnightManeuver.Point ||
                              stroke.weapon == "axe" && stroke.maneuver == KnightManeuver.Heavy) &&
            World.world.units.get(target) is { } struck && struck.isAlive() &&
            CombatStatusEffects.HasStatus(struck, KnightTechniqueStatuses.ArmorBreak, source);
        Actor dragged = stroke.weapon == "axe" && stroke.maneuver == KnightManeuver.Pull && !guard &&
                        ((Vector2)velocity).sqrMagnitude > .01f ? World.world.units.get(target) : null;
        stroke.sparks.Add((point, forward, at, guard, armor, stage, exhausted, dragged?.id ?? 0,
            dragged == null ? default : (Vector2)dragged.current_position));
        if (guard)
        {
            stroke.Report(stroke.weapon == "sword"
                ? stroke.maneuver == KnightManeuver.Guard ? "SwordParry" : "SwordBlocked"
                : stroke.weapon == "spear" ? opposed ? "SpearBlocked" : "SpearParry"
                : stroke.weapon == "axe" ? opposed ? "AxeBlocked" : exhausted ? "AxeYield" : "AxeParry"
                : stroke.weapon == "hammer" ? opposed ? "HammerBlocked" : exhausted ? "HammerYield" : "HammerParry"
                : stroke.weapon == "shield" && opposed ? "ShieldOpposed"
                : stroke.weapon == "shield" && exhausted ? "ShieldYield" : "ShieldCatch", point, 0f, forward,
                height: point.z);
            SpatialCombatFeedback.Shake(point, stroke.weapon == "shield" && exhausted ? .10f : .045f);
        }
        else if (stroke.weapon == "shield")
        {
            stroke.Report("ShieldStrike", point, 0f, forward, target, height: point.z);
            if (stroke.maneuver == KnightManeuver.Bash) SpatialCombatFeedback.Shake(point, .095f);
        }
        else if (stroke.weapon == "axe")
        {
            stroke.Report("AxeStrike", point, velocity.magnitude, forward, target, height: point.z);
            if (stroke.maneuver is KnightManeuver.Heavy or KnightManeuver.Advance ||
                stroke.maneuver == KnightManeuver.Split && stage == 2)
                SpatialCombatFeedback.Shake(point, .085f);
        }
        else if (stroke.weapon == "hammer")
        {
            stroke.Report("HammerStrike", point, velocity.magnitude, forward, target, height: point.z);
            SpatialCombatFeedback.Shake(point, stroke.HammerHeavy(stage) ? .12f : .055f);
        }
        else if (stroke.maneuver == KnightManeuver.RushStop ||
                 stroke.maneuver == KnightManeuver.Lift && stage > 0)
            SpatialCombatFeedback.Shake(point, .078f);
        else if (stroke.weapon == "sword" &&
                 (stroke.maneuver == KnightManeuver.Heavy || stroke.maneuver == KnightManeuver.Flurry && stage == 2))
            SpatialCombatFeedback.Shake(point, .065f);
    }

    /// <summary>触点回调读同一次施放的兵器材质及用途。</summary>
    private readonly string weapon = weaponName;
    private readonly KnightManeuver maneuver = motion;

    /// <summary>实际落地才从同一个点画出震波。</summary>
    internal static void Ground(Actor source, long cast, Vector2 point, Vector2 direction, double at, bool hasWorldFootprint)
    {
        if (!active.TryGetValue(cast, out var stroke) || stroke.Source != source || stroke.impactSurface != null ||
            !GroundCoverageV4.OpenGround(GroundCoverageV4.At(point))) return;
        stroke.CaptureGroundImpact(point, direction, at, hasWorldFootprint);
        bool spear = stroke.weapon == "spear";
        stroke.Report(spear ? "SpearLanding" : stroke.weapon == "shield" ? "ShieldLanding" : "HammerLanding",
            point, 0f, direction);
        if (stroke.weapon == "shield") SpatialCombatFeedback.Shake(point, .13f);
        if (stroke.weapon == "hammer") SpatialCombatFeedback.Shake(point, stroke.maneuver == KnightManeuver.Skyfall ? .19f : .13f);
        if (spear)
        {
            SpatialCombatFeedback.Sound(CombatContactFeedback.Stone, point);
            SpatialCombatFeedback.Shake(point, stroke.maneuver == KnightManeuver.Skyfall ? .16f : .08f);
        }
    }

    /// <summary>开一层锋尖和一层地面。像素资料固定在本招实际地图起点附近。</summary>
    protected override void Begin(PixelWorldCastInput input)
    {
        OpenCanvas(Root, input.Target);
    }

    private SubWorldCombat scene;
    private SurfaceAftermath.Preview preview;
    private bool local => scene != null;
    private Vector3 localFoot;
    private float Height => local ? localFoot.z : Source.position_height;

    private Actor localActor;

    internal void OpenLocal(Transform root, Vector3 start, SubWorldCombat arena, Actor bearer)
    {
        localActor = bearer;
        scene = arena;
        preview = new SurfaceAftermath.Preview(arena);
        localFoot = start;
        OpenCanvas(root, start);
    }

    internal void HitLocal(Vector3 point, Vector2 direction, float age, int stage, bool guard, bool exhausted = false, bool armor = false)
    {
        if (sparks.Count < 8) sparks.Add((point, direction, age, guard, armor, stage, exhausted, 0, default));
    }

    internal void DrawLocal(AbilityCast action, BodyActionBinding binding, Vector3 position, float time)
    {
        if (Ended) return;
        localFoot = position;
        if(weapon=="bow"&&action.BodyPose is { } draw&&!action.Finished)
            Echo(action,draw.Hand,draw.Hand+(Vector3)binding.Direction,binding.Direction,time);
        else if (action.Plan.Body.WeaponForm != null && action.BodyPose is { } pose && !action.Finished)
        {
            var matrix = action.Plan.Body.HeldWeaponMatrix(pose);
            if (binding.StrokePoint(matrix, pose.Hand, action.Age) is { } tip)
                ReadPose(action, pose.Hand, tip, binding.Direction, time, matrix);
        }
        readEnd = action.Finished;
        Advance(time);
    }

    private void OpenCanvas(Transform root, Vector2 start)
    {
        canvasRoot = root;
        origin = foot = departure = start;
        air = Own(new PixelWorldCanvas(root, "兵器锋势", RenderSortingLayerNames.EffectsTop_5, 2, CanvasSize, CanvasSize, CanvasDensity));
        ground = Own(new PixelWorldCanvas(root, "兵器落点", RenderSortingLayerNames.Objects_4, -36, CanvasSize, CanvasSize, CanvasDensity));
        air.Place(origin, false);
        ground.Place(origin, false);
    }

    /// <summary>最新样点取正式动作。上一段余势先淡下去，结束后回收两层。</summary>
    protected override void Advance(float elapsed)
    {
        float linger = HasEdge ? EdgeLife : weapon == "shield"
            ? ShieldTrailLife : weapon == "axe" ? AxeTrailLife : weapon == "hammer" ? HammerTrailLife : maneuver switch
        {
            KnightManeuver.Sweep => .235f, KnightManeuver.Charge => .25f, KnightManeuver.Skyfall => .21f,
            KnightManeuver.CloseSweep or KnightManeuver.Flurry => .12f,
            _ => .175f
        };
        double now = local ? elapsed : Map.getCurWorldTime();
        float contactLife = weapon is "shield" or "hammer" ? .37f : weapon == "axe" ? .34f : .26f;
        sparks.RemoveAll(spark => now - spark.At > contactLife);
        while (path.Count > 0 && elapsed - path[0].At > linger) path.RemoveAt(0);
        if (!readEnd)
        {
            Vector2 next = local ? localFoot : Source.current_position;
            if ((next - foot).sqrMagnitude > .016f)
            {
                if (!airborne && Height < .12f && (next - foot).sqrMagnitude < 1.45f)
                {
                    float stride = Mathf.Clamp01((next - foot).magnitude / .62f);
                    Disturb(foot, foot - next, .54f + stride * .54f, dustOnly: true);
                }
                foot = next;
            }
            airborne = Height >= .12f;
            if (!local) ReadWeapon();
        }
        Vector2 center = foot + Vector2.up * Height * .5f;
        if ((center - origin).sqrMagnitude > 12.25f)
        {
            origin = center;
            air.Place(origin, false);
            ground.Place(origin, false);
        }
        float landAge = impactSurface == null ? -1f : (float)(now - impactSurface.At);
        if (readEnd && path.Count == 0 && sparks.Count == 0 &&
            preview?.Active != true && (landAge < 0f || landAge >= ImpactLife))
        { Complete(); return; }
        air.Clear();
        ground.Clear();
        if (currentWeapon is { } held)
        {
            ground.ShadowEdge(held.Hand, held.Tip, .10f, .84f);
            if (held.RimSide != default || held.RimUp != default)
            {
                float radius = Mathf.Max(held.RimSide.magnitude, held.RimUp.magnitude) / CanvasDensity;
                ground.Shadow(held.Tip, radius, radius * .44f, .78f);
            }
            currentWeapon = null;
        }
        if (landAge is >= 0f and < ImpactLife) DrawGroundImpact(landAge);
        preview?.Draw(ground, origin, CanvasSize * .5f, CanvasDensity);
        if (HasEdge) DrawEdge(elapsed, linger);
        else if (weapon == "shield") DrawShield(elapsed, linger);
        else if (weapon == "axe") DrawAxe(elapsed, linger);
        else if (weapon == "hammer") DrawHammer(elapsed, linger);
        else DrawTrail(elapsed, linger);
        DrawContacts(now);
        air.Publish();
        ground.Publish();

        void ReadWeapon()
        {
            if(weapon=="bow")
            {
                if((grade>=3||accent!=null)&&ActionSimulation.TryReadActingHand(castId,out var grip,out var aim,out var draw))
                    Echo(draw,grip,grip+(Vector3)aim,aim,elapsed);
                return;
            }
            if (!ActionSimulation.TryReadHeldStrokePose(castId, out var hand, out var tip, out var direction,
                    out var action, out var weaponPose))
                readEnd = true;
            else ReadPose(action, hand, tip, direction, elapsed, weaponPose);
        }
    }

    /// <summary>出手、格挡和收臂共用本人的阶段。脱手后不再保留手中兵器的重影。</summary>
    private void Echo(AbilityCast action,Vector3 hand,Vector3 tip,Vector2 facing,float time,Matrix4x4 held=default)
    {
        if(action.Finished)return;
        var motion=accent!=null?DrawAccent(accent,action,hand,tip,facing,time,held):default;
        if(grade<3||echo==null)return;
        var body=action.Plan.Body;
        float stamp=action.Age;
        if(action.Plan.UsesHeldWeapon && stamp>=body.ReleaseAt)return;
        float rise=Mathf.Clamp01(stamp/Mathf.Max(.052f,body.ReleaseAt));
        float settle=Mathf.Clamp01((body.Duration-stamp)/Mathf.Max(.079f,body.Duration-body.ActiveUntil));
        motion.Gather=rise;
        motion.Ready=settle;
        float progress=Mathf.Clamp01(stamp/Mathf.Max(.01f,body.Duration));
        float scale=Mathf.Lerp(.93f,2.61f,(grade-3)/6f);
        var at=InkPose.Project(new Vector3(foot.x,foot.y,Height));
        var grip=InkPose.Project(hand);
        var steel=InkPose.Project(tip);
        float intensity=(.47f+.061f*(grade-3))*Mathf.Min(1,rise*2)*settle;
        if(intensity<.013f)return;
        var surface=new InkToken(null,0,edge:accent?.Reflection);
        InkPose pose=new(at,grip-at,steel-grip,time,progress,scale,(int)castId,
            behind:tip.y>hand.y+.08f,actionAge:stamp-body.ReleaseAt,working:intensity,section:facing,
            contents:(grade&15)|(Mathf.Max(0,action.BodyStage)<<4),flow:motion,token:surface);
        if (Systems.Render.RealmDisplayRenderSystem.Equip(local ? localActor : Source, scene, echo, pose)) return;
        InkBatch.Add(this, echo, pose, HasEdge ? Metal : Pigment.Bronze, 5, true);
    }

    /// <summary>所有场地使用相同的锋面投影与采样间隔。</summary>
    private void SampleWeapon(Vector3 hand, Vector3 tip, Vector2 direction, float elapsed, int stage, Matrix4x4 weaponPose, bool active)
    {
        if (weapon is "spear" or "shield" or "hammer" && maneuver is KnightManeuver.Ground or KnightManeuver.Skyfall)
        {
            // 枪势压到地表就收住，落地后的力量由真实落点另画。
            if (impactSurface != null) return;
            tip.z = Mathf.Max(0f, tip.z);
        }
        Vector2 rimSide = default, rimUp = default;
        if (weapon == "shield")
        {
            // 与铁盾模型的椭圆外缘取同一平面，再投到原版俯视画面。
            tip += weaponPose.MultiplyVector(new Vector3(0f, 0f, -.09f));
            rimSide = ShieldCanvasVector(weaponPose.MultiplyVector(Vector3.right * .88f));
            rimUp = ShieldCanvasVector(weaponPose.MultiplyVector(Vector3.up * 1.16f));
        }
        else if (weapon == "hammer")
        {
            rimSide = HammerCanvasVector(weaponPose.MultiplyVector(Vector3.up * .27f));
            rimUp = HammerCanvasVector(weaponPose.MultiplyVector(Vector3.forward * .35f));
        }
        var sample = new StrokeSample(hand, tip, direction, elapsed, stage, rimSide, rimUp);
        currentWeapon = sample;
        if (active) SweepSurface(sample);
        else previousGroundSample = null;
        if (path.Count == 0) path.Add(sample);
        else
        {
            var last = path[path.Count - 1];
            if (stage != last.Stage || (weapon is "spear" or "sword" or "shield" or "axe" or "hammer"
                    ? elapsed - last.At >= .018f
                    : elapsed > last.At && (tip - last.Tip).sqrMagnitude > .0003f))
                path.Add(sample);
        }
    }

    /// <summary>将实际三维枪头投到原版俯视画面，地面另外绘制。</summary>
    private Vector2 Pixel(Vector3 at) => Pixel(new Vector2(at.x, at.y + at.z));

    /// <summary>地图往上为正，画布从上往下数行。</summary>
    private Vector2 Pixel(Vector2 at) => CanvasDirection(at - origin) * CanvasDensity + Vector2.one * (CanvasSize * .5f);

    /// <summary>世界来向和高度偏移也按画布的行方向换算。</summary>
    private static Vector2 CanvasDirection(Vector2 direction) => new(direction.x, -direction.y);

    /// <summary>横扫用不同时间的杆与锋尖围成刃面。其他直刺以锋尖原路拖出厚短痕。</summary>
    private void DrawTrail(float elapsed, float linger)
    {
        for (int i = 1; i < path.Count; i++)
        {
            var before = path[i - 1];
            var after = path[i];
            Vector2 a = Pixel(before.Tip), b = Pixel(after.Tip);
            float trail = 1f - Mathf.Clamp01((elapsed - after.At) / linger);
            Vector2 stride = b - a;
            if (stride.sqrMagnitude < .04f) continue;
            if (maneuver is KnightManeuver.Sweep or KnightManeuver.Pull or KnightManeuver.Lift or KnightManeuver.CloseSweep)
            {
                fan[0] = Vector2.Lerp(a, Pixel(before.Hand), .58f);
                fan[1] = a;
                fan[2] = b;
                fan[3] = Vector2.Lerp(b, Pixel(after.Hand), .58f);
                air.Poly(colors.Dark, trail * .69f, fan);
                fan[0] = Vector2.Lerp(a, fan[0], .53f);
                fan[3] = Vector2.Lerp(b, fan[3], .53f);
                air.Poly(colors.Body, trail * .75f, fan);
            }
            else if (weapon is "hammer" or "shield" || maneuver is KnightManeuver.RushStop or KnightManeuver.Skyfall)
            {
                Vector2 side = new Vector2(-stride.y, stride.x).normalized * (weapon == "shield" ? 5.7f : 4f) * trail;
                fan[0] = a - side * .44f; fan[1] = a + side * .44f;
                fan[2] = b + side; fan[3] = b - side;
                air.Poly(colors.Dark, .80f * trail, fan);
                air.Bar(b - side, b + side, 1.3f * trail, colors.Body, .92f * trail);
            }
            else air.Bar(a, b, (maneuver == KnightManeuver.Charge ? 2f : 3.5f) * trail + .45f, colors.Dark, trail * .84f);
            air.Bar(a, b, (weapon is "hammer" or "shield" ? 2.6f : 1.24f) * trail + .36f, colors.Light, trail * .94f);
            if (trail > .53f) air.Bar(Vector2.Lerp(a, b, .34f), b, .55f, Edge, trail);
        }
    }

    /// <summary>接触高光朝来势分开，盾面火星沿盾缘向两侧散开。</summary>
    private void DrawContacts(double now)
    {
        foreach (var spark in sparks)
        {
            float age = (float)(now - spark.At);
            if(accent!=null)DrawReceipt(accent,spark.Point,spark.Forward,age,spark.Stage,spark.Guard);
            if (HasEdge)
            {
                DrawEdgeContact(spark.Point, spark.Forward, age, spark.Stage, spark.Guard, spark.Armor);
                continue;
            }
            Vector2 center = Pixel(spark.Point);
            Vector2 forward = CanvasDirection(spark.Forward);
            Vector2 side = new(-forward.y, forward.x);
            if (weapon == "shield")
            {
                DrawShieldContact(center, forward, side, age, spark.Guard, spark.Exhausted);
                continue;
            }
            if (weapon == "axe")
            {
                DrawAxeContact(center, forward, side, age, spark.Guard, spark.Armor, spark.Stage, spark.Dragged, spark.DragStart);
                continue;
            }
            if (weapon == "hammer")
            {
                DrawHammerContact(center, forward, age, spark.Guard, spark.Stage);
                continue;
            }
        }
    }
}
