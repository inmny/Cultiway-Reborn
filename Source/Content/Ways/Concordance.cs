using System;
using Cultiway.Content.Artifacts;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;

namespace Cultiway.Content;

/// <summary>可借的本领按作用登记，不逐对列职业组合。</summary>
internal enum WayGift : byte
{
    /// <summary>聚势贯穿。</summary>
    Edge,

    /// <summary>合拍分发。</summary>
    Chorus,

    /// <summary>锁定一片地势。</summary>
    Reach,

    /// <summary>偏转余力护身。</summary>
    Guard,

    /// <summary>回流疗伤。</summary>
    Mend,

    /// <summary>以身喂招，击中时收回血气。</summary>
    Blood,

    /// <summary>辨清空隙，缩短蓄势。</summary>
    Insight
}

/// <summary>一个实修来源的投影，只在当前查询中持有资产。</summary>
internal readonly struct WaySource(BaseCultisysAsset path, CultibookAsset volume, PracticeLine line)
{
    /// <summary>支付者必须拥有的体系。</summary>
    internal readonly BaseCultisysAsset Path = path;

    /// <summary>需要原书时重新核实本人启用的版本。</summary>
    internal readonly CultibookAsset Volume = volume;

    /// <summary>道印与实修动作的来源。</summary>
    internal readonly PracticeLine Line = line;

    /// <summary>展示、交流所用的版本编号。</summary>
    internal string Id => Volume?.id ?? Path?.id;

    /// <summary>当前版本和境界共同决定能借来什么。</summary>
    internal WayGift Gift => Line switch
    {
        PracticeLine.Blood or PracticeLine.Hunger or PracticeLine.Cellar => WayGift.Blood,
        PracticeLine.Strings or PracticeLine.Echo or PracticeLine.StringsOfFate or PracticeLine.Nest
            or PracticeLine.Beast => WayGift.Chorus,
        PracticeLine.Fate or PracticeLine.Dream or PracticeLine.Oracle or PracticeLine.Dipper or PracticeLine.Footpath
            or PracticeLine.Balance => WayGift.Insight,
        PracticeLine.Stones or PracticeLine.Pattern or PracticeLine.Landscape or PracticeLine.Compass
            or PracticeLine.Grove => WayGift.Reach,
        PracticeLine.Elixir or PracticeLine.Healing or PracticeLine.Kitchen or PracticeLine.Distilling => WayGift.Mend,
        PracticeLine.Loom or PracticeLine.Ossuary or PracticeLine.Printing or PracticeLine.Papermaking
            or PracticeLine.Battle => WayGift.Guard,
        PracticeLine.Sword or PracticeLine.Forging or PracticeLine.Script or PracticeLine.Smelting => WayGift.Edge,
        _ => Path == Cultisyses.Magic ? WayGift.Reach :
            Path == Cultisyses.Knight ? WayGift.Guard :
            Path == Cultisyses.Yao ? WayGift.Blood : WayGift.Edge
    };

    /// <summary>一次查询不认无效版本。道印来自真实读到的条款。</summary>
    internal static WaySource Resolve(ActorExtend owner, string id)
    {
        var path = ProgressionService.GetRegistered(id);
        if (path != null)
        {
            if (!path.IsOwnedBy(owner)) return default;
            if (path == Cultisyses.Yao && !owner.HasComponent<YaoBody>()) return default;
            return new WaySource(path, null,
                path == Cultisyses.Xian && owner.GetMainCultibook() != null
                    ? ImmortalPractice.Select(owner)
                    : PracticeLine.None);
        }

        var volume = Libraries.Manager.CultibookLibrary.get(id);
        if (!Ways.Enabled(owner, volume)) return default;
        var method = volume.GetCultivateMethod();
        if (method == null) return default;
        var state = owner.GetComponent<ActorCultibookState>();
        var page = state.Notes?.Find(id);
        var line = method.Course?.Line ?? PracticeLine.None;
        if (volume.Clause is { } term && (page?.Depth(volume.Pattern, owner.GetMaster(volume)) ?? 1) >= term.Chapter)
        {
            var actual = ImmortalPractice.FromClause(term);
            if (actual != PracticeLine.None) line = actual;
            if (line == PracticeLine.None && term.Pledge is PledgeRight.Teach or PledgeRight.Capture)
                line = PracticeLine.Echo;
        }

        return new WaySource(Cultisyses.Xian, volume, line);
    }

    /// <summary>供力当天还要能动用依托。缺弦、受惊、器物转手和失去兽契均可让相关招式停摆。</summary>
    internal bool Supported(ActorExtend owner)
    {
        if (Path == null) return false;
        if (Path == Cultisyses.Yao && owner.GetCultisys<Yao>().BodyStability < 25) return false;
        if (Line == PracticeLine.Strings)
            return PracticeResponse.Current(owner, out var voice) && voice.Recovery <= 0 && voice.Reserve >= 1;
        if (Line == PracticeLine.Beast)
            return YaoBeasts.SpiritBond.Other(owner.Base) is { } pet &&
                   FormationSpace.Together(owner.Base, pet, out _, out var a, out var b) && (a - b).sqrMagnitude <= 36;
        if (Line == PracticeLine.Echo) return Pledges.Occupied(owner) > 0;
        if (Volume?.GetCultivateMethod()?.Course is ArtCourse art)
            return ArtCourse.Read(owner, art.Key) is { Days: >= 9 };
        return true;
    }

    /// <summary>组合所用的一半题名。</summary>
    internal string Title => Volume?.Name ?? Path?.GetName();
}

