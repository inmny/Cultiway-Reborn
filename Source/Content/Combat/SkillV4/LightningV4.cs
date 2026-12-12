using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cultiway.Content.Combat.BasicSpells.Lightning;
using Cultiway.Content.Skills;
using Cultiway.Core;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.Visuals;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>普通落雷在锁定的地面阵位蓄势，一次接通后留下短暂的余电。</summary>
internal static class LightningV4
{
    /// <summary>每次施放的各阵位分别保存真实触点和原版结算回执。</summary>
    private static readonly ConditionalWeakTable<WorldSpellCast, Dictionary<int, Strike>> strikes = new();

    /// <summary>四代安排落点和蓄势，普通落雷沿用原术数值。</summary>
    internal static SpellRecipe Recipe { get; } = new(new LightningShape())
    {
        Origin = GroundSlot,
        Windup = LightningSkills.Basic.Windup,
        Duration = LightningCast.FinishAfter,
        ContactEvents =
        [
            new(SpellEventKind.Released | SpellEventKind.Ground, CollectContacts, emits: SpellEventKind.Actor),
            new(SpellEventKind.Released, Connect, SpellRepeat.OncePerPart,
                emits: SpellEventKind.Ground | SpellEventKind.Blocked),
        ],
        Effects =
        [
            new(SpellEventKind.Ground, StrikeSurface, SpellRepeat.OncePerPart),
            new(SpellEventKind.Actor, ApplyDamage, SpellRepeat.OncePerTarget,
                emits: SpellEventKind.Damage | SpellEventKind.Blocked),
        ],
    };

    /// <summary>预告和雷击使用同一个地面阵位。</summary>
    /// <param name="aim">施放时的瞄准资料。</param>
    /// <param name="slot">本份的阵位。</param>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => (Vector2)slot;

    /// <summary>原术以圆面放电，按当前的横向尺寸取半径。</summary>
    /// <param name="size">本份当前的尺寸。</param>
    private static float Radius(Vector3 size) => LightningSkills.Basic.Radius * Mathf.Max(size.x, size.y);

    /// <summary>在接通的同一拍记下合法敌人的实际脚点，确认接地后才发出人物触点。</summary>
    /// <param name="effect">出手或已确认的接地事件。</param>
    private static void CollectContacts(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Strike strike = StrikeFor(world, effect.Part.Frame.Seed);
        if (effect.Result.Kind == SpellEventKind.Ground)
        {
            foreach (SpellEvent contact in strike.Footpoints) effect.Emit(contact);
            strike.Footpoints.Clear();
            return;
        }

        Vector2 centre = effect.Result.Point;
        if (!Allows(world, centre)) return;
        if (world.Local != null)
        {
            foreach (var actor in world.LocalTargets(centre, Radius(effect.Part.Frame.Size)))
                if (actor.Foot.z <= LightningCast.GroundHeight)
                    strike.Footpoints.Add(new SpellEvent(SpellEventKind.Actor, actor.Foot, actor.Id));
            return;
        }
        Actor caster = world.Caster;
        var enemies = new CombatTargeting.CastEnemies(caster.id, world.Order.AttackKingdom ?? caster.kingdom,
            effect.Part.Step.TargetId);
        foreach (Actor target in CombatTargeting.EnemiesAround(centre, Radius(effect.Part.Frame.Size), enemies))
        {
            Vector2 foot = target.current_position;
            if (target.position_height <= LightningCast.GroundHeight && Allows(world, foot))
                strike.Footpoints.Add(new SpellEvent(SpellEventKind.Actor, foot, target.id));
        }
    }

