using Cultiway.Core.Institutions;
using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Autonomy;
using Cultiway.Content.Behaviours;
using Cultiway.Content.Combat;
using Cultiway.Content.Components;
using Cultiway.Content.Knowledge;
using Cultiway.Content.Sects;
using Cultiway.Content.VillageDuties;
using Cultiway.Core;
using Cultiway.Core.CollectiveProjects;
using Cultiway.Core.Coordination;
using Cultiway.Core.Knowledge;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Organizations;

internal sealed partial class Registry
{
    /// <summary>每个行动独立声明所需能力和验收条件。同一活动只有一家付薪，合约委托另有验收方。</summary>
    private sealed class Method(bool pair,Func<Actor,bool> qualified,Func<Registry,Association,Lodge,Assignment,Actor,Actor,string> apply)
    {
        internal readonly bool Pair=pair;
        internal readonly Func<Actor,bool> Qualified=qualified;
        internal readonly Func<Registry,Association,Lodge,Assignment,Actor,Actor,string> Apply=apply;
    }

    private static readonly Dictionary<Purpose,Method> Work = new()
    {
        [Purpose.Teach]=new(true,_=>true,(r,g,b,w,teacher,pupil)=>
        {
            var lesson=r.Subject(g,b,teacher,pupil,w.Subject);
            if(lesson==null || !Scholarship.Receive(pupil.GetExtend(),lesson,teacher.GetExtend(),Lesson.Guidance))return null;
            var member=g.Members[pupil.id];
            member.Courses++;
            member.Qualification=lesson.Title;
            b.Focus=lesson.Title;
            b.Lessons++;
            return pupil.getName()+" 学得 "+lesson.Title;
        }),
        [Purpose.Study]=new(false,a=>a.GetExtend().HasCultisys<Magic>(),(_,g,b,w,a,_)=>
        {
            if(!MagicSpellProgressionService.TryImproveAndPublish(a.GetExtend()))return null;
            b.Papers++;
            return MagicSpellProgressionService.Trial(a.GetExtend(),out _)?"提出试稿，等待验证":"完成研究评审";
        }),
        [Purpose.Guard]=new(false,a=>a.GetExtend().HasCultisys<Knight>(),(_,g,b,w,a,_)=>
        {
            if(b.Space!=0 || a.stats[BaseStatses.MaxVigor.id]<=0)return null;
            new BehKnightTrain().execute(a);
            ref var k=ref a.GetExtend().GetCultisys<Knight>();
            var member=g.Members[a.id];
            member.Pledged=k.oath.Promise!=Commitment.Duty.None && k.oath.Faithful;
            b.Drills++;
            return member.Pledged?"操练完成，誓约有效":"完成一次兵器操练";
        }),
        [Purpose.Heal]=new(true,_=>true,(_,g,b,w,a,patient)=>
        {
            if(b.Amount("herbs")<=0 || patient.getHealth()>=patient.getMaxHealth())return null;
            float gain=CombatResourceEffects.RestoreHealthResult(patient,6);
            if(gain<=0)return null;
            b.Stock["herbs"]--;
            b.Saved++;
            return patient.getName()+" 得到救治";
        }),
        [Purpose.Escort]=new(true,a=>a.hasWeapon(),(_,g,b,w,a,partner)=>
        {
            if(w.Target<0 || b.Space!=0 || a.has_attack_target || partner.has_attack_target)return null;
            b.Journeys++;
            return a.getName()+" 护送 "+partner.getName()+" 抵达";
        }),
        [Purpose.Trade]=new(false,_=>true,(r,g,b,w,a,_)=>
        {
            if(b.Space!=0 || w.Resource==null || b.Amount(w.Resource)<1 || w.Contract==0 ||
                !r.Deals.TryGetValue(w.Contract,out var d) || r.Get(d.From)?.At(d.Origin) is not { } destination ||
                !Accessible(r.Get(d.From),destination))return null;
            b.Stock[w.Resource]--;
            destination.Stock[w.Resource]=destination.Amount(w.Resource)+1;
            b.Deliveries++;
            return "实物交付 "+w.Resource;
        }),
        [Purpose.Explore]=new(false,_=>true,(r,g,b,w,a,_)=>r.Cross(g,b,w,a)),
        [Purpose.Build]=new(false,_=>true,(_,_,_,_,_,_)=>null)
    };

