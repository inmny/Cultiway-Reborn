using System;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class PlacedArt
{
    /// <summary>连成的边可以单独击断。没落下和已打碎的位置不参与遮挡、封路和下一拍的伤害。</summary>
    internal bool Linked { get; private set; }
    /// <summary>折断几处后停止后续构筑。零表示各边相互独立。</summary>
    private int breakLimit;
    internal bool Independent => creature == null;

    /// <summary>阵位、受击和出手顺序共用场内计数。每次施放各存一份，配方上不留人的数据。</summary>
    internal static SpellRecipe Link(SpellRecipe recipe, float capacity,int breakLimit=0)
    {
        if (recipe.Shape is not PlacedArt shape || shape.Size is <2 or >16 || !shape.Closed)
            throw new ArgumentException("连阵须每边有一个落点");
        if (breakLimit<0 || breakLimit>shape.Size) throw new ArgumentOutOfRangeException(nameof(breakLimit));
        shape.breakLimit=breakLimit;
        shape.Linked = true;
        recipe.Contact = new ContactRule(K.None,K.None,capacity);
        recipe.Effects = [..recipe.Effects,new(K.Intercepted,shape.Break)];
        return recipe;
    }

    // 连续落子的阵每拍立一边。圆阵一次立起全圈，阵脚随每一拍真实半径一道收放。
    private int staves;

    /// <summary>在收放的圆阵外围编入可击断的阵脚。保留本术的圆形范围、落地拍数和收拢比例。</summary>
    internal static SpellRecipe Enclose(SpellRecipe recipe,int count,float capacity,int losses)
    {
        if(recipe.Shape is not PlacedArt shape || shape.HasCorners || shape.Linked ||
            !shape.Independent || count is <3 or >16 || capacity<=0 || losses<0 || losses>count)
            throw new ArgumentException("圆阵的阵脚与承力不符");
        shape.staves=count;
        return Link(recipe,capacity,losses);
    }

    private bool HasCorners=>sides!=0;
    private int Size => staves>0?staves:sides;
    /// <summary>先行布下的实子也参与挡招。最后一手仍由原法体完成。</summary>
    internal void Anticipate(FieldPulse pulse,int count) =>
        pulse.Count=Math.Max(pulse.Count,Math.Min(count,steps-1));

    /// <summary>只认本拍调度的阵脚。该处已破不再偷偷改从另一处发出。</summary>
    internal bool Post(SpellInstance part,FieldPulse pulse,out Vector3 position)
    {
        position=default;
        if(!Linked || pulse is not {Count:>0}) return false;
        int which=(pulse.Count-1)%Size;
        if(which>=Standing(pulse.Count) || ((pulse.Mask|pulse.Reserved)&(1<<which))!=0) return false;
        position=Edge(part,which,pulse.Count).Centre;
        return true;
    }

    private int Standing(int count) => staves>0 && count>0 ? staves : count;
    private float Belt(int count) => staves>0 ? Coverage(count) : finalWidth;
    internal bool Complete(int count) => count == steps;
    private bool Closed => staves>0 || sides == steps;

    internal const float HalfEdge=.43f;
    private Vector2 Normal(int index) => Radial(index,Size);

    /// <summary>实际拦截与画面使用同一方向。</summary>
    internal static Vector2 Radial(int index,int sides)
    {
        float a = Mathf.PI*2*(index+.5f)/sides;
        return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
    }

    internal SpellVolume Edge(SpellInstance part, int i,int placed)
    {
        var axis=Normal(i);
        float w=part.Volume.Half.x*(staves>0?Belt(placed):1);
        Vector3 foot=part.Frame.Position+(Vector3)(axis*(w*(staves>0?1:finalWidth)));
        return new SpellVolume(foot+Vector3.forward*.56f,new Vector3(w*HalfEdge,.13f,.64f),axis,false);
    }

    /// <summary>只在实际连起的边上挑最近的接触。多个挡面相交时，未胜出的候选不失子。</summary>
    internal bool Sweep(FieldPulse pulse, SpellInstance part, Vector3 from, Vector3 to, float radius, out float at)
    {
        at=1;
        if(pulse==null) return false;
        for(int i=0,n=Standing(pulse.Count);i<n;i++)
            if((pulse.Mask & 1<<i)==0 && Edge(part,i,pulse.Count).SweepPoint(from,to,radius,out float pos) && pos<at)
                at=pos;
        return at<1;
    }

    /// <summary>夺子与主动舍阵也使用同样的落点。点选须落在该边近处。</summary>
    internal int Closest(FieldPulse pulse, SpellInstance part,Vector2 point,ref float distance,bool reserve=false)
    {
        int found=-1;
        if(pulse==null) return found;
        for(int i=0,n=Standing(pulse.Count);i<n;i++)
        {
            if(((pulse.Mask|(reserve?pulse.Reserved:0)) & 1<<i)!=0) continue;
            float d=(point-(Vector2)Edge(part,i,pulse.Count).Centre).sqrMagnitude;
            if(d>=distance) continue;
            found=i;
            distance=d;
        }
        return found;
    }

    private bool Collapsed(int mask)
    {
        if(breakLimit==0)return false;
        int losses=0;
        for(int bits=mask;bits!=0;bits&=bits-1)
            if(++losses>=breakLimit)return true;
        return false;
    }

    private void Break(SpellEffectContext effect)
    {
        var pulse=((WorldSpellCast)effect.World).PulseFor(effect.Part);
        float best=float.MaxValue;
        int lost=Closest(pulse,effect.Part,effect.Result.Point,ref best);
        pulse.Recent=lost;
        if(lost<0)return;
        pulse.Reserved&=~(1<<lost);
        pulse.Mask|=1<<lost;
        if(!Collapsed(pulse.Mask))return;
        effect.Part.Barrier=0;
        effect.Part.Ended=true;
    }

    /// <summary>开口一侧失守。所有已下的子都被拔掉时，下一子落下前没有镇压。</summary>
    private bool Held(FieldPulse pulse,Vector2 delta)
    {
        if(!Linked || pulse.Mask==0) return true;
        if(pulse.Mask==(1<<Standing(pulse.Count))-1) return false;
        float best=0;
        int side=-1;
        for(int i=0,n=Standing(pulse.Count);i<n;i++)
        {
            float d=Vector2.Dot(Normal(i),delta);
            if(d<=best) continue;
            best=d;
            side=i;
        }
        return side<0 || (pulse.Mask & 1<<side)==0;
    }

    /// <summary>存档恢复只接受原配方范围内已落下的边。</summary>
    internal bool Valid(int count,int broken) => Independent && count>=0 && count<=steps &&
        (broken==0 || Linked && broken>=0 && broken<(1<<Standing(count)) && !Collapsed(broken));
}

