using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一口叶风送到点中的原版麦株，触穗时推进一个生长阶段。</summary>
internal sealed class GrainBreathCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.GrainBreath", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d4d884")
        {
            DistinctTiles = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = ReleaseAt,
            Effect = ContactAt,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, appearance, _) => FindTile(input.Source, target) is { } site
                ? new GrainBreathCast(site, target.WorldScope, part.Slot.Power >= 2f, appearance)
                : null,
        },
    };

    /// <summary>能力编号、灵力代价和点选距离。</summary>
    internal const string AbilityId = "basic.grain_breath";
    internal const float Cost = 3f, Range = 4f;

    /// <summary>出手、触穗和两种收势的世界秒数。</summary>
    internal const float ReleaseAt = .07f, ContactAt = .34f, SettleFor = .30f, EmptyFor = .13f;

    /// <summary>受理时选中的田格、原株及编号和世界许可。</summary>
    private readonly WorldTile tile;
    private readonly Building crop;
    private readonly long cropId;
    private readonly ConstructionWorldScope scope;
    /// <summary>预付两拍的配方会从同一株麦根回卷一次。</summary>
    private readonly bool returnWind;
    /// <summary>本阵位叶风与穗束的大小和生长时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>风口从人物手边移动到穗根，画面和事件使用同一条路径。</summary>
    private Vector3 launch;
    private Vector2 foot, direction;
    private GrainBreathDrawing drawing;
    private GrainBreathGrandDrawing grandDrawing;

    /// <summary>出手和实际结算时点。</summary>
    private bool released;
    private float resolvedAt = -1f;
    /// <summary>回风起点及实际开始时点。负数表示仍在第一拍。</summary>
    private float returnAt = -1f;

    /// <summary>触穗后从原版读回的推进步数。</summary>
    internal int Steps { get; private set; }

    /// <summary>固定通过受理检查的那一株。</summary>
    /// <param name="tile">玩家点中的麦株主格。</param>
    /// <param name="scope">本次施放的世界许可。</param>
    /// <param name="returnWind">成功催动原株后是否再续一拍。</param>
    /// <param name="appearance">巨相的大小和生长时间。</param>
    private GrainBreathCast(WorldTile tile, ConstructionWorldScope scope, bool returnWind = false,
        SpellAppearance appearance = default)
    {
        this.tile = tile;
        this.scope = scope;
        this.returnWind = returnWind;
        this.appearance = appearance;
        crop = tile.building;
        cropId = crop.data.id;
    }

    /// <summary>支付前只读检查距离和麦株是否可以生长。</summary>
    /// <param name="source">准备施放的人物。</param>
    /// <param name="target">正式入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTile(source, target) != null;

    /// <summary>受理时锁定点中的原株。</summary>
    /// <param name="input">实际施术者和备用朝向。</param>
    /// <param name="target">点选坐标和世界许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        FindTile(input.Source, target) is { } site ? new GrainBreathCast(site, target.WorldScope) : null;

    /// <summary>从地图点选取唯一的一格，以麦株所在位置量距离。</summary>
    /// <param name="source">用当前位置判断距离的人物。</param>
    /// <param name="target">玩家点选的地图位置。</param>
    private static WorldTile FindTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile site = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        Building candidate = site?.building;
        return candidate != null && candidate.current_tile == site &&
               ((Vector2)site.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               CanGrow(site, candidate, target.WorldScope) ? site : null;
    }

    /// <summary>只接受能在当前时代生长、种在田里且未成熟的原版麦株。</summary>
    /// <param name="tile">作物占据的一格田。</param>
    /// <param name="crop">当时占据该格的作物。</param>
    /// <param name="scope">本次施放的世界许可。</param>
    internal static bool CanGrow(WorldTile tile, Building crop, ConstructionWorldScope scope) =>
        GrowthBlock(tile, crop, scope) == null;

    /// <summary>在受理和触穗时共用的生长检查。触穗落空时记录实际拦下它的条件。</summary>
    /// <param name="tile">麦株占据的田格。</param>
    /// <param name="crop">正在检查的麦株。</param>
    /// <param name="scope">本次施放的世界许可。</param>
    private static string GrowthBlock(WorldTile tile, Building crop, ConstructionWorldScope scope)
    {
        if (crop.data == null || crop.asset.id != "wheat" || !crop.asset.can_be_grown ||
            crop.component_wheat is not { } growth) return "催穗失效·已非可生长麦株";
        if (growth.isMaxLevel()) return "催穗失效·麦株已熟";
        if (!crop.isUsable() || !crop.isNormal() || crop.getHealth() <= 0) return "催穗失效·麦株状态异常";
        if (!crop.isAnimationState(BuildingAnimationState.Normal)) return "催穗失效·麦株动作未结束";
        if (!World.world_era.flag_crops_grow) return "催穗失效·时令不宜";
        if (!tile.Type.farm_field) return "催穗失效·田格已变";
        if (tile.isFrozen()) return "催穗失效·田格已冻";
        if (!tile.canGrow()) return "催穗失效·田格不能生长";
        return scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) ? null : "催穗失效·世界许可已变";
    }

    /// <summary>确定风的来向和出手点，并建立一张随风移动的小画布。</summary>
    /// <param name="input">共用施放入口交来的备用朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = tile.posV3;
        direction = (foot - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        launch = SpatialActorPose.Hand(Source, direction, .18f);
        if (appearance.Target > 1f)
            grandDrawing = Own(new GrainBreathGrandDrawing(Root, direction));
        else drawing = Own(new GrainBreathDrawing(Root, direction));
        Note("催穗起风", launch, 0f, EffectEventKind.Preparing, crop.component_wheat.getCurrentLevel());
    }

    /// <summary>推进叶风，到原株时尝试一次原版生长，按结果收去画面。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!released && elapsed >= ReleaseAt)
        {
            released = true;
            Note("催穗送风", launch, elapsed, EffectEventKind.Released);
        }

        Vector3 contact = new(foot.x, foot.y, GrainBreathDrawing.ContactHeight);
        float phase = returnAt < 0f ? elapsed : elapsed - returnAt;
        float travel = Mathf.InverseLerp(returnAt < 0f ? ReleaseAt : 0f, ContactAt, phase);
        Vector3 air = returnAt < 0f ? Vector3.Lerp(launch, contact, travel) : contact;
        if (returnAt >= 0f)
        {
            // 叶风从麦根卷出小弧，再回到同一触点。
            Vector2 across = new(-direction.y, direction.x);
            air += (Vector3)(across * Mathf.Sin(2f * Mathf.PI * travel) * .32f
                - direction * Mathf.Sin(Mathf.PI * travel) * .52f);
        }
        air.z += (returnAt < 0f ? .16f : .34f) * Mathf.Sin(Mathf.PI * travel);
        if (resolvedAt < 0f && phase >= ContactAt) Resolve(air, elapsed);

        float duration = Steps == 1 ? (grandDrawing == null ? SettleFor : 1.60f) : EmptyFor;
        float size = grandDrawing == null ? 1f : Mathf.Min(7f, appearance.At(elapsed, appearance.Seconds));
        if (resolvedAt < 0f)
        {
            float gather = Mathf.InverseLerp(0f, ReleaseAt, phase);
            if (grandDrawing != null) grandDrawing.Wind((Vector2)air, air.z, travel, gather, size);
            else drawing.Wind((Vector2)air + Vector2.up * air.z, travel, gather);
        }
        else if (elapsed - resolvedAt < duration)
        {
            float age = (elapsed - resolvedAt) / duration;
            if (grandDrawing != null) grandDrawing.Settle(foot, age, Steps == 1, size);
            else drawing.Settle(foot, age, Steps == 1);
        }
        else if (returnWind && returnAt < 0f && Steps == 1)
        {
            returnAt = elapsed;
            resolvedAt = -1f;
            Note("催穗回风", contact, elapsed, EffectEventKind.Released);
        }
        else
        {
            Note("催穗收尽", foot, elapsed, EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>仍是原株时，把它的原版生长时钟推进到下一阶段的门槛，再读回阶段。</summary>
    /// <param name="air">风尖实际抵达的位置和高度。</param>
    /// <param name="elapsed">实际触及的世界秒数。</param>
    private void Resolve(Vector3 air, float elapsed)
    {
        resolvedAt = elapsed;
        Steps = 0;
        Building current = tile.building;
        string blocked = current == null ? "催穗失效·田格无麦株" :
            current != crop || current.data?.id != cropId ? "催穗失效·原株已更换" :
            current.current_tile != tile ? "催穗失效·原株主格已变" :
            GrowthBlock(tile, current, scope);
        if (blocked == null)
        {
            int before = current.component_wheat.getCurrentLevel();
            Note("催穗触穗", air, elapsed, EffectEventKind.Contact, before);
            Steps = AdvanceOneStep(current);
            if (Steps != 1)
                Note("催穗失效·原版阶段步数异常", air, elapsed, EffectEventKind.WorldResult, Steps);
        }
        else Note(blocked, air, elapsed, EffectEventKind.WorldResult);
        Note(Steps == 1 ? "催穗推进" : "催穗空收", air, elapsed, EffectEventKind.WorldResult, Steps);
        if (Steps == 1)
            ReportResult(SpellResultKind.GroundContact, foot, direction, cropId, Steps, height: air.z);
    }

    internal static int AdvanceOneStep(Building crop)
    {
        Wheat growth = crop.component_wheat;
        int before = growth.getCurrentLevel();
        float nextStep = crop.asset.growth_time * (before + 1);
        growth.update(Mathf.Max(0f, nextStep - crop.data.grow_time));
        return growth.getCurrentLevel() - before;
    }

    /// <summary>把原株编号和画出的风尖交给实录。</summary>
    /// <param name="phase">实际发生的阶段。</param>
    /// <param name="point">地面位置和离地高度。</param>
    /// <param name="elapsed">经过的世界秒数。</param>
    /// <param name="kind">阶段类别。</param>
    /// <param name="strength">已确认的生长步数。</param>
    private void Note(string phase, Vector3 point, float elapsed, EffectEventKind kind, float strength = 0f) =>
        Report(phase, point, elapsed, direction, cropId, kind: kind, strength: strength, height: point.z);
}
