using System;
using Cultiway.Core.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Core.SubWorlds.Runtime;
using UnityEngine;
using Fighter = Cultiway.Core.SubWorlds.Runtime.SubWorldCombat.Fighter;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>需要原版人物、建筑或地块对象的作用，在注册处绑定相同操作的局部存储实现。</summary>
internal static class SpellOperations
{
    internal static Action<SpellEffectContext> Bind(Action<SpellEffectContext> native, Action<SpellEffectContext> local) =>
        context =>
        {
            if (context.World is WorldSpellCast { Local: not null }) local(context);
            else native(context);
        };

    /// <summary>两界在场人物通过同一状态服务结算，只有演武替身和临时投影保留场内数值。</summary>
    internal static Action<SpellEffectContext> OnPerson(Action<SpellEffectContext> apply, string key, float seconds, float pulse = 0f) =>
        effect =>
        {
            var cast = Cast(effect);
            if (cast.Local != null && cast.ContactPerson(effect.Result.Target) == null)
                ApplyStatus(effect, key, seconds, pulse * cast.EffectScale);
            else apply(effect);
        };

    internal static void Arrive(SpellEffectContext effect)
    {
        if (Target(effect) is not { Alive: true } target || Vector2.Distance(effect.Result.Point, target.Foot) > .65f) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, effect.Result.Point, target.Id, direction: effect.Part.Frame.Forward));
    }

    internal static void Revive(SpellEffectContext effect)
    {
        if (Target(effect) is not { Alive: false } target) return;
        var cast = Cast(effect);
        if (!cast.ConfirmEffect(effect.Part, () => { target.Health = Mathf.Max(1, Mathf.RoundToInt(target.Maximum * .35f)); return true; })) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, target.Foot, target.Id, target.Health));
    }

    internal static void Summon(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        if (!cast.Allows(effect.Part.Step.Aim)) return;
        Fighter ally = null;
        if (!cast.ConfirmEffect(effect.Part, () => (ally = cast.Local.Summon(effect.Part.Step.Aim, cast.LocalCaster)) != null)) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, ally.Foot, ally.Id));
    }

    internal static void Portal(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        if (!cast.Allows(effect.Part.Step.Aim)) return;
        var target = cast.LocalCaster;
        if (!cast.ConfirmEffect(effect.Part, () =>
        {
            target.Move(effect.Part.Step.Aim);
            return (target.Foot - effect.Part.Step.Aim).sqrMagnitude < .0001f;
        })) return;
        effect.Emit(new SpellEvent(SpellEventKind.Arrived, target.Foot, target.Id));
    }

    internal static void TouchFire(SpellEffectContext effect)
    {
        var scene = Cast(effect).Local;
        int cell = scene.Site(effect.Result.Point);
        if (scene.Burning.Contains(cell)) effect.Emit(new SpellEvent(SpellEventKind.TileContact, effect.Result.Point, cell));
    }

    internal static void Extinguish(SpellEffectContext effect)
    {
        var scene = Cast(effect).Local;
        if (!scene.Burning.Remove((int)effect.Result.Target)) return;
        scene.Changes++;
        effect.Emit(new SpellEvent(SpellEventKind.Extinguished, effect.Result.Point, effect.Result.Target, subject: SpellSubject.Tile));
    }

    internal static void Pull(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        var centre = effect.Part.Volume.Centre;
        foreach (var target in cast.LocalTargets(centre, effect.Part.Volume.Reach))
        {
            var foot = target.Foot;
            var end = Vector3.MoveTowards(foot, (Vector2)centre, .6f);
            if (foot == end || cast.Local.Wall(Vector2Int.FloorToInt(end))) continue;
            target.Move(end);
            if (target.Foot != foot)
                effect.Emit(new SpellEvent(SpellEventKind.Pulled, target.Foot, target.Id, Vector3.Distance(foot, target.Foot), from: foot));
        }
    }

    internal static void DrainLife(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        var caster = cast.LocalCaster;
        int gain = caster.Heal(effect.Result.Amount, cast.Local.Time);
        if (gain > 0) effect.Emit(new SpellEvent(SpellEventKind.Healed, caster.Foot, caster.Id, gain));
    }

    internal static void Ignite(SpellEffectContext effect)
    {
        var scene = Cast(effect).Local;
        if (scene.Burning.Add(scene.Site(effect.Result.Point))) scene.Changes++;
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

    internal static Action<SpellEffectContext> Restore(float amount) => effect =>
    {
        if (Target(effect) is not { Alive: true } target) return;
        var cast = Cast(effect);
        float scale = cast.EffectScale * effect.Part.Recipe.Potency * effect.Part.Step.EffectShare;
        float requested = amount > 0 ? amount * scale : SpringHealCast.RequestRecovery((target.Health, target.Maximum), scale);
        int added = 0;
        if (cast.ConfirmEffect(effect.Part, () => (added = target.Heal(requested, cast.Local.Time)) > 0))
            effect.Emit(new SpellEvent(SpellEventKind.Healed, target.Foot, target.Id, added, recipientFoot: target.Foot));
    };

    internal static SpellEvent Applied(Fighter target, string key, float seconds, SpellGroundFootprint? ground = null) =>
        new SpellEvent(SpellEventKind.StatusApplied, target.Foot, target.Id, seconds,
            ground: ground, recipientFoot: target.Foot).WithStatus(new Core.Combat.StatusReceipt(null, default, key, seconds));

    internal static Action<SpellEffectContext> Status(string key, float seconds, float pulse = 0) => effect =>
        ApplyStatus(effect, key, seconds, pulse * Cast(effect).EffectScale);

    internal static void ApplyStatus(SpellEffectContext effect, string key, float seconds, float damage = 0)
    {
        if (Target(effect) is not { Alive: true } target) return;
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
            if (cast.ConfirmEffect(effect.Part, ApplyPulse)) effect.EmitStatus(result);
            return;
        }
        double now = cast.Local.Time;
        var group = target.Allied(cast.LocalCaster) ? ControlGroup.None : CombatControl.NativeGroup(key);
        seconds = CombatControl.Duration(target.Balance, group, seconds, target.Power - cast.CasterPower, now);
        if (seconds <= 0f || target.Status(key)?.Until >= now + seconds) return;
        if (!cast.ConfirmEffect(effect.Part, () => target.Apply(key, now, seconds, damage) != null)) return;
        if (group != ControlGroup.None) target.Balance.Confirm(group, now, seconds);
        var hit = effect.Result;
        effect.Emit(new SpellEvent(SpellEventKind.StatusApplied, hit.Point, target.Id, seconds,
            effect.Part.Frame.Forward, ground: hit.Ground, recipientFoot: target.Foot)
            .WithStatus(new Core.Combat.StatusReceipt(null, default, key, seconds)));
    }

    internal static Action<SpellEffectContext> Clear(string key) => effect => Clear(effect, key, SpellEventKind.StatusCleared);

    /// <summary>真实人物先解除本人持有的状态。临时对象和无正式状态的效果仍从场内取回执。</summary>
    internal static void Clear(SpellEffectContext effect, string key, SpellEventKind kind)
    {
        var cast = Cast(effect);
        if (Target(effect) is not { Alive: true } target) return;
        var asset = key switch { "poison" => StatusEffects.Poison, "burn" => StatusEffects.Burn, _ => null };
        StatusReceipt receipt = default;
        bool Remove()
        {
            if (asset != null && target.Person != null)
                receipt = CombatStatusEffects.RemoveStatusResult(target.Person, asset);
            return receipt.Changed || target.Clear(key, cast.Local.Time);
        }
        if (!cast.ConfirmEffect(effect.Part, Remove)) return;
        if (receipt.Changed && kind == SpellEventKind.StatusCleared) effect.EmitStatus(receipt, target.Foot);
        else effect.Emit(new SpellEvent(kind, target.Foot, target.Id, Mathf.Max(1, receipt.Removed),
            effect.Part.Frame.Forward, SpellSubject.Actor, recipientFoot: target.Foot).WithStatus(receipt));
    }

    /// <summary>按动作规定的时间推移。以实际落脚点判定受阻，离场或死亡不能接招。</summary>
    internal static void Slide(SpellEffectContext effect, float distance, float seconds, float minimum)
    {
        var cast = Cast(effect);
        if (Target(effect) is not { Alive: true } target) return;
        Vector2 axis = effect.Result.DirectionOr(effect.Part.Frame.Forward);
        float travel = distance * CombatControl.Multiplier(target.Power - cast.CasterPower, ControlGroup.Motion);
        if (travel < minimum) return;
        Vector3 start = target.Foot;
        effect.AwaitResult(confirm => cast.ConfirmEffect(effect.Part, () =>
        {
            target.Push(cast.Now, axis * travel, 0, seconds, point =>
            {
                if (!cast.Local.Owns(target) || !target.Alive) { confirm(default); return; }
                float moved = Vector2.Dot(point - start, axis);
                confirm(new SpellEvent(moved >= minimum ? SpellEventKind.Arrived : SpellEventKind.Blocked,
                    point, target.Id, moved, axis, from: start, recipientFoot: point));
            });
            return true;
        }));
    }

    internal static Action<SpellEffectContext> Move(float distance, float lift = 0) => effect =>
    {
        var cast = Cast(effect);
        if (Target(effect) is not { Alive: true } target) return;
        Vector3 from = target.Foot;
        // 配方由各目标和各世界共享，境界差只作用于本次位移。
        float ratio = target.Allied(cast.LocalCaster) ? 1f :
            CombatControl.Multiplier(target.Power - cast.CasterPower, ControlGroup.Motion);
        Vector2 axis = distance < 0 ? ((Vector2)(from - cast.Foot)).normalized : effect.Result.DirectionOr(effect.Part.Frame.Forward);
        float travel = distance < 0 ? -Mathf.Min(-distance, Mathf.Max(0f, Vector2.Distance(from, cast.Foot) - .65f)) : distance;
        travel *= ratio;
        Vector3 end = from;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(travel) * 5));
        for (int i = 1; i <= steps; i++)
        {
            var point = from + (Vector3)axis * (travel * i / steps);
            if (cast.Local.Wall(Vector2Int.FloorToInt(point))) break;
            end = point;
        }
        end.z = Mathf.Max(0, end.z + lift * ratio);
        if (end == from || !cast.ConfirmEffect(effect.Part, () => { target.Move(end); return (target.Foot - end).sqrMagnitude < .0001f; })) return;
        effect.Emit(new SpellEvent(distance < 0 ? SpellEventKind.Pulled : SpellEventKind.Arrived,
            end, target.Id, Vector3.Distance(from, end), axis, from: from, recipientFoot: end));
    };

    internal static void Brake(SpellEffectContext effect)
    {
        var cast = Cast(effect);
        if (Target(effect) is not { Alive: true } target || target.Velocity.sqrMagnitude < .001f) return;
        var motion = target.Velocity;
        if (!cast.ConfirmEffect(effect.Part, () => { target.Velocity = default; return true; })) return;
        effect.Emit(new SpellEvent(SpellEventKind.Braked, target.Foot, target.Id, motion.magnitude, motion.normalized));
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

    internal static void AtCaster(SpellEffectContext effect)
    {
        var caster = Cast(effect).LocalCaster;
        if ((caster.Foot - effect.Result.Point).sqrMagnitude > effect.Part.Volume.Half.sqrMagnitude) return;
        effect.Emit(new SpellEvent(SpellEventKind.Actor, caster.Foot, caster.Id, direction: effect.Part.Step.Forward));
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

    internal static Action<SpellEffectContext> Structure(SpellEventKind kind, int amount = 1) => effect =>
    {
        var cast = Cast(effect);
        var target = cast.Local.Structure;
        if (target == null || target.Id != effect.Result.Target || !target.Alive) return;
        int change = 0;
        if (!cast.ConfirmEffect(effect.Part, Apply)) return;
        cast.Local.ObjectChanges++;
        effect.Emit(new SpellEvent(kind, target.Foot, target.Id, change, effect.Part.Step.Forward, SpellSubject.Object));
        bool Apply()
        {
            if (kind == SpellEventKind.Extinguished) change = target.Clear("burn", cast.Local.Time) ? 1 : 0;
            else if (kind == SpellEventKind.StatusApplied) target.Apply("burn", cast.Local.Time, change = amount);
            else if (kind == SpellEventKind.Damage)
            {
                change = Math.Min(amount, target.Health);
                target.Health -= change;
            }
            else if (kind == SpellEventKind.Grown) target.Growth += change = amount;
            else change = target.Heal(amount, cast.Local.Time);
            return change > 0;
        }
    };
}