/// <summary>从实际所用的主路和可动用的旁路取一对。同一招只认一对。</summary>
internal readonly struct WayMatch(WayBond bond, WaySource lead, WaySource aid)
{
    /// <summary>印证记录、出手者的本领与调用的本领。</summary>
    internal readonly WayBond Bond = bond;

    /// <summary>当前发起与实际供养的两个来源。</summary>
    internal readonly WaySource Lead = lead, Aid = aid;

    /// <summary>双方使用的真实资源，可落在同一份真元上。</summary>
    internal SkillCastResourceAsset Second => Ways.Reservoir(Aid.Path);
}

internal static partial class Ways
{
    /// <summary>按有效合流程度、实绩、稳定登记顺序择优。先匹配本次施法或工课所用的一边。</summary>
    internal static WayMatch Match(ActorExtend owner, BaseCultisysAsset origin, string method = null, bool live = true)
    {
        if (Read(owner) is not { Links.Count: > 0 } book || origin == null || live &&
            (book.Stress >= 62 || book.Pace == WayPace.Rest || book.Scars > 0)) return default;
        WayMatch best = default;
        int score = 0;
        foreach (var bond in book.Links)
        {
            if (bond.Depth < (live ? 2 : 1)) continue;
            var a = WaySource.Resolve(owner, bond.First);
            var b = WaySource.Resolve(owner, bond.Second);
            if (a.Path == null || b.Path == null) continue;
            if (a.Path != origin || a.Path == b.Path &&
                (method != null ? b.Volume?.CultivateMethodId == method : b.Volume == owner.GetMainCultibook()))
                (a, b) = (b, a);
            if (a.Path != origin || method != null &&
                (a.Volume?.CultivateMethodId ?? owner.GetMainCultibook()?.CultivateMethodId) != method ||
                live && (!a.Supported(owner) || !b.Supported(owner))) continue;
            int rank = bond.Depth * 100 + Math.Min(40, bond.Worked) + (b.Volume == null ? 0 : 5);
            if (rank <= score) continue;
            score = rank;
            best = new WayMatch(bond, a, b);
        }

        return best;
    }

    /// <summary>按两路的具体本领组合题名，不为每一对再注册一种职业。</summary>
    internal static string Name(WaySource first, WaySource second)
    {
        string start = first.Gift switch
        {
            WayGift.Edge => "长锋", WayGift.Reach => "周天", WayGift.Chorus => "鸣弦", WayGift.Mend => "青囊",
            WayGift.Guard => "玄甲", WayGift.Insight => "观微", _ => "赤河"
        };
        return start + (second.Gift switch
        {
            WayGift.Edge => "开岳", WayGift.Reach => "列宿", WayGift.Chorus => "叠浪", WayGift.Mend => "回春",
            WayGift.Guard => "明镜", WayGift.Insight => "先机", _ => "归血"
        });
    }

    /// <summary>只在真正跨过一层时入传。</summary>
    private static void Announce(ActorExtend owner, WayBond bond, int before)
    {
        if (bond.Depth >= 3 && bond.Written == null && bond.Worked - bond.AtReading >= 3) Read(owner).CanWrite = true;
        if (bond.Depth <= before || bond.Depth < 2) return;
        var a = WaySource.Resolve(owner, bond.First);
        var b = WaySource.Resolve(owner, bond.Second);
        if (a.Path == null || b.Path == null) return;
        ResultArt.Show(bond.Depth == 2 ? WaySign.Blend : WaySign.Joined, owner.Base);
        ActorChronicle.Add(owner.Base, bond.Depth == 2 ? "WayAssist" : bond.Depth == 3 ? "WayBlend" : "WayOne",
            Name(a, b));
    }

