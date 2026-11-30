using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收身凝成贴地石掌，推出后在第一个敌人或挡面前停住。</summary>
/// <param name="order">点地请求及本次施放可用的世界范围。</param>
/// <param name="widthScale">石掌横向展开的倍率，宽掌推出得更慢。</param>
/// <param name="appearance">巨相石脊的高度与生长时间。</param>
/// <param name="targets">整阵已经结算过的敌人。</param>
internal sealed partial class RockPalmCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RockPalm", "element_root/earth",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#cbab82")
        {
            Release = Windup,
            Sequential = true,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, shared) => CanAim(input.Source, aim)
                ? new RockPalmCast(aim, part.Slot.Scale, look, shared)
                : null,
        },
    };

    /// <summary>登记编号、灵力消耗和最远选点距离。</summary>
    internal const string AbilityId = "basic.rock_palm";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>蓄势、松开站姿及散尽碎角的世界秒数。</summary>
    internal const float Windup = .22f, Recover = .19f, Fade = .28f;

    /// <summary>最长滑行时间及减伤前的土伤。</summary>
    internal const float FullTravel = .30f, BaseDamage = 15f;

    /// <summary>固定脚位、推出方向、横向及选点控制的前后尺寸和行程。</summary>
    private Vector2 foot, forward, side;
    private float halfLength, launchDepth, endDepth, travelEnd;

    /// <summary>本次的站姿、敌我归属及正式受击资料。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId;
    private GetHitEvent damage;

    /// <summary>上一拍及停止时使用的真实石体和接触位置。</summary>
    private float time, stoppedFrame = -1f;
    private AbilityCapsule stone;
    private Vector3 contact;
    private bool released, chipped, pending, cancelled;
    private RockPalmDrawing drawing;

    /// <summary>石掌离手后，可以自行走完并散尽。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>检查脚下地面和选点，可朝墙面瞄准。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">提交给正式施放入口的选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !Steady(source) ||
            BodyControlState.IsBusy(source.id, BodyOccupancy.Stance) || order.Object != null ||
            order.WorldScope?.IsValid() == false) return false;

        Vector2 foot = source.current_position;
        float squared = ((Vector2)order.Position - foot).sqrMagnitude;
        if (!(squared > .000001f && squared <= Range * Range)) return false;
        WorldTile ground = TileAt(map, foot);
        return Allows(order, ground) && OpenGround(ground) && Allows(order, TileAt(map, order.Position));
    }

    /// <summary>供基础法术登记使用的创建入口。</summary>
    /// <param name="input">施术者与实际选点。</param>
    /// <param name="order">点地请求及其范围许可。</param>
    internal static RockPalmCast Create(PixelWorldCastInput input, ActiveAbilityTarget order) =>
        CanAim(input.Source, order) ? new RockPalmCast(order) : null;

    /// <summary>固定脚位与选点，建立整身站姿、真石体及首帧敌身资料。</summary>
    /// <param name="input">正式施放入口给出的资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = Source.current_position;
        Vector2 offset = input.Target - foot;
        float distance = offset.magnitude;
        forward = offset / distance;
        side = new Vector2(-forward.y, forward.x);
        halfLength = Mathf.Min(.51f, distance * .48f);
        endDepth = distance - halfLength;
        launchDepth = Mathf.Min(.64f, endDepth);
        travelEnd = Windup + Mathf.Lerp(.12f, FullTravel, (endDepth - launchDepth) / 2.85f) *
            Mathf.Sqrt(widthScale);

        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        sourceId = Source.id;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        stone = ShapeAt(0f);
        CaptureBodies();
        drawing = Own(new RockPalmDrawing(Root, unchecked((int)Id), appearance));
        Report("岩掌蓄势", stone.A, 0f, forward, kind: EffectEventKind.Preparing, height: stone.A.z);
    }

    /// <summary>依次推进身旁凝石、推出扫掠及收势。接触时立刻停住，最后回收站姿和画层。</summary>
    /// <param name="elapsed">已过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stance == null || order.WorldScope?.IsValid() == false ||
            stoppedFrame < 0f && !released && (!stance.IsHeld || !Steady(Source) ||
                (Source.current_position - foot).sqrMagnitude > .12f * .12f))
        {
            Cancel();
            return;
        }

        if (stoppedFrame < 0f)
        {
            CaptureBodies();
            if (!released)
                Sweep(time, Mathf.Min(elapsed, Windup), elapsed, false);
            if (stoppedFrame < 0f && elapsed >= Windup)
            {
                if (!released)
                {
                    released = true;
                    Report("岩掌推出", stone.A, Windup, forward, kind: EffectEventKind.Released, height: stone.A.z);
                }

                float end = Mathf.Min(elapsed, travelEnd);
                Sweep(Mathf.Max(time, Windup), end, elapsed, true);
                if (stoppedFrame < 0f && end >= travelEnd)
                    Stop(stone.A, end, elapsed, "岩掌空放", EffectEventKind.WorldResult);
            }
        }

        time = elapsed;
        float after = stoppedFrame < 0f ? -1f : elapsed - stoppedFrame;
        float recovery = stoppedFrame < 0f ? Windup : Mathf.Min(Windup, stoppedFrame);
        if (elapsed >= recovery + Recover && stance.IsHeld)
        {
            stance.Dispose();
            Report("岩掌回身", foot, elapsed, forward, kind: EffectEventKind.Recovering);
        }

        if (after >= Fade && !pending)
        {
            Report("岩掌散尽", contact, elapsed, forward, kind: EffectEventKind.Completed, height: contact.z);
            Complete();
            return;
        }
        drawing.Draw(foot, forward, stone, contact, time, stoppedFrame, after, chipped);
    }

    /// <summary>记录唯一停止原因和实际触点。只有硬面或敌身接触会弹出碎角。</summary>
    /// <param name="point">石掌表面的实际接触位置，空放时是石掌中心。</param>
    /// <param name="at">扫掠中的接触时点。</param>
    /// <param name="elapsed">游戏确认停止的帧时点。</param>
    /// <param name="phase">写进实录的停止原因。</param>
    /// <param name="kind">实录事件种类。</param>
    /// <param name="target">撞到的敌人或地图格编号。</param>
    private void Stop(Vector3 point, float at, float elapsed, string phase, EffectEventKind kind, long target = 0)
    {
        stoppedFrame = elapsed;
        contact = point;
        chipped = kind is EffectEventKind.Contact or EffectEventKind.Clash;
        Report(phase, contact, at, forward, target, kind: kind, height: contact.z);
    }

    /// <summary>只给首触敌人排一次土伤，并用正式回执记录实际扣血或吸盾。</summary>
    /// <param name="target">撞到的敌人编号。</param>
    /// <param name="at">共同扫掠求得的触敌时点。</param>
    private void Strike(long target, float at)
    {
        pending = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
        {
            pending = false;
            if (cancelled || World.world != Map) return;
            if (result.HealthLost > 0 || result.ShieldAbsorbed > 0f) targets?.Mark(target);
            if (result.HealthLost > 0)
            {
                ReportResult(SpellResultKind.Damage, contact, forward, target, result.HealthLost, height: contact.z);
                Report("岩掌受伤", contact, at, forward, target, result.HealthLost, result.ShieldAbsorbed,
                    EffectEventKind.Damage, height: contact.z);
            }
            else if (result.ShieldAbsorbed > 0f)
                Report("岩掌护盾吸收", contact, at, forward, target, shield: result.ShieldAbsorbed,
                    kind: EffectEventKind.Clash, height: contact.z);
        });
    }

    /// <summary>共用生命周期收回姿势和画布，迟到的回执随之失效。</summary>
    protected override void OnCancel() => cancelled = true;

    /// <summary>检查施术者仍踩在地上，能够完成固定脚位的准备动作。</summary>
    /// <param name="actor">施术者。</param>
    internal static bool Steady(Actor actor) => actor.position_height <= .03f && !actor.isInAir() &&
        !actor.asset.is_boat && !actor.isInsideSomething() && !actor.under_forces;
}
