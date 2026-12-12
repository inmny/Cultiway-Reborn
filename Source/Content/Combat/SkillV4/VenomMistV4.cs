using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>蚀雾在阵位聚拢，张开的前缘触敌，停下后只留下逐渐散去的雾。</summary>
internal static class VenomMistV4
{
    /// <summary>雾缘向外扩散和停止后散去的时长。</summary>
    private const float SpreadSeconds = VenomMistCast.FadeAt - VenomMistCast.ReleaseAt;
    private const float FadeSeconds = VenomMistCast.EndAt - VenomMistCast.FadeAt;

    /// <summary>保留每份雾的上一帧和触敌记录，随对应的施放实例一同释放。</summary>
    private static readonly ConditionalWeakTable<SpellInstance, MistSweep> sweeps = new();

    /// <summary>原术在一个地面阵位出手，由四代安排各份起点、轨迹和独立效果。</summary>
    internal static SpellRecipe Recipe { get; } = new(new MistShape())
    {
        Origin = OnGround,
        Trajectory = SpellTrajectories.Still,
        Count = 1,
        Windup = VenomMistCast.ReleaseAt,
        Duration = SpreadSeconds,
        PulseInterval = 1f / 60f,
        ContactEvents =
        [
            new(SpellEventKind.Released | SpellEventKind.Pulse | SpellEventKind.Expired, SpellOperations.Bind(SweepFront, SpellOperations.Touch),
                emits: SpellEventKind.Actor),
        ],
        Effects =
        [
            new(SpellEventKind.Released | SpellEventKind.Actor, SpellOperations.Bind(ApplyPoisonDamage, SpellOperations.Damage(VenomMistCast.BaseDamage, Cultiway.Core.ElementComposition.Static.Poison)), SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>原式把四代给出的阵位落到地面。</summary>
    /// <param name="aim">本次施放的瞄准资料。</param>
    /// <param name="slot">当前一份雾的阵位。</param>
    private static Vector3 OnGround(in CastAim aim, Vector3 slot) => new(slot.x, slot.y, 0f);

    /// <summary>蚀雾保持圆形，按横向尺寸放大实际雾区。</summary>
    /// <param name="size">四代给出的当前尺寸。</param>
    private static float FullRadius(Vector3 size) => VenomMistCast.Radius * Mathf.Max(size.x, size.y);

    /// <summary>沿四代给出的轨迹找实际经过的触点，每份雾对同一个人只发出一次接触。</summary>
    /// <param name="effect">本份雾的时点和效果入口。</param>
    private static void SweepFront(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        MistSweep sweep = sweeps.GetValue(effect.Part, static _ => new MistSweep());
        if (effect.Result.Kind == SpellEventKind.Released)
        {
            Actor caster = world.Caster;
            sweep.Start(effect.Part.Frame, new CombatTargeting.CastEnemies(caster.id,
                world.Order.AttackKingdom ?? caster.kingdom, effect.Part.Step.TargetId));
            return;
        }

        sweep.Advance(effect.Part.Frame, world, effect);
    }

    /// <summary>离手时确定毒伤，随后只对确实碰到前缘的人请求受击。</summary>
    /// <param name="effect">本份雾的离手或触敌事件。</param>
    private static void ApplyPoisonDamage(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        MistSweep sweep = sweeps.GetValue(effect.Part, static _ => new MistSweep());
        SpellEvent contact = effect.Result;
        if (contact.Kind == SpellEventKind.Released)
        {
            sweep.Damage = VenomMistCast.PreparePoisonDamage(world.Caster, world.EffectScale, world.OriginFor(effect.Part));
            return;
        }

        if (!world.Allows(contact.Point)) return;
        GetHitEvent damage = sweep.Damage;
        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(damage, contact.Target, contact.Point, 1f, result =>
        {
            if (result.HealthLost > 0)
                confirmed(new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost));
            else if (result.ShieldAbsorbed > 0f)
                confirmed(new SpellEvent(SpellEventKind.Blocked, contact.Point, contact.Target, result.ShieldAbsorbed));
            else
                confirmed(default);
        }));
    }

    /// <summary>按相对运动扫雾缘，沿用旧版只碰前缘的规则。</summary>
    private sealed class MistSweep
    {
        /// <summary>两次采集的位置和本份雾已经碰过的人。</summary>
        private Dictionary<long, Vector2> previous = new(), current = new();
        private readonly HashSet<long> touched = new();

        /// <summary>上次采集的雾心、尺寸和选敌条件。</summary>
        private SpellFrame last;
        private CombatTargeting.CastEnemies enemies;

        /// <summary>离手时确定的毒伤。</summary>
        internal GetHitEvent Damage;

        /// <summary>记录离手位置和附近敌人的脚点。</summary>
        /// <param name="frame">离手时的形态。</param>
        /// <param name="targets">这份雾的选敌条件。</param>
        internal void Start(in SpellFrame frame, CombatTargeting.CastEnemies targets)
        {
            last = frame;
            enemies = targets;
            Capture(frame.Position, FullRadius(frame.Size) + 1f);
        }

        /// <summary>扫过本次推进的前缘，停雾时截断最后一段路。</summary>
        /// <param name="next">四代推进后的形态。</param>
        /// <param name="world">提供地图边界的施放。</param>
        /// <param name="effect">将触点送回四代执行队列的入口。</param>
        internal void Advance(in SpellFrame next, WorldSpellCast world, SpellEffectContext effect)
        {
            if (next.Age <= last.Age || last.Age >= SpreadSeconds) return;

            float end = Mathf.Min(next.Age, SpreadSeconds);
            float portion = Mathf.InverseLerp(last.Age, next.Age, end);
            Vector2 origin = last.Position, destination = next.Position;
            Vector2 drift = (destination - origin) * portion;
            float radius = Mathf.Max(FullRadius(last.Size), FullRadius(next.Size));
            Capture((origin + destination) * .5f, radius + 1f + Vector2.Distance(origin, destination) * .5f);
            float inner = VenomMistCast.FrontAt(last.Age, FullRadius(last.Size));
            float outer = VenomMistCast.FrontAt(end, FullRadius(Vector3.Lerp(last.Size, next.Size, portion)));
            foreach (var enemy in current)
            {
                Vector2 start = previous.TryGetValue(enemy.Key, out Vector2 known) ? known : enemy.Value;
                Vector2 finish = Vector2.Lerp(start, enemy.Value, portion);
                if (!VenomMistCast.TryReach(start - origin, finish - start - drift, inner, outer, out float fraction))
                    continue;

                Vector2 point = Vector2.Lerp(start, finish, fraction);
                if (!world.Allows(point)) continue;
                touched.Add(enemy.Key);
                var contact = new SpellEvent(SpellEventKind.Actor, point, enemy.Key);
                effect.Emit(contact);
            }

            last = next;
        }

        /// <summary>采集脚点后再接触，避免受击影响原版人物枚举。</summary>
        /// <param name="centre">本段扫过区域的中心。</param>
        /// <param name="radius">包含扫掠前后位置的查找半径。</param>
        private void Capture(Vector2 centre, float radius)
        {
            (previous, current) = (current, previous);
            current.Clear();
            foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies))
                if (!touched.Contains(actor.id)) current[actor.id] = actor.current_position;
        }
    }

    /// <summary>使用原有雾层，随四代形态更新位置、展幅和退场。</summary>
    private sealed class MistShape : SpellShape
    {
        /// <summary>雾的范围取同一条前缘曲线，起手时从雾心开始。</summary>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float front = VenomMistCast.FrontAt(frame.Age, FullRadius(frame.Size));
            return new SpellVolume(frame.Position, new Vector3(front, front, .06f), frame.Forward, true);
        }

        /// <summary>在实际出手点把薄雾缩拢成短蓄画面。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) GetArt(world, frame).Prepare(frame.Progress);
        }

        /// <summary>按四代当前的位置和尺寸画出扩散前缘。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world) GetArt(world, frame).Draw(frame.Age, Measure(frame).Half.x, 0f);
        }

        /// <summary>人物脚边的雾卷短暂亮起，扩散结束后续画原来的散雾。</summary>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (brush is not WorldSpellBrush world) return;
            if (result.Kind == SpellEventKind.Actor)
            {
                Vector2 outward = ((Vector2)result.Point - (Vector2)frame.Position).normalized;
                world.FindArt<VenomMistDrawing>(frame.Seed)?.Touch(result.Point, outward, frame.Age);
            }
            else if (result.Kind == SpellEventKind.Expired)
            {
                VenomMistDrawing art = GetArt(world, frame);
                float clock = frame.Age, front = Measure(frame).Half.x;
                world.KeepArt(frame.Seed, FadeSeconds, age => art.Draw(clock + age, front, age / FadeSeconds));
            }
        }

        /// <summary>同一阵位从聚雾到消退使用同一套雾层。</summary>
        /// <param name="brush">掌管画层使用和退场的画笔。</param>
        /// <param name="frame">要绘制的四代形态。</param>
        private static VenomMistDrawing GetArt(WorldSpellBrush brush, in SpellFrame frame)
        {
            Vector2 centre = (Vector2)frame.Position + Vector2.up * (frame.Position.z * .83f);
            int seed = frame.Seed;
            float radius = FullRadius(frame.Size);
            var art = brush.UseArt(seed, parent => new VenomMistDrawing(parent, centre, seed, radius, default,
                SpreadSeconds));
            art.MoveTo(centre);
            return art;
        }
    }
}
