using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Sects;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.ControlledTasks;
using Cultiway.Core.Coordination;
using Cultiway.Core.Interaction;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Persistence;
using Cultiway.Core.SubWorlds;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using static Cultiway.Content.Knowledge.Scholarship;
using Host = Cultiway.Core.Coordination.CoordinatedActivityService;

namespace Cultiway.Content.Interaction;

/// <summary>只在实际邀约后分配。交接保存稳定编号和轮次，不保存角色对象、实体、生成的译文。</summary>
[PersonRecord("Conversation")]
internal struct Contact : IComponent
{
    /// <summary>最近往来与重试时间。跨界时换算到本地时钟。</summary>
    public long Last, Partner, Space;
    public double After;
    /// <summary>未完约定只由发起者持有。最后一句结算后立即清掉。</summary>
    public string Topic;
    public Intent Purpose;
    public int Turns;
    /// <summary>最近一次有出处的认识与待验证思路。</summary>
    public string Heard, Idea, Plan;
    public Motive Approach;
    public long Source, InspiredBy;
    /// <summary>记下这次往来。同一套休息时间用于现场和家庭月结。</summary>
    internal void Meet(long other, double now)
    {
        Last = other;
        Partner = 0;
        Turns = 0;
        After = now + 35;
    }
    internal static Contact Read(Actor actor) =>
        actor.TryGetExtend(out var person) && person.E.TryGetComponent(out Contact note) ? note : default;
}

/// <summary>候选的内容只在本轮使用。正式答复与交付都要重新取得原知识。</summary>
internal static class Meetings
{
    internal const string Initiator = "host", Guest = "guest";
    private const string Group = "conversation";
    internal static readonly List<Discussion> Live = new();

    /// <summary>按发起人划分临时群组。成员资格由该次邀约确认。</summary>
    private sealed class Pair : ICoordinationGroupProvider
    {
        public string Id => Group;
        public Actor ResolveLeader(in CoordinationGroupKey key) => World.world.units.get(key.OwnerId);
        public bool IsValid(in CoordinationGroupKey key) => ResolveLeader(key)?.isAlive() == true;
        public bool Contains(in CoordinationGroupKey key, Actor actor) => actor?.data != null && actor.isAlive();
        public void CollectMembers(in CoordinationGroupKey key, IList<Actor> output)
        {
            var leader = ResolveLeader(key);
            if (leader == null) return;
            output.Add(leader);
            var peer = World.world.units.get(Contact.Read(leader).Partner);
            if (peer != null) output.Add(peer);
        }
    }

    /// <summary>发出邀请和接纳均走原有协调工作。不能占用其他工作中的参与者。</summary>
    internal static void Configure(CoordinatedActivityDefinitionAsset definition)
    {
        Host.RegisterGroupProvider(new Pair());
        definition.Priority = 140;
        definition.MinimumReadyCount = 2;
        definition.HeartbeatSeconds = .15f;
        definition.RecruitmentTimeoutSeconds = 22;
        definition.AssemblyTimeoutSeconds = 25;
        definition.RunningTimeoutSeconds = 45;
        definition.RunningReadinessPolicy = CoordinationRunningReadinessPolicy.Fail;
        definition.Roles = new[] { Initiator, Guest }.Select(id => new CoordinationRoleDefinition
        {
            Id = id, MinimumCount = 1, MaximumCount = 1, MinimumReadyCount = 1,
            ParticipationMode = CoordinationParticipationMode.Voluntary,
            ParticipantLifetime = CoordinationParticipantLifetime.ActivityBound,
            ExecutionTaskIds = id == Initiator ? [ActorTasks.CoordinatedActivity.id, ActorTasks.TeachApprentice.id]
                : [ActorTasks.CoordinatedActivity.id]
        }).ToArray();
        Host.RegisterDefinition(definition);
        Host.Idle += (host, person) =>
        {
            // 洞天建设本就参加换工。主图停转或其他有访客的世界由当地时钟接手。
            if (host.Space.Settlement != null && !ModClass.I.Game.IsPaused() && !host.Invited(person.id)) return;
            if (Available(host, person))
                Choose(host, person, new Core.ActorAI.WorkChoice(person.id, (int)host.CurrentTime));
        };
        Cultiway.Patch.PatchMapBox.RegisterActionOnClearWorld(Live.Clear);
        SubWorldManager.PersonalClockShifted += (person, delta) =>
        {
            if (!person.E.TryGetComponent(out Contact note)) return;
            note.After += delta;
            note.Partner = 0;
            person.E.AddComponent(note);
        };
    }

