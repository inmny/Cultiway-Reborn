using System;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using static Cultiway.Content.WayLoad.Seat;

namespace Cultiway.Content;

internal static partial class Ways
{
    /// <summary>给每一条路登记会占用的部位，同一处才会相争。</summary>
    private static WayLoad.Seat Seats(BaseCultisysAsset path) =>
        path == Cultisyses.Xian ? Veins | WayLoad.Seat.Core | Soul :
        path == Cultisyses.Magic ? Mind | Soul :
        path == Cultisyses.Knight ? Veins | Flesh :
        path == Cultisyses.Yao ? Flesh | WayLoad.Seat.Core : 0;

    /// <summary>只有已有第二条路，或者确实挂上另一篇，才有同修负担。</summary>
    internal static bool Mixed(ActorExtend owner)
    {
        return owner.TryGetComponent(out ActorCultibookState state) && state.Notes?.Aids?.Length > 0 ||
               SeveralPaths(owner);
    }

    /// <summary>只计本人已入门的体系，不把当前可拜访的门派当成已经开修。</summary>
    private static bool SeveralPaths(ActorExtend owner)
    {
        int count = 0;
        var paths = ProgressionService.RegisteredCultisyses;
        for (int i = 0; i < paths.Count; i++)
            if (paths[i].IsOwnedBy(owner) && ++count > 1)
                return true;
        return false;
    }

    /// <summary>只计算已行功的路。先天可学但从未操练的体系不凭空挤占经脉。</summary>
    internal static WayLoad Burden(ActorExtend owner, WayLedger book)
    {
        int strongest = 0;
        ulong sum = 0;
        foreach (var pair in heights)
        {
            int rank = pair.Key.GetCurrentLevel(owner);
            if (rank < 0 || rank == 0 && book.Find(pair.Key.id)?.Months is not > 0) continue;
            int depth = Math.Min(6, 6 * rank / pair.Value);
            sum += WayLoad.Demand(Seats(pair.Key), 4 + depth);
            strongest = Math.Max(strongest, depth);
        }

        if (owner.TryGetComponent(out ActorCultibookState state) && state.Notes?.Aids?.Length > 0 &&
            state.MainCultibook?.Pattern != null && owner.HasCultisys<Xian>())
        {
            var flow = new ManualFlow(owner, state.MainCultibook, state);
            sum += WayLoad.Demand(Mind | Veins, Math.Clamp(4 * flow.Load / flow.Capacity, 1, 8));
        }

        var actor = owner.Base;
        int health = (int)(4L * actor.getHealth() / Math.Max(1, actor.getMaxHealth()));
        int limit = 6 + health + strongest + Math.Clamp((int)actor.stats[strings.S.intelligence] / 25, 0, 3);
        return new WayLoad(sum, Math.Max(4, limit - book.Scars));
    }

    /// <summary>一段训练只花原有日程。分时换稳，强运换快，伤势损害后续效率。</summary>
    internal static float Rate(ActorExtend owner, BaseCultisysAsset path)
    {
        var book = Read(owner);
        if (book == null) return 1;
        float pace = book.Pace switch
        {
            WayPace.Force => 1.08f,
            WayPace.Alternate => .93f,
            WayPace.Rest when Primary(owner) != path => .5f,
            _ => 1
        };
        return Math.Max(.36f, pace * (1 - book.Stress * .003f - book.Scars * .09f));
    }

    /// <summary>自主分时者完成一月后交还日程。单体系的旁篇由行功本身轮换，接管时保留玩家指令。</summary>
    internal static bool Rotate(ActorExtend owner)
    {
        if (Read(owner)?.Pace != WayPace.Alternate || ControllableUnit.isControllingUnit(owner.Base)) return false;
        return SeveralPaths(owner);
    }

    /// <summary>只在已经有合格工位的候选之间比较，不会挤掉救援、饥饿与已承诺的差事。</summary>
    internal static bool Waiting(ActorExtend owner, BaseCultisysAsset path) =>
        Read(owner) is { Pace: WayPace.Alternate, Last: not null } book && book.Last != path.id;

    /// <summary>沿用人物原本的候工日程。临近寿尽时保住能冲关的主路。</summary>
    internal static int Preference(ActorExtend owner, BaseCultisysAsset path)
    {
        var book = Read(owner);
        if (book == null) return 0;
        bool late = !owner.Base.hasTrait(ActorTraits.Immortal.id) &&
                    owner.Base.stats[strings.S.lifespan] - owner.Base.getAge() is > 0 and < 5;
        return WayLoad.Bias(book.Pace, Primary(owner) == path, book.Last == path.id, book.Stress, late);
    }

    /// <summary>主动调息不免费消除旧伤。真正再练才减轻。</summary>
    internal static bool SetPace(ActorExtend owner, WayPace pace)
    {
        if (owner == null || !Enum.IsDefined(typeof(WayPace), pace) || Read(owner) == null && !Mixed(owner))
            return false;
        var book = Write(owner);
        book.Retreat = false;
        book.Pace = pace;
        return true;
    }