    private static readonly CoordinatedActivityDefinitionAsset Duty=new()
    {
        id="Cultiway.Organizations.Duty",Priority=145,HandoverSeconds=1.6f,Preemptible=true,RecruitmentTimeoutSeconds=3,
        AssemblyTimeoutSeconds=26,RunningTimeoutSeconds=2592040,HeartbeatSeconds=.2f,
        MinimumReadyCount=1,MinimumReadyRatio=1,RunningReadinessPolicy=CoordinationRunningReadinessPolicy.Reassemble,
        Roles=[new CoordinationRoleDefinition { Id="crew",MinimumCount=1,MaximumCount=2,MinimumReadyCount=1,
            ParticipationMode=CoordinationParticipationMode.Forced,ParticipantLifetime=CoordinationParticipantLifetime.ActivityBound,
            ExecutionTaskIds=[ActorTasks.CoordinatedActivity.id] }]
    };
    internal static void Activities()
    {
        CoordinatedActivityService.RegisterGroupProvider(new OrganizationGroup());
        CoordinatedActivityService.RegisterDefinition(Duty);
    }

    private Chapter Subject(Association g,Lodge b,Actor teacher,Actor pupil,string key=null)
    {
        if(!Allowed(g,b,teacher,Right.Teach)||!Allowed(g,b,pupil,Right.Read))return null;
        var student=pupil.GetExtend();
        var lessons=b.Books.Where(id=>Shelved(g,b,id)).SelectMany(id=>Volume.Contents(World.world.books.get(id)))
            .Where(page=>Scholarship.Knows(teacher.GetExtend(),page));
        return lessons.Concat(Scholarship.SourcesIncludingObjects(teacher.GetExtend(),false)).Take(32).FirstOrDefault(page=>
            (key==null || page.Key==key) && (g.Rule.Field==null || Scholarship.PathOf(page)==g.Rule.Field) &&
            Scholarship.Valid(page) && !Scholarship.Knows(student,page) && Scholarship.Shareable(teacher.GetExtend(),student,page));
    }

    /// <summary>直接授课和正式课程都要求本地同一份有效授权。拒绝把两个组织的权限合并。</summary>
    internal bool CanTeach(Actor teacher,Actor pupil,string path)
    {
        if (teacher==null||pupil==null||Where(teacher)!=Where(pupil))return false;
        foreach(var g in Of(teacher))
        {
            if(g.Sect>=0 || g.Legacy!=null || (g.Rule.Goals&Purpose.Teach)==0 || g.Rule.Field!=null && g.Rule.Field!=path)continue;
            foreach(var b in g.Sites)
                if (Present(teacher,b)&&Present(pupil,b)&&Allowed(g,b,teacher,Right.Teach)&&Allowed(g,b,pupil,Right.Read))return true;
        }
        return false;
    }

    private bool Available(Association g,Lodge b,Actor actor)
    {
        if(!Present(actor,b) || !Contains(g,actor) || actor.has_attack_target || actor.isBaby() ||
            !g.Members.ContainsKey(actor.id) || ControllableUnit.isControllingUnit(actor) ||
            Concord.Occupied(actor) || actor.isInMagnet())return false;
        var host=SectLectureService.Space(actor);
        return !host.Occupied(actor.id) && !host.HandingOver(actor) && !host.Invited(actor.id) &&
            (b.Space==0?VillageDutyService.CanChangeAssignment(actor):host.LocalFree(actor));
    }

