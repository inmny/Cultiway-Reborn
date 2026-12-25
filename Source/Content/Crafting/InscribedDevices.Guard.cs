using System;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

internal static partial class InscribedDevices
{
    /// <summary>来袭方向所在的护面先承力，压力超过本旗上限时再从其余闲置护面借力。</summary>
    private static float Shelter(ref InscribedDevice d, int face, double now, float force, bool pay)
    {
        if (face <= 0 || d.Field.Next[face] == 0 || d.BlockUntil?[face] > now) return 0;
        float left = Core.Skills.Spells.SpellRunner.Absorbed(SpiritScreen.Strength(d.Charge), force);
        float total = 0;
        for (int n = 0; n < d.Field.Ring.Length && left > .0001f; n++)
        {
            int i = (face - 1 + n) % d.Field.Ring.Length + 1;
            if (d.Field.Next[i] == 0 || d.BlockUntil?[i] > now) continue;
            float part = Core.Skills.Spells.SpellRunner.Absorbed(24 * d.Conductor(i).Conduction, left);
            if (part <= 0) continue;
            left -= part;
            total += part;
            if (!pay) continue;
            d.BlockUntil ??= new double[d.Nodes.Length];
            d.BlockUntil[i] = now + .5;
            AssistBranch(ref d, i, SpiritScreen.Expense(part), now);
        }
        return total;
    }

    /// <summary>与人物护体共用飞行段的最近碰撞。查询不扣费，只有胜出的接触才提交。</summary>
    internal static bool FindWard(Vector3 from, Vector3 to, Kingdom side, long source, float force,
        ref float limit, out Vector3 point, out Action confirm)
    {
        confirm = null;
        point = default;
        if (Wards.Count == 0 || !Cultiway.Const.GeneralSettings.EnableSkillSystems) return false;
        double now = SimulationTime.Now;
        Actor attacker = source == 0 ? null : World.world.units.get(source);
        foreach (var item in Wards)
        {
            if (item.IsNull || !item.TryGetComponent(out InscribedDevice d) || !d.Defends ||
                d.Pattern is not { Height: > 0 } || d.Field == null || d.OpensAt > now || d.Owner <= 0 ||
                d.Owner == source || SpiritScreen.Strength(d.Charge) < force || d.NextBlock > now) continue;
            Vector2 centre = d.Field.Points[0];
            if ((centre - (Vector2)from).magnitude > d.Field.Extent + (to - from).magnitude) continue;
            var owner = World.world.units.get(d.Owner);
            if (owner == null || owner.isRekt() || !Usable(owner.GetExtend(), item) ||
                !(attacker != null ? new CombatTargeting.CastEnemies(d.Owner, owner.kingdom).Matches(attacker) :
                    side != null && owner.kingdom?.isEnemy(side) == true)) continue;
            RefreshNetwork(ref d);
            int face = d.Field.Entry(from, to, d.Pattern.Height, limit, out float at);
            if (face == 0 || Shelter(ref d, face, now, force, false) + .0001f < force) continue;
            limit = at;
            Vector3 hit = point = Vector3.Lerp(from, to, at);
            confirm = () =>
            {
                if (item.IsNull || !item.TryGetComponent(out InscribedDevice live) || live.Field != d.Field ||
                    live.Owner != d.Owner || live.Revision != d.Revision) return;
                RefreshNetwork(ref live);
                if (Shelter(ref live, face, now, force, false) + .0001f < force) return;
                Shelter(ref live, face, now, force, true);
                live.Contact = hit;
                live.Interceptions++;
                SpellInsights.Observe(owner, FieldSpells.Screen);
                Signal(live, Core.Skills.Spells.SpellEventKind.Intercepted, hit, source, now, FieldSpells.Screen);
                RespondTo(ref live, source, now);
                item.Set(live);
            };
        }
        return confirm != null;
    }
}