    /// <summary>确有回报才推进。连失三次退回分练，需要重新印证。</summary>
    internal static void Answer(ActorExtend owner, WayBond bond, bool worked, string use)
    {
        int before = bond.Depth;
        bond.LastUse = use;
        if (worked)
        {
            bond.Worked = Math.Min(100000, bond.Worked + 1);
            bond.Faults = 0;
            Announce(owner, bond, before);
        }
        else
        {
            bond.Missed = Math.Min(100000, bond.Missed + 1);
            bond.Faults = Math.Min(3, bond.Faults + 1);
            if (bond.Faults >= 3 && before > 1)
            {
                ActorChronicle.Add(owner.Base, "WayUnravel", use);
                ResultArt.Show(WaySign.Fracture, owner.Base);
            }

            var book = Read(owner);
            book.Stress = Math.Min(100, book.Stress + 7);
            if (book.Stress >= 85) Wound(owner, book, Primary(owner));
        }
    }

    /// <summary>临时护劲只占本人血量的一部分。冲关与平时行功共用同一个上限。</summary>
    private static float GuardLimit(ActorExtend owner) => Math.Min(90, owner.Base.getMaxHealth() * .3f);

    /// <summary>不同门类只共享余力。伤势确实存在才回生；未用护劲保存在本人身上，不能叠到超过当前上限。</summary>
    internal static bool ReturnForce(ActorExtend owner, WayGift gift, float amount)
    {
        if (!(amount > 0)) return false;
        if (gift is WayGift.Mend or WayGift.Blood) return SpellOperations.Heal(owner.Base, amount) > 0;
        if (gift != WayGift.Guard || Read(owner) is not { } book) return false;
        float gain = Math.Min(GuardLimit(owner), book.Ward + amount);
        if (gain <= book.Ward) return false;
        book.Ward = gain;
        return true;
    }

    /// <summary>已交付的护劲每点只能实际抵挡一点，后续护盾只处理余伤。</summary>
    internal static void Shield(ActorExtend owner, CoreFormationEffectEvent evt)
    {
        if (evt.Damage <= 0 || evt.IsReaction || Read(owner) is not { Ward: > 0 } book) return;
        float paid = Math.Min(evt.Damage, book.Ward);
        book.Ward -= paid;
        evt.Damage -= paid;
    }

    /// <summary>百艺只在完工或回访真正有结果后尝试配合。仅见到工序、候火或准备中都不计。</summary>
    internal static void Work(ActorExtend owner, string method, bool success) =>
        Settle(owner, Match(owner, Cultisyses.Xian, method), method, success, false);

    /// <summary>本人已经付过主路的出手费用。多段武技、格挡与离手物按原招第一次实触才可能借力收势。</summary>
    internal static void FollowThrough(ActorExtend owner, BaseCultisysAsset path, string action)
    {
        var pair = Match(owner, path);
        if (pair.Bond != null && Settle(owner, pair, action, true, true))
            ResultArt.Show(WaySign.Blend, owner.Base);
    }

    /// <summary>已经落到实处的回报才付第二笔。收势时可将余力护身，收工时可慢慢消解积郁。</summary>
    private static bool Settle(ActorExtend owner, WayMatch match, string use, bool success, bool defend)
    {
        if (match.Bond == null || match.Second == null || !match.Second.IsAvailable(owner)) return false;
        var gift = match.Aid.Gift;
        bool heal = gift is WayGift.Blood or WayGift.Mend;
        bool guard = !heal && (gift == WayGift.Guard || defend);
        var ledger = Read(owner);
        if (success && (heal ? owner.Base.getHealth() >= owner.Base.getMaxHealth() :
                guard ? ledger.Ward >= GuardLimit(owner) : ledger.Stress <= 0)) return false;
        using var payment =
            SkillCastPayment.TryBegin(owner, new[] { match.Second }, SkillCastResourceRequirementMode.Single, 2);
        if (payment == null || !payment.HasSpend) return false;
        if (success)
        {
            if (guard || heal)
            {
                if (!ReturnForce(owner, guard ? WayGift.Guard : gift, 3 + match.Bond.Depth)) return false;
            }
            else ledger.Stress = Math.Max(0, ledger.Stress - 2 * match.Bond.Depth);
        }

        payment.Commit();
        Release(owner, match);
        Answer(owner, match.Bond, success, use);
        return true;
    }
}