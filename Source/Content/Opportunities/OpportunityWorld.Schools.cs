using System;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.ActorAI;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Performance;
using Cultiway.Utils.Extension;
using Newtonsoft.Json;

namespace Cultiway.Content;

internal sealed partial class OpportunityWorld
{
    /// <summary>每门最多一个主修传承和一份待查证词。供养按本门实收计算。</summary>
    internal sealed class School
    {
        /// <summary>宗门正式采纳的书版。</summary>
        public string Book;
        /// <summary>维持者、上次供给月、上次复核月。</summary>
        public long Leader, Last = -1, Checked = -1;
        /// <summary>尚可维持的月份及本门已收的灵气。</summary>
        public int Support, Fund;
        /// <summary>已在当地形成道统。</summary>
        public bool Established;
        /// <summary>本轮供给期内是否已有掌门之外的传人实际入账。</summary>
        public bool HasDisciple;
        /// <summary>已交到本门的最近一份证词。</summary>
        public PracticeEvidence Evidence;
        /// <summary>已经从本门库存中独立划出的悬赏。</summary>
        public Writ Order;
    }

    /// <summary>一个目的地、一份已付报酬、一次结案。换世界不保存出行委托。</summary>
    internal sealed class Writ
    {
        /// <summary>本局编号、宗门、发令人和最后可受理月。</summary>
        public long Number, Sect, Leader, Until;
        /// <summary>已封存的灵气。</summary>
        public int Reward;
        /// <summary>发令依据。</summary>
        public PracticeEvidence Proof;
        /// <summary>仅在本次场景中占用一个出行人选。</summary>
        [JsonIgnore] internal long Traveller;
    }

    /// <summary>本局单调递增的告示号，不把旧行程认作新任务。</summary>
    public long LastWrit;

    /// <summary>只校验存档自足的数据，人物、库存和宗门在各自恢复完毕后再连接。</summary>
    private void ValidateSchools()
    {
        bool ValidProof(PracticeEvidence proof) => proof is { Witness: > 0, Source: > 0, Tile: >= 0 } &&
            proof.Tile < MapBox.width * MapBox.height && proof.Source != proof.Witness && !string.IsNullOrEmpty(proof.Book);
        foreach (var pair in Lineages)
        {
            if (pair.Value.Practice is not { } school) continue;
            if (school.Fund is < 0 or > 12 || school.Support is < 0 or > 6 ||
                school.Evidence != null && !ValidProof(school.Evidence) ||
                school.Order is { } order && (order.Sect != pair.Key || order.Leader != school.Leader ||
                    order.Number <= 0 || order.Number > LastWrit || order.Reward != 2 || !ValidProof(order.Proof) ||
                    order.Until != order.Proof.Month + 6))
                throw new System.IO.InvalidDataException("宗门供养或追查资料无效 " + pair.Key);
        }
    }

    /// <summary>沿用原有宗门兴衰记录，只在发生实际来往后扩展。</summary>
    private School Affairs(Sect sect)
    {
        if (!Lineages.TryGetValue(sect.id, out var line))
            Lineages.Add(sect.id, line = new Lineage { Seed = (int)sect.id });
        return line.Practice ??= new School { Leader = sect.data.LeaderActorID };
    }

    /// <summary>每月只接受一个在驻地练过本门正本的成员供养。每份灵气都有实际出资者。</summary>
    internal void ContributeSchool(ActorExtend member, CultibookAsset book)
    {
        var sect = member.sect;
        var actor = member.Base;
        if (sect == null || sect.isRekt() || sect.GetDoctrineCultibook() != book || book.Clause == null ||
            actor.current_tile == null || ModClass.I.SubWorldManager.IsAway(actor) ||
            sect.GetResidenceTile() is not { } home || DistanceTo(actor, home) > 24 || !Operates(member, book) ||
            sect.GetLeaderActor() is not { } leader || !leader.isAlive() || ModClass.I.SubWorldManager.IsAway(leader)) return;
        long month = FortuneWorld.Current.Month;
        var school = Affairs(sect);
        if (school.Leader != leader.id || school.Book != null && school.Book != book.id)
            CloseSchool(sect, school, false);
        if (member.Base != leader) school.HasDisciple = true;
        if (school.Last >= month || school.Support >= 6 && school.Fund >= 12 ||
            !WakanResourceService.TrySpend(member, 2)) return;
        school.Last = month;
        school.Book = book.id;
        school.Leader = leader.id;
        school.Fund = Math.Min(12, school.Fund + 1);
        school.Support = Math.Min(6, school.Support + 2);
        if (school.Established || school.Support < 4 || !school.HasDisciple) return;
        school.Established = true;
        ActorChronicle.Add(actor, "TraditionRise", book.Name);
    }

