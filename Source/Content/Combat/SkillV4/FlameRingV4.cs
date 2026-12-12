using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameRingCast;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>焰环的默认配方、环带触点和火伤效果。</summary>
internal static class FlameRingV4
{
    /// <summary>从压火开始到火唇翻至峰值的世界秒数。</summary>
    private const float PeakTime = PressTime + RiseTime;

    /// <summary>在峰值处检查环带，可与不同的命中效果搭配。</summary>
    private static readonly EffectRule RingContacts = new(SpellEventKind.Pulse, SpellOperations.Bind(CollectContacts, SpellOperations.Touch),
        SpellRepeat.OncePerPart, emits: SpellEventKind.Actor | SpellEventKind.Obstacle);

    /// <summary>默认压红、上翻时只打一次，之后留出内塌和火屑收势。</summary>
    internal static SpellRecipe Recipe { get; } = new(new RingShape())
    {
        Origin = AroundSource,
        SharesEffect = true,
        PulseInterval = PeakTime,
        Duration = PeakTime + FinishAfter,
        ContactEvents = [RingContacts],
        Effects =
        [
            new(SpellEventKind.Actor, SpellOperations.Bind(ApplyFire, SpellOperations.Damage(BaseDamage, Cultiway.Core.ElementComposition.Static.Fire)), SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>以施术者脚下的地面位置为阵心，各份仍保留自己的阵位偏移。</summary>
    /// <param name="aim">施放时的来源位置与瞄点。</param>
    /// <param name="slot">本份按配方排出的阵位。</param>
    private static Vector3 AroundSource(in CastAim aim, Vector3 slot) =>
        (Vector2)(aim.Source + (slot - aim.Target));

    /// <summary>在轨迹确实经过的峰值位置取得有效脚点和墙面触点。</summary>
    /// <param name="effect">本份焰环的峰值事件。</param>
    private static void CollectContacts(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector3 centre = effect.Result.Point;
        if (centre.z > .0001f || !world.Allows(centre)) return;

        SpellFrame frame = effect.Part.Frame;
        var ring = new FlameRingFootprint(centre, frame.Forward, frame.Size);
        var enemies = new CombatTargeting.CastEnemies(world.Caster.id,
            world.AttackKingdom ?? world.Caster.kingdom, effect.Part.Step.TargetId);
        foreach (var (target, point, direction, blocked) in ring.Contacts(World.world, enemies, world.Allows))
            effect.Emit(new SpellEvent(blocked ? SpellEventKind.Obstacle : SpellEventKind.Actor, point, target,
                direction: direction));
    }

    /// <summary>地面敌人的真实接触进入标准火伤结算，随后报告实际扣血或完全由护盾接下的伤害。</summary>
    /// <param name="effect">已通过环带和墙面检查的人物接触。</param>
    private static void ApplyFire(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        if (!world.Allows(contact.Point)) return;
        var damage = CombatDamageEffects.PrepareDamage(world.Caster, BaseDamage * world.EffectScale * effect.Part.Step.EffectShare,
            ElementComposition.Static.Fire, damageOrigin: world.OriginFor(effect.Part));
        if (!(damage.Damage > 0f)) return;

        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f,
            result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost, contact.Direction)
                : result.ShieldAbsorbed > 0f
                    ? new SpellEvent(SpellEventKind.Blocked, contact.Point, contact.Target, result.ShieldAbsorbed)
                    : default)));
    }

    /// <summary>沿每份法术当前的位置、朝向和尺寸画出原版三层焰环。</summary>
    private sealed class RingShape : SpellShape
    {
        /// <summary>提供供阵位检查和装饰使用的环外缘尺寸。</summary>
        /// <param name="frame">本份当前的位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame) =>
            new(frame.Position, new Vector3(OuterRadius * frame.Size.x, OuterRadius * frame.Size.y,
                .05f * frame.Size.z), frame.Forward, true);

        /// <summary>按实际时间推进压红、上折与内塌。</summary>
        /// <param name="frame">本帧的位置、外观尺寸和经过时间。</param>
        /// <param name="brush">本次施放的画布管理。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world || frame.Age >= PeakTime + FinishAfter) return;
            int seed = unchecked((int)world.Cast.Id - frame.Seed);
            FlameRingDrawing art = world.UseArt(frame.Seed, root => new FlameRingDrawing(root, seed));
            art.Draw(World.world, frame.Position, frame.Forward, frame.Size, frame.Age,
                Mathf.Clamp01(frame.Age / PressTime), Mathf.Clamp01((frame.Age - PressTime) / RiseTime),
                Mathf.Max(0f, frame.Age - PeakTime));
        }
    }
}
