using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Pathfinding;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>引风步短暂接管原人物的站姿，沿地面移动到点选的位置。</summary>
internal sealed partial class WindStepCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.wind_step", "Cultiway.BasicSpell.WindStep", "skills/haste_blessing",
        4f, Range, 0f, target => new WindStepCast(target), ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanReach(caster, target, "basic.wind_step"),
        Pattern = new("#a9dacc")
        {
            Release = Windup,
            CanTraverse = (actor, from, aim) => CanTraverse(actor, from, aim, "basic.wind_step"),
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, look, _) => new WindStepCast(aim, look),
        },
    };

    /// <summary>从人物实际位置量出的最远点选距离，单位为地块。</summary>
    internal const float Range = 4f;

    /// <summary>蹬地前的收身、实际掠行和收步所需的世界秒数。</summary>
    internal const float Windup = .065f, Travel = .235f, Settle = .15f;

    /// <summary>玩家选定的位置及本次任务的地块许可。</summary>
    private readonly ActiveAbilityTarget order;

    /// <summary>配方指定的巨相大小和展开时间。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>固定的起点、落点和方向，以及已经写回原人物的最近位置。</summary>
    private Vector2 origin, destination, forward, position;

    /// <summary>本次对站姿的控制，结束时由共用施放入口归还。</summary>
    private BodyControlLease stance;

    /// <summary>已处理的世界秒数，以及实际收步的时点。负值表示仍在起步或掠行。</summary>
    private float time, settledAt = -1f;

    /// <summary>由正式基础法术入口创建。</summary>
    /// <param name="order">施放入口交付的地面目标。</param>
    /// <param name="appearance">该段的外观设置。</param>
    internal WindStepCast(ActiveAbilityTarget order, SpellAppearance appearance = default)
    {
        this.order = order;
        this.appearance = appearance;
    }

    /// <summary>取得站姿并结束旧寻路，人物从当前真实脚下开始收身。</summary>
    /// <param name="input">共用施放入口交付的来源和瞄准资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        if (!CanReach(Source, order, Definition)) return;

        origin = position = Source.current_position;
        destination = order.Position;
        Vector2 offset = destination - origin;
        forward = offset / offset.magnitude;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);

        PathFinder.Instance.Cancel(Source);
        Source.stopMovement();
        if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        PublishPosition(origin);
        CreateDrawing();
        Report("引风步收身", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>核对站姿，画出本帧已经显示的脚边余势，再检查并写回下一小段。</summary>
    /// <param name="elapsed">施放以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (stance?.IsHeld != true || !CanStand(Source) || !Source.current_position.Equals(position) ||
            order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (time > Windup) DrawWake();
        if (elapsed <= time) return;
        time = elapsed;
        if (time <= Windup)
        {
            DrawGrandWake();
            return;
        }

        if (settledAt < 0f)
        {
            float progress = Mathf.InverseLerp(Windup, Windup + Travel, time);
            Vector2 next = progress >= 1f ? destination :
                Vector2.Lerp(origin, destination, Mathf.SmoothStep(0f, 1f, progress));
            bool blocked = !PathIsOpen(Source, Map, position, next, order.WorldScope, Definition);
            if (!blocked)
            {
                bool departing = position.Equals(origin) && !next.Equals(origin);
                PublishPosition(next);
                if (departing) Report("引风步蹬地", origin, time, forward, kind: EffectEventKind.Released);
            }
            if (blocked || progress >= 1f)
            {
                settledAt = time;
                Report(blocked ? "引风步受阻" : "引风步收步", position, time, forward,
                    kind: blocked ? EffectEventKind.Interrupted : EffectEventKind.Recovering);
            }
        }

        DrawGrandWake();
        if (settledAt >= 0f && time - settledAt >= Settle)
        {
            RememberGrandStep();
            Report("引风步结束", position, time, forward, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>把本次已通过检查的位置交给原版人物、地块和显示入口。</summary>
    /// <param name="point">实际到达的地图坐标。</param>
    private void PublishPosition(Vector2 point)
    {
        position = Source.current_position = point;
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (Source.current_tile != tile) Source.setCurrentTile(tile);
        Source.dirty_current_tile = true;
        Source.move_jump_offset = Vector2.zero;
        Source.checkIsInLiquid();
        Source.updatePos();
    }
}
