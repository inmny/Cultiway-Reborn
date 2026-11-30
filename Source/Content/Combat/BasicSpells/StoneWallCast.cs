using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁定点选位置，在真实地面上立起一段短时岩垒。</summary>
/// <param name="order">正式入口传入的点选及任务许可。</param>
/// <param name="formationNormal">阵位指定的墙面朝向。</param>
/// <param name="widthScale">实体墙带的尺寸倍率。</param>
/// <param name="appearance">巨垒的层状岩脊和生长时间。</param>
internal sealed class StoneWallCast(ActiveAbilityTarget order, Vector2? formationNormal = null, float widthScale = 1f,
    SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneWall", "element_root/earth",
        6f, Range, 0f, target => new StoneWallCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>阵位入口的目标搜索、真实挡击和巨垒绘制规则。</summary>
    internal static BasicSpellDefinition SeriesRegistration
    {
        get
        {
            BasicSpellDefinition definition = Registration;
            definition.Pattern = new("#caa16f")
            {
                Scale = true,
                VisualScale = true,
                VisualGrowth = true,
                AimAtEnemies = true,
                Release = 0f,
                Effect = Warning,
                HalfLength = StoneWallCast.HalfLength,
                HalfWidth = StoneWallCast.HalfWidth,
                Results = [SpellResultKind.Intercepted],
                CanPlace = (actor, target, normal) => CanPlace(actor, target, normal, 1f),
                Create = (input, target, part, look, _) => CanPlace(input.Source, target, part.Normal, part.Slot.Scale)
                    ? new StoneWallCast(target, part.Normal, part.Slot.Scale, look)
                    : null,
            };
            return definition;
        }
    }

    /// <summary>点选入口所用的编号。</summary>
    internal const string AbilityId = "basic.stone_wall";

    /// <summary>点选距离、墙身半长和半厚，单位为地块。</summary>
    internal const float Range = 8f, HalfLength = 2f, HalfWidth = .27f;

    /// <summary>预警、起岩、站立到结束和落尘所用的世界秒数。</summary>
    internal const float Warning = .22f, Rise = .12f, Lifetime = 2.6f, DustTime = .36f;

    /// <summary>共同岩墙的原尺寸为五格。</summary>
    private const float WallScale = HalfLength * 2f / 5f;

    /// <summary>共同岩墙的原尺寸为五格。四格墙沿用原形状的承托和贴地边界。</summary>
    private static readonly AbilityDefinition Wall = new()
    {
        Id = AbilityId,
        Name = "岩垒",
        Lifetime = Lifetime + DustTime,
        ConcurrentLimit = 1,
        Resource = "none",
        Cost = 0f,
        Cooldown = 0f,
        TargetRange = Range,
        Impact = new ConstructionImpact { DamageScale = 0f },
        Use = new ConstructionUse { Channels = ActiveAbilityChannel.World, Target = ActiveAbilityTargetMode.Point },
        Binding = new ConstructionBinding { Anchor = AbilityAnchor.Target, FaceTarget = true },
        Root = new ConstructionNode
        {
            Id = "wall",
            Form = "earth_wall",
            Matter = "earth",
            State = "solid",
            Scale = WallScale,
            Rotation = FacingAngles(),
            DisappearAt = Lifetime,
            ActiveUntil = Lifetime,
            ContactRole = ConstructionContactRole.Barrier,
            BlocksGroundActors = true,
            SourceLoss = ConstructionSourceLoss.Continue,
            PixelPainter = StoneWallDrawing.PainterId,
            Operations =
            [
                new ConstructionOperation { Kind = ConstructionOperationKind.Grow, Seconds = Rise },
                new ConstructionOperation
                {
                    Kind = ConstructionOperationKind.Fly, Vector = new float[3], WorldVelocity = true,
                    Ground = ConstructionGroundResponse.Follow
                }
            ],
            Children =
            [
                new ConstructionNode
                {
                    Id = "rubble",
                    Form = "earth_wall_strata_rubble",
                    Matter = "earth",
                    State = "solid",
                    Scale = WallScale,
                    ContactRole = ConstructionContactRole.Decoration,
                    SourceLoss = ConstructionSourceLoss.Continue,
                    PixelPainter = StoneWallDrawing.RubblePainterId,
                    Activation = new ConstructionActivation { Trigger = ConstructionChangeTrigger.End },
                    DisappearAt = DustTime,
                    Operations =
                    [
                        new ConstructionOperation { Kind = ConstructionOperationKind.Animate, Clip = "collapse", Seconds = DustTime }
                    ]
                }
            ]
        }
    };

    /// <summary>把原墙的模型朝向换到共同构造的标准方向。</summary>
    private static float[] FacingAngles()
    {
        Vector3 facing = FormResource.ReadFacing(new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 1f }, "earth_wall").eulerAngles;
        return [facing.x, facing.y, facing.z];
    }

    /// <summary>锁定的墙心、瞄准方向和贴地画层。</summary>
    private Vector2 centre, normal;
    private StoneWallDrawing drawing;

    /// <summary>按本次施放时钟记录的实际起岩时点。</summary>
    private float raisedAt = -1f;

    /// <summary>只跟踪本段墙的真实构造编号及退场时间。</summary>
    private long barrierId;
    private float collapsedAt = -1f;
    private bool dustCleared;

    /// <summary>最近一次实际挡击的位置、向外方向和发生时点。</summary>
    private Vector3 clashPoint;
    private Vector2 clashDirection;
    private float clashAt = -1f;

    /// <summary>巨垒和有结果接续的阵位一直观察到实体墙退场。</summary>
    private bool TrackBarrier => ObservesResults || appearance.Target > 1f;

    /// <summary>山垒的宽坡与撞击碎块由专有画法承接。</summary>
    private bool Terraced => appearance.Target >= 3f;

    /// <summary>岩面离手后，起岩时的碎屑自行落完。</summary>
    protected override bool SurvivesSource => raisedAt >= 0f;

    /// <summary>供点选入口在支付前检查完整墙带所需的位置。</summary>
    /// <param name="source">当前施术者。</param>
    /// <param name="target">本次点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target)
        => source != null && CanPlace(source, target, Aim(source, target.Position), 1f);

    /// <summary>阵中墙段由相邻墙段决定方向和长宽，再检查扩展后的实际墙带。</summary>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target, Vector2 normal, float widthScale)
    {
        Vector2 point = target.Position;
        return source != null && (point - source.current_position).sqrMagnitude <= Range * Range &&
               target.WorldScope?.IsValid() != false &&
               FootprintAllows(World.world, point, normal, target.WorldScope, widthScale);
    }

    /// <summary>点到脚下时沿人物面向决定墙的正面。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">已锁定墙心。</param>
    private static Vector2 Aim(Actor source, Vector2 point)
    {
        Vector2 offset = point - source.current_position;
        return offset.sqrMagnitude > .0001f ? offset.normalized : source.flip ? Vector2.left : Vector2.right;
    }

    /// <summary>检查地面墙心、地图边界和任务准许的地块。</summary>
    /// <param name="map">当前世界。</param>
    /// <param name="point">已经选中的墙心。</param>
    /// <param name="facing">与墙身垂直的水平方向。</param>
    /// <param name="scope">本次任务的地块许可。</param>
    internal static bool FootprintAllows(MapBox map, Vector2 point, Vector2 facing, ConstructionWorldScope scope, float widthScale)
    {
        if (map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))?.Type is not
            { ground: true, block: false, liquid: false }) return false;

        var extent = new Vector2(Mathf.Abs(facing.y) * HalfLength + Mathf.Abs(facing.x) * HalfWidth,
            Mathf.Abs(facing.x) * HalfLength + Mathf.Abs(facing.y) * HalfWidth) * widthScale;
        int left = Mathf.FloorToInt(point.x - extent.x), right = Mathf.FloorToInt(point.x + extent.x);
        int bottom = Mathf.FloorToInt(point.y - extent.y), top = Mathf.FloorToInt(point.y + extent.y);
        if (left < 0 || bottom < 0 || right >= MapBox.width || top >= MapBox.height) return false;
        if (scope == null) return true;
        for (int y = bottom; y <= top; y++)
        for (int x = left; x <= right; x++)
            if (!scope.Allows(AbilityId, map.GetTileSimple(x, y))) return false;
        return true;
    }

    /// <summary>按实际点选锁住墙心和方向，先给出一段地面预警。</summary>
    /// <param name="input">正式受理后交付的来源和目标。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        normal = formationNormal ?? Aim(Source, centre);
        if (!CanPlace(Source, order, normal, widthScale)) return;

        PixelFxPresentation.RegisterStoneWallPainter();
        drawing = Own(new StoneWallDrawing(Root, centre, normal, unchecked((int)Id), widthScale));
        drawing.DrawWarning(0f);
        Report("岩垒预警", centre, 0f, normal, kind: EffectEventKind.Preparing, strength: HalfLength * 2f * widthScale);
    }

    /// <summary>预警后立墙，交给共同屏障独立运行。起岩碎屑落完即结束本次施术动作。</summary>
    /// <param name="elapsed">施放已经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null)
        {
            Cancel();
            return;
        }

        if (raisedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (elapsed < Warning)
            {
                drawing.DrawWarning(elapsed / Warning);
                return;
            }

            if (!FootprintAllows(Map, centre, normal, order.WorldScope, widthScale) || !Raise())
            {
                Cancel();
                return;
            }

            raisedAt = elapsed;
            Report("岩垒起岩", centre, elapsed, normal, kind: EffectEventKind.Active, strength: HalfLength * 2f * widthScale);
        }

        float age = elapsed - raisedAt;
        float clashAge = elapsed - clashAt;
        if (clashAt >= 0f && clashAge < DustTime)
        {
            drawing.DrawClash(clashPoint, clashDirection, clashAge, Terraced);
            dustCleared = false;
        }
        else if (age < DustTime) drawing.DrawDust(age);
        else if (TrackBarrier && !dustCleared)
        {
            drawing.ClearDust();
            dustCleared = true;
        }
        if (TrackBarrier ? collapsedAt >= 0f && elapsed - collapsedAt >= DustTime : age >= DustTime)
        {
            Report("岩垒收势", centre, elapsed, normal, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>把已支付的一段实体墙交给共同构造，容量只用于屏障交锋。</summary>
    private bool Raise()
    {
        var target = new ActiveAbilityTarget(null, centre, attackKingdom: order.AttackKingdom,
            runtimeData: order.RuntimeData, worldScope: order.WorldScope);
        if (TrackBarrier)
        {
            if (!RaiseTracked(Source, target, normal, widthScale, appearance, formationNormal.HasValue, out barrierId))
                return false;
            ConstructedAbilityService.ActionConfirmed += ObserveBarrier;
            return true;
        }
        var resistance = CombatDamageEffects.PrepareEffect(Source, 36f, ElementComposition.Static.Earth);
        AbilityDefinition definition = Wall;
        if (formationNormal.HasValue)
        {
            definition = ConstructionEditing.Copy(Wall);
            definition.ConcurrentLimit = 0;
            definition.Root.Scale *= widthScale;
        }
        return ConstructedAbilityService.StartPrepaid(Source.GetExtend(), definition, target, null,
            damage: resistance, direction: normal, selectionAlreadyChecked: true, cacheDefinition: !formationNormal.HasValue);
    }

    internal static bool RaiseTracked(Actor source, in ActiveAbilityTarget target, Vector2 normal, float size,
        SpellAppearance look, bool allowMultiple, out long barrier)
    {
        AbilityDefinition definition = ConstructionEditing.Copy(Wall);
        if (allowMultiple) definition.ConcurrentLimit = 0;
        definition.Root.Scale *= size;
        if (look.Target > 1f)
        {
            definition.Root.PixelPainter = look.Target >= 3f ? StoneWallDrawing.TerracePainterId : StoneWallDrawing.GrandPainterId;
            definition.Root.Children[0].Scale *= size;
            definition.Root.Operations[0].Seconds = Mathf.Clamp(look.Seconds, Rise, 1.2f);
        }
        var resistance = CombatDamageEffects.PrepareEffect(source, 36f, ElementComposition.Static.Earth);
        return ConstructedAbilityService.StartTrackedStoneWall(source, definition, target, resistance, normal, out barrier);
    }

    /// <summary>从同一实体墙读取实际挡击与退场，挡击点用于派生接续。</summary>
    /// <param name="action">共同构造已确认的动作。</param>
    private void ObserveBarrier(ConstructedActionEvent action)
    {
        if (action.CastId != barrierId || action.Fact.Node != 0 || Map != World.world) return;
        AbilityActionEvent fact = action.Fact;
        float elapsed = raisedAt + fact.Age;
        if (fact.Kind == AbilityActionEventKind.Contact && fact.ContactKind == AbilityActionContactKind.Ability)
        {
            Vector3 hit = ConstructedAbilityService.StoneWallContactHeight(fact.Point);
            Vector2 outward = Vector2.Dot((Vector2)hit - centre, normal) >= 0f ? normal : -normal;
            clashPoint = hit;
            clashDirection = outward;
            clashAt = elapsed;
            Report("岩垒挡击", hit, elapsed, outward, kind: EffectEventKind.Clash, height: hit.z);
            if (Terraced)
            {
                SpatialCombatFeedback.Sound(CombatContactFeedback.Stone, hit);
                Report("岩垒震裂", hit, elapsed, outward, kind: EffectEventKind.Clash, height: hit.z);
            }
            ReportResult(SpellResultKind.Intercepted, hit, outward, amount: 1f, height: hit.z);
        }
        else if (fact.Kind == AbilityActionEventKind.Completed)
        {
            collapsedAt = elapsed;
            Report("岩垒垮落", centre, elapsed, normal, kind: EffectEventKind.Recovering);
        }
        else if (fact.Kind == AbilityActionEventKind.Interrupted) Cancel();
    }

    /// <summary>收势或退出时解除本阵位的观察。</summary>
    protected override void OnCancel() => ConstructedAbilityService.ActionConfirmed -= ObserveBarrier;
}