    internal static bool Faithful(Association g,Actor a)=>a!=null && g.Members.TryGetValue(a.id,out var m) &&
        m.Pledged && a.GetExtend().TryGetComponent(out Knight k) && k.oath.Faithful && k.oath.Promise!=Commitment.Duty.None;

    internal bool Start(Association g,Lodge b,Actor by,Purpose kind,Actor worker,Actor companion,
        int target,long otherWorld,long contract,string subject)
        =>b?.Matter is not {Settled:false} &&
          Dispatch(g,b,by,kind,worker,companion,target,otherWorld,contract,subject,0,-1);

    private bool Dispatch(Association g,Lodge b,Actor by,Purpose kind,Actor worker,Actor companion,
        int target,long otherWorld,long contract,string subject,long matter,int index)
    {
        if(!Owned(g,b)||b.Work!=null || !Work.TryGetValue(kind,out var method) || (g.Rule.Goals&kind)==0 ||
            !Allowed(g,b,by,Right.Dispatch) || !Present(by,b) || !Available(g,b,worker) ||
            !method.Qualified(worker) || method.Pair && (worker==companion || !Available(g,b,companion)) ||
            g.Rule.Wage<0 || b.Gold<g.Rule.Wage)return false;
        if(!method.Pair)companion=null;
        if (g.Rule.Sworn && kind is Purpose.Escort or Purpose.Explore &&
            !Faithful(g,worker))return false;
        if(contract!=0 && (!Deals.TryGetValue(contract,out var deal) || deal.Destination!=b.Id ||
            deal.To!=g.Id || deal.Closed || deal.Alliance || (deal.Services&kind)==0 || deal.Deadline<=Now(b)))return false;
        var task=new Assignment { Id=++Sequence,Matter=matter,StepIndex=index,Executor=worker.id,Partner=companion?.id??0,Kind=kind,Site=b.Id,
            Space=b.Space,Target=target,Subject=subject,Client=by.id,Escrow=g.Rule.Wage,Contract=contract,
            Version=b.Version,Due=Now(b)+55+(kind==Purpose.Guard?WorldCalendar.DaySeconds*30d:0) };
        if(kind==Purpose.Teach)
        {
            var chapter=Subject(g,b,worker,companion,subject);
            if(chapter==null)return false;
            task.Subject=chapter.Key;
        }
        if(kind==Purpose.Trade)
        {
            if (target<0 || contract==0 || subject==null || b.Amount(subject)<1 || Deals[contract].License!=subject)return false;
            task.Resource=subject;
        }
        if(kind==Purpose.Explore)
        {
            var room=Space(otherWorld);
            if(b.Space!=0 || !Open(room) || !room.AllowsMember(worker))return false;
            task.Project=room.InstanceId;
            var gate=World.world.buildings.get(room.EntranceId);
            var approach=Core.SubWorlds.SubWorldManager.EntranceApproach(gate);
            if(approach==null || gate.current_tile.zone?.city?.id!=b.City)return false;
            task.Target=approach.tile_id;
        }
        if(kind==Purpose.Build)
        {
            if(!CollectiveProjectService.TryGetAssignedProject(worker.GetExtend(),out var project)||
                project.Owner.ProviderId!="worldbox.city"||project.Owner.OwnerId!=b.City)return false;
            task.Project=project.ProjectId;
        }
        b.Gold-=task.Escrow;
        b.Work=task;
        if(kind==Purpose.Build)return true;
        if(Begin(g,b,task,worker,companion))return true;
        Cancel(g,b,"未能集结");
        return false;
    }

