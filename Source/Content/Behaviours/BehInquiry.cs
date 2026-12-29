using System;
using ai.behaviours;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Content.Crafting;
using Cultiway.Core;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Behaviours;

/// <summary>自主安排与附体共用现场动作。询问时不改地块和装备，执行时只取仍在场的东西。</summary>
public sealed class BehInquiry : BehaviourActionActor
{
    internal static readonly BehInquiry Orchard = new(Thin);
    internal static readonly BehInquiry Flag = new(InscribedDevices.Relinquish);
    internal static readonly BehInquiry Visit = new(WayInsight.Discuss);
    internal static readonly BehInquiry Inscribe = new((a,c)=>OpportunityWorld.Current.Inscribe(a,c));
    internal static readonly BehInquiry GrantWork = new((a,c)=>OpportunityWorld.Current.Title(a,false,c));
    internal static readonly BehInquiry TakeWork = new((a,c)=>OpportunityWorld.Current.Title(a,true,c));
    internal static readonly BehInquiry SowWork = new((a,c)=>OpportunityWorld.Current.SowWork(a,c));
    internal static readonly BehInquiry EnterWork = new((a,c)=>OpportunityWorld.Current.EnterWork(a,c));
    internal static readonly BehInquiry Debate = new(SchoolPractice.Debate);
    internal static readonly BehInquiry Amend = new(SchoolPractice.Amend);
    internal static readonly BehInquiry Turn = new(SchoolPractice.Turn);
    internal static readonly BehInquiry PractiseArt = new(ArtCourse.Act);
    internal static readonly BehInquiry Taste = new(TableArt.Taste);
    internal static readonly BehInquiry DefyFate = new(OracleArt.Pledge);
    internal static readonly BehInquiry Bequeath = new(ArtCourse.Pass);
    private readonly Func<ActorExtend,bool,bool> attempt;
    private BehInquiry(Func<ActorExtend,bool,bool> attempt) => this.attempt=attempt;
    internal bool Can(Actor actor) => actor?.data!=null && actor.isAlive() && actor.TryGetExtend(out var owner) &&
        attempt(owner,false);

    public override BehResult execute(Actor actor)
    {
        if (!actor.isAlive() || !actor.TryGetExtend(out var owner) || !attempt(owner,true)) return BehResult.Stop;
        actor.timer_action = WorldCalendar.DaySeconds;
        return BehResult.Continue;
    }

    /// <summary>从三株已采空的果丛中疏去最早一株的花。只用该株放弃的生长时间，不能让满枝果实凭空翻倍。</summary>
    private static bool Thin(ActorExtend owner,bool commit)
    {
        var person=owner.Base;
        if (ModClass.I.SubWorldManager.IsAway(person) || person.current_tile==null) return false;
        Building donor=null, first=null, second=null;
        float a=float.MaxValue,b=a,c=a;
        for(int y=-3;y<=3;y++)
        for(int x=-3;x<=3;x++)
        {
            var tile=World.world.GetTile(person.current_tile.x+x,person.current_tile.y+y);
            var plant=tile?.building;
            if (!RipenBerriesCast.IsEmptyBush(plant) || plant.current_tile!=tile || tile.isOnFire() ||
                tile.zone?.city!=null && tile.zone.city!=person.city) continue;
            float delay=RipenBerriesCast.ReadDelay(plant);
            if (delay<=0) continue;
            if (delay<a){second=first;c=b;first=donor;b=a;donor=plant;a=delay;}
            else if (delay<b){second=first;c=b;first=plant;b=delay;}
            else if (delay<c){second=plant;c=delay;}
        }
        if (second==null || a+b+c>90f) return false;
        if (!commit) return true;
        donor.component_fruit_growth.reset();
        int kept=0;
        if (RipenBerriesCast.TryRipen(first,b)) kept++;
        if (RipenBerriesCast.TryRipen(second,c)) kept++;
        WayInsight.Resolve(owner,ExperienceSite.Grove,new Decision(1,kept,1,true));
        ResultArt.Show(PracticeArt.Blossom,person,start:(0,new Vector2(donor.current_tile.x+.5f,donor.current_tile.y+.5f),0));
        return true;
    }
}
