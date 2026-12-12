using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Skills.ActiveAbilities;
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
internal static class StoneWallCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.StoneWall", "element_root/earth",
        6f, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
    };

    /// <summary>点选入口所用的编号。</summary>
    internal const string AbilityId = "basic.stone_wall";

    /// <summary>点选距离、墙身半长和半厚，单位为地块。</summary>
    internal const float Range = 8f, HalfLength = 2f, HalfWidth = .27f;

    /// <summary>预警、起岩、站立到结束和落尘所用的世界秒数。</summary>
    internal const float Warning = .22f, Rise = .12f, Lifetime = 2.6f, DustTime = .36f;

    /// <summary>共同岩墙的原尺寸为五格。</summary>
    internal const float Resistance = 36f;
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
        var resistance = CombatDamageEffects.PrepareEffect(source, Resistance, ElementComposition.Static.Earth);
        return ConstructedAbilityService.StartTrackedStoneWall(source, definition, target, resistance, normal, out barrier);
    }
}
