using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收拢一点焦土，只清除点选地块的原版焦黑。</summary>
/// <param name="order">正式施放核对过的点选和世界许可。</param>
/// <param name="appearance">本阵位翻卷焦壳的外观和生长时间。</param>
/// <param name="axis">阵列朝向，用于确定两岸外翻的方向。</param>
internal sealed class CleanEarthCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    Vector2 axis = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CleanEarth", "element_root/earth",
        4f, Range, 0f, target => new CleanEarthCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#dbbd83")
        {
            DistinctTiles = true,
            Release = 0f,
            Effect = GatherTime,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Create = (_, aim, part, look, _) => new CleanEarthCast(aim, look, part.Normal),
        },
    };

    /// <summary>点选登记和世界许可共用的编号。</summary>
    internal const string AbilityId = "basic.clean_earth";

    /// <summary>从施术者到目标格中心的最大距离。</summary>
    internal const float Range = 3.5f;

    /// <summary>土片收拢到真实翻土的一拍，单位为世界秒。</summary>
    internal const float GatherTime = .26f;

    /// <summary>固定的目标格、格心和人物朝向，以及这一次的土片画层。</summary>
    private Vector2Int cell;
    private Vector2 centre, direction;
    private CleanEarthDrawing drawing;

    /// <summary>当前经过的世界秒数和实际清掉焦黑的时点。负值表示还没清除。</summary>
    private float time, clearedAt = -1f;

    /// <summary>供正式入口在支付前判断点选的这一格能否清焦。</summary>
    /// <param name="source">当前施术者。</param>
    /// <param name="target">点选位置及任务许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return false;

        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanClean(source, tile, target.WorldScope);
    }

    /// <summary>受理和翻土前共用同一套格心距离、地表、原版焦黑与许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">当前地图里的目标格。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanClean(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanCleanTile(tile, scope) && (CentreOf(tile.pos) - source.current_position).sqrMagnitude <= Range * Range;

    internal static bool CanCleanTile(WorldTile tile, ConstructionWorldScope scope) =>
        tile?.main_type is { liquid: false } &&
        tile.Type is { ground: true, liquid: false } &&
        tile.burned_stages > 0 && !tile.isOnFire() &&
        scope?.IsValid() != false && scope?.Allows(AbilityId, tile) != false;

    /// <summary>取原版地图格中心，让距离、画层和结果使用同一处位置。</summary>
    /// <param name="tileCell">原版地图格坐标。</param>
    private static Vector2 CentreOf(Vector2Int tileCell) => new(tileCell.x + .5f, tileCell.y + .5f);

    /// <summary>锁定点到的原版地块，在原地开始收拢土片。</summary>
    /// <param name="input">正式入口交付的实际点选。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        cell = new Vector2Int(Mathf.FloorToInt(input.Target.x), Mathf.FloorToInt(input.Target.y));
        centre = CentreOf(cell);
        direction = (centre - Source.current_position).normalized;
        Vector2 bank = new(-axis.y, axis.x);
        if (Vector2.Dot(centre - (Vector2)Source.current_position, bank) < 0f) bank = -bank;
        drawing = Own(new CleanEarthDrawing(Root, centre, unchecked((int)Id), appearance, bank));
        Report("净壤拢土", centre, 0f, direction, kind: EffectEventKind.Preparing);
    }

    /// <summary>收土时持续复核，翻土时只写一次，回读成功才亮出新土。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        time = elapsed;
        if (clearedAt < 0f)
        {
            WorldTile tile = Map.GetTile(cell.x, cell.y);
            if (!CanClean(Source, tile, order.WorldScope))
            {
                FinishEmpty();
                return;
            }

            if (elapsed < GatherTime)
            {
                drawing.Gather(elapsed);
                return;
            }

            tile.removeBurn();
            if (tile.burned_stages != 0)
            {
                FinishEmpty();
                return;
            }
            clearedAt = elapsed;
            Report("净壤清除焦黑", centre, elapsed, direction, kind: EffectEventKind.WorldResult, strength: 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, 1f);
        }

        float age = elapsed - clearedAt;
        if (age < drawing.Duration) drawing.Turn(age);
        else
        {
            Report("净壤收尽", centre, elapsed, direction, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>目标失效时空收，回收土片和人物姿态。</summary>
    private void FinishEmpty()
    {
        Report("净壤空收", centre, time, direction, kind: EffectEventKind.WorldResult, strength: 0f);
        Complete();
    }

    /// <summary>以原版整身在脚点上轻收、前倾、回正。</summary>
    /// <param name="actor">当前正在绘制的人物。</param>
    /// <param name="renderer">此人物的原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || renderer.sprite == null) return false;

        float gather = clearedAt < 0f ? Mathf.SmoothStep(0f, 1f, time / GatherTime) : 0f;
        float turn = clearedAt < 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (time - clearedAt) / .21f);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .65f;
        Vector3 shift = (Vector3)direction * (shoulder * (.14f * turn - .08f * gather));
        shift.z = -shoulder * (.09f * gather + .06f * turn);
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
            null, Vector2.zero, flipX: Mathf.Abs(direction.x) > .01f ? direction.x > 0f : null);
        return true;
    }
}
