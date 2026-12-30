using Cultiway.Core.Skills.Spells;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using System;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>一种依托。问价不落账，真正放行才消耗。返回可用份数，零表示不可用。</summary>
/// <param name="owner">实际施术者。</param>
/// <param name="spend">是否已经出手。</param>
internal delegate int ArtOffering(ActorExtend owner, bool spend);

/// <summary>修行来历与依托。学过的术随人保存，能否动用始终重新询问原持有者。</summary>
internal sealed class ArtRoot(PracticeLine line, ArtOffering offering, Func<ActorExtend, bool> insight, bool beast = false)
{
    /// <summary>无外部编排时如何按供力形成阵位。</summary>
    internal Func<float, int, SpellSwarm> Array;
    /// <summary>按已登记的来历筛选新线索。现能出手者优先。</summary>
    internal static List<string> Lessons(ActorExtend actor, HashSet<string> known, PracticeLine line)
    {
        var choices = new List<string>();
        int best = 0;
        foreach (var entry in SpellV4Catalog.Traditions)
        {
            var id = entry.Key;
            var root = entry.Value;
            if (known.Contains(id) || !root.Knows(actor, line)) continue;
            int score = (root.Ready(actor.Base) ? 2 : 0) + (root.Matches(line) ? 1 : 0);
            if (score < best) continue;
            if (score > best) choices.Clear();
            best = score;
            choices.Add(id);
        }
        return choices;
    }

    /// <summary>依托跟随原术，无论成品后来换了哪种形体。</summary>
    internal static ArtRoot For(SpellRecipe recipe) =>
        recipe?.Requirement is { } key && SpellV4Catalog.Traditions.TryGetValue(key, out var root) ? root : null;

    /// <summary>余韵作为主术依托时，不再从同一拍领取同修代价。</summary>
    internal readonly bool Rhythm = line == PracticeLine.Strings;
    /// <summary>同等可用时，本人此刻所练的一脉先于恰好携带的器物。</summary>
    internal bool Matches(PracticeLine current) => current != PracticeLine.None && line == current;
    /// <summary>供力的体系独立于本人主修。</summary>
    internal readonly bool Beast = beast;
    /// <summary>知其理即可学，能否立即用另算。</summary>
    internal bool Knows(ActorExtend owner, PracticeLine current) =>
        (Beast ? owner.HasCultisys<Yao>() : owner.HasCultisys<Xian>()) &&
        (line != PracticeLine.None && current == line || insight(owner));

    /// <summary>控制栏与自动选招共用同一次只读判断。</summary>
    internal bool Ready(Actor actor) => actor != null && actor.TryGetExtend(out var owner) && Take(owner, false) > 0;

    /// <summary>起手至放行间可能换书、换器或受惊。</summary>
    internal int Take(ActorExtend owner, bool spend) =>
        (Beast ? owner.HasCultisys<Yao>() : owner.HasCultisys<Xian>()) ? offering(owner, spend) : 0;

    /// <summary>普通佩剑和运转中的剑器各占一道锋。剑意可以先悟，空手不能放剑。</summary>
    internal static int Blades(ActorExtend owner, bool spend)
    {
        int count = WeaponControlRules.TryResolveWeapon(owner, out _, out _, out var kind) &&
            kind == WeaponControlCategory.Sword ? 1 : 0;
        if (!owner.HasComponent<ArtifactLoadoutState>()) return count;
        var links = owner.E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < links.Length; i++)
            if (links[i].state is ArtifactControlState.Operating or ArtifactControlState.Overloaded &&
                links[i].artifact.TryGetComponent(out ItemShape shape) && shape.Type == ItemShapes.Sword) count++;
        return count;
    }

    /// <summary>动用两滴已经炼成的真血，和逃遁、重塑共用余量。</summary>
    internal static int Blood(ActorExtend owner, bool spend)
    {
        if (PracticeShares.Read(owner) is not { Essence: >= 2 } stock || !PracticeShares.CanReform(owner)) return 0;
        stock.Essence -= 2;
        if (spend) owner.GetOrAddComponent<PracticeReserve>() = stock;
        return 1;
    }

    /// <summary>只从受托的在役器物请出一念。拘念仍有反噬风险。</summary>
    internal static int Echo(ActorExtend owner, bool spend)
    {
        if (!owner.HasComponent<ArtifactLoadoutState>()) return 0;
        var links = owner.E.GetRelations<EquippedArtifactRelation>();
        for (int i = 0; i < links.Length; i++)
        {
            var item = links[i].artifact;
            if (!Pledges.Ready(owner, item, out _)) continue;
            if (!spend) return 1;
            if (!Pledges.Support(owner, item, out var pledge)) return 0;
            Pledges.Finish(owner, item, pledge, false);
            return 1;
        }
        return 0;
    }

    /// <summary>受惊与合奏同时影响可支用的余韵。</summary>
    internal static int Chord(ActorExtend owner, bool spend)
    {
        if (!PracticeResponse.Current(owner, out var voice) || voice.Recovery > 0 || voice.Reserve < 1) return 0;
        if (spend) voice.Reserve--;
        return 1;
    }

    /// <summary>按画法取笔，辅修者不动用书法笔势。</summary>
    internal static int Ink(ActorExtend owner, bool spend)
    {
        string id = CultivateMethods.PaintedHills.id;
        if (!owner.TryGetComponent(out CultivationPracticeState state) || Ways.Practising(owner, id) == null) return 0;
        var note = state.brush;
        if (note?.Method != id && (state.OtherBrushes == null || !state.OtherBrushes.TryGetValue(id, out note))) return 0;
        if (note is not { Ready: > 0 }) return 0;
        if (spend) note.Used++;
        return 1;
    }

    /// <summary>不借隐性血脉或别人的妖躯。</summary>
    internal static bool Dragon(ActorExtend owner) => owner.TryGetComponent(out YaoGenome genome) &&
        YaoBloodlines.Jiaolong != null && genome.PrimaryBloodlineId == YaoBloodlines.Jiaolong.Id && genome.PrimaryPurity > 0;

    /// <summary>按本人还能运转的主篇或辅篇查来历。</summary>
    internal static ArtRoot Course(PracticeLine line, Func<Cultiway.Content.Libraries.CultivateMethodAsset> method, ArtOffering pay = null)
    {
        bool Has(ActorExtend owner) => Ways.Practising(owner, method().id) != null;
        return new ArtRoot(line, pay ?? ((owner, _) => Has(owner) ? 1 : 0), Has);
    }
}