    /// <summary>在当前空间有行动权才可参加。战斗、玩家操控、生产和在途任务优先。</summary>
    internal static bool Available(Host host, Actor actor)
    {
        if (!host.Present(actor) || !actor.isSapient() || actor.isBaby() || actor.isStarving() ||
            ControllableUnit.isControllingUnit(actor) || ControlledTaskOrderService.TryGetActiveOrderId(actor.id, out _) ||
            Crafting.CraftSessionService.HasActiveCraft(actor)) return false;
        if (host.Space != null) return host.LocalFree(actor);
        return actor.current_tile != null && !actor.has_attack_target && actor.ai.task?.in_combat != true &&
            !actor.under_forces && !Core.ActorAI.MainWorldActorTasks.Instance.Owns(actor) &&
            !Autonomy.PopulationRegister.Visiting(actor) && !Autonomy.SupplyOrders.Assigned(actor.id) &&
            actor.city?.isInDanger() != true;
    }

    /// <summary>只在自然换工时提出。普通居民错开机会，已经约定的事优先重查。</summary>
    internal static int Interest(Host host, Actor actor)
    {
        if (host.Occupied(actor.id) || host.Invited(actor.id)) return 0;
        var note = Contact.Read(actor);
        if (note.Partner != 0) return 90;
        if (note.After > host.CurrentTime) return 0;
        var owner = actor.GetExtend();
        if (owner.HasCultisys<Xian>())
        {
            if (Inquiry.Pending(actor, out _) != Motive.None) return 76;
            if (owner.HasMaster() || owner.E.GetIncomingLinks<MasterApprenticeRelation>().Count != 0) return 64;
            if (actor.hasTrait(ActorTraits.OpenSource)) return 55;
            if (owner.sect != null) return 48;
        }
        return (actor.id + (long)(host.CurrentTime / 5)) % 13 == 0 ? 22 : 0;
    }

    /// <summary>只有胜出的邀请才占席。两种空间共用同一轮工作比较。</summary>
    internal static bool Choose(Host host, Actor actor, Core.ActorAI.WorkChoice choice)
    {
        if (choice.Tier != Core.ActorAI.WorkTier.Routine || host.Occupied(actor.id)) return false;
        bool invited = host.HasVoluntaryJobHere(actor);
        int weight = invited ? 68 : Interest(host, actor);
        if (weight <= 0) return false;
        const string key = "conversation";
        choice.Offer(key, weight);
        if (choice.Selected != key) return false;
        if (host.Space?.Settlement != null && !invited && actor.GetExtend().sect is { } sect &&
            SectAffairExecutionPolicy.CanExecute(actor, SectAffairs.LectureCultibook) &&
            SectLectureService.Select(actor, sect, false, out var lesson, out var audience) && audience.Count >= 2 &&
            host.TryStartHere(CoordinationActivities.SectLecture,
                new CoordinationGroupKey(SectCoordinationGroupProvider.ProviderId, sect.id),
                new SectLectureSession(sect, actor, lesson, audience, host.Tile(actor)),
                [new CoordinationInitialParticipant(actor, SectLectureSession.LecturerRoleId)], out _)) return true;
        string job = null;
        return invited ? host.TryAcceptVoluntaryJobHere(actor, ref job) : Start(host, actor);
    }

    private static IEnumerable<Actor> Neighbours(Host host, Actor actor)
    {
        var owner = actor.GetExtend();
        yield return owner.GetMaster();
        if (owner.HasCultisys<Xian>())
            foreach (var pupil in owner.GetApprentices().Take(5)) yield return pupil.Base;
        if (host.Space != null)
        {
            foreach (var guest in ModClass.I.SubWorldManager.GetVisitors(host.Space).Take(16)) yield return guest.Actor;
        }
        else if (actor.city is { } city)
        {
            var units = city.units;
            int count = units.Count;
            for (int i = 0; i < Math.Min(count, 16); ++i)
                yield return units[(int)((actor.id + (long)host.CurrentTime + i) % count)];
        }
    }

    /// <summary>只抽取有限条已学知识。实物必须先经过正式研习才能口授。</summary>
    internal static IEnumerable<Chapter> Lessons(ActorExtend owner)
    {
        if (!owner.HasCultisys<Xian>()) yield break;
        if (owner.GetMainCultibook() is { } main && owner.GetMainCultibookMastery() > 0)
            yield return MethodPage(main, owner.GetMainCultibookMastery());
        foreach (var page in SourcesIncludingObjects(owner, false)) yield return page;
    }

