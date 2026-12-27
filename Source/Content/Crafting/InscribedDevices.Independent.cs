using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;

namespace Cultiway.Content.Crafting;

internal partial struct InscribedDevice
{
    internal readonly bool Deployed => Autonomous || Owner > 0;
    internal readonly Actor Controller => Owner > 0 ? World.world.units.get(Owner) : null;
    internal readonly Kingdom Side => !Autonomous ? Controller?.kingdom :
        Faction != 0 && World.world.kingdoms.getCivOrWildViaID(Faction) is { } side &&
        (side.wild || side.isAlive()) ? side : null;
    internal readonly CombatTargeting.CastEnemies Enemies => new(Owner, Side);
    internal readonly bool Friendly(Actor unit) => unit != null && !unit.isRekt() && unit.isAlive() &&
        !ModClass.I.SubWorldManager.IsAway(unit) && (Autonomous ? Side != null && unit.kingdom == Side :
            unit.id == Owner || SkillTargetRelationResolver.IsFriendly(Controller, unit));
}

internal static partial class InscribedDevices
{
    private static bool Authorized(in InscribedDevice d, Actor actor, Entity item) => d.Autonomous
        ? d.Owner == 0 && item.IsAvailable() && !item.GetIncomingLinks<InventoryRelation>().Entities.Any()
        : actor != null && !actor.isRekt() && actor.id == d.Owner && Usable(actor.GetExtend(), item);

    private static bool Knows(in InscribedDevice d, ActorExtend owner, BasicSpellDefinition spell) =>
        d.Autonomous ? SpellPort.For(spell).Independent : Projectable(owner).Any(s => s.Id == spell.Id);

    /// <summary>合炼只取材质和定价，不会施放每旗的原术。其余阵图必须能独立投送整术。</summary>
    private static bool CanContribute(ArrayPattern plan, BasicSpellDefinition spell) =>
        plan.Combines ? spell.Ready == null : SpellPort.For(spell).Independent;

    /// <summary>解除控制前一次性核实原件、所有支路及所学。人物挂点和随身法宝必须留在主人手上。</summary>
    internal static bool CanDetach(ActorExtend owner, Entity item, InscribedDevice d)
    {
        if (!Usable(owner, item) || owner.Base.id != d.Owner || d.Cargo != null ||
            d.Mobile && (d.Work != DeviceWork.Cast || Carrier(item, d.Carrier)?.isAlive() != true ||
                ModClass.I.SubWorldManager.TryGetVisitor(d.Carrier, out _, out _)) ||
            d.Pattern is { Mount: not (ArrayMount.Fixed or ArrayMount.Conduit) } || Tool(d, DeviceSlot.Rack) == DeviceTool.Relic ||
            d.Fittings?.Any(part => !part.IsNull && !owner.GetItems().Contains(part)) == true ||
            Spell(item) is not { } spell) return false;
        if (d.Work is DeviceWork.Cast or DeviceWork.Cycle or DeviceWork.Lightning && d.Pattern?.Spells == null &&
            !SpellPort.For(spell).Independent) return false;
        if (d.Pattern?.Spells != null && !d.Pattern.Spells.All(id =>
            Arsenal(owner).Any(s => s.Id == id && CanContribute(d.Pattern, s)))) return false;
        return d.Pattern?.Responses == null || d.Pattern.Responses.All(rule =>
            Projectable(owner).Any(s => s.Id == rule.Spell && SpellPort.For(s).Independent));
    }

    /// <summary>机架独立值守时停用原版生物的游荡和追击，外力仍可推动真实机架。</summary>
    internal static void GuardPost(ActorExtend body, BaseStats stats)
    {
        if (body.TryGetComponent(out DeviceCarrier link) && !link.Source.IsNull &&
            link.Source.TryGetComponent(out InscribedDevice d) && d.Autonomous && d.Carrier == body.Base.id)
            stats.addTag("frozen_ai");
    }

    /// <summary>整套实物同时进出背包。只在这次同步搬运中跳过自动拆件，普通交易仍会撤阵。</summary>
    private static Entity movingItem;
    internal static bool Moving(Entity item) => item == movingItem;

    private static void TransferSet(ActorExtend owner, Entity item, Entity[] fittings, bool take)
    {
        void Move(Entity piece)
        {
            movingItem = piece;
            if (take) owner.AddSpecialItem(piece);
            else owner.ExtractSpecialItem(piece);
        }
        try
        {
            Move(item);
            if (fittings != null)
                foreach (var part in fittings)
                    if (!part.IsNull) Move(part);
        }
        finally { movingItem = default; }
    }

