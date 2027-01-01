using System;
using Cultiway.Content.Skills;
using Cultiway.Utils.Extension;
using Cultiway.Core.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>法体从所属空间取得目标，按其实际身份、位置和结算结果提交作用。</summary>
internal static class SpellOperations
{
    /// <summary>人物和在场身体的治疗共用一次实收，元神按命魂完整度计算。</summary>
    internal static float Heal(Actor actor, float requested, Fighter body, double time)
    {
        if (actor == null) return body?.Heal(requested, time) ?? 0;
        float gain = CombatResourceEffects.RestoreHealthResult(actor, requested);
        if (body != null && gain > 0)
        {
            body.Health = actor.data.health;
            body.LastHeal = time;
        }
        return gain;
    }

    /// <summary>无弹道的生命恢复也使用实际所在空间，绝不更新别处的身体副本。</summary>
    internal static float Heal(Actor actor, float requested)
    {
        if (ModClass.I.SubWorldManager.Locate(actor, out var space, out _) && space.Combat?.Scene is { } scene)
            return Heal(actor, requested, scene.FindPerson(actor.id), scene.Time);
        return Heal(actor, requested, null, 0);
    }

    /// <summary>目标在当前空间中的身份与脚点。延迟回执同时核对原人物数据和进入场次。</summary>
    internal readonly struct Recipient
    {
        internal readonly long Id;
        internal readonly Actor Person;
        internal readonly Fighter Body;
        private readonly ActorData identity;
        private readonly WorldSpellCast cast;
        internal Recipient(WorldSpellCast cast, long id)
        {
            this.cast = cast;
            Id = id;
            Body = cast.Local?.Find(id);
            Person = cast.ContactPerson(id);
            identity = Person?.data;
        }

        internal bool Alive => cast.Local != null ? cast.Local.Owns(Body) && Body.Alive && Body.Person == Person :
            identity != null && Person.data == identity && Person.isAlive();
        internal Vector3 Foot => Body?.Foot ?? SpatialActorPose.Foot(Person);
        internal float Height => Body?.Height ?? SpatialActorPose.Height(Person);
        internal (float Current, float Maximum) Life => Person == null ? (Body.Health, Body.Maximum) : SpringHealCast.ReadLife(Person);
        internal float Response => Body == null ? Mathf.Clamp01(Person.GetExtend().ForceResponseScale(cast.PresentAuthor, cast.CasterPower)) :
            Body.Allied(cast.LocalCaster) ? 1f : CombatControl.Multiplier(Body.Power - cast.CasterPower, ControlGroup.Motion);
        internal object Lifetime => (object)Body ?? identity;

        /// <summary>按原生命池实收。真实人物在洞天仍可恢复元神的生命池。</summary>
        internal void Restore(SpellEffectContext effect, float requested, Vector3 point)
        {
            if (!Alive || requested <= 0 || !cast.Allows(point)) return;
            float gain = 0;
            var actor = Person;
            var body = Body;
            var world = cast;
            if (!world.ConfirmEffect(effect.Part, Apply)) return;
            effect.Emit(new SpellEvent(SpellEventKind.Healed, point, Id, gain, effect.Result.Direction,
                recipientFoot: Foot));

            bool Apply()
            {
                gain = Heal(actor, requested, body, world.Now);
                return gain > 0;
            }
        }
    }

    /// <summary>两界在场人物通过同一状态服务结算，只有演武替身和临时投影保留场内数值。</summary>
    internal static Action<SpellEffectContext> OnPerson(Action<SpellEffectContext> apply, string key, float seconds, float pulse = 0f) =>
        new StatusApplication(apply,key,seconds,pulse).Run;

