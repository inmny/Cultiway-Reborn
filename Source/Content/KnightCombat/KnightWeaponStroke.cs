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
internal sealed partial class KnightWeaponStroke(long cast, string weaponName, KnightManeuver motion) : PixelWorldCast
{
    /// <summary>旧招的余势淡出时，新招的触点交给自己的画层。</summary>
    private static readonly Dictionary<long, KnightWeaponStroke> active = new();
    private readonly long castId = cast;
    private const float Density = 16f;
    private const int Size = 192;
    /// <summary>盾缘和飞屑用更密的像素。同样覆盖起点附近十二格。</summary>
    private float CanvasDensity => weapon == "shield" ? 24f : Density;
    private int CanvasSize => weapon == "shield" ? 288 : Size;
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
    private readonly string anchor = weaponName switch
    {
        "axe" when motion == KnightManeuver.Guard => "short",
        "axe" => "edge",
        "hammer" when motion == KnightManeuver.Withdraw => "pommel",
        "hammer" when motion == KnightManeuver.Counter => "short",
        "hammer" => "face/right",
        "shield" => "face",
        "spear" when motion is KnightManeuver.CloseSweep or KnightManeuver.Guard => "shaft",
        "sword" when motion == KnightManeuver.Guard => "edge",
        "spear" when motion == KnightManeuver.Ground => "butt", _ => "tip"
    };
    private readonly List<(Vector3 Point, Vector2 Forward, double At, bool Guard, bool Armor, int Stage,
        bool Exhausted, long Dragged, Vector2 DragStart)> sparks = new(5);
    private bool groundIsSpear;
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
    private readonly List<(Vector2 From, Vector2 To, float At)> steps = new(12);
    private Vector2 foot;
    private readonly Vector2[] fan = new Vector2[4], stone = new Vector2[3];
    private Vector2 origin, landing;
    private Vector2 groundForward;
    private double landedAt = -1d;
    private PixelWorldCanvas air, ground;
    private bool readEnd;

    /// <summary>这层只显示，不取得动作控制；真正的能力仍按原入口完整执行。</summary>
    protected override bool HoldsCaster => false;
    protected override bool SurvivesSource => true;

    /// <summary>已受理的武器动作在可见时沿真实握点及锋面绘制。</summary>
    internal static void Start(Actor source, ConstructedCastStarted fact, KnightTechniqueAsset technique)
    {
        string group = source.getWeaponAsset()?.group_id;
        if (group is not ("spear" or "sword" or "axe" or "hammer" or "shield" or "bow") ||
            !SpatialVisualEffects.IsRelevant(source.current_position, 7f)) return;
        var stroke = (KnightWeaponStroke)Start(technique.id + ".Stroke", new PixelWorldCastInput(source, source.current_position),
            _ => new KnightWeaponStroke(fact.CastId, group, technique.ActiveUse.Maneuver.Motion), ownsCaster: false);
        if (stroke != null) active[fact.CastId] = stroke;
    }

    /// <summary>旧招归还人物时只停止采样，已经出现的余势继续散开。</summary>
    internal static void StopTracking(long id)
    {
        if (active.TryGetValue(id, out var stroke)) stroke.readEnd = true;
    }

    protected override void OnCancel() => active.Remove(castId);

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

    /// <summary>箭真的伤人后在原版触点留下几枚轻屑。</summary>
    internal static void ArrowContact(Vector3 point, Vector2 forward)
    {
        if (!SpatialVisualEffects.IsRelevant(point, 3f)) return;
        Vector3 travel = forward;
        SpatialVisualEffects.Particle(point, -travel * 1.1f + Vector3.forward * .55f,
            new Color(.94f, .86f, .63f), .17f, .19f, SpatialParticleMaterial.Fragment);
    }

    /// <summary>实际落地才从同一个点画出震波。</summary>
    internal static void Ground(Actor source, long cast, Vector2 point, Vector2 direction, double at, bool spear = false)
    {
        if (!active.TryGetValue(cast, out var stroke) || stroke.Source != source || stroke.landedAt >= 0d) return;
        stroke.landing = point;
        stroke.landedAt = at;
        stroke.groundIsSpear = spear;
        stroke.groundForward = direction;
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
        origin = foot = input.Target;
        air = Own(new PixelWorldCanvas(Root, "兵器锋势", RenderSortingLayerNames.EffectsTop_5, 2, CanvasSize, CanvasSize, CanvasDensity));
        ground = Own(new PixelWorldCanvas(Root, "兵器落点", RenderSortingLayerNames.Objects_4, -36, CanvasSize, CanvasSize, CanvasDensity));
        air.Place(origin, false);
        ground.Place(origin, false);
    }

