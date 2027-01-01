using System;
using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Skills.Spells;
using Cultiway.Utils.Extension;
using UnityEngine;
using static UnityEngine.Mathf;
using K = Cultiway.Core.Skills.Spells.SpellEventKind;
using A = Cultiway.Core.Visuals.ActorActions.ActorActionId;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>接触发生在身体前方、正在传递的波面、守住的内圈或已铺开的地块。</summary>
internal enum Front { Thrust, Ripple, Well, Ground, Thread, Line, Inward }

/// <summary>动作的有效拍和世界位置决定接触；姿态和绘制复用相同取样。配方不保存人物。</summary>
internal sealed partial class BeatShape(Front front, Measure form, float reach, int beats, float period,
    InkPattern ink, Pigment color, float aperture = .29f, bool releaseOnBreak = false, bool sweeping = false, InkPattern response=null, K respondTo=K.None, bool directional=false,StrikePath stroke=default) : SpellShape, IInkBody, ISceneMotion, IStrikeReach, ISpellSweepWarning
{
    private const int Samples=14;

    /// <summary>出手所及的中心距离。</summary>
    internal float Reach => reach;
    /// <summary>落地后可留在原处，其余动作须有活着的施术者。</summary>
    internal bool Attached => front!=Front.Ground;
    /// <summary>规模增益依实际所在的面结算。</summary>
    internal SpellExtent Extent => front switch
    {
        Front.Thrust=>SpellExtent.Strike, Front.Well=>SpellExtent.Guard, _=>SpellExtent.Surface
    };

    /// <summary>生成正式法体。拦截只由来袭物的扫掠触发，不靠每拍自行寻找假想来招。</summary>
    internal SpellRecipe Compose(SpellGesture gesture,A action,float windup,float guard,params EffectRule[] effects)
    {
        return new SpellRecipe(this)
        {
            ActorAction=action,Gesture=gesture,Origin=SpellOrigins.AtSource,Windup=windup,
            Duration=beats*period+.12f,PulseInterval=front is Front.Ground or Front.Well?period:period/Samples,
            Contact=new ContactRule(K.None,K.None,guard),
            ContactEvents=[new(K.Released|K.Pulse,Step,emits:K.Actor)],
            Effects=guard<=0?effects:[..effects,new(K.Intercepted,Collect)]
        };
    }

    /// <summary>为已到手的冲击留一个短暂的向心回卷。</summary>
    private static void Collect(SpellEffectContext e)
    {
        var pulse=((WorldSpellCast)e.World).PulseFor(e.Part);
        pulse.Contact=e.Result.Point;
        pulse.Age=e.Part.Frame.Age;
        pulse.Delivered+=e.Result.Amount;
    }

    /// <summary>收拳与再出拳各自按本拍时间取样。</summary>
    internal float Motion(float age) => Min(.999f,Repeat(age/period,1));

    /// <summary>刀浪和声场各自使用登记的半角。扩势时可放宽锋面，也可完整环身。</summary>
    private float Limit => !form.Wide&&!form.Giant ? aperture :
        !directional ? -1 : Max(-1,aperture-(form.Giant?.54f:.32f));

    /// <summary>身体实触、拉开弹奏、近处吞招各自适用的距离。</summary>
    internal int Preference(int weight,float distance) => front switch
    {
        Front.Thrust=>distance<=reach+.35f?weight+49:0,
        Front.Ripple=>distance>2f?weight+25:weight/2,
        Front.Well=>distance<reach*.66f?weight+12:weight/2,
        Front.Thread=>distance>=1.5f && distance<=reach?weight+13:weight/2,
        Front.Inward=>distance>reach*.42f?weight+17:weight/2,
        _=>weight+14
    };

    /// <inheritdoc />
    public (float Min,float Max) StraightReach(Vector3 size) => (0,reach);

    /// <summary>将实际扫过的下一段交给共用闪避、格挡与回手。读时钟和几何，不预扣接触。</summary>
    public bool TryRead(WorldSpellCast cast,SpellInstance part,Vector2 foot,out Vector3 from,
        out Vector3 to,out float lead,out float width)
    {
        Vector2 root=cast.Foot, axis=part.Step.Forward;
        Vector2 delta=foot-root;
        float d=delta.magnitude;
        float r=Radius(part.Frame);
        float elapsed=cast.Visuals.Clock-part.Step.Start-part.PausedSeconds;
        int beat=Max(0,FloorToInt(elapsed/period));
        from=to=cast.Foot+Vector3.forward*.58f;
        lead=width=0;
        if (beat>=beats || front is Front.Ground or Front.Well || d<.01f || d>r+1) return false;
        float t;
        if (front==Front.Thrust)
        {
            float side=Vector2.Dot(delta,Vector2.Perpendicular(axis));
            bool cross=form.Sweep || sweeping;
            int sign=(beat&1)==0?1:-1;
            t=cross?Clamp(.415f-.24f*Atan2(sign*side,Vector2.Dot(delta,axis)),.21f,.72f):.46f;
            width=.34f+r*(form.Giant?.28f:.18f);
            if(stroke.Shaped)
            {
                if(Vector2.Dot(delta,axis)<-.08f || !stroke.Forecast(axis,delta,r,width,sign,cross,
                    elapsed/period-beat,Samples,out t,out var contact))return false;
                to+=(Vector3)contact;
            }
            else to+=(Vector3)Hand(axis,Vector2.Perpendicular(axis),r,t,sign,cross);
        }
        else if (front is Front.Thread or Front.Line)
        {
            width=aperture*(form.Wide?1.68f:1);
            t=4f/Samples;
            to+=(Vector3)(axis*r);
        }
        else
        {
            if (Limit>-.999f && Vector2.Dot(delta,axis)<Limit*d) return false;
            width=r*(form.Back?.08f:.046f)+.22f;
            t=front==Front.Inward?1-d/r:d/r;
            if (t<0 || t>1)return false;
            if (form.Back)t=elapsed-beat*period>period*.5f?1-t*.5f:t*.5f;
            var start=from;
            to=start+(Vector3)delta;
            from=to-(Vector3)(delta.normalized*(front==Front.Inward?-.47f:.47f));
        }
        lead=(beat+t)*period-elapsed;
        return lead>.04f && lead<.76f && GroundCoverageV4.Clear(cast,root,foot,true);
    }

    /// <summary>在同一战场跟随施术者，方向取出手时的朝向，不能随意转到背后。</summary>
    public Vector3 PositionAt(WorldSpellCast cast,SpellInstance part,float age,Vector3 planned) =>
        Attached?cast.Foot:planned;

    /// <summary>接触与画稿共同使用的半径。</summary>
    private float Radius(in SpellFrame frame)
    {
        float maximum=reach*Clamp(Sqrt(frame.DetailScale),.85f,front==Front.Thrust?1.3f:1.16f);
        if(front!=Front.Thrust||!stroke.Shaped)return maximum;
        // 咬、勾和扫的着力处在末端。贴身会收肘，隔远才伸直，不能让巨相的爪尖越过眼前的人。
        // 取已经瞄好的位置。对手后退或横移不会牵着手转弯，仍须在这一拍擦到对手。
        float forward=Vector2.Dot((Vector2)(frame.Aim-frame.Position),frame.Forward);
        return Clamp(forward+.12f,Min(maximum,.68f),maximum);
    }

    /// <inheritdoc />
    public override SpellVolume Measure(in SpellFrame frame)
    {
        float r=Radius(frame);
        if (front==Front.Well) r*=.63f;
        return new(frame.Position+Vector3.forward*.66f,new(r,r,front==Front.Well?1.6f:.71f),frame.Forward,true);
    }

    /// <summary>相邻两拍交界处，手程和依附其上的纹饰从同一侧翻转。</summary>
    private float Progress(float age,out int beat)
    {
        beat=Min(beats-1,FloorToInt(age/period));
        return Clamp01(age/period-beat);
    }

    /// <summary>实伤那一瞬的手程横向变化让余劲顺刃翻起。留住原器色，亮芯沿用这门术的实际五行。</summary>
    internal float ContactSweep(in SpellFrame frame,in SpellSourceRuntime.Ink light,out SpellSourceRuntime.Ink surface)
    {
        surface=new(color.Edge,color.Base,color.Mid,color.Lit,light.Wisp,light.Flash);
        float t=Progress(frame.Age,out int beat);
        int hand=(beat&1)==0?1:-1;
        bool sweep=form.Sweep||sweeping;
        var prior=stroke.At(Vector2.right,Vector2.up,1,Max(0,t-.07f),hand,sweep);
        var current=stroke.At(Vector2.right,Vector2.up,1,t,hand,sweep);
        return Clamp((current.y-prior.y)*2.51f,-1,1);
    }

    /// <summary>术式半径还用于警戒和搜敌，纹饰只能落在这一拍实际铺开的锋面、手尖或河头。</summary>
    internal override SpellVolume? Ornament(in SpellFrame frame,ISpellBrush brush)
    {
        var cast=(brush as WorldSpellBrush)?.Cast;
        var state=cast?.ReadPulse(frame.Seed);
        var axis=state?.Facing??frame.Forward;
        float t=Progress(frame.Age,out int beat);
        float r=Radius(frame);
        Vector2 centre=frame.Position;
        float width=Clamp(r*.067f,.18f,.43f),lift=.54f;
        switch(front)
        {
            case Front.Thrust:
                if(!stroke.Active(t))return null;
                centre+=stroke.At(axis,Vector2.Perpendicular(axis),r,t,(beat&1)==0?1:-1,form.Sweep||sweeping);
                break;
            case Front.Ripple:
            case Front.Inward:
                float u=Wave(t,form.Back);
                float turn=Sin(frame.Age*3.1f)*Acos(Clamp(Limit,-1,1))*.47f;
                var normal=axis*Cos(turn)+Vector2.Perpendicular(axis)*Sin(turn);
                centre+=normal*(r*(front==Front.Inward?1-u:u));
                break;
            case Front.Line:
            case Front.Thread:
                if(state?.Fired!=true || state.Turn!=beat+1 || t>.82f)return null;
                var end=ThreadEnd(cast,state,centre,r);
                if((end-centre).sqrMagnitude<.001f)return null;
                centre=Vector2.Lerp(centre,end,InverseLerp(.24f,.77f,t));
                break;
            case Front.Ground:
                if(state?.Flow?.LeadingCell is not { } tip)return null;
                centre=tip;
                lift=.16f;
                width=.23f;
                break;
            case Front.Well:
                float a=frame.Age*2.7f;
                centre+=new Vector2(Cos(a),Sin(a))*(r*.55f);
                break;
        }
        return new SpellVolume((Vector3)centre+Vector3.forward*lift,new(width,width*.63f,.23f),axis,true);
    }

    /// <summary>从蓄力到打实较快，回收略慢。横扫以转腰的弧度计算拳端。</summary>
    internal static Vector2 Hand(Vector2 x, Vector2 y,float r,float phase,int side,bool sweep)
    {
        float thrust=phase<.46f?SmoothStep(0,1,phase/.46f):1-SmoothStep(0,1,(phase-.46f)/.54f);
        float angle=sweep?Lerp(1.36f,-1.36f,SmoothStep(0,1,phase/.83f))*side:side*.12f*(1-thrust);
        return (x*Cos(angle)+y*Sin(angle))*r*(.23f+(sweep?.56f:.77f)*thrust)+y*(side*r*.16f*(1-thrust));
    }

    /// <summary>可折返的脉冲。每次过境只作用一次。</summary>
    internal static float Wave(float phase,bool back) =>
        back?1-Abs(phase*2-1):phase;

    /// <summary>每一拍首个有效取样才调度后招。受惊停拍和收势的空拍均不发出。</summary>
    internal bool Accents(SpellEffectContext effect)
    {
        if (effect.Part.Ended || ((WorldSpellCast)effect.World).ReadPulse(effect.Part.Step.Index) is not { } pulse)
            return false;
        int samples=front is Front.Ground or Front.Well ? 1 : Samples;
        int n=pulse.Count-1;
        return n>=0 && n<beats*samples && n%samples==0;
    }

    /// <summary>按正式时钟发出接触。长帧可跨越多拍，按每个约定时刻结算。</summary>
    private void Step(SpellEffectContext effect)
    {
        var cast=(WorldSpellCast)effect.World;
        var part=effect.Part;
        var pulse=cast.PulseFor(part);
        pulse.Facing=part.Step.Forward;
        int n=pulse.Count++;
        int samples=front is Front.Ground or Front.Well?1:Samples;
        int beat=n/samples;
        if (beat>=beats) return;
        if (Attached && (cast.Local==null && (cast.PresentAuthor is not { } person || !person.isAlive() ||
                CombatControl.BlocksCast(person)) || cast.Local!=null && cast.LocalCaster?.Active!=true ||
            !releaseOnBreak && ArtRoot.For(part.Recipe)?.Rhythm==true && cast.PresentAuthor is { } singer &&
            (!PracticeResponse.Current(singer.GetExtend(),out var tune)||tune.Recovery>0)))
        {
            part.Ended=true;
            return;
        }
        var origin=Attached?(Vector2)cast.Foot:(Vector2)part.Step.Origin;
        Vector2 x=part.Step.Forward, y=Vector2.Perpendicular(x);
        float radius=Radius(part.Frame);
        float phase=(n%samples)/(float)samples;
        int side=(beat&1)==0?1:-1;
        if(front==Front.Thrust&&!stroke.Active(phase))return;
        // 已经离体的波前走完本拍。再发一拍或仍要借臂、借翼、借尾着力时必须还能出力。
        if((front is Front.Thrust or Front.Line or Front.Thread || n%samples==0) &&
            !cast.Supported(part.Recipe))
        {
            part.Ended=true;return;
        }
        if (front==Front.Ripple && phase==0 && beat==0) return;
        if (front is Front.Thread or Front.Line)
        {
            // 沿固定出手方向取最近的通路，吸取只认先扣住的对象。退离、转身或隔墙便会落空。
            if (phase < .27f || phase > .78f || pulse.Turn == beat + 1) return;
            if (!form.Back && phase > .46f) return;
            pulse.Turn = beat + 1;
            Trace(cast,effect,pulse,origin,x,radius,aperture*(form.Wide?1.68f:1));
            return;
        }
        if (front==Front.Ground)
        {
            pulse.Flow??=new Floodplain(origin,x,radius,form);
            pulse.Flow.Advance(cast,beat,beats,pulse.Loss);
        }
        int turn=beat*2+(front is Front.Ripple or Front.Inward && form.Back && phase>.5f?1:0);
        if (pulse.Turn!=turn) { pulse.Struck?.Clear();pulse.Turn=turn; }
        Vector2 tip=stroke.At(x,y,radius,phase,side,form.Sweep||sweeping);
        Vector2 last=stroke.At(x,y,radius,Max(0,phase-1f/samples),side,form.Sweep||sweeping);
        foreach (var enemy in cast.Opponents(origin,radius+1,part.Step.TargetId))
        {
            if (pulse.Struck?.Contains(enemy.Id)==true || !cast.Allows(enemy.Foot,part.Step.FollowPermission))continue;
            Vector2 delta=(Vector2)enemy.Foot-origin;
            float d=delta.magnitude;
            if (front==Front.Thrust)
            {
                if (enemy.Foot.z>1.45f || Vector2.Dot(delta,x)<-.08f) continue;
                float size=.34f+radius*(form.Giant?.28f:.18f);
                if(!StrikePath.Hits(last,tip,delta,size,phase))continue;
            }
            if (front is Front.Ripple or Front.Inward)
            {
                if (Limit>-.999f && Vector2.Dot(delta,x)<Limit*d || enemy.Foot.z>1.9f) continue;
                float wave = Wave(phase,form.Back);
                if (front==Front.Inward) wave=1-wave;
                if (Abs(d-radius*wave)>radius*(form.Back?.08f:.046f)+.22f) continue;
            }
            if (front==Front.Well && (d>radius||d<.28f)) continue;
            if (front==Front.Ground)
            {
                if (enemy.Foot.z>.32f|| !pulse.Flow.Wet(enemy.Foot) || (beat%3!=0 && !form.Again)) continue;
            }
            else if (!GroundCoverageV4.Clear(cast,origin,enemy.Foot,true)) continue;
            (pulse.Struck??=new()).Add(enemy.Id);
            Vector3 lift=Vector3.forward*.58f;
            if (front!=Front.Ground && cast.FindScreen((Vector3)origin+lift,enemy.Foot+lift,.06f,out var block))
            {
                block.Confirm(part.ContactForce);
                continue;
            }
            effect.Emit(new SpellEvent(K.Actor,enemy.Foot,enemy.Id,direction:delta.normalized,
                subject:SpellSubject.Actor,recipientFoot:enemy.Foot));
        }
    }

    /// <summary>一次穿线可以扫过数人，牵丝只连最近一人。中途挡面只承受一次来力。</summary>
    private void Trace(WorldSpellCast cast, SpellEffectContext effect, FieldPulse pulse, Vector2 origin,
        Vector2 x, float distance, float width)
    {
        var part=effect.Part;
        Vector3 lift=Vector3.forward*.62f;
        Vector2 tip=origin+x*distance;
        for (float at=.32f; at<distance; at+=.32f)
        {
            if (GroundCoverageV4.Clear(cast,origin+x*(at-.32f),origin+x*at,true)) continue;
            distance=Max(0,at-.32f);
            tip=origin+x*distance;
            break;
        }
        long target=0;
        Vector3 contact=default;
        var options=cast.Opponents(origin,distance+width,part.Step.TargetId);
        foreach (var enemy in options)
        {
            Vector2 delta=(Vector2)enemy.Foot-origin;
            float along=Vector2.Dot(delta,x);
            if (along<=0 || along>distance || enemy.Foot.z>1.85f ||
                Abs(Vector2.Dot(delta,Vector2.Perpendicular(x)))>width ||
                !cast.Allows(enemy.Foot,part.Step.FollowPermission) ||
                !GroundCoverageV4.Clear(cast,origin,enemy.Foot,true)) continue;
            if (front==Front.Thread)
            {
                if (target!=0 && along>=distance) continue;
                target=enemy.Id;
                contact=enemy.Foot;
                distance=along;
                tip=enemy.Foot;
            }
            else
            {
                if (cast.FindScreen((Vector3)origin+lift,enemy.Foot+lift,.06f,out _)) continue;
                effect.Emit(new SpellEvent(K.Actor,enemy.Foot,enemy.Id,direction:x,recipientFoot:enemy.Foot));
            }
        }
        if (cast.FindScreen((Vector3)origin+lift,(Vector3)tip+lift,.06f,out var block))
        {
            tip = Vector2.Lerp(origin,tip,block.Fraction);
            block.Confirm(part.ContactForce);
            target=0;
        }
        pulse.Delivered=0;
        if (target!=0) effect.Emit(new SpellEvent(K.Actor,contact,target,direction:x,recipientFoot:contact));
        pulse.Tether=target;
        pulse.End=tip;
        pulse.Fired=true;
    }

    /// <summary>穿线保持出手时的截点。牵丝随本场真的受力者移动，越界、离场或断线不能再把人牵回来。</summary>
    private static Vector2 ThreadEnd(WorldSpellCast cast,FieldPulse pulse,Vector2 from,float reach)
    {
        if (pulse.Tether==0)return pulse.End;
        var target=new SpellOperations.Recipient(cast,pulse.Tether);
        if (!target.Alive || cast.Local==null && ModClass.I.SubWorldManager.IsAway(target.Person)) return from;
        Vector2 end=target.Foot;
        if ((end-from).sqrMagnitude>(reach+.25f)*(reach+.25f) || !cast.Allows(end))return from;
        return end;
    }

    /// <summary>收回物件只能取决于真正取得的物资、气血或牵引，空接触只留下引线。</summary>
    internal bool DrawsIn => front==Front.Thread;

    /// <summary>按原序号恢复地表，地块连通性仍从恢复后的本场重新查。</summary>
    internal void Restore(WorldSpellCast cast,SpellInstance part,SpellFlightArchive.Member saved)
    {
        if (Attached || saved.Placed<0 || saved.Placed>beats+1 ||
            !(saved.Fed>=0 && saved.Fed<=40) || !(saved.PaidBack>=0 && saved.PaidBack<=2))
            throw new InvalidOperationException("流域进度或回补量无效");
        var state=cast.PulseFor(part);
        state.Count=saved.Placed;
        state.Loss=saved.Fed;
        state.Delivered=saved.PaidBack;
        state.Facing=part.Step.Forward;
        state.Flow=new Floodplain(part.Step.Origin,part.Step.Forward,Radius(part.Frame),form);
        if (saved.Placed>0) state.Flow.Advance(cast,Min(beats-1,saved.Placed-1),beats,state.Loss);
    }

    /// <inheritdoc />
    /// <summary>附着在实际受体的余势，只在事件确认后送出，画稿不持有受击者。</summary>
    public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
    {
        if(response==null || (respondTo&result.Kind)==0 || brush is not WorldSpellBrush world)return;
        var at=result.RecipientFoot??(Vector2)result.Point;
        var axis=result.DirectionOr(frame.Forward);
        world.After(response,new InkPose(at,axis,Vector2.Perpendicular(axis),0,0,
            Clamp(Sqrt(frame.DetailScale),.83f,1.6f),frame.Seed),color,.42f,3);
    }

    public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,true);
    /// <inheritdoc />
    public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,false);

    /// <summary>只传数值快照。落点、手臂、回波与断流均随本场时间更新。</summary>
    private void Paint(in SpellFrame f,ISpellBrush brush,bool prep)
    {
        if (brush is not WorldSpellBrush world) return;
        var state=world.Cast?.ReadPulse(f.Seed);
        var at=InkPose.Project(f.Position);
        if (Attached && (form.Giant || front is Front.Thrust or Front.Thread or Front.Line) && world.Cast is { } live)
        {
            // 近身起势在腰侧让出真刃。重新立定时随收势回位，远法不夺常驻形体。
            float need=form.Giant ? front==Front.Thrust?1:.73f : front==Front.Thrust?.79f:.56f;
            float room=prep?SmoothStep(0,1,Min(1,f.Progress*1.86f)):1-SmoothStep(0,1,InverseLerp(.68f,1,f.Progress));
            Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(live.PresentAuthor,live.Local,need*room);
        }
        float r=Radius(f);
        float age=prep?0:f.Age;
        float phase=Progress(age,out int beat);
        if(prep)phase=Brushwork.Wind(f.Progress,f.Tension);
        float alpha=prep?f.Progress:Clamp01((beats*period+.12f-age)*6);
        var flags=(form.Giant?1:0)|((form.Sweep || sweeping)?2:0)|(form.Back?4:0)|(form.Wide?8:0);
        if(front==Front.Thread&&state is { Tether:not 0 }&&state.Turn==beat+1)flags|=16;
        var dir=state?.Facing??f.Forward;
        Vector2 section=front is Front.Thread or Front.Line
            ? state?.Fired==true && state.Turn==beat+1 ? ThreadEnd(world.Cast,state,f.Position,r)-(Vector2)f.Position : Vector2.zero
            : front is Front.Ripple or Front.Inward ? new Vector2(Limit,front==Front.Inward?1:0)
            : state!=null && state.Delivered>0?(InkPose.Project(state.Contact)-at)*Clamp01(1-(age-state.Age)*2.8f):default;
        var side=Vector2.Perpendicular(dir);
        Vector2 tip=default;
        InkPath trail=null;
        if(front==Front.Thrust)
        {
            int hand=(beat&1)==0?1:-1;
            bool sweep=form.Sweep||sweeping;
            tip=stroke.At(dir,side,r,prep?0:phase,hand,sweep);
            // 横扫的刃光与碰撞共用同一段手程。长帧补回已走过的五个时点，不跨到上一手。
            if(!prep&&sweep&&stroke.Shaped)
            {
                trail=world.Spine(f.Seed);
                trail.Begin();
                for(int i=1;i<=5;i++)
                    trail.Push(stroke.At(dir,side,r,Max(0,phase-i*.042f),hand,true));
            }
        }
        var pose=new InkPose(at,dir,side,f.Age,phase,r,f.Seed,
            new(beat,state?.Delivered??0),actionAge:prep?-1:age,working:alpha,contents:flags,
            section:section,tension:f.Tension,stroke:tip,path:trail);
        if (state?.Flow is { } field) field.Paint(world,pose,ink,color);
        else if (front!=Front.Ground || prep) world.Figure(ink,pose,color,r*2+4);
    }
}
