using Cultiway.Content.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Core;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Components;
using Cultiway.Core.Coordination;
using Cultiway.Core.Interaction;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Knowledge.Scholarship;
using static Cultiway.Core.Chronicles.WorldChronicle;
using Host = Cultiway.Core.Coordination.CoordinatedActivityService;

namespace Cultiway.Content.Interaction;

/// <summary>一次相约只占两个席位。每次轮到说话时核实身份、地点和议题，最后一次交付。</summary>
internal sealed class Discussion(Host host, Actor a, Actor b, Intent purpose, Chapter topic, int resume)
    : ICoordinatedActivitySession, IDisposable
{
    internal readonly Actor First = a, Second = b;
    internal readonly Intent Purpose = purpose;
    internal readonly long Space = host.SpaceId;
    internal readonly string Key = topic?.Key;
    internal readonly string Title = topic?.Title ?? a.city?.name ?? "";
    internal int Turns = resume;
    internal Speech Action;
    internal string ProposalTitle, Result;
    internal Func<string> Comparison;
    internal Actor Speaker => Turns > 0 && Turns % 2 == 0 ? Second : First;
    internal CoordinatedActivityStage Stage;
    /// <summary>对方可能在谈话结束前被回收，始终按开始时的编号清理约定。</summary>
    private readonly long partnerId = b.id;
    private readonly ActorData firstIdentity = a.data, secondIdentity = b.data;
    private readonly int tile = host.Tile(b);
    private readonly int side = host.Foot(a).x > host.Foot(b).x ? 1 : -1;
    private double next;
    private bool settled;
    private string plan;
    private Motive reason;
    private Actor Teacher => Purpose == Intent.Teach ? First : Second;
    private Actor Student => Purpose == Intent.Teach ? Second : First;

    /// <inheritdoc />
    public void CollectCandidates(in CoordinatedActivityView activity, CoordinationRoleDefinition role,
        IList<CoordinationCandidate> output)
    {
        if (role.Id == Meetings.Guest && Meetings.Available(host, Second))
            output.Add(new CoordinationCandidate(Second, Purpose == Intent.Visit ? 10 : 80));
    }

    /// <inheritdoc />
    public bool IsParticipantValid(in CoordinatedActivityView activity, in CoordinationParticipantView participant, Actor actor)
    {
        if (participant.RoleId == Meetings.Initiator ? actor != First : actor != Second) return false;
        return First.data == firstIdentity && Second.data == secondIdentity && Meetings.Available(host, actor) &&
            host.Present(First) && host.Present(Second) && !First.areFoes(Second);
    }

    /// <summary>等对方同意后才动身。选择相邻落点，不能隔墙或隔界授业。</summary>
    public void OnStageChanged(in CoordinationUpdateContext context)
    {
        Stage = context.Controller.View.Stage;
        if (Stage == CoordinatedActivityStage.Recruiting) return;
        context.Controller.SetPlacement(First.id, CoordinationPlacementOrder.AtTile(tile, new Vector2Int(2 * side, 0), .8f));
        context.Controller.SetPlacement(Second.id, CoordinationPlacementOrder.AtTile(tile, default, .8f));
        if (Stage != CoordinatedActivityStage.Running) return;
        next = context.Now;
        if (Purpose == Intent.Discuss) FindIdea();
        Action = Conversation.Open(Purpose);
        for (int i = 1; i < Turns && !Conversation.Last(Action); i++)
            Action = Conversation.Next(Purpose, Action, i >= 3, plan != null);
    }

    /// <summary>对方提出实践方向。只能从本人现有材料、能力和当前可推演的方案中寻找交集。</summary>
    private void FindIdea()
    {
        reason = Inquiry.Pending(Second, out _);
        if (reason == Motive.None) reason = Inquiry.Pending(First, out _);
        if (reason == Motive.None) reason = Motive.Reading;
        var owner = First.GetExtend();
        var other = Second.GetExtend();
        var idea = Proposals(owner, reason).Where(p => p.Sources.Any(s => s.Key == Key))
            .OrderByDescending(p => p.Sources.Count(s => Knows(other, s)))
            .ThenByDescending(p => p.Score(owner.sect)).ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
        Comparison = idea?.Comparison;
        plan = idea?.Id;
        ProposalTitle = idea?.Title;
    }

    internal Chapter Page() => Key == null ? null : Meetings.Lessons(Teacher.GetExtend()).FirstOrDefault(p => p.Key == Key);

    /// <inheritdoc />
    public CoordinationSessionResult Update(in CoordinationUpdateContext context)
    {
        if (context.Now < next) return CoordinationSessionResult.Continue;
        if (Stage == CoordinatedActivityStage.Assembling && context.Controller.View.Participants.Count < 2)
            return CoordinationSessionResult.Fail;
        if (Stage == CoordinatedActivityStage.Recruiting)
        {
            if (!host.Present(Second) || host.Occupied(Second.id) && context.Controller.View.Participants.Count < 2)
                return CoordinationSessionResult.Fail;
            return CoordinationSessionResult.Continue;
        }
        if (Stage != CoordinatedActivityStage.Running || !context.Controller.MeetsReadinessRequirements)
            return CoordinationSessionResult.Continue;
        if (settled) return CoordinationSessionResult.Complete;
        var page = Page();
        if (Key != null && (page == null || !Shareable(Teacher.GetExtend(), Student.GetExtend(), page) ||
            Purpose == Intent.Discuss && !Knows(First.GetExtend(), page))) return CoordinationSessionResult.Fail;
        if (Purpose == Intent.Teach && Second.GetExtend().GetMaster() != First) return CoordinationSessionResult.Fail;
        if (Turns > 0) Action = Conversation.Next(Purpose, Action, Turns >= 3, plan != null);
        ++Turns;
        var note = Contact.Read(First);
        note.Turns = Turns;
        First.GetExtend().E.AddComponent(note);
        if (Space == 0)
        {
            Actor listener = Speaker == First ? Second : First;
            Speaker.spawnSlashTalk(listener.current_position);
        }
        if (Conversation.Last(Action))
        {
            settled = true;
            Commit(page);
        }
        next = context.Now + (settled ? 2.6 : 1.85);
        return CoordinationSessionResult.Continue;
    }

    /// <summary>在同一主线程提交点关闭约定。受教、闻知和研究线索分开保存。</summary>
    private void Commit(Chapter page)
    {
        Complete(First);
        Complete(Second);
        Organizations.Registry.Observe(First.id,"Meet",Key,Second.id);
        Organizations.Registry.Observe(Second.id,"Meet",Key,First.id);
        Result = "Met";
        if (page == null) return;
        var person = Student.GetExtend();
        var memory = Contact.Read(Student);
        memory.Heard = Key;
        memory.Source = Teacher.id;
        if (Purpose == Intent.Discuss)
        {
            if (plan != null)
            {
                memory.Idea = Key;
                memory.InspiredBy = Second.id;
                memory.Plan = plan;
                memory.Approach = reason;
                Result = "Inspired";
            }
            else Result = "Unresolved";
        }
        else
        {
            bool disciple = person.GetMaster() == Teacher;
            bool known = Knows(person, page);
            bool changed = Receive(person, page, Teacher.GetExtend(), disciple ? Lesson.Tuition : Lesson.Guidance);
            Result = changed ? known ? "Improved" : "Learned" : "Heard";
            if (changed && !disciple && PathOf(page) != nameof(Components.Xian) &&
                RankIn(Teacher.GetExtend(), PathOf(page)) >= 3 && !person.HasMaster())
                MasterApprenticeTools.Recruit(Teacher.GetExtend(), person, null, PathOf(page));

        }
        person.E.AddComponent(memory);
        if (!CanWrite(First)) return;
        var parties = Context(First);
        parties.Add(ActorRef(Second, "peer"));
        parties.Add(new Witness("knowledge:" + Key, Title, "work"));
        WorldChronicle.Book.Append(new Fact(Stamp(First), "Converse", parties.ToArray(), subject: Purpose.ToString(), reason: Result));
    }

    private void Complete(Actor actor)
    {
        var memory = Contact.Read(actor);
        memory.Meet(actor == First ? Second.id : First.id, host.CurrentTime);
        actor.GetExtend().E.AddComponent(memory);
    }

    /// <inheritdoc />
    public CoordinationParticipantResult TickParticipant(in CoordinationParticipantContext context)
    {
        if (Space == 0 && context.PlacementReady && Stage == CoordinatedActivityStage.Running)
            context.Actor.lookTowardsPosition((context.Actor == First ? Second : First).current_position);
        return CoordinationParticipantResult.Continue;
    }

    /// <inheritdoc />
    public string ResolvePresentationLocaleKey(in CoordinatedActivityView activity, in CoordinationParticipantView participant) =>
        "Cultiway.Talk." + (Stage == CoordinatedActivityStage.Running ? Purpose.ToString() : Stage.ToString());

    /// <summary>整界回收只清除观察引用，不回写即将卸载的人物。</summary>
    public void Dispose() => Meetings.Live.Remove(this);

    /// <inheritdoc />
    public void OnEnded(in CoordinatedActivityResult result)
    {
        Dispose();
        if (settled || First.data != firstIdentity || !host.Present(First)) return;
        var memory = Contact.Read(First);
        // 原身体可能已离场或进入复用池，只解除签约时那个人的会面。
        if (memory.Partner != secondIdentity.id) return;
        memory.Partner = 0;
        memory.After = host.CurrentTime + 8;
        First.GetExtend().E.AddComponent(memory);
    }
}