    /// <summary>在原宗门月检内核对实物供养、污染及到期追令，不逐人遍历居民。</summary>
    internal void ReviewSchool(Sect sect, School school, long month)
    {
        if (school.Checked >= month) return;
        long elapsed = school.Checked < 0 ? 1 : month - school.Checked;
        school.Checked = month;
        if (school.Leader != sect.data.LeaderActorID || school.Book != null && school.Book != sect.data.DoctrineCultibookId)
            CloseSchool(sect, school, false);
        if (sect.GetLeaderActor() is not { } leader || !leader.isAlive() || sect.GetResidenceTile() is not { } home)
        {
            CloseSchool(sect, school, false);
            return;
        }
        var book = sect.GetDoctrineCultibook();
        bool needsBane = book?.Clause is { } term &&
            (term.Source == PracticeClause.Whole || term.Source == CultivationResources.TileDirtyWakan.id);
        bool barren = needsBane && !During(Epoch.Corruption) && WorldWakanService.GetDirty(home) < 1;
        school.Support = Math.Max(0, school.Support - (int)Math.Min(6, elapsed) * (barren ? 2 : 1));
        if (school.Support == 0) school.HasDisciple = false;
        if (school.Established && school.Support == 0)
        {
            school.Established = false;
            ActorChronicle.Add(leader, "TraditionFade", book?.Name);
        }
        if (school.Order is { } active)
        {
            if (!CurrentOrder(active)) WithdrawOrder(school, leader);
            else AnnounceOrder(active, leader);
        }
        if (school.Evidence is not { } proof) return;
        if (month >= proof.Month + 6) { school.Evidence = null; return; }
        if (school.Order != null || school.Fund < 2 || proof.Source == leader.id ||
            ModClass.I.SubWorldManager.IsAway(leader) || DistanceTo(leader, home) > 24) return;
        school.Evidence = null;
        school.Fund -= 2;
        school.Order = new Writ
        {
            Number = ++LastWrit, Sect = sect.id, Leader = leader.id, Until = proof.Month + 6,
            Proof = proof, Reward = 2
        };
        ActorChronicle.Add(leader, "SeekProof", proof.Name);
        if (CurrentOrder(school.Order)) AnnounceOrder(school.Order, leader);
        else WithdrawOrder(school, leader);
    }

    /// <summary>已查明的当事人须当面送达。当事人离界、证词过期或发令人就是受益者时不立案。</summary>
    internal void Report(ActorExtend witness, ManualStudy study)
    {
        var sect = witness.sect;
        if (study.Evidence is not { } proof || proof.Witness != witness.Base.id || sect == null ||
            sect.isRekt() || sect.GetLeaderActor() is not { } leader || proof.Source == leader.id ||
            !Near(witness.Base, leader) || ModClass.I.SubWorldManager.IsAway(leader)) return;
        if (proof.Source <= 0 || proof.Source == proof.Witness || proof.Tile < 0 ||
            proof.Tile >= World.world.tiles_list.Length || string.IsNullOrEmpty(proof.Book) ||
            FortuneWorld.Current.Month >= proof.Month + 6) { study.Evidence = null; return; }
        var school = Affairs(sect);
        if (school.Order != null || school.Evidence != null) return;
        school.Evidence = proof;
        study.Evidence = null;
        ActorChronicle.Add(leader, "Testify", proof.Name, person: witness.Base);
    }

    /// <summary>撤回尚未兑现的报酬。新掌门重新确认传承，旧主的命令不能继承。</summary>
    private static void WithdrawOrder(School school, Actor leader)
    {
        if (school.Order is not { } order) return;
        school.Order = null;
        school.Fund = Math.Min(12, school.Fund + order.Reward);
        if (leader != null) ActorChronicle.Add(leader, "RevokeCase", order.Proof.Name);
    }

    /// <summary>宗门消失后没有接收方，剩余供奉随之消散。</summary>
    private void CloseSchool(Sect sect, School school, bool disband)
    {
        WithdrawOrder(school, sect.GetLeaderActor());
        school.Support = 0;
        school.Established = false;
        school.Book = null;
        school.HasDisciple = false;
        school.Evidence = null;
        school.Leader = disband ? 0 : sect.data.LeaderActorID;
        if (disband) school.Fund = 0;
    }

    /// <summary>只在本局、有原主、未过期且仍未付赏时出行。目标离界后不读取停放位置。</summary>
    private bool CurrentOrder(Writ order) => ReferenceEquals(Current, this) && order.Reward > 0 &&
        FortuneWorld.Current.Month < order.Until && Lineages.TryGetValue(order.Sect, out var line) &&
        line.Practice?.Order == order && WorldboxGame.I.Sects.get(order.Sect) is { } sect &&
        !sect.isRekt() && sect.data.LeaderActorID == order.Leader &&
        World.world.units.get(order.Leader) is { } leader && leader.isAlive() &&
        World.world.units.get(order.Proof.Source) is { } target && target.isAlive() &&
        !ModClass.I.SubWorldManager.IsAway(target);