    private static Chapter Extra(ActorExtend from, ActorExtend to, Chapter[] list) =>
        list.FirstOrDefault(p => Shareable(from, to, p) && !Knows(to, p));

    /// <summary>主线程拍下有限的见闻、利益和距离。没有联系也没有相遇的人不可全图寻访。</summary>
    internal static bool Start(Host host, Actor actor, bool teachOnly = false)
    {
        if (!Available(host, actor) || host.Occupied(actor.id) || host.Invited(actor.id)) return false;
        var note = Contact.Read(actor);
        bool resume = note.Partner > 0 && note.Space == host.SpaceId;
        if (!resume && note.After > host.CurrentTime) return false;
        var self = actor.GetExtend();
        bool urgent = Inquiry.Pending(actor, out _) != Motive.None;
        var own = Lessons(self).Take(16).ToArray();
        var scores = new List<Opportunity>();
        var choices = new List<(Actor Peer, Chapter Page)>();
        var people = resume ? new[] { World.world.units.get(note.Partner) } : Neighbours(host, actor);
        foreach (var peer in people.Where(p => p != null && p != actor).Distinct().Take(16))
        {
            if (!Available(host, peer) || host.Space == null && !actor.current_tile.isSameIsland(peer.current_tile) || host.Occupied(peer.id) || host.Invited(peer.id) || actor.areFoes(peer)) continue;
            var other = peer.GetExtend();
            var prior = Contact.Read(peer);
            if (prior.Partner != 0 || !resume && prior.After > host.CurrentTime) continue;
            bool pupil = other.GetMaster() == actor;
            bool master = self.GetMaster() == peer;
            bool fellow = self.sect != null && self.sect == other.sect;
            if (teachOnly && !pupil) continue;
            if ((master || pupil) && (pupil ? self : other).E.TryGetComponent(out MasterApprenticeState state) &&
                state.TeachWillingness < 30 && (actor.id + peer.id + (long)host.CurrentTime) % 100 >= state.TeachWillingness) continue;
            int distance = (int)(host.Foot(peer) - host.Foot(actor)).magnitude;
            if (distance > (pupil || master || fellow ? 40 : 10)) continue;
            var theirs = own.Length > 0 || self.HasCultisys<Xian>() ? Lessons(other).Take(16).ToArray() : [];
            var give = pupil ? Extra(self, other, own) : null;
            if (pupil && give == null)
                give = own.FirstOrDefault(p => Topic(p) == Method && Shareable(self, other, p) &&
                    other.GetMaster(Libraries.Manager.CultibookLibrary.get(p.Id)) < p.Depth * .8f);
            var ask = Extra(other, self, theirs);
            var common = own.FirstOrDefault(p => Topic(p).Combine != null && Knows(other, p) &&
                Shareable(self, other, p) && Shareable(other, self, p));
            var item = new Opportunity(peer.id, distance, master || pupil ? 22 : fellow ? 10 : 0,
                urgent, pupil, give != null, ask != null, common != null,
                urgent || actor.hasTrait("ambitious") || peer.hasTrait("wise"), note.Last == peer.id);
            var page = item.Purpose switch { Intent.Teach => give, Intent.Ask => ask, Intent.Discuss => common, _ => null };
            if (teachOnly && item.Purpose != Intent.Teach) continue;
            if (resume && (note.Purpose != item.Purpose || note.Topic != page?.Key)) continue;
            scores.Add(item);
            choices.Add((peer, page));
        }
        int best = Opportunity.Choose(scores.ToArray(), Environment.ProcessorCount);
        if (best < 0)
        {
            if (resume) { note.Partner = 0; note.After = host.CurrentTime + 3; self.E.AddComponent(note); }
            return false;
        }
        var (partner, topic) = choices[best];
        var purpose = scores[best].Purpose;
        var session = new Discussion(host, actor, partner, purpose, topic, resume ? note.Turns : 0);
        if (!host.TryStartHere(CoordinationActivities.Conversation, new CoordinationGroupKey(Group, actor.id),
                session, [new CoordinationInitialParticipant(actor, Initiator)], out _)) return false;
        note.Partner = partner.id;
        note.Space = host.SpaceId;
        note.Topic = topic?.Key;
        note.Purpose = purpose;
        note.Turns = session.Turns;
        self.E.AddComponent(note);
        Live.Add(session);
        return true;
    }
}