    private bool Begin(Association g,Lodge b,Assignment task,Actor worker,Actor companion)
    {
        var host=SectLectureService.Space(worker);
        int tile=(int)task.Target;
        if(tile<0) tile=host.Tile(worker);
        if(b.Space==0 && (tile<0 || tile>=World.world.tiles_list.Length ||
            task.Kind!=Purpose.Explore && World.world.tiles_list[tile].zone?.city?.id!=b.City))return false;
        if(b.Space>0 && (uint)tile>=host.Space.Grid.TileCount)return false;
        var participants=new List<CoordinationInitialParticipant>{new(worker,"crew")};
        if(companion!=null)participants.Add(new(companion,"crew"));
        var key=new CoordinationGroupKey("cultiway.organization",g.Id,checked((int)b.Id));
        if (!host.TryStartHere(Duty,key,new Service(this,g,b,task,tile),participants,out _))return false;
        if (b.Space==0)
            foreach(var member in participants)
            {
                string job=null;
                if(!host.TryContinueAssignedJobHere(member.Actor,ref job))continue;
                member.Actor.cancelAllBeh();
                member.Actor.ai.setJob(job);
            }
        return true;
    }

    private sealed class Service(Registry registry,Association group,Lodge branch,Assignment order,int tile) : ICoordinatedActivitySession
    {
        private double started, next;
        private bool Valid=>branch.Work==order && registry.Owned(group,branch) && order.Version==branch.Version &&
            registry.Allowed(group,branch,Person(order.Client),Right.Dispatch);
        public void CollectCandidates(in CoordinatedActivityView activity,CoordinationRoleDefinition role,IList<CoordinationCandidate> output) {}
        public bool IsParticipantValid(in CoordinatedActivityView activity,in CoordinationParticipantView participant,Actor actor)=>
            Valid && registry.Contains(group,actor) && Where(actor)==branch.Space && !actor.has_attack_target;
        public void OnStageChanged(in CoordinationUpdateContext context)
        {
            foreach(var p in context.Controller.View.Participants)
                context.Controller.SetPlacement(p.ActorId,CoordinationPlacementOrder.AtTile(tile,
                    p.ActorId==order.Executor?default:new Vector2Int(1,0),1.3f));
            started=context.Controller.View.Stage==CoordinatedActivityStage.Running?context.Now:0;
        }
        public CoordinationSessionResult Update(in CoordinationUpdateContext context)
        {
            if(!Valid || context.Controller.View.Participants.Count!=(order.Partner>0 ? 2:1))return CoordinationSessionResult.Fail;
            if(context.Controller.View.Stage!=CoordinatedActivityStage.Running || !context.Controller.MeetsReadinessRequirements)
                return CoordinationSessionResult.Continue;
            order.Step=1;
            double duration=order.Kind==Purpose.Guard ? WorldCalendar.DaySeconds*30d : 2.2;
            if(context.Now-started<duration)return CoordinationSessionResult.Continue;
            order.Step=2;
            return CoordinationSessionResult.Complete;
        }
        public CoordinationParticipantResult TickParticipant(in CoordinationParticipantContext context)
        {
            if(context.Activity.Stage==CoordinatedActivityStage.Running && branch.Space==0 &&
                context.Now>=next && order.Partner>0)
            {
                next=context.Now+.7;
                context.Actor.spawnSlashTalk(context.Actor.current_position);
            }
            return CoordinationParticipantResult.Continue;
        }
        public string ResolvePresentationLocaleKey(in CoordinatedActivityView activity,in CoordinationParticipantView participant)=>
            "Cultiway.Org."+order.Kind;
        public void OnEnded(in CoordinatedActivityResult result)
        {
            if(registry!=Current || branch.Work!=order)return;
            // 不在协调组遍历途中移交人物或物品。
            order.Step=result.Reason==CoordinatedActivityEndReason.Completed && order.Step==2 ? 3:-1;
            registry.receipts.Enqueue((group,branch,order));
        }
    }