    internal static bool Detach(ActorExtend owner, Entity item, int revision)
    {
        if (item.IsNull || !item.TryGetComponent(out InscribedDevice d) || d.Revision != revision ||
            !CanDetach(owner, item, d) || pending.ContainsKey(item) || d.Focus != null || d.Remaining != 0) return false;
        if (d.Work == DeviceWork.Purify && !LoadFilter(ref d, owner.Base)) return false;
        if (d.Mobile)
        {
            var body = Carrier(item, d.Carrier);
            body.cancelAllBeh();
            body.stopMovement();
            d.Nodes[0] = new InscribedNode(body.current_tile.x, body.current_tile.y);
        }
        d.Faction = owner.Base.kingdom?.id ?? 0;
        d.Power = owner.GetPowerLevel();
        d.Autonomous = true;
        d.Owner = d.CounterId = 0;
        d.OffersSeat = d.Maintain = d.UseTreasury = false;
        d.Revision++;
        d.Deployment++;
        d.ResetFormation();
        d.Field = null;
        item.Set(d);
        if (d.Mobile) Carrier(item, d.Carrier).GetExtend().MarkCultiwayStatsDirty();
        TransferSet(owner, item, d.Fittings, false);
        return true;
    }

    private static bool WithinReach(Actor actor, Entity item, in InscribedDevice device)
    {
        var body = device.Mobile ? Carrier(item, device.Carrier) : null;
        if (body != null && ModClass.I.SubWorldManager.IsAway(body)) return false;
        var point = body?.current_position ?? Center(device.Nodes[0]);
        return (point - actor.current_position).sqrMagnitude <= 16;
    }

    /// <summary>只检查本层正在部署的阵器。原阵营消失后也能现场回收。</summary>
    internal static IEnumerable<Entity> NearbyDevices(Actor actor)
    {
        if (actor == null || actor.isRekt() || !actor.isAlive() || ModClass.I.SubWorldManager.IsAway(actor)) yield break;
        foreach (var item in Active)
            if (!item.IsNull && item.TryGetComponent(out InscribedDevice d) && d.Autonomous &&
                WithinReach(actor, item, d) &&
                (d.Side == null || d.Side == actor.kingdom)) yield return item;
    }

    /// <summary>只给本人携有且在触及范围内展开的阵眼充能。容量不足时让修士留下余量。</summary>
    /// <param name="owner">实际修炼的持有人。</param>
    /// <param name="offer">本次实际收入中可以交付的净灵。</param>
    internal static float Contribute(ActorExtend owner, float offer)
    {
        var actor = owner.Base;
        if (ModClass.I.SubWorldManager.IsAway(actor) || !actor.isAlive()) return 0;
        foreach (var item in owner.GetItems())
        {
            if (!item.IsAvailable() || !item.TryGetComponent(out InscribedDevice d) ||
                d.Mobile || d.Owner != actor.id || d.Nodes is not { Length: > 0 } ||
                !d.Emits(0) || !WithinReach(actor, item, d) || d.OpensAt > World.world.getCurWorldTime()) continue;
            float next = System.Math.Min(d.Capacity, d.Charge + offer);
            if (!(next > d.Charge)) continue;
            // 大容量阵眼的最小可表示增量可能已经超过所付份额。
            if (next - d.Charge > offer)
                next = System.BitConverter.Int32BitsToSingle(System.BitConverter.SingleToInt32Bits(next) - 1);
            if (next <= d.Charge) continue;
            item.GetComponent<InscribedDevice>().Charge = next;
            return next - d.Charge;
        }
        return 0;
    }

    internal static bool Recover(ActorExtend owner, Entity item, int revision)
    {
        if (!NearbyDevices(owner?.Base).Contains(item)) return false;
        var d = item.GetComponent<InscribedDevice>();
        if (d.Revision != revision || !Authorized(d, null, item) ||
            d.Fittings?.Any(part => !part.IsNull && part.GetIncomingLinks<InventoryRelation>().Entities.Any()) == true) return false;
        d.Autonomous = false;
        d.Faction = 0;
        d.Power = 0;
        d.Revision++;
        d.Deployment++;
        Close(item, d);
        TransferSet(owner, item, d.Fittings, true);
        return true;
    }
}
