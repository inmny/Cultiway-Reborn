using System.Linq;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Performance;
using Cultiway.Core.Skills.Effects;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

/// <summary>阵旗负责支付与磨损，末段可以借用阵内仍然有效的真实挂点。</summary>
internal enum ArrayMount { Fixed, Owner, Companion, Carrier, Dharma, Ally, Conduit }

/// <summary>一次出手锁定一个移动出口。阵主、同伴或载体离场后不再投送。</summary>
internal sealed class ArrayRelay(Actor owner, Actor person, SpellStation station, Entity token)
{
    /// <summary>友方以自己展开的阵器授权借位，可以随时撤回。契约与器身按原关系绑定。</summary>
    internal static ArrayRelay Bind(Actor owner, in InscribedDevice device)
    {
        var kind = device.Pattern.Mount;
        if (kind == ArrayMount.Owner) return new ArrayRelay(owner, owner, null, default);
        if (kind == ArrayMount.Ally)
        {
            foreach (var item in InscribedDevices.Active)
            {
                if (item.IsNull || !item.TryGetComponent(out InscribedDevice host) || !host.OffersSeat ||
                    host.Owner <= 0 || host.OpensAt > SimulationTime.Now || host.Owner == owner.id || host.Broken(0)) continue;
                Actor member = World.world.units.get(host.Owner);
                if (member == null || member.isRekt()) continue;
                var candidate = new ArrayRelay(owner, member, null, item);
                if (candidate.Point(device) != null) return candidate;
            }
            return null;
        }
        var source = kind switch
        {
            ArrayMount.Carrier => SpellSourceKind.Device,
            ArrayMount.Companion => SpellSourceKind.Companion,
            _ => SpellSourceKind.Dharma
        };
        var mount = SpellStation.Bind(owner, source);
        return mount == null ? null : new ArrayRelay(owner, null, mount, default);
    }

    /// <summary>只借同一战场、畅通阵路上的位置。原阵主仍是施法者。</summary>
    internal Vector2? Point(in InscribedDevice d)
    {
        Vector2 p;
        if (station != null)
        {
            if (!station.Sample((float)SimulationTime.Now, out var at)) return null;
            p = at;
        }
        else
        {
            if (person == null || person.isRekt() || !person.isAlive() || person.is_unconscious ||
                CombatControl.BlocksCast(person) || ModClass.I.SubWorldManager.IsAway(person)) return null;
            if (person != owner && (token.IsNull || !token.TryGetComponent(out InscribedDevice host) ||
                !host.OffersSeat || host.OpensAt > SimulationTime.Now || host.Owner != person.id || host.Broken(0) ||
                !SkillTargetRelationResolver.IsFriendly(owner, person) || !person.GetExtend().GetItems().Contains(token))) return null;
            p = person.current_position;
        }
        if (d.Field == null || !d.Field.Contains(d, p)) return null;
        return p;
    }
}

internal static partial class InscribedDevices
{
    /// <summary>只允许现场持有人开启或关闭协作。</summary>
    internal static bool OfferSeat(ActorExtend owner, Entity item)
    {
        if (!Usable(owner, item) || !item.TryGetComponent(out InscribedDevice d) || d.Owner != owner.Base.id) return false;
        d.OffersSeat = !d.OffersSeat;
        item.Set(d);
        return true;
    }
}