    /// <summary>同一人只收到一个原始编号。重新加载后由同一张未结告示恢复择业。</summary>
    private void AnnounceOrder(Writ order, Actor leader)
    {
        if (!CurrentOrder(order) || order.Traveller != 0) return;
        double now = SimulationTime.Now;
        Hear(leader.id, new Lead
        {
            Order = order, Informant = order.Proof.Witness, Known = now, Until = now + 36,
            Tile = order.Proof.Tile, ReturnValue = 96, Enter = (actor, payment) => Follow(order, actor, payment)
        });
    }

    /// <summary>只追到证词所载地点。原行程到场后重新核实身份、距离和实力，悬赏只交付一次。</summary>
    private bool Follow(Writ order, Actor actor, Action accepted)
    {
        if (actor.id != order.Leader || !CurrentOrder(order) || order.Traveller != 0) return false;
        var destination = World.world.tiles_list[order.Proof.Tile];
        bool ValidTrip() => CurrentOrder(order) && actor.data?.id == order.Leader &&
            actor.GetExtend().sect?.id == order.Sect && !ModClass.I.SubWorldManager.IsAway(actor);
        bool Arrived() => actor.current_tile != null && DistanceTo(actor, destination) <= 3;
        if (!ValidTrip()) return false;
        if (Arrived())
        {
            accepted?.Invoke();
            ResolveOrder(order, actor);
            return true;
        }
        order.Traveller = actor.id;
        if (MainWorldActorTasks.Instance.TryJourney(actor, destination, false, result =>
        {
            order.Traveller = 0;
            if (result == ActorTaskResult.Completed && ValidTrip() && Arrived()) ResolveOrder(order, actor);
        }, Arrived, ValidTrip))
        {
            accepted?.Invoke();
            return true;
        }
        order.Traveller = 0;
        return false;
    }

    /// <summary>追查以斩断仍在的暗约和制止继续取夺为目的。无权遥杀、瞬移或制造永久敌意。</summary>
    private void ResolveOrder(Writ order, Actor hunter)
    {
        if (!CurrentOrder(order) || order.Leader != hunter.id) return;
        var school = Lineages[order.Sect].Practice;
        var target = World.world.units.get(order.Proof.Source);
        if (!Near(hunter, target) || !hunter.GetExtend().HasCultisys<Xian>() ||
            hunter.GetExtend().GetPowerLevel() < target.GetExtend().GetPowerLevel())
        {
            WithdrawOrder(school, hunter);
            return;
        }
        if (Sponsors.TryGetValue(target.id, out var tie) && tie.Book == order.Proof.Book &&
            tie.Pupil == order.Proof.Witness) EndLink(target.id);
        school.Order = null;
        var paid = CultivationSettlementService.GainWakan(hunter.GetExtend(), order.Reward);
        order.Reward = 0;
        ActorChronicle.Add(hunter, "CloseCase", order.Proof.Name, rank: (int)paid, person: target);
    }

    /// <summary>共同传承只增加已有遗府协商的意愿，仍须双方实际抵达、满足互利与非敌对条件。</summary>
    internal bool Accord(ActorExtend first, ActorExtend second, string book)
    {
        if (first.sect == null || second.sect == null || first.sect == second.sect ||
            !Lineages.TryGetValue(first.sect.id, out var a) || !Lineages.TryGetValue(second.sect.id, out var b) ||
            a.Practice is not { Established: true } one || b.Practice is not { Established: true } two) return false;
        return one.Book == book && two.Book == book ||
            one.Order != null && two.Order != null && one.Order.Proof.Source == two.Order.Proof.Source;
    }

    /// <summary>本门实收、查明的差额和环境共同影响择书。不会替人直接换功法。</summary>
    internal float SchoolWeight(ActorExtend member, CultibookAsset book)
    {
        if (book?.Clause is not { } term || ModClass.I.SubWorldManager.IsAway(member.Base)) return 0;
        float weight = 0;
        if (member.sect != null && Lineages.TryGetValue(member.sect.id, out var line) &&
            line.Practice is { } school)
        {
            if (school.Book == book.id) weight += school.Established ? 8 : -2;
            if (school.Order?.Proof.Book == book.id || school.Evidence?.Book == book.id) weight -= 12;
        }
        if (term.Source == PracticeClause.Whole || term.Source == CultivationResources.TileDirtyWakan.id)
            weight += During(Epoch.Corruption) ? 5 : WorldWakanService.GetDirty(member.Base.current_tile) < 1 ? -6 : 0;
        if (member.TryGetComponent(out ActorCultibookState state) && state.Notes?.Find(book.id)?.Exposed == true)
            weight -= 24;
        return weight;
    }
}