    /// <summary>记下本人的有效投入，不从这里授予修为、补灵或再结算功法。</summary>
    private static WayStudy Credit(WayLedger book, string id, float months)
    {
        var study = book.Find(id);
        if (study == null)
        {
            if (book.Studies.Count >= StudyLimit) return null;
            study = new WayStudy { Id = id };
            book.Studies.Add(study);
        }

        study.Months = Math.Min(TimeLimit, study.Months + months);
        return study;
    }

    /// <summary>仅从已结算的操练进入。切路过快争用经脉，整段修习后方能看出效果。</summary>
    internal static void Practised(ActorExtend owner, BaseCultisysAsset path, float months,
        CultivateMethodAsset method = null, CultibookAsset volume = null)
    {
        if (owner?.Base == null || !float.IsFinite(months) || months <= 0 || !path.IsOwnedBy(owner)) return;
        var book = Read(owner);
        if (book == null && !Mixed(owner)) return;
        book ??= Write(owner);
        if (Credit(book, path.id, months) == null) return;
        if (path == Cultisyses.Xian) ReadPage(owner, book, months, method, volume);
        // 半个月才算换过一门。细碎的战斗心得和每帧的闭关按同样份量相加。
        if (book.Pursuing != path.id)
        {
            book.Pursuing = path.id;
            book.Interval = 0;
        }

        book.Interval += months;
        if (book.Interval < .5f) return;
        float spent = (float)Math.Floor(Math.Min(TimeLimit, book.Interval) * 2) * .5f;
        book.Interval %= .5f;
        bool changed = book.Last != null && book.Last != path.id;
        var previous = book.Last;
        book.Last = path.id;
        var burden = Burden(owner, book);
        float force = burden.Friction(book.Pace, changed);
        // 一次转路只产生一次冲击。长段闭关的余下时间按继续此路结算。
        float delta = force * .5f + burden.Friction(book.Pace, false) * (spent - .5f);
        if (changed && book.Pace == WayPace.Natural && book.Stress < 62 && force > 0) delta += 2;
        book.Stress = Math.Clamp(book.Stress + delta, 0, 100);
        if (book.Stress >= 85)
        {
            Wound(owner, book, path);
            return;
        }

        if (book.Scars > 0 && book.Stress < 22 && book.Pace != WayPace.Force)
        {
            book.Mending += spent;
            while (book.Mending >= 6 && book.Scars > 0)
            {
                book.Scars--;
                if (book.Retreat && book.Scars == 0)
                {
                    book.Retreat = false;
                    book.Pace = WayPace.Natural;
                }

                book.Mending = book.Scars == 0 ? 0 : book.Mending - 6;
                ResultArt.Show(WaySign.Recover, owner.Base);
                ActorChronicle.Add(owner.Base, "WayHeal", path.GetName());
            }
        }

        if (changed && book.Stress < 62) Verify(owner, book, previous, path.id);
    }

    /// <summary>走火留下可养的道伤，中断强运并让当前一系散去部分积蓄。切换主路不能抹掉它。</summary>
    internal static void Wound(ActorExtend owner, WayLedger book, BaseCultisysAsset path)
    {
        book.Scars = Math.Min(4, book.Scars + 1);
        book.Fractures = Math.Min(100000, book.Fractures + 1);
        book.Pace = WayPace.Rest;
        book.Retreat = true;
        book.Stress = 55;
        book.Mending = 0;
        var reservoir = Reservoir(path);
        if (reservoir != null && reservoir.IsAvailable(owner))
        {
            double amount = reservoir.ReadAmount(owner);
            if (amount > 0) reservoir.SpendAmount(owner, Math.Min(amount, Math.Ceiling(amount * .2)));
        }

        ResultArt.Show(WaySign.Fracture, owner.Base);
        ActorChronicle.Add(owner.Base, "WayFracture", path.GetName(), rank: book.Scars);
        owner.MarkCultiwayStatsDirty();
    }

    /// <summary>本人能动用的唯一对应资源，和施法登记共用。</summary>
    internal static Core.Skills.SkillCastResourceAsset Reservoir(BaseCultisysAsset path) =>
        path == Cultisyses.Xian ? SkillCastResources.Wakan :
        path == Cultisyses.Magic ? SkillCastResources.Mana :
        path == Cultisyses.Knight ? SkillCastResources.Vigor :
        path == Cultisyses.Yao ? SkillCastResources.YaoPower : null;

    /// <summary>只记录真实交替的两路，优先留住长期修成的联系。</summary>
    private static void Verify(ActorExtend owner, WayLedger book, string from, string to)
    {
        if (from == to || book.Find(from)?.Evidence is not >= .5f || book.Find(to)?.Evidence is not >= .5f) return;
        var bond = book.Tie(from, to);
        if (bond == null)
        {
            if (book.Links.Count >= 24) return;
            bond = new WayBond { First = from, Second = to };
            book.Links.Add(bond);
        }

        // 已练过的时间约束交替积累，不能只修其中一侧刷出合流。
        float paired = Math.Min(book.Find(from).Evidence, book.Find(to).Evidence);
        if (paired < (bond.Turns + 1) * .5f) return;
        int before = bond.Depth;
        bond.Turns = Math.Min(100000, bond.Turns + 1);
        if (bond.Faults > 0) bond.Faults--;
        Announce(owner, bond, before);
    }
}