    private void Settle(Association g,Lodge b)
    {
        if(b.Work is not { } task)return;
        var actor=Person(task.Executor);
        var other=Person(task.Partner);
        if(!Allowed(g,b,Person(task.Client),Right.Dispatch) || !Contains(g,actor) || Where(actor)!=task.Space ||
            (task.Kind&g.Rule.Goals)==0 || task.Version!=b.Version || task.Partner>0 && (!Contains(g,other)||Where(other)!=task.Space) ||
            task.Contract>0 && (!Deals.TryGetValue(task.Contract,out var d)||d.Closed || Now(b)>=d.Deadline) ||
            task.Step<0 || task.Due>0 && Now(b)>task.Due)
        { Cancel(g,b,"人员、时限或授权失效"); return; }
        if(task.Due==0 && task.Step!=3){Cancel(g,b,"重新安排未完成的集结");return;}
        if(task.Step!=3)return;
        if(task.Kind!=Purpose.Explore && (!Present(actor,b) || other!=null && !Present(other,b)) ||
            actor.has_attack_target || other?.has_attack_target==true ||
            g.Rule.Sworn && task.Kind is Purpose.Escort or Purpose.Explore && !Faithful(g,actor))
        { Cancel(g,b,"验收时已离场、遇敌或违誓"); return; }
        if(actor.money>99999-task.Escrow){Cancel(g,b,"无法领取报酬");return;}
        var result=Work[task.Kind].Apply(this,g,b,task,actor,other);
        if(result==null) Cancel(g,b,"现场条件变化，退回预留");
        else Finish(g,b,result);
    }

    private string Cross(Association g,Lodge b,Assignment w,Actor a)
    {
        var room=Space(w.Project);
        if(!Open(room)||Core.SubWorlds.SubWorldManager.EntranceApproach(World.world.buildings.get(room.EntranceId))?.tile_id!=w.Target ||
            !ModClass.I.SubWorldManager.TryEnter(w.Project,a))return null;
        b.Journeys++;
        return a.getName()+" 已进入异界";
    }

    private void Finish(Association g,Lodge b,string result)
    {
        var w=b.Work;
        b.Work=null;
        if(w.Contract!=0)End(Deals[w.Contract],true);
        var who=Person(w.Executor);
        if(who!=null) { who.addMoney(w.Escrow); b.Paid+=w.Escrow; }
        else b.Gold+=w.Escrow;
        if(g.Members.TryGetValue(w.Executor,out var member)){
            member.Service++;
            member.Merit++;
            member.Interest=w.Kind;
            if(g.Rule.Election==Succession.Ballot && w.Partner>0 && g.Members.TryGetValue(w.Partner,out var other))
                other.Vote=w.Executor;
        }
        b.Standing++;
        b.Last=result;
        Log(g,null,result);
        if(b.Matter is { Settled:false } c && c.Id==w.Matter)
        {
            var progress=c.Steps[w.StepIndex];
            int start=progress.Done;
            Accept(g,b,c,w.Executor,w.Partner,w.Kind.ToString(),w.Subject,1,w.StepIndex,Where(Person(w.Executor)));
            if(progress.Done==start && ++progress.Failed>c.Rule.Steps[w.StepIndex].Retry)
            {
                if(c.Rule.Steps[w.StepIndex].Optional)progress.Skipped=true;
                else Abort(g,b,Stage.Rejected);
            }
        }
    }

    private void Cancel(Association g,Lodge b,string reason)
    {
        if(b.Work==null)return;
        var w=b.Work;
        b.Work=null;
        b.Gold+=w.Escrow;
        b.Last=reason;
        if(b.Matter is { Settled:false } c && c.Id==w.Matter)
        {
            var s=c.Rule.Steps[w.StepIndex];
            var state=c.Steps[w.StepIndex];
            if (++state.Failed>s.Retry)
            {
                if(s.Optional)state.Skipped=true;
                else Abort(g,b,Stage.Rejected);
            }
        }
        if(w.Contract>0 && Deals.TryGetValue(w.Contract,out var deal))End(deal,false);
    }
}
