using Cultiway.Core.Skills.Spells;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using System;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.WeaponControl;
using Cultiway.Content.YaoBeasts;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Utils.Extension;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>只标明哪一门修为能够支撑本术。实际费用交给原有资源规则。</summary>
internal enum ArtSource { Spirit, Yao, Mana, Vigor }

/// <summary>一种依托。问价不落账，真正放行才消耗。返回可用份数，零表示不可用。</summary>
/// <param name="owner">实际施术者。</param>
/// <param name="spend">是否已经出手。</param>
internal delegate int ArtOffering(ActorExtend owner, bool spend);

/// <summary>修行来历与依托。学过的术随人保存，能否动用始终重新询问原持有者。</summary>
internal sealed class ArtRoot(PracticeLine line, ArtOffering offering, Func<ActorExtend, bool> insight, ArtSource source = ArtSource.Spirit, bool scroll = false, bool land = false, string share = null, Func<ActorExtend,UnityEngine.Vector2,bool> at = null, bool exact = false, Func<PracticeLine> discipline = null)
{
    /// <summary>无外部编排时如何按供力形成阵位。</summary>
    internal Func<float, int, SpellSwarm> Array;
    /// <summary>物件逐份离手时，每一份须重新验物。没有出手的部分不预扣。</summary>
    internal bool Each;
    /// <summary>已支付后，下一次身体接触是否仍有支点。不得在此处再次收费。</summary>
    internal Func<ActorExtend,bool> Attached;
    /// <summary>按本次施放者的状态取动作幅度。只在受理时读取，此后使用已冻结的数值。</summary>
    internal Func<ActorExtend,float> Sway;
    /// <summary>只有能号召同伴接手的术才报价。先估价，不发令也不占住人手。</summary>
    internal Func<ActorExtend, float> Assistance;
    /// <summary>需要借实物形色的画稿在主线程取一次原件，定格后交给画工。</summary>
    internal Func<ActorExtend,Cultiway.Content.Visuals.PixelFx.InkToken> Prop;
    /// <summary>有卷册的术沿卷内主线和旁支学习，不占去首卷个人依托的候选。</summary>
    internal readonly bool InScroll = scroll;
    /// <summary>牺牲器物的依托只准本人主动选择，训练、跟招与旁人代发均不可用。</summary>
    internal bool Voluntary;
    /// <summary>需要真实疆域的术不可借洞天中的原人坐标取用主图。</summary>
    internal readonly bool NeedsLand = land;
    /// <summary>同一份已缴依托能接出的后招，使用同一个原术身份登记收据。</summary>
    internal readonly string Share = share;
    /// <summary>必须在依托脚下才能交付时，预备和离手分别复核。</summary>
    internal readonly Func<ActorExtend,UnityEngine.Vector2,bool> At = at;
    /// <summary>按已登记的来历筛选新线索。现能出手者优先。</summary>
    internal static List<string> Lessons(ActorExtend actor, HashSet<string> known, PracticeLine line)
    {
        var choices = new List<string>();
        int best = 0;
        foreach (var entry in SpellV4Catalog.Traditions)
        {
            var id = entry.Key;
            var root = entry.Value;
            if (root.InScroll || known.Contains(id) || !root.Knows(actor, line)) continue;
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
    internal bool Rhythm => Line == PracticeLine.Strings;
    private PracticeLine Line => discipline?.Invoke() ?? line;
    /// <summary>有明确修行篇或妖躯来历。一般身法和任何人可用的内视不抢占本门名额。</summary>
    internal bool HasDiscipline => exact || Line != PracticeLine.None || Beast;
    internal bool Matches(PracticeLine current) => current != PracticeLine.None && Line == current;
    /// <summary>供力的体系独立于本人主修。</summary>
    internal readonly ArtSource Source = source;
    internal bool Beast => Source==ArtSource.Yao;
    internal bool Mana => Source==ArtSource.Mana;
    internal bool Martial => Source==ArtSource.Vigor;
    internal bool Meditates => Source is ArtSource.Spirit or ArtSource.Yao;
    internal int Level(ActorExtend p) => Source switch
    {
        ArtSource.Vigor=>p.TryGetComponent(out Knight fighter)?fighter.CurrLevel:-1,
        ArtSource.Mana=>p.TryGetComponent(out Magic mage)?mage.CurrLevel:-1,
        ArtSource.Yao=>p.TryGetComponent(out Yao spirit)?spirit.CurrLevel:-1,
        _=>p.TryGetComponent(out Xian xian)?xian.CurrLevel:-1
    };
    /// <summary>知其理即可学，能否立即用另算。</summary>
    internal bool Knows(ActorExtend owner, PracticeLine current) =>
        Level(owner)>=0 &&
        (!exact && line != PracticeLine.None && current == line || insight(owner));

    /// <summary>控制栏与自动选招共用同一次只读判断。</summary>
    internal bool Ready(Actor actor) => actor != null && actor.TryGetExtend(out var owner) && Take(owner, false) > 0;

    /// <summary>起手至放行间可能换书、换器或受惊。</summary>
    internal int Take(ActorExtend owner, bool spend) =>
        Level(owner)>=0 ? offering(owner, spend) : 0;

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

    /// <summary>以一件真器换出手。佩剑失去耐久，法器退出驾驭并停止自动装备。锁定、本命、借用和已出阵的器物不取。</summary>
    internal static int RelinquishBlade(ActorExtend owner, bool commit)
    {
        if (WeaponControlRules.TryResolveWeapon(owner,out var weapon,out _,out var kind) &&
            kind==WeaponControlCategory.Sword && weapon.isDestroyable())
        {
            if (!commit) return 1;
            weapon.getDamaged(weapon.getDurabilityCurrent());
            owner.Base.setStatsDirty();
            return weapon.isBroken() ? 1 : 0;
        }
        if (!owner.HasComponent<ArtifactLoadoutState>()) return 0;
        var links=owner.E.GetRelations<EquippedArtifactRelation>();
        Entity chosen=default;
        int priority=int.MaxValue;
        for (int i=0;i<links.Length;i++)
        {
            var link=links[i];
            var item=link.artifact;
            if (link.locked || link.priority>priority || !item.IsAvailable() ||
                link.state is not (ArtifactControlState.Operating or ArtifactControlState.Overloaded) ||
                !item.TryGetComponent(out ItemShape shape) || shape.Type!=ItemShapes.Sword ||
                item.HasComponent<ArtifactDeployment>() || item.HasComponent<ArtifactIndependentMotion>() ||
                item.HasComponent<Crafting.DeviceAttachment>() || Skills.ConstructedInventoryInputs.IsBorrowed(item) ||
                item.TryGetComponent(out ArtifactAttunement bond) && bond.life_bound) continue;
            chosen=item;
            priority=link.priority;
        }
        return !chosen.IsNull && (!commit || owner.UnequipArtifact(chosen,true)) ? 1 : 0;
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
    internal static int Ink(ActorExtend owner, bool spend) => Brush(owner,spend,CultivateMethods.PaintedHills.id);

    internal static int Brush(ActorExtend owner,bool spend,string id)
    {
        if (!owner.TryGetComponent(out CultivationPracticeState state) || Ways.Practising(owner, id) == null) return 0;
        var note = state.brush;
        if (note?.Method != id && (state.OtherBrushes == null || !state.OtherBrushes.TryGetValue(id, out note))) return 0;
        if (note is not { Ready: > 0 }) return 0;
        if (spend) note.Used++;
        return 1;
    }

    /// <summary>不借隐性血脉或别人的妖躯。</summary>
    internal static bool Dragon(ActorExtend owner) =>
        YaoBloodlineService.Available(owner,YaoBloodlines.Jiaolong);

    /// <summary>按本人还能运转的主篇或辅篇查来历。</summary>
    internal static ArtRoot Course(PracticeLine line, Func<Cultiway.Content.Libraries.CultivateMethodAsset> method, ArtOffering pay = null)
    {
        bool Has(ActorExtend owner) => Ways.Practising(owner, method().id) != null;
        return new ArtRoot(line, pay ?? ((owner, _) => Has(owner) ? 1 : 0), Has);
    }
}
