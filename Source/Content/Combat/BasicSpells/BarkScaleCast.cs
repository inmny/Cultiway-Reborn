using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在脚边翻出一片硬木鳞，只等第一支实际碰上它的普通箭。</summary>
/// <param name="root">木鳞铰边的地面点。</param>
/// <param name="forward">从施术者脚边指向落点的方向。</param>
/// <param name="scale">站稳后能长到的实体尺寸。</param>
/// <param name="appearance">本片木鳞的生长时长与曲线。</param>
internal sealed class BarkScaleCast(Vector2 root, Vector2 forward, float scale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BarkScale", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#b1b579")
        {
            Effect = Rise, Scale = true, VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.Intercepted],
            Create = (input, target, part, growth, _) => Place(input, target, part.Slot.Scale, growth)
        },
    };

    /// <summary>集中登记用的能力编号。</summary>
    internal const string AbilityId = "basic.bark_scale";

    /// <summary>灵力消耗、最远及最近的点选距离。</summary>
    internal const float Cost = 4f, Range = 3f;
    private const float MinimumRange = .75f;

    /// <summary>翻起、站立至到期、收势完毕所需的世界秒数。</summary>
    internal const float Rise = .14f, Lifetime = 1.05f, Fold = .27f, Break = .38f;

    /// <summary>仅跟踪本招仍可能挡箭的实例。</summary>
    private static readonly List<BarkScaleCast> Waiting = new();

    /// <summary>同一个木鳞轮廓供绘制和实际接触使用。</summary>
    private readonly BarkScaleShape shape = new(root, forward);

    /// <summary>本次画布和接触资料。</summary>
    private BarkScaleDrawing drawing;
    private Vector3? contact;
    private Vector3 direction;
    private float struckAt, struckScale;
    private bool stood, folding;
    private double started;

    /// <summary>离手后的木鳞照常落回地面。</summary>
    protected override bool SurvivesSource => true;

    /// <summary>只允许点选脚边距离内的可用干地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选位置及世界许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target)
    {
        if (source == null || target.WorldScope?.IsValid() == false) return false;
        Vector2 point = target.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        if (!(distance >= MinimumRange * MinimumRange && distance <= Range * Range)) return false;
        return IsDryPlot(point, target.WorldScope);
    }

    internal static bool IsDryPlot(Vector2 point, ConstructionWorldScope scope)
    {
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile?.Type is { ground: true, block: false, liquid: false } &&
               scope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>从正式入口取脚下和点选位置，锁住本片木鳞的方向。</summary>
    /// <param name="input">实际施术者和出手资料。</param>
    /// <param name="target">近处地面点选。</param>
    internal static BarkScaleCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Place(input, target, 1f, default);

    /// <summary>沿用脚边干地准入，把实际尺寸和增长时长交给同一份轮廓。</summary>
    private static BarkScaleCast Place(PixelWorldCastInput input, ActiveAbilityTarget target, float scale,
        SpellAppearance appearance)
    {
        if (!CanPlace(input.Source, target)) return null;
        Vector2 point = target.Position;
        return new BarkScaleCast(point, (point - input.Source.current_position).normalized, scale, appearance);
    }

    /// <summary>建立画面并记录开始翻起的时间。</summary>
    /// <param name="input">本次施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        drawing = Own(new BarkScaleDrawing(Root, shape, unchecked((int)Id), scale));
        Waiting.Add(this);
        Report("木鳞翻起", shape.Root, 0f, shape.Forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>查找箭当前一小段飞行中，实际最先碰到的木鳞表面。</summary>
    /// <param name="from">箭原版本步起点，含离地高度。</param>
    /// <param name="to">箭原版本步终点，含离地高度。</param>
    /// <param name="hit">箭真正进入木鳞表面的位置。</param>
    internal static BarkScaleCast FirstAlong(Vector3 from, Vector3 to, out Vector3 hit)
    {
        float nearest = float.PositiveInfinity;
        BarkScaleCast first = null;
        foreach (BarkScaleCast cast in Waiting)
        {
            if (cast.Map != World.world) continue;
            double age = cast.Map.getCurWorldTime() - cast.started;
            if (age < Rise || age >= Lifetime || !cast.shape.Crosses(from, to, cast.SizeAt((float)age), out float at) || at >= nearest)
                continue;
            nearest = at;
            first = cast;
        }
        hit = first == null ? default : Vector3.LerpUnclamped(from, to, nearest);
        return first;
    }

    /// <summary>收下唯一的一支箭，裂口和落向都取实际接触资料。</summary>
    /// <param name="point">原版箭的实际停止位置。</param>
    /// <param name="incoming">原版箭本步的入射方向。</param>
    internal void Strike(Vector3 point, Vector3 incoming)
    {
        Waiting.Remove(this);
        struckAt = (float)(Map.getCurWorldTime() - started);
        AnnounceStanding(struckAt);
        contact = point;
        direction = incoming.normalized;
        struckScale = SizeAt(struckAt);
        drawing.Crack(point, struckScale);
        Report("木鳞挡箭", point, struckAt, direction, kind: EffectEventKind.Clash, height: point.z);
        ReportResult(SpellResultKind.Intercepted, point, direction, amount: 1f, height: point.z);
    }

    /// <summary>实体与画面共用一条增长曲线，完整增长仍受阵位实际尺寸限制。</summary>
    private float SizeAt(float age)
    {
        if (appearance.Target <= 1f || appearance.Seconds <= 0f) return scale;
        float growth = (appearance.At(age, appearance.Seconds) - 1f) / (appearance.Target - 1f);
        return Mathf.Lerp(Mathf.Min(scale, 1f), scale, growth);
    }

    /// <summary>保证低帧率时先记立稳，再记同一拍可能出现的接触。</summary>
    /// <param name="age">已经过的世界秒数。</param>
    private void AnnounceStanding(float age)
    {
        if (stood || age < Rise) return;
        stood = true;
        Report("木鳞立稳", shape.Root, age, shape.Forward, kind: EffectEventKind.Active);
    }

    /// <summary>推进翻起、命中开裂或空场翻回，到期回收画布。</summary>
    /// <param name="elapsed">经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        AnnounceStanding(elapsed);
        float after = elapsed - (contact.HasValue ? struckAt : Lifetime);
        float tail = contact.HasValue ? Break : Fold;
        if (after >= tail)
        {
            Report("木鳞收尽", shape.Root, elapsed, shape.Forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        if (!contact.HasValue && after >= 0f && !folding)
        {
            folding = true;
            Waiting.Remove(this);
            Report("木鳞翻回", shape.Root, elapsed, shape.Forward, kind: EffectEventKind.Recovering);
        }

        float opening = Mathf.SmoothStep(0f, 1f, elapsed / Rise);
        drawing.Draw(opening, after / tail, contact, direction, contact.HasValue ? struckScale : SizeAt(elapsed), elapsed);
    }

    /// <summary>结束或换世界时清掉剩余挡箭资格。</summary>
    protected override void OnCancel() => Waiting.Remove(this);
}