    /// <summary>沿原来的垂直通路结算挡雷，只有剩余雷力才接地并交给原版地表处理。</summary>
    /// <param name="effect">本份落雷出手时的实际阵位。</param>
    private static void Connect(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        Vector2 centre = effect.Result.Point;
        if (!Allows(world, centre)) return;

        SpellFrame frame = effect.Part.Frame;
        Strike strike = StrikeFor(world, frame.Seed);
        if (world.Local != null)
        {
            strike.Flashed = 0f;
            strike.Radius = Radius(frame.Size);
            strike.GroundFraction = 1f;
            effect.Emit(new SpellEvent(SpellEventKind.Ground, centre, amount: strike.GroundFraction));
            return;
        }
        Actor caster = world.Caster;
        Kingdom kingdom = world.Order.AttackKingdom ?? caster.kingdom;
        strike.Damage = CombatDamageEffects.PrepareDamage(caster, LightningSkills.Basic.Damage * world.EffectScale,
            ElementComposition.Static.Lightning, damageOrigin: world.OriginFor(effect.Part));
        float power = strike.Damage.Damage;
        if (!(power > 0f)) return;

        strike.Flashed = 0f;
        float remaining = ConstructedAbilityService.ConductOverhead(centre, effect.Part.Recipe.Source?.Height ?? LightningSkills.Basic.Height * frame.Size.z,
            kingdom, caster.id, power, (point, absorbed) =>
            {
                strike.Shields.Add(point);
                effect.Emit(new SpellEvent(SpellEventKind.Blocked, point, amount: absorbed));
            });
        Vector3 impact = remaining > 0f ? centre : strike.Shields[strike.Shields.Count - 1];
        SpatialCombatFeedback.Sound(CombatContactFeedback.Lightning, impact);
        if (remaining <= 0f) return;

        strike.GroundFraction = Mathf.Clamp01(remaining / power);
        strike.Radius = Radius(frame.Size);
        effect.Emit(new SpellEvent(SpellEventKind.Ground, centre, amount: strike.GroundFraction));
    }

    /// <summary>接通地面后的默认地表效果可以和人物伤害一起被词条替换。</summary>
    private static void StrikeSurface(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellFrame frame = effect.Part.Frame;
        Strike strike = StrikeFor(world, frame.Seed);
        if (world.Local != null) return;
        Actor caster = world.Caster;
        Kingdom kingdom = world.Order.AttackKingdom ?? caster.kingdom;
        MapBox map = World.world;
        double at = map.getCurWorldTime();
        Vector2 centre = effect.Result.Point;
        if (!Allows(world, centre)) return;
        EventSystemHub.Publish(new CombatSurfaceStrike(map, caster.id, kingdom, centre, strike.Radius,
            0f, strike.GroundFraction, false, ArtSeed(world, frame.Seed), world.Order.WorldScope,
            LightningCast.Operation,
            scorch => strike.Scorches.Add((scorch, (float)(map.getCurWorldTime() - at))),
            hit => strike.DamagedBuildings.Add((hit, (float)(map.getCurWorldTime() - at)))));
    }

    /// <summary>沿用计入雷系精通的受击入口，等实际扣血或个人护盾回报。</summary>
    /// <param name="effect">已接地的雷力实际碰到的人物脚点。</param>
    private static void ApplyDamage(SpellEffectContext effect)
    {
        var world = (WorldSpellCast)effect.World;
        SpellEvent contact = effect.Result;
        if (!Allows(world, contact.Point)) return;
        Strike strike = StrikeFor(world, effect.Part.Frame.Seed);
        if (world.Local != null)
        {
            WorldSpellEffects.ApplyDamage(effect, LightningSkills.Basic.Damage * strike.GroundFraction, ElementComposition.Static.Lightning);
            return;
        }
        effect.AwaitResult(confirmed => CombatDamageEffects.QueueContact(strike.Damage, contact.Target, contact.Point,
            strike.GroundFraction, result => confirmed(result.HealthLost > 0
                ? new SpellEvent(SpellEventKind.Damage, contact.Point, contact.Target, result.HealthLost)
                : result.ShieldAbsorbed > 0f
                    ? new SpellEvent(SpellEventKind.Blocked, contact.Point, contact.Target, result.ShieldAbsorbed)
                    : default)));
    }

    /// <summary>同时核对四代施放和原落雷地表操作的许可。</summary>
    /// <param name="world">本次四代施放。</param>
    /// <param name="point">真正要接触的地面位置。</param>
    private static bool Allows(WorldSpellCast world, Vector2 point)
    {
        if (!world.Allows(point)) return false;
        var scope = world.Order.WorldScope;
        if (scope == null) return true;
        Vector2Int cell = LightningWater.CellOf(point);
        return scope.Allows(LightningCast.Operation, World.world.GetTileSimple(cell.x, cell.y));
    }