internal sealed partial class WorldSpellCast
{
    /// <summary>从本战场中找一处已激活、可承力的阵位。舍己只动本人，争夺只动敌方。</summary>
    internal bool Contest(Vector2 point, bool own, float reach, float force,out Vector2 edge)
    {
        edge=point;
        int selected=-1;
        float best=reach*reach;
        SpellInstance node=null;
        WorldSpellCast holder=null;
        foreach(var other in (Local?.Casts??Main).Active)
        {
            if(other is not WorldSpellCast rival || rival==this || rival.Ended ||
               rival.order.WorldScope?.IsValid()==false || rival.AuthorId==0) continue;
            if(own ? rival.AuthorId!=AuthorId :
                !(Local!=null ? !rival.LocalCaster.Allied(LocalCaster) :
                    new CombatTargeting.CastEnemies(rival.AuthorId,rival.Side).Matches(PresentAuthor))) continue;
            foreach(var part in rival.runner.Parts)
            {
                if(!part.Released||part.Ended||part.Barrier<=0 ||
                    part.Step.Shape is not PlacedArt {Linked:true} linked) continue;
                var pulse=rival.ReadPulse(part.Step.Index);
                int slot=linked.Closest(pulse,part,point,ref best,true);
                if(slot<0) continue;
                selected=slot;
                edge=linked.Edge(part,slot,pulse.Count).Centre;
                holder=rival;
                node=part;
            }
        }
        if(node==null || !holder.Allows(edge) || !Allows(edge)) return false;
        // 入队时已经扣挡力，断面在持阵者下一次处理事件时确认。此间同一位置只允许交割一次。
        float before=node.Barrier;
        holder.runner.Intercept(node,edge,force);
        if(node.Barrier>=before)return false;
        holder.ReadPulse(node.Step.Index).Reserved|=1<<selected;
        return true;
    }
}
