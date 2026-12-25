using System;
using System.Linq;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core;
using Cultiway.Content.Visuals;
using Friflo.Engine.ECS;
using UnityEngine;

namespace Cultiway.Content.Crafting;

internal static partial class InscribedDevices
{
    /// <summary>从上一次确认使用的旗位起算。受损或失联出口不会领到下一份费用。</summary>
    private static int NextOutlet(in InscribedDevice d, int step)
    {
        var order = d.Pattern?.Order;
        int n = d.Nodes.Length - 1;
        if (order == ArrayOrder.Centre) return step == 0 ? 0 : -1;
        if (order == ArrayOrder.Nearest || order == null)
            return d.Work == DeviceWork.Cycle ? (d.Outlet + 1 + step) % (n + 1) : step;
        if (step >= n) return -1;
        int dir = order == ArrayOrder.Reverse || order == ArrayOrder.Alternate && d.Backward ? -1 : 1;
        int first = d.Turn == 0 ? dir > 0 ? 1 : n : d.Turn + dir;
        return 1 + (first - 1 + step * dir + n * 2) % n;
    }

    /// <summary>验证本人仍掌握相应法术。实际支付由原封存施法入口承担。</summary>
    private static BasicSpellDefinition BoundSpell(ActorExtend owner, in InscribedDevice d, int node)
    {
        if (node <= 0 || node > d.Pattern.Spells.Length) return null;
        string id = d.Pattern.Spells[node - 1];
        if (d.Autonomous) return SpellV4Catalog.TryGet(id, out var spell) && CanContribute(d.Pattern, spell) ? spell : null;
        return Arsenal(owner).FirstOrDefault(spell => spell.Id == id);
    }

    /// <summary>蓄势只锁定目标和本批可用出口。放行前不预扣，破阵或目标离场便撤销余波。</summary>
    private static bool ReadyToFire(ref InscribedDevice d, Actor target, int outlet, double now)
    {
        var plan = d.Pattern;
        if (plan == null || plan.Prepare <= 0 && plan.Waves == 1) return true;
        if (target == null) return false;
        if (d.Remaining == 0)
        {
            d.AimId = target.id;
            d.Remaining = plan.Waves;
            d.BeginAt = now;
            d.FireAt = now + plan.Prepare;
            d.Formed = d.Field.Sources;
        }
        d.AimPoint = target.current_position;
        d.PreparingOutlet = outlet;
        if (now >= d.FireAt) return true;
        d.NextAt = Math.Min(d.FireAt, now + .12);
        return false;
    }

    /// <summary>供能路径按阵图约束；相邻围合边仍须分别检查地形。</summary>
    private static bool AllowsLink(in InscribedDevice d, int a, int b) => d.Pattern?.Links switch
    {
        ArrayLinks.Spokes => a == 0,
        ArrayLinks.Chain => Math.Abs(a - b) == 1,
        ArrayLinks.Wheel => a == 0 || Math.Abs(a - b) == 1 || Math.Abs(a - b) == d.Nodes.Length - 2,
        _ => true
    };

    /// <summary>变更姿态、地形和磨损后统一刷新。未部署阵图的旧阵仍使用原有语义。</summary>
    internal static int RefreshNetwork(ref InscribedDevice d)
    {
        if (d.Pattern != null)
        {
            d.Field ??= new ArrayField(d.Nodes);
            if (d.Colors == null && d.Pattern.Spells != null)
            {
                d.Colors = d.Pattern.Spells.Select(id => SpellV4Catalog.RecipeFor(id)?.Material).ToArray();
                d.Marks = d.Pattern.Spells.Select(id => TalismanVfxManager.Strokes(TalismanVfxManager.Signature(id))).ToArray();
            }
        }
        int mask = Network(d);
        if (d.Remaining > 0 && (d.Field == null || d.Field.Sources != d.Formed)) d.AbortWave();
        if (d.Pattern?.Steps > 0 && d.Field.Sources != (1 << d.Nodes.Length) - 1)
        {
            if (d.Focus != null) d.AbortWave();
            d.ResetFormation();
            d.Field.Echoes.Clear();
        }
        return d.Connected = mask;
    }

    /// <summary>逐拍检查目标实际位置，放行后的法体继续使用原碰撞。</summary>
    private static bool InDomain(in InscribedDevice d, Vector2 point) =>
        d.Pattern == null || d.Field != null && d.Field.Contains(d, point);
}