    /// <summary>同一阵位的规则和画法读取同一份接触记录。</summary>
    /// <param name="world">阵位所属的施放。</param>
    /// <param name="index">本份的阵位编号。</param>
    private static Strike StrikeFor(WorldSpellCast world, int index)
    {
        var parts = strikes.GetOrCreateValue(world);
        if (!parts.TryGetValue(index, out Strike strike)) parts.Add(index, strike = new Strike());
        return strike;
    }

    /// <summary>沿用原落雷按施放和阵位取画法种子的方式。</summary>
    /// <param name="world">阵位所属的施放。</param>
    /// <param name="index">本份的阵位编号。</param>
    private static int ArtSeed(WorldSpellCast world, int index) => unchecked((int)(world.Id * 53) + index * 719);

    /// <summary>当前阵位的触点、雷伤和接地结果。</summary>
    private sealed class Strike : LightningImpact
    {
        /// <summary>接通一拍时记录的人物脚点。</summary>
        internal readonly List<SpellEvent> Footpoints = new();
        /// <summary>原版结算给这份落雷的伤害资料。</summary>
        internal GetHitEvent Damage;
        /// <summary>接地时的实际放电范围。</summary>
        internal float Radius;
    }

    /// <summary>在实际阵位复用原落雷的预告、挡点、主闪和接地画法。</summary>
    private sealed class LightningShape : SpellShape, ISpellOverheadStrike
    {
        /// <summary>接通后的放电圆面和受击高度。</summary>
        /// <param name="frame">本份的当前位置和尺寸。</param>
        public override SpellVolume Measure(in SpellFrame frame)
        {
            float radius = Radius(frame.Size);
            return new SpellVolume(frame.Position, new Vector3(radius, radius, LightningCast.GroundHeight),
                frame.Forward, true);
        }

        /// <summary>落雷本体只在出手时接通，余势从该时点独立绘制。</summary>
        /// <param name="frame">本份的当前形态。</param>
        /// <param name="brush">管理画层的画笔。</param>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) { }

        /// <summary>沿原画法在本份锁定的地面范围内聚光。</summary>
        /// <param name="frame">蓄势时的形态和进度。</param>
        /// <param name="brush">管理画层的画笔。</param>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush)
        {
            if (brush is WorldSpellBrush world)
                UseArt(world, frame).DrawWarning(world.Clock, Radius(frame.Size), frame.Progress,
                    unchecked(world.Seed * 53 + frame.Seed * 719));
        }

        /// <summary>从接通时点继续绘制原画法，屏障和地表只读取实际结算。</summary>
        /// <param name="frame">出手时的形态。</param>
        /// <param name="result">四代确认的出手事件。</param>
        /// <param name="brush">管理画层和余势的画笔。</param>
        public override void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush)
        {
            if (result.Kind != SpellEventKind.Released || brush is not WorldSpellBrush world) return;
            LightningDrawing art = world.FindArt<LightningDrawing>(frame.Seed) ?? UseArt(world, frame);
            Strike strike = StrikeFor(world.Cast, frame.Seed);
            float radius = Radius(frame.Size);
            int seed = unchecked(world.Seed * 53 + frame.Seed * 719);
            bool sampled = false;
            world.KeepArt(frame.Seed, LightningCast.FinishAfter, age =>
            {
                if (!sampled && world.Cast.Local == null && strike.GroundFraction > 0f)
                {
                    art.CaptureSurface(World.world, strike.Radius, world.Cast.Order.WorldScope);
                    sampled = true;
                }
                art.DrawImpact(strike, age, radius, seed);
            });
        }

        /// <summary>每个阵位持有自己的原落雷画布。</summary>
        /// <param name="world">负责回收画布的画笔。</param>
        /// <param name="frame">用于确定画布位置和尺寸的形态。</param>
        private static LightningDrawing UseArt(WorldSpellBrush world, in SpellFrame frame)
        {
            Vector2 centre = frame.Position;
            float height = world.SourceHeight(frame.Seed) ?? LightningSkills.Basic.Height * frame.Size.z;
            float radius = Radius(frame.Size);
            return world.UseArt(frame.Seed, root => new LightningDrawing(root, centre, height, radius, 0, new(1f, 0f)));
        }
    }
}
