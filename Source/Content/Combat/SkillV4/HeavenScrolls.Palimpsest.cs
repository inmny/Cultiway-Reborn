using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using L = Cultiway.Core.Skills.Spells.SwarmLayout;
using B = Cultiway.Core.Skills.Spells.SwarmBond;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class HeavenScrolls
{
    /// <summary>一门合参只交一份全势。阵位仍各自受击、消散，不由巨相代打。</summary>
    internal sealed class Crest(InkPattern paint,Pigment ink,int rank,int height)
    {
        /// <summary>取在场阵位的重心和相距。全部失效时立刻撤去，不补画尚未满足条件的后招。</summary>
        internal void Draw(WorldSpellBrush world,IReadOnlyList<SpellInstance> parts,float now,ref InkFormation formation)
        {
            formation?.Clear();
            if(parts.Count==0)return;
            int count=0,launched=0;
            Vector2 sum=default,at=default,axis=default;
            float pulse=0,force=0,size=0;
            for(int j=0;j<parts.Count;j++)
            {
                var part=parts[j];
                if(part.Ended||part.IsFollowUp||part.InTransit)continue;
                float age=now-part.PreparationAt-part.PausedSeconds;
                if(age<0)continue;
                if(count==0)
                {
                    at=part.NominalOrigin;
                    axis=part.NominalForward;
                }
                float forming=Brushwork.Wind(Clamp01(age/Max(.001f,part.Recipe.Preparation)),part.Recipe.Tension);
                force=Max(force,part.Released?Clamp01((part.Duration-part.Frame.Age)*5):forming);
                pulse=Max(pulse,part.Released?part.Frame.Progress:0);
                size=Max(size,part.Frame.DetailScale);
                var position=part.Released?part.Frame.Position:part.Step.Origin;
                if (formation==null && part.Recipe.Count>1)
                    formation=new InkFormation(part.Recipe.Count);
                formation?.Place(part.Step.FormationIndex,position,part.Released,
                    part.Released?part.Frame.Progress:forming);
                sum+=(Vector2)position;
                if(part.Released)launched++;
                count++;
            }
            if(count==0||force<.04f)return;
            if(axis.sqrMagnitude<.001f)axis=Vector2.right;
            var delta=sum/count-at;
            float relative=rank/(float)height;
            float radius=Clamp(Sqrt(size),.9f,1.65f)*(.58f+.72f*relative);
            // 合相占肩背和上空，先让常驻法身退开。旧场或离身已远的法术不能压暗本人。
            if(world.Cast is { } owner && ((Vector2)owner.Foot-at).sqrMagnitude<4)
                Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(owner.PresentAuthor,owner.Local,
                    force*SmoothStep(.35f,1,relative));
            var pose=new InkPose(at,axis,Vector2.Perpendicular(axis),now,pulse,radius,rank,
                new(relative,launched),actionAge:launched>0?now:-1,working:force,
                section:delta,contents:count,formation:formation);
            world.Cast.Batch?.Ink.Backdrop(world,paint,pose,ink,radius*4+delta.magnitude);
        }
    }

    /// <summary>配方身份在装卷时生成。由静态目录持有，换世界时不存人物或施法实例。</summary>
    private static class Illustrations
    {
        internal static readonly Dictionary<string,Crest> Covers=new(StringComparer.Ordinal);
        internal static readonly Dictionary<string,InkPattern> Figures=new(StringComparer.Ordinal);

        /// <summary>只在编卷时建立。阵势与接法不能唯一辨篇时留空，改作不借形。</summary>
        internal static readonly Dictionary<string,string> Bodies=new(StringComparer.Ordinal);
    }

    /// <summary>只在构造施法时取得这一册的合相画稿。</summary>
    internal static Crest Cover(string key)=>key!=null&&Illustrations.Covers.TryGetValue(key,out var crest)?crest:null;

    /// <summary>取卷中旁支的局部动作。改作由 FigureFor 先核实原阵和修为。</summary>
    internal static InkPattern Emphasis(string key) =>
        key!=null && Illustrations.Figures.TryGetValue(key,out var form)?form:null;

    /// <summary>按卷中记录的顺序刻入旁支。施放和画工都不再查原术名称。</summary>
    private static void Inscribe(string path,params InkPattern[] editions)
    {
        var group=All[path].Branches;
        if(group.Count!=editions.Length)throw new ArgumentException("旁支数和画稿数不符 "+path);
        for(int i=0;i<editions.Length;i++)
            Illustrations.Figures.Add(group[i].Key,editions[i]??throw new ArgumentException("缺少旁支画稿 "+path));
    }

    /// <summary>沿用创法中的各阵形、实伤确认、后招费用和回程限制。</summary>
    private static SpellSwarm Flock(L from,L to,B bond,int count,int wave,int step,int spacing=144,int back=0) =>
        new(){ From=from,To=to,Bond=bond,Beat=step,Window=(count-1)*step,Wave=wave,Spacing=spacing,
            Extent=count>7?14:9,Shift=520,Returns=back,Distribute=bond!=B.Converge };

    private static SpellStage When(string next,K on,int delay,int gather=0,int repeat=1)=>
        new(){Spell="v4."+next,On=on,Delay=delay,Gather=gather,Repeat=repeat,Interval=repeat>1?288:0};

    /// <summary>大法体的外缘伤人时以当时的脚点定下落剑处。</summary>
    private static SpellStage Wound(string next,int delay) =>
        new(){Spell="v4."+next,On=K.Damage,Condition=StageCondition.Wound,Delay=delay};

    /// <summary>先等人移到新脚点再起后招。原地留势仍用实伤接续，落地后仍可在后招蓄力时走出。</summary>
    private static SpellStage Landing(string next,int delay,bool pull=false) =>
        new(){Spell="v4."+next,On=pull?K.Pulled:K.Arrived,Condition=StageCondition.Displaced,Delay=delay};

    /// <summary>自带独立运动和接触的成品沿用已编好的阵形与交接。合相只跟随这套真实成品。</summary>
    private static void Illustrate(string path,InkPattern crest,Pigment ink)
    {
        var keys=All[path].Keys;
        for(int rank=1;rank<keys.Length;rank++)
            Illustrations.Covers.Add(keys[rank],new Crest(crest,ink,rank,keys.Length-1));
    }

    /// <summary>各卷的进阶、旁支、巨相和原术共用一份登记。</summary>
    private static void Repertoire()
    {
        static void Write(string path,InkPattern crest,Pigment ink,Verse[] grades,Branch[] branches)
        {
            All[path].Bind(grades,branches);
            Illustrate(path,crest,ink);
        }
        FirstScroll(Write);
        SenseScroll(Write);
        PactsScroll(Write);
        AdversariesScroll(Write);
        AltarsScroll(Write);
        MemoryScroll(Write);
        BrushAndSealScroll(Write);
        AlchemyScroll(Write);
        FoundryScroll(Write);
        LivingScroll(Write);
        ProvincesScroll(Write);
        WildLimbsScroll(Write);
        SpiritKindScroll(Write);
        ConstructionsScroll(Write);
        MysteriesScroll(Write);
        LegionsScroll(Write);
        ElementCrests();
        AccentPages();
    }
    private delegate void Book(string path,InkPattern crest,Pigment ink,Verse[] grades,Branch[] branches);
}
