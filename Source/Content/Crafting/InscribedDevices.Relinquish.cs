using Friflo.Engine.ECS;
using Cultiway.Core;
using Cultiway.Content.Extensions;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Crafting;

internal static partial class InscribedDevices
{
    /// <summary>卸下一面仍可用的旗，拆取两份寿数，救回一处已断的支路。试算不能改写在线路由。</summary>
    internal static bool Relinquish(ActorExtend owner, bool commit)
    {
        if (ModClass.I.SubWorldManager.IsAway(owner.Base)) return false;
        foreach (var item in owner.GetItems())
        {
            if (!item.TryGetComponent(out InscribedDevice d) || d.Mobile || d.Owner != owner.Base.id ||
                d.Nodes.Length < 3 || d.Wear == null || d.Autonomous || pending.ContainsKey(item) ||
                d.Focus != null || d.Remaining > 0 || !Usable(owner,item)) continue;
            d.Parents = null;
            int before = Trace(d);
            if (before == 0) continue;
            for (int take=1; take<d.Nodes.Length; take++)
            {
                if ((before & (1<<take))==0 || !d.Emits(take) || d.Wear[take]>Endurance-2 ||
                    (Center(d.Nodes[take])-owner.Base.current_position).sqrMagnitude > 16) continue;
                for (int fix=1;fix<d.Nodes.Length;fix++)
                {
                    if (!d.Broken(fix) || d.Torn(fix) || ((d.Folded|d.Lowered)&(1<<fix))!=0) continue;
                    var plan=d;
                    plan.Wear=(int[])d.Wear.Clone();
                    plan.Wear[take]+=2;
                    plan.Lowered |= 1<<take;
                    plan.Wear[fix]=Endurance-1;
                    int after=Trace(plan);
                    // 新支路必须通到阵眼，且不允许顺手切断其余原有的旗。
                    if ((after&(1<<fix))==0 || (before&~after)!=(1<<take)) continue;
                    if (!commit) return true;
                    plan.Parents = new int[plan.Nodes.Length];
                    plan.Revision++;
                    RefreshNetwork(ref plan);
                    item.Set(plan);
                    int kept=0;
                    for (int bits=after&~before;bits!=0;bits&=bits-1) kept++;
                    WayInsight.Resolve(owner,ExperienceSite.Array,new Decision(1,kept,0,true));
                    ResultArt.Show(PracticeArt.RetreatFlag,owner.Base,start:(0,Center(plan.Nodes[take]),0));
                    return true;
                }
            }
        }
        return false;
    }
}
