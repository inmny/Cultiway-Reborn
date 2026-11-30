using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在起点短暂收身，整段路线复查通过后一次移到地面落点。</summary>
/// <param name="order">正式入口交付的点选位置和任务许可。</param>
/// <param name="appearance">折影在地面铺开和向上翻起的外观设置。</param>
internal sealed partial class VoidStepCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VoidStep", "element_root/entropy",
        Cost, Range, 0f, target => new VoidStepCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target),
        Pattern = new("#c2a1e1")
        {
            Release = Windup,
            Effect = Windup,
            VisualScale = true,
            VisualGrowth = true,
            CanTraverse = (actor, from, aim) => CanTraverse(actor, from, aim),
            Results = [SpellResultKind.Arrived],
            Create = (_, aim, _, look, _) => new VoidStepCast(aim, look),
        },
    };

    /// <summary>能力、实录及地块许可使用同一编号。</summary>
    internal const string AbilityId = "basic.void_step";

    /// <summary>受理支付的灵力和从实际脚点量出的最远距离。</summary>
    internal const float Cost = 5f, Range = 2.5f;

    /// <summary>从收身到换脚点所用的世界秒数。</summary>
    internal const float Windup = .10f;

    /// <summary>实际出发脚点、瞄准脚点以及行进方向。</summary>
    private Vector2 origin, destination, forward;

    /// <summary>从受理到落脚由这一份凭据暂管站姿。</summary>
    private BodyControlLease stance;

    /// <summary>起落画层。实际落脚后交给共用特效时钟。</summary>
    private VoidStepDrawing drawing;

    /// <summary>巨相只在确认落脚后才交给共用特效时钟。</summary>
    private VoidStepGrandDrawing grandDrawing;

    /// <summary>原人物已经收身的世界秒数。</summary>
    private float time;

    /// <summary>通过原人物身份和实际脚点核对收身动作的归属。</summary>
    private bool HoldsOrigin => stance?.IsHeld == true && SourceAlive && CanStand(Source) &&
                                Source.current_position.Equals(origin);

    /// <summary>交给基础法术登记的工厂。点选失效时，正式施放入口可以退回支付。</summary>
    /// <param name="input">共用施放入口给出的原人物。</param>
    /// <param name="target">实际点选和任务许可。</param>
    internal static VoidStepCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanReach(input.Source, target) ? new VoidStepCast(target) : null;

    /// <summary>用已有站姿控制停止旧寻路，记录起点并画出脚下收影。</summary>
    /// <param name="input">共用施放入口交付的人物和点选资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        destination = order.Position;
        Vector2 offset = destination - origin;
        forward = offset / offset.magnitude;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        Source._jump_time = 0f;
        Source.move_jump_offset = Vector2.zero;
        Source.checkFlipAgainstTargetPosition(destination);
        Source.updatePos();

        drawing = new VoidStepDrawing(Root, origin, forward, unchecked((int)Id));
        drawing.DrawOrigin(0f, 0f);
        if (appearance.Target > 1f)
        {
            grandDrawing = new VoidStepGrandDrawing(Root, origin, destination, appearance);
            grandDrawing.Gather(0f);
        }
        Report("虚步收影", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先核对收身归属，再确认整段路径。落点写回原人物后立即归还站姿。</summary>
    /// <param name="elapsed">从施放受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (!HoldsOrigin || order.WorldScope?.IsValid() == false)
        {
            Interrupt("虚步中断", elapsed);
            return;
        }

        if (elapsed <= time) return;
        time = elapsed;
        if (time < Windup)
        {
            drawing.DrawOrigin(time / Windup, 0f);
            grandDrawing?.Gather(time / Windup);
            return;
        }

        WorldTile landing = TileAt(Map, destination);
        if (!RouteIsOpen(Source, Map, origin, destination, order.WorldScope))
        {
            Interrupt("虚步受阻", time);
            return;
        }

        Source.current_position = destination;
        Source.setCurrentTile(landing);
        Source.dirty_current_tile = true;
        Source.checkIsInLiquid();
        Source.updatePos();
        Vector2 actual = Source.current_position;
        stance.Dispose();
        Report("虚步离点", origin, time, forward, kind: EffectEventKind.Released);
        Report("虚步落脚", actual, time, forward, kind: EffectEventKind.Contact);
        ReportResult(SpellResultKind.Arrived, actual, forward, Source.id, height: Source.position_height);
        Report("虚步归还控制", actual, time, forward, kind: EffectEventKind.Completed);
        drawing.Arrive(actual, Map.getCurWorldTime());
        PixelFxPresentation.Play(drawing);
        drawing = null;
        if (grandDrawing != null)
        {
            grandDrawing.Arrive(actual, Map.getCurWorldTime());
            Report("虚步巨相翻折", actual, time, forward, kind: EffectEventKind.Active);
            PixelFxPresentation.Play(grandDrawing);
            grandDrawing = null;
        }
        Complete();
    }

    /// <summary>沿用原版整身，轻压上身，脚底仍在原位。</summary>
    /// <param name="actor">原版此刻绘制的人物。</param>
    /// <param name="renderer">该人物的整身原版贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && HoldsOrigin && PaintPose(renderer, forward, time / Windup);
    }

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, float progress)
    {
        if (renderer.sprite == null) return false;
        float load = Mathf.SmoothStep(0f, 1f, progress);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector2 shift = forward * (.05f * shoulder * load);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -.14f * shoulder * load),
            shoulder, renderer.transform.position, scale, null, new Vector2(-.12f * load, 0f));
        return true;
    }

    /// <summary>保留人物实际所在点。先归还已有控制，再记录受阻或外力中断。</summary>
    /// <param name="phase">记录所采用的实际中断原因。</param>
    /// <param name="elapsed">确定中断的世界秒数。</param>
    private void Interrupt(string phase, float elapsed)
    {
        if (stance != null)
        {
            stance.Dispose();
            if (Map == World.world && SourceAlive)
                Report(phase, Source.current_position, elapsed, forward,
                    kind: EffectEventKind.Interrupted, height: Source.position_height);
        }
        Cancel();
    }

    /// <summary>销毁还由施放持有的画层。已落脚的余势由共用特效时钟结束。</summary>
    protected override void OnCancel()
    {
        drawing?.Dispose();
        grandDrawing?.Dispose();
    }
}