    /// <summary>具名操作取代闭包。执行和只读说明共用状态与时长，展示时不触发委托。</summary>
    internal sealed class StatusApplication(Action<SpellEffectContext> apply, string key, float seconds, float pulse)
    {
        internal (string Key, float Seconds) Status => (key,seconds);
        internal void Run(SpellEffectContext effect)
        {
            var cast = Cast(effect);
            if (cast.Local != null && cast.ContactPerson(effect.Result.Target) == null)
                ApplyStatus(effect, key, seconds, pulse * cast.EffectScale);
            else apply(effect);
        }
    }

    internal static void Arrive(SpellEffectContext effect)
    {
        if (Target(effect) is not { Alive: true } target || Vector2.Distance(effect.Result.Point, target.Foot) > .65f) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, effect.Result.Point, target.Id, direction: effect.Part.Frame.Forward));
    }

    internal static void Revive(SpellEffectContext effect)
    {
        if (Target(effect) is not { Active: true, Alive: false, Person: null } target) return;
        var cast = Cast(effect);
        if (!cast.ConfirmEffect(effect.Part, () => { target.Health = Mathf.Max(1, Mathf.RoundToInt(target.Maximum * .35f)); return true; })) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, target.Foot, target.Id, target.Health));
    }

    private static WorldSpellCast Cast(SpellEffectContext effect) => (WorldSpellCast)effect.World;
    private static Fighter Target(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        var id = effect.Result.Subject == SpellSubject.Actor && effect.Result.Target > 0 ? effect.Result.Target : effect.Part.Step.TargetId;
        return id == 0 && effect.Part.Recipe.SelfTarget ? cast.LocalCaster : cast.Local.Find(id);
    }

    internal static Action<SpellEffectContext> Damage(float amount, ElementComposition element) => effect =>
    {
        if (effect.Result.Kind == SpellEventKind.Actor)
            WorldSpellEffects.ApplyDamage(effect, amount * effect.Part.Step.EffectShare, element);
    };

    internal static SpellEvent Applied(Fighter target, string key, float seconds, SpellGroundFootprint? ground = null) =>
        new SpellEvent(SpellEventKind.StatusApplied, target.Foot, target.Id, seconds,
            ground: ground, recipientFoot: target.Foot).WithStatus(new Core.Combat.StatusReceipt(null, default, key, seconds));

    /// <summary>使用真实人物的状态实例。无人物的参演者只持有本场的一份状态。</summary>
    internal static bool Affect(SpellEffectContext effect, string key, float seconds,
        Func<Actor, StatusReceipt> attach, float pulse = 0)
    {
        var cast = Cast(effect);
        var target = new Recipient(cast, effect.Result.Target);
        if (!target.Alive || !cast.Allows(effect.Result.Point)) return false;
        if (target.Person == null)
        {
            if (seconds > 0) return ApplyStatus(effect, key, seconds, pulse * cast.EffectScale);
            return Clear(effect, key, SpellEventKind.StatusCleared);
        }
        StatusReceipt receipt = default;
        if (!cast.ConfirmEffect(effect.Part, () => (receipt = attach(target.Person)).Changed)) return false;
        effect.EmitStatus(receipt, target.Foot);
        return true;
    }

    internal static bool ApplyStatus(SpellEffectContext effect, string key, float seconds, float damage = 0)
    {
        if (Target(effect) is not { Alive: true } target) return false;
        var cast = Cast(effect);
        if (target.Person != null && damage > 0 && key is "poison" or "burn")
        {
            StatusReceipt result = default;
            bool ApplyPulse()
            {
                result = key == "poison"
                    ? VenomDartCast.ApplyPoison(target.Person, cast.LocalCaster.Person, cast.CasterPower, seconds, damage)
                    : CombatStatusEffects.ApplyTickingStatusResult(target.Person, StatusEffects.Burn, seconds, damage,
                        ElementComposition.Static.Fire, cast.LocalCaster.Person);
                return result.Changed;
            }
            if (!cast.ConfirmEffect(effect.Part, ApplyPulse)) return false;
            effect.EmitStatus(result);
            return true;
        }
        double now = cast.Local.Time;
        var group = target.Allied(cast.LocalCaster) ? ControlGroup.None : CombatControl.NativeGroup(key);
        seconds = CombatControl.Duration(target.Balance, group, seconds, target.Power - cast.CasterPower, now);
        if (seconds <= 0f || target.Status(key)?.Until >= now + seconds) return false;
        if (!cast.ConfirmEffect(effect.Part, () => target.Apply(key, now, seconds, damage) != null)) return false;
        if (group != ControlGroup.None) target.Balance.Confirm(group, now, seconds);
        var hit = effect.Result;
        effect.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, target.Id, seconds,
            effect.Part.Frame.Forward, ground: hit.Ground, recipientFoot: target.Foot)
            .WithStatus(new Core.Combat.StatusReceipt(null, default, key, seconds)));
        return true;
    }

    /// <summary>真实人物先解除本人持有的状态。临时对象和无正式状态的效果仍从场内取回执。</summary>
    internal static bool Clear(SpellEffectContext effect, string key, SpellEventKind kind)
    {
        var cast = Cast(effect);
        if (Target(effect) is not { Alive: true } target) return false;
        var asset = key switch
        {
            "poison" => StatusEffects.Poison, "burn" => StatusEffects.Burn,
            "haste" => StatusEffects.HasteBlessing, "weakness" => StatusEffects.Weaken,
            "concealed" => StatusEffects.Concealed, _ => null
        };
        StatusReceipt receipt = default;
        bool Remove()
        {
            if (asset != null && target.Person != null)
                receipt = CombatStatusEffects.RemoveStatusResult(target.Person, asset);
            return receipt.Changed || target.Clear(key, cast.Local.Time);
        }
        if (!cast.ConfirmEffect(effect.Part, Remove)) return false;
        if (receipt.Changed && kind == SpellEventKind.StatusCleared) effect.EmitStatus(receipt, target.Foot);
        else effect.Emit(new SpellEvent(kind, target.Foot, target.Id, Mathf.Max(1, receipt.Removed),
            effect.Part.Frame.Forward, SpellSubject.Actor, recipientFoot: target.Foot).WithStatus(receipt));
        return true;
    }

    /// <summary>场地提供可达距离和实际位移。方向、起止拍、受阻与接招统一看原人物实际走过的距离。</summary>
    internal static void Slide(SpellEffectContext effect, Recipient target, Vector2 axis, float distance,
        float seconds, float minimum, float finish, bool pull = false, bool showReaction = false,
        Action<SpellEvent> stopped = null, float requireDistance = 0f)
    {
        var cast = Cast(effect);
        if (!target.Alive || axis.sqrMagnitude < .000001f) return;
        Vector3 start = target.Foot;
        double began = cast.Now;
        if (target.Body != null)
        {
            if (cast.Local.FrozenAt(target.Body)) return;
            float clear = cast.Local.FirstWall(new SpellFlightSegment(start, start + (Vector3)axis * distance), 0);
            if (clear <= 1f) distance = Mathf.Max(0, distance * clear - minimum);
        }
        if (distance < minimum)
        {
            Complete(new SpellEvent(SpellEventKind.Blocked, start, target.Id, direction: axis), hit => effect.Emit(hit));
            return;
        }
        effect.AwaitResult(confirm => cast.ConfirmEffect(effect.Part, () =>
        {
            if (target.Body != null)
                target.Body.Push(began, axis * distance, 0, seconds, point => Report(point, confirm));
            else
            {
                ConstructedActorImpulse.BeginDirected(target.Person, axis * (distance / seconds), seconds,
                    CombatTerrain.BodyTerrain);
                if (showReaction) ConstructedActorImpulse.ShowReaction(target.Person);
                bool done = false;
                cast.Batch.Enroll(() =>
                {
                    if (cast.Ended) return;
                    double age = cast.Now - began;
                    if (target.Alive && age < finish && (age < seconds || ConstructedActorImpulse.Owns(target.Person))) return;
                    done = true;
                    Report(target.Alive ? target.Foot : start, confirm);
                }, () => done || cast.Ended);
            }
            return true;
        }));

        void Report(Vector3 point, Action<SpellEvent> confirm)
        {
            if (cast.Ended) return;
            if (!target.Alive || target.Body == null && target.Person.under_forces)
            {
                Complete(default, confirm);
                return;
            }
            float moved = Vector2.Dot(point - start, axis);
            var kind = moved < minimum || moved + minimum < requireDistance ? SpellEventKind.Blocked :
                pull ? SpellEventKind.Pulled : SpellEventKind.Arrived;
            if (requireDistance > 0f && (point.z > .01f || Vector2.Distance(point, start) > requireDistance + minimum))
                kind = SpellEventKind.Interrupted;
            Complete(new SpellEvent(kind, point, target.Id, Mathf.Max(0, moved), axis, from: start, recipientFoot: point), confirm);
        }

        void Complete(SpellEvent result, Action<SpellEvent> confirm)
        {
            stopped?.Invoke(result);
            confirm(result);
        }
    }

    /// <summary>垂直作用交给场内同一受力过程，抛升后自然落回地面。向下施力只作用于离地目标。</summary>
    internal static void Lift(SpellEffectContext effect, float height, float seconds)
    {
        var cast = Cast(effect);
        var target = new Recipient(cast, effect.Result.Target);
        if (!target.Alive || target.Body != null && cast.Local.FrozenAt(target.Body)) return;
        Vector3 start = target.Foot;
        float rise = Mathf.Max(0, height * target.Response * cast.EffectScale);
        if (height > 0 ? rise <= 0 || start.z > .035f : start.z <= 0) return;
        Vector2 axis = effect.Result.DirectionOr(effect.Part.Frame.Forward);
        if (!cast.ConfirmEffect(effect.Part, () =>
        {
            if (target.Body == null)
            {
                Actor actor = target.Person;
                if (height <= 0 || actor.under_forces || actor.position_height != 0 || actor.isImmovable() ||
                    actor.mustAvoidGround() || actor.asset.is_boat || !actor.asset.can_be_moved_by_powers ||
                    UpdraftCast.IsOccupied(actor) || !UpdraftCast.HasGround(actor.current_tile) ||
                    !cast.Allows(start) || !UpdraftCast.TryLift(actor, rise, seconds, out float speed, out float airTime))
                    return false;
                ConstructedActorImpulse.BeginDirected(actor, Vector3.forward * speed, 0f, CombatTerrain.BodyTerrain);
                rise = speed * airTime / 4f;
                return ConstructedActorImpulse.Owns(actor);
            }
            target.Body.Push(cast.Now, Vector2.zero, rise, seconds);
            return true;
        })) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, start, target.Id, rise > 0 ? rise : start.z,
            axis, from: start, recipientFoot: start));
    }

    internal static void Brake(SpellEffectContext effect, float retain = 0, SpellEventKind result = SpellEventKind.Braked)
    {
        var cast = Cast(effect);
        if (cast.Local == null)
        {
            var who = new Recipient(cast, effect.Result.Target);
            if (retain != 0 || !who.Alive || !cast.Allows(who.Foot) ||
                !ConstructedActorImpulse.TryGetGroundPush(who.Person, out var impulse, out Vector2 velocity) ||
                !cast.ConfirmEffect(effect.Part, () => ConstructedActorImpulse.TryEndGroundPush(who.Person, impulse))) return;
            effect.Emit(new SpellEvent(result, who.Foot, who.Id, velocity.magnitude, velocity.normalized));
            return;
        }
        if (Target(effect) is not { Alive: true } target || target.Velocity.sqrMagnitude < .001f) return;
        var motion = target.Velocity;
        if (retain >= 1 || !cast.ConfirmEffect(effect.Part, () => { target.Velocity *= retain; return true; })) return;
        effect.Emit(new SpellEvent(result, target.Foot, target.Id, motion.magnitude * (1 - retain), motion.normalized));
    }

    /// <summary>以法体量出的落区为边界，只将实际覆盖的脚点送给效果规则。</summary>
    internal static void Touch(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        var part = effect.Part;
        var volume = part.Volume;
        var step = part.Step;
        var centre = (Vector2)volume.Centre;
        float reach = part.Frame.ImpactRadius(part.Recipe.Radius);
        float radius = Mathf.Max(volume.Reach, reach);
        var ground = effect.Result.Ground ?? new SpellGroundFootprint(volume, centre);
        bool friendly = WorldSpellCast.FriendlyTarget(part.Recipe);
        foreach (var actor in cast.LocalTargets(centre, radius + .42f, friendly))
        {
            if (actor == cast.Local.Structure) continue;
            if (friendly && actor == cast.LocalCaster && part.Step.TargetId != actor.Id && part.Step.Origin != cast.Foot) continue;
            if (!WorldSpellEffects.IncludesGround(ground, actor.Foot)) continue;
            var point = actor.Foot;
            point.z = Mathf.Clamp(volume.Centre.z, point.z, point.z + 1);
            if (!volume.SweepPoint(point, point, .42f, out _) &&
                Vector2.Distance(centre, actor.Foot) > reach) continue;
            effect.Emit(new SpellEvent(SpellEventKind.Actor, point, actor.Id, direction: step.Forward,
                ground: ground, recipientFoot: actor.Foot));
        }
    }

    internal static void AtGround(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        Vector2 point = effect.Result.Point;
        if (cast.Local.Wall(Vector2Int.FloorToInt(point))) return;
        effect.Emit(new SpellEvent(SpellEventKind.Ground, point, direction: effect.Part.Frame.Forward,
            ground: new SpellGroundFootprint(effect.Part.Volume, point)));
    }

    internal static void TouchObject(SpellEffectContext effect)
    {
        var scene = Cast(effect).Local;
        if (scene.Structure is not { Alive: true } building ||
            Vector2.Distance(building.Foot, effect.Result.Point) > effect.Part.Volume.Reach + .7f) return;
        effect.Emit(new SpellEvent(SpellEventKind.ObjectContact, building.Foot, building.Id,
            direction: effect.Part.Step.Forward, subject: SpellSubject.Object));
    }

    /// <summary>一处提交物件变化，统一认领编号、真实收支、按效果付款和后招回执。</summary>
    internal static void ChangeObject(SpellEffectContext effect, SpellEventKind kind, int amount,
        Func<float> writeBuilding, int reserve = 0)
    {
        var cast = Cast(effect);
        var hit = effect.Result;
        if (!cast.Allows(hit.Point)) return;
        float change = 0;
        if (!cast.ConfirmEffect(effect.Part, Apply)) return;
        if (cast.Local != null) cast.Local.ObjectChanges++;
        effect.Emit(new SpellEvent(kind, hit.Point, hit.Target, change, hit.Direction, SpellSubject.Object));

        bool Apply()
        {
            if (cast.Local == null) return (change = writeBuilding()) > 0;
            var target = cast.Local.Structure;
            if (target == null || target.Id != hit.Target || !target.Alive) return false;
            switch (kind)
            {
                case SpellEventKind.Extinguished:
                    change = target.Clear("burn", cast.Now) ? 1 : 0;
                    break;
                case SpellEventKind.StatusApplied:
                    if (target.Has("burn", cast.Now)) return false;
                    target.Apply("burn", cast.Now, amount);
                    change = amount;
                    break;
                case SpellEventKind.Damage:
                    int lost = Mathf.Clamp(amount, 0, Mathf.Max(0, target.Health - reserve));
                    target.Health -= lost;
                    change = lost;
                    break;
                case SpellEventKind.Grown:
                    target.Growth += amount;
                    change = amount;
                    break;
                case SpellEventKind.Repaired:
                    change = target.Heal(amount, cast.Now);
                    break;
            }
            return change > 0;
        }
    }
}