    /// <summary>最新样点取正式动作。上一段余势先淡下去，结束后回收两层。</summary>
    protected override void Advance(float elapsed)
    {
        float linger = weapon == "spear" ? SpearTrailLife : weapon == "sword" ? SwordTrailLife : weapon == "shield"
            ? ShieldTrailLife : weapon == "axe" ? AxeTrailLife : weapon == "hammer" ? HammerTrailLife : maneuver switch
        {
            KnightManeuver.Sweep => .235f, KnightManeuver.Charge => .25f, KnightManeuver.Skyfall => .21f,
            KnightManeuver.CloseSweep or KnightManeuver.Flurry => .12f,
            _ => .175f
        };
        double now = Map.getCurWorldTime();
        float contactLife = weapon is "shield" or "hammer" ? .37f : weapon == "axe" ? .34f : .26f;
        sparks.RemoveAll(spark => now - spark.At > contactLife);
        while (path.Count > 0 && elapsed - path[0].At > linger) path.RemoveAt(0);
        while (steps.Count > 0 && elapsed - steps[0].At > .24f) steps.RemoveAt(0);
        if (!readEnd)
        {
            Vector2 next = Source.current_position;
            if ((next - foot).sqrMagnitude > .016f)
            {
                if ((next - foot).sqrMagnitude < 1.45f && Source.position_height < .12f)
                    steps.Add((foot, next, elapsed));
                foot = next;
            }
            if (weapon != "bow") ReadWeapon();
        }
        Vector2 center = foot + Vector2.up * Source.position_height * .5f;
        if ((center - origin).sqrMagnitude > 12.25f)
        {
            origin = center;
            air.Place(origin, false);
            ground.Place(origin, false);
        }
        float landAge = landedAt < 0d ? -1f : (float)(Map.getCurWorldTime() - landedAt);
        if (readEnd && path.Count == 0 && steps.Count == 0 && sparks.Count == 0 && (landAge < 0f || landAge > .42f))
        { Complete(); return; }
        air.Clear();
        ground.Clear();
        DrawFootwork(elapsed);
        if (weapon == "spear") DrawSpear(elapsed, linger);
        else if (weapon == "sword") DrawSword(elapsed, linger);
        else if (weapon == "shield") DrawShield(elapsed, linger);
        else if (weapon == "axe") DrawAxe(elapsed, linger);
        else if (weapon == "hammer") DrawHammer(elapsed, linger);
        else DrawTrail(elapsed, linger);
        DrawContacts(now);
        if (landAge is >= 0f and <= .42f)
        {
            if (weapon == "shield") DrawShieldGround(landAge);
            else if (weapon == "hammer") DrawHammerGround(landAge);
            else DrawGround(landAge);
        }
        air.Publish();
        ground.Publish();

        void ReadWeapon()
        {
            if (!ConstructedAbilityService.TryReadHeldStrokePose(castId, out var hand, out var tip, out var direction,
                    out bool released, out bool active, out int stage, out var weaponPose, anchor,
                    weapon == "hammer" ? maneuver switch
                    {
                        KnightManeuver.Split => "face/left", KnightManeuver.Counter => "face/right", _ => null
                    } : null))
                readEnd = true;
            else if (active || released && (maneuver is KnightManeuver.Ground or KnightManeuver.Skyfall ||
                         weapon == "shield" && maneuver is KnightManeuver.Cover or KnightManeuver.Counter or KnightManeuver.Bash ||
                         weapon == "axe" && maneuver == KnightManeuver.Pull ||
                         maneuver == KnightManeuver.Lift && stage > 0))
            {
                if (weapon is "spear" or "shield" or "hammer" && maneuver is KnightManeuver.Ground or KnightManeuver.Skyfall)
                {
                    // 枪势压到地表就收住，落地后的力量由真实落点另画。
                    if (landedAt >= 0d) return;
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
        }
    }

    /// <summary>实际踏步划开薄尘，左右散开，和前招兵器的余势分层。</summary>
    private void DrawFootwork(float time)
    {
        foreach (var step in steps)
        {
            float age = time - step.At;
            float fade = 1f - Mathf.Clamp01(age / .24f);
            Vector2 from = Pixel(step.From), to = Pixel(step.To);
            Vector2 heading = (to - from).normalized;
            Vector2 side = new(-heading.y, heading.x);
            float width = maneuver is KnightManeuver.RushStop or KnightManeuver.Withdraw ? 4.0f : 2.9f;
            if (maneuver == KnightManeuver.Charge) width = 1.8f;
            if (weapon == "axe" && maneuver is KnightManeuver.Advance or KnightManeuver.Withdraw or KnightManeuver.Whirl) width = 4.85f;
            if (weapon == "hammer" && maneuver is KnightManeuver.Advance or KnightManeuver.Withdraw or KnightManeuver.Sweep) width = 5.25f;
            ground.Bar(from, to, width * fade + .4f, "#635746", .66f * fade);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 offset = side * (i * (1.4f + age * 15f));
                ground.Bar(from + offset - heading * (age * 12f), Vector2.Lerp(from, to, .6f) + offset,
                    fade * 1.52f, "#D9C5A0", .61f * fade);
            }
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
            float life = Mathf.Clamp01(1f - age / .26f);
            if (age < .115f)
            {
                float width = spark.Guard ? 6.3f : maneuver switch
                {
                    KnightManeuver.RushStop => 7.5f,
                    KnightManeuver.CloseSweep or KnightManeuver.Turn => 5.25f,
                    KnightManeuver.Lift => spark.Stage > 0 ? 6.4f : 3.2f,
                    _ => weapon == "hammer" ? 4.3f : 3.4f
                };
                Vector2 spread = (spark.Guard || weapon == "hammer" || weapon == "sword" &&
                    maneuver is not (KnightManeuver.Point or KnightManeuver.Advance) ||
                    maneuver is KnightManeuver.RushStop or KnightManeuver.CloseSweep ? side : forward) * width * life;
                if (weapon == "spear")
                {
                    air.Bar(center - spread, center + spread, 3.5f * life, colors.Dark, .9f * life);
                    air.Bar(center - side * 3.3f * life, center + side * 3.3f * life, 1f, colors.Light, life);
                }
                air.Bar(center - spread, center + spread, (weapon == "spear" ? 1.9f : 2.6f) * life, colors.Body, life);
                air.Bar(center - spread * .66f, center + spread * .66f, 1.10f, Edge, life);
            }
            for (int i = -2; i <= 2; i++)
            {
                Vector2 drift = side * (i * (spark.Guard ? 1.6f : .85f)) + forward * (spark.Guard ? -.65f : 1.2f);
                Vector2 end = center + drift * (.95f + age * 27f) + Vector2.down * (age * (13f - i * i));
                if (spark.Armor && i % 2 == 0)
                    air.Disc(end, 1.45f * life + .45f, .82f * life + .3f, "#EBC778", life);
                else
                    air.Bar(Vector2.Lerp(center, end, .68f), end, .7f + .85f * life, i % 2 == 0 ? colors.Light : Edge, life);
            }
        }
    }

    /// <summary>从实际落点翻开带暗缘的碎石波。只在地表范围内留短余势。</summary>
    private void DrawGround(float age)
    {
        const int segments = 24;
        bool high = maneuver == KnightManeuver.Skyfall;
        float radius = (high ? 2f : groundIsSpear ? 2.34f : KnightHammerImpact.Radius) *
            (1f - Mathf.Pow(1f - Mathf.Clamp01(age / (high ? .27f : .19f)), 2f));
        float opacity = 1f - Mathf.Clamp01((age - .07f) / .35f);
        Vector2 at(float angle, float step) => landing + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float reach = radius * (.93f + (i * 17 % 11) * .007f);
            if (!groundIsSpear && !KnightTechniqueRuntimeService.IsStraightPathClear(landing, at(angle, reach))) continue;
            float lower = Mathf.Max(0f, reach - .26f - i % 4 * .035f);
            stone[0] = Pixel(at(angle - .112f, reach));
            stone[1] = Pixel(at(angle + .111f, reach));
            stone[2] = Pixel(at(angle + .021f, lower));
            ground.Poly("#4A493C", opacity * .77f, stone);
            ground.Bar(stone[0], stone[1], i % 3 == 0 ? 1.45f : .87f,
                i % 3 == 0 ? "#E1D5A8" : "#B7AB87", opacity * .84f);
            if (groundIsSpear && age < .22f)
            {
                Vector2 start = Pixel(at(angle - .10f, lower)), end = Pixel(at(angle + .102f, lower));
                float fade = 1f - age / .22f;
                ground.Bar(start, end, 2.2f, colors.Dark, fade * .91f);
                ground.Bar(start, end, 1.15f, i % 3 == 0 ? colors.Light : colors.Body, fade);
            }
            if (i % 3 != 0) continue;
            Vector2 fragment = Pixel(at(angle + .03f, reach * .91f)) +
                Vector2.down * (Mathf.Sin(age * 7f) * (i % 5 + (high ? 5 : 1)));
            ground.Disc(fragment, 1.9f, 1.35f, "#897451", opacity);
            ground.Bar(fragment + Vector2.down, fragment + new Vector2(2f, -1f), .55f, Edge, opacity * .6f);
        }
        if (age < .14f) ground.Disc(Pixel(landing), 2.4f, 1.7f, Edge, 1f - age / .14f);
    }
}
