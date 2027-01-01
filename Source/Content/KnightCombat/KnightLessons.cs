using System;
using System.Collections.Generic;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Libraries;
using Cultiway.Content.VillageMilitary;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using K=Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.KnightCombat;

/// <summary>兵器只教实际持有且掌握流派的骑士。每条合参是普通四代战技草稿，不占专门的执行入口。</summary>
internal static class KnightLessons
{
    internal sealed class Form(string move,string after,int level,K when=K.Damage)
    {
        /// <summary>接招不能早于手中真正用来起招的战技。后招仍须通过各自的研习和持械条件。</summary>
        internal int Level=>Math.Max(level,KnightTechniqueCatalog.Get(First).MinimumKnightLevel);
        internal readonly string First="Cultiway.KnightTechnique."+move;
        internal readonly string Second="v4."+after;
        internal readonly K When=when;
        internal string Key { get; private set; }
        internal void Bind(string group)
        {
            Key=Vigor.Pattern(First,Second,group,When).Identity();
            titles.Add(Key,"Cultiway.Knight.Link."+after);
        }
    }

    private static readonly Dictionary<string,string> titles=new(StringComparer.Ordinal);
    internal static readonly Dictionary<string,Form[]> Books=new(StringComparer.Ordinal)
    {
        ["sword"]=[new("CommittedStrike","edge_light",3),new("CounterStance","turn_blade",5,K.Blocked),
            new("SwordDoubleCut","falling_oath",9)],
        ["spear"]=[new("ArmorPiercingThrust","lance_point",3),new("FormationCharge","pike_ranks",5),
            new("SpearPursuit","sky_lance",9)],
        ["shield"]=[new("ShieldBrace","rebound",3,K.Blocked),new("ShieldButt","ward_line",5),
            new("ShieldDrop","hold_wall",9,K.Ground)],
        ["axe"]=[new("AxeReturn","chop",3),new("AxeCast","axe_halo",5),
            new("AxeCleave","cleft_peak",9)],
        ["hammer"]=[new("HammerShove","bell_shock",3),new("HammerCrush","sunder_iron",5),
            new("HammerDive","landslip",9,K.Ground)],
        ["bow"]=[new("BowQuick","wing_arrow",3),new("BowPierce","arrowhead",5),
            new("BowRain","star_shower",9)]
    };

    static KnightLessons()
    {
        foreach(var row in Books)
            foreach(var form in row.Value)form.Bind(row.Key);
    }

    internal static string Title(string key) => titles.TryGetValue(key,out string label)?label:null;

    /// <summary>根据这次装备重新判定武器和训练，不根据已学清单猜测手里还有什么。</summary>
    internal static bool Wield(ActorExtend person,string group=null)
    {
        if(!KnightTechniqueAccessService.TryResolveWeapon(person,out var held,out var asset) ||
            group!=null && asset.group_id!=group || KnightStyles.TrainingStyles==null)return false;
        foreach(var style in KnightStyles.TrainingStyles)
            if(style.MatchesEquipment(person,held,asset)&&KnightStyleMasteryService.IsMastered(person,style))return true;
        return false;
    }

    /// <summary>军阵依托同场武装同伴。近邻限量检查，洞天只查访客的本地脚点。</summary>
    internal static int Companions(ActorExtend owner) => Nearby(owner, false, out _);

    /// <summary>出手前不占用同伴。须先打实、再集结，故只按在场空闲同伴一次普通出手的一半估价。</summary>
    internal static float Support(ActorExtend owner)
    {
        if (!Concord.Free(owner.Base, false)) return 0;
        Nearby(owner, true, out float power);
        return power * .5f;
    }

    private static int Nearby(ActorExtend owner, bool answering, out float power)
    {
        power = 0;
        var a=owner.Base;
        var squad = VillageMilitaryService.SquadOf(a);
        int found=0,seen=0;
        if(ModClass.I.SubWorldManager.Locate(a,out var space,out _))
        {
            if(space.Combat?.Scene is not { } scene||scene.FindPerson(a.id) is not {Alive:true} leader)return 0;
            foreach(var ally in scene.Fighters)
            {
                if(ally==leader||!ally.Alive||!leader.Allied(ally)||ally.Person is not { } person||
                   (leader.Foot-ally.Foot).sqrMagnitude>64||!Concord.Fellow(person,squad))continue;
                if (answering)
                {
                    if (!Concord.Free(person, true) || !scene.ClearPath(leader.Foot, ally.Foot)) continue;
                    power += KnightTechniqueAiRules.ResolveAttackDamage(person.GetExtend());
                }
                if(++found>=4)break;
            }
            return found;
        }
        if(a.kingdom==null)return 0;
        foreach(var ally in CombatTargeting.CandidateChunks(a.current_position,8))
        {
            if(++seen>128)break;
            if(ally==a||ally?.data==null||!ally.isAlive()||ally.kingdom!=a.kingdom||
                (a.current_position-ally.current_position).sqrMagnitude>64 || ally.isInsideSomething() ||
                ModClass.I.SubWorldManager.IsAway(ally)||!Concord.Fellow(ally,squad))continue;
            if (answering)
            {
                if (!Concord.Free(ally, true) || !Concord.Clear(a.current_position, ally.current_position)) continue;
                power += KnightTechniqueAiRules.ResolveAttackDamage(ally.GetExtend());
            }
            if(++found>=4)break;
        }
        return found;
    }

    /// <summary>仅在习武或进阶时补传。当场失去同伴不会遗忘阵法；再次出手仍要有人在侧。</summary>
    internal static int Train(ActorExtend owner)
    {
        if(owner?.Base==null||!owner.TryGetComponent(out Knight knight)||!Wield(owner))return 0;
        var group=owner.Base.getWeaponAsset().group_id;
        if(!Books.TryGetValue(group,out var book))return 0;
        var known=LearnedSpellV4Abilities.KnownRecipes(owner);
        int learned=0;
        bool enlisted=VillageMilitaryService.SquadOf(owner.Base)!=null||Companions(owner)>0;
        void Read(string key)
        {
            if(!known.Contains(key)&&LearnedSpellV4Abilities.TryLearn(owner,key))
            {
                learned++;
                known.Add(key);
            }
        }
        void Course(string key)
        {
            var volume=HeavenScrolls.All[key];
            foreach(string id in volume.Basics)Read(id);
            int i=Math.Min(knight.level,volume.Keys.Length-1);
            if(i>0 && known.Contains(volume.Basis) && !known.Contains(volume.Keys[i]) &&
                (volume.DesignAt(i).Stages is not {Length:>0} || known.Contains(volume.Finish)) &&
                volume.Teach(owner,i)!=null)learned++;
            foreach(var branch in volume.Branches)
                if(branch.Eligible(known,knight.level)&&HeavenScrolls.Pass(owner,branch.Draft,branch.Key)!=null)learned++;
        }
        Course("vitality");
        if(enlisted)Course("company");
        foreach(var form in book)
        {
            Read(form.Second);
            if(knight.level<form.Level||!known.Contains(form.Second)||KnightTechniqueSkills.HasLearnedTechnique(owner,form.Key))continue;
            if(Vigor.Weave(owner,form.First,form.Second,form.When)!=null)learned++;
        }
        return learned;
    }
}
