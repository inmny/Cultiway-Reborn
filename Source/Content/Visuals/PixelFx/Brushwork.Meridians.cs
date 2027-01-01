using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>悬丝、授气、接骨与回阳以实际接收者为中心。诊脉与复查读取同一份手记。</summary>
internal static partial class Brushwork
{
    /// <summary>握针、落针和退针由同一根针的两端给出，针柄有金丝绕缠。</summary>
    private static void Needle(InkLines l,Vector2 tip,Vector2 tail,float w,in Pigment c,float a,bool rear=false)
    {
        var n=Vector2.Perpendicular((tail-tip).normalized)*w;
        var grip=Vector2.Lerp(tip,tail,.67f);
        l.Line(tip,tail,.087f*w+.066f,"#1c253c",a,rear);
        l.Line(tip+n*.11f,tail+n*.11f,.078f,c.Core,a,rear);
        l.Line(grip,tail,.43f*w,"#b16d29",a,rear);
        for(int j=0;j<4;j++)
        {
            var q=Vector2.Lerp(grip,tail,j/4f);
            l.Line(q-n*.19f,q+n*.19f,.077f,"#fff197",a,rear);
        }
        l.Spot(tail,.26f*w,c.Fleck,a,rear);
    }

    /// <summary>脉动只沿起止两点走动。气路与旁边一缕微弱的回气有先后。</summary>
    private static void Channel(InkLines l,Vector2 from,Vector2 to,float t,float force,
        in Pigment c,float a)
    {
        Vector2 d=to-from,side=Vector2.Perpendicular(d.normalized);
        var bend=side*(.29f+.16f*Sin(6*t));
        Strand(l,from,to,bend,.038f,t,.08f+.09f*force,c.Base,a);
        for(int i=0;i<3;i++)
        {
            float f=Clamp01(t*1.61f-.26f*i);
            if(f<=0||f>=1)continue;
            var q=from+d*f+bend*(4*f*(1-f));
            l.Part(q.y-to.y);
            Gloss(l,q,(.094f+.126f*force)*(1-.19f*i),.81f,c,a);
        }
    }

    /// <summary>葫芦的重腹、细腰、葫芦嘴和绶带可随倾角移动。</summary>
    private static void Flask(InkLines l,Vector2 at,Vector2 up,float r,float t,in Pigment c,float a)
    {
        var y=Vector2.Perpendicular(up);
        var neck=at+up*(.89f*r);
        Gloss(l,at,.71f*r,1.03f,c,a);
        Gloss(l,neck,.44f*r,1.06f,c,a);
        var mouth=neck+up*r*.54f;
        l.Line(neck+up*.28f*r,mouth,.28f*r,c.Base,a);
        l.Line(mouth-y*.23f*r,mouth+y*.23f*r,.134f,c.Lit,a);
        var knot=neck-up*.32f*r;
        l.Line(knot-y*.49f*r,knot+y*.49f*r,.116f,"#bb3a2f",a);
        Knot(l,knot-y*.41f*r,r*.14f,.51f,Pigment.Flame,a);
        var loose=knot-y*.57f*r;
        Strand(l,loose,loose+new Vector2(.29f*Sin(7*t),-.95f)*r,y*.21f*r,.07f,t,.099f,"#ff5a47",a);
    }

    /// <summary>金针在针尖反光，后跟一缕蓝线；疗伤或截咒直到回执时才分流。</summary>
    internal static void PassingGold(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        var tip=p.At+p.X*r;
        Trail(l,p,2.29f*r,.11f*r,c,p.Working,.21f);
        Needle(l,tip,p.At-p.X*(1.87f*r),.81f*r,c,p.Working,p.Behind);
        Glint(l,tip,r*.46f,.28f+3*p.Time,c,p.Working,p.Behind);
    }

    /// <summary>望诊切一缕悬丝，投药才移出小瓶，回访读的是原病人此时的实效。</summary>
    internal static void TakePulse(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var wrist=p.At+new Vector2(-.51f,.87f);
        var paper=wrist+new Vector2(-.71f,-.39f);
        Scroll(l,paper,new(.51f,.13f),new(0,.91f),.1f,.07f,a);
        Inscribe(l,paper+Vector2.up*.47f,Vector2.right*.48f,Vector2.up*.42f,t,c.Edge,a);
        if(t==0)return;
        var to=p.At+p.Section+Vector2.up*.68f;
        var check=(PracticeStep)p.Contents;
        if((check&PracticeStep.Delivered)!=0)
        {
            var dose=Vector2.Lerp(wrist,to,Window(t,.04f,.87f))+Vector2.up*(.83f*Sin(PI*t));
            Flask(l,dose,Turn(Vector2.up,t-.5f),.51f,p.Time,Pigment.Bronze,a);
        }
        else
        {
            Channel(l,to,wrist,t,.37f,c,a);
            l.Part(p.Section.y);
            if((check&PracticeStep.Effective)!=0)
                Glint(l,to,.56f*Sin(PI*t),.51f,c,a);
            else Palm(l,to,Turn(Vector2.up,.54f),.41f,1-t,1,c,a);
        }
    }

    /// <summary>布带从外端绕入，在落脚处前后穿插。宽边有暗缝，扣到最后才露出线结。</summary>
    private static Vector2 Binding(InkLines l,Vector2 at,Vector2 across,Vector2 depth,Vector2 advance,
        float turns,float progress,float width,float foot,in Pigment c,float a)
    {
        int steps=l.Detail>.36f?27:14;
        float extent=2*PI*turns;
        var last=at+across;
        for(int i=1;i<=steps;i++)
        {
            float u=Min(progress,i/(float)steps);
            float phase=u*extent;
            float side=Sin(phase);
            var next=at+across*Cos(phase)+depth*side+advance*u;
            l.Part(foot+side*.29f);
            l.Line(last-Vector2.up*width*.36f,next-Vector2.up*width*.36f,width*1.23f,c.Edge,a);
            l.Line(last,next,width,side>0?c.Mid:c.Lit,a);
            if(l.Detail>.28f && side<.11f)
                l.Line(last+Vector2.up*width*.24f,next+Vector2.up*width*.24f,width*.38f,c.Core,a*.87f);
            last=next;
            if(u>=progress)break;
        }
        l.Part(foot-.34f);
        return last;
    }

    /// <summary>先踏脉止住出血，白绫从指腹放出，绕至伤口后，末端回挑压住朱结。</summary>
    internal static void Gauze(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=Clamp(p.Scale,.87f,1.47f);
        float pass=Window(t,0,.36f);
        var silk=new Pigment("#40223b","#942e42","#c86954","#ffdec4","#fffde7","#f79c69");
        var hand=p.At+p.X*.47f+Vector2.up*.91f;
        var wound=p.At+p.Section+Vector2.up*.47f;
        var drive=Vector2.Lerp(hand,wound,pass)+Vector2.up*(.94f*Sin(PI*pass));
        float foot=p.Section.y*pass;
        l.Part(foot-.31f);
        if(pass<1)
        {
            var end=Vector2.Lerp(hand,drive,.61f)-Vector2.up*(.36f+.21f*Sin(PI*pass));
            Spine(l,drive,end,-p.X*.39f,.136f*r,silk,a);
            Gloss(l,drive,.29f*r,1,silk,a);
        }
        if(t>.29f)
        {
            float turn=Window(t,.29f,.79f);
            var finish=Binding(l,wound,new(.83f*r,.15f),Vector2.up*.269f*r,
                Vector2.up*.43f,1.82f,turn,.192f*r,p.Section.y,silk,a);
            float tie=Window(t,.69f,.87f);
            if(tie>0)
            {
                var loose=finish+new Vector2(.55f*r,.38f*Sin(t*14.7f));
                Spine(l,finish,loose,Vector2.up*.21f,.103f*r,silk,a*tie);
                Knot(l,finish,.32f*r,tie,Pigment.Flame,a*tie);
            }
        }
        var finger=drive+new Vector2(.54f*r,.47f)*(1-Window(t,.17f,.53f));
        if(t<.62f)Palm(l,finger,Vector2.left,.52f*r,.57f+.43f*pass,-1,Pigment.Bronze,a*(1-Window(t,.43f,.62f)));
        if(pass>.47f)Gloss(l,wound,.23f*(1-t),1,c,a);
    }

    /// <summary>两节玉骨各自转正。竹片从左右夹住旧伤，最后一圈青绳才勒紧，不遮病人的脸。</summary>
    internal static void Splints(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=Clamp(p.Scale,.86f,1.31f),pass=Window(t,.01f,.37f);
        float set=Window(t,.25f,.63f);
        float sign=p.X.x<0?-1:1;
        var hand=p.At+new Vector2(sign*.66f,.94f);
        var along=Turn(Vector2.up,sign*.36f);
        var across=Vector2.Perpendicular(along);
        var joint=Vector2.Lerp(hand,p.At+p.Section+new Vector2(-sign*.59f,.77f),pass)
            +Vector2.up*(Sin(PI*pass)*1.1f);
        float foot=p.Section.y*pass;
        l.Part(foot-.31f);
        for(int j=-1;j<=1;j+=2)
        {
            var axis=Turn(along,j*.69f*(1-set));
            var toe=joint+axis*(j*.17f*(1-set));
            Bone(l,toe,toe+axis*(j*.58f*r),.124f*r,Pigment.Glass,a);
            float fold=Window(t,.39f,.69f);
            var d=Turn(along,j*(1-fold)*.31f);
            var block=joint+across*(j*r*(.32f+.58f*(1-fold)));
            var root=block-d*(.73f*r);
            var top=block+d*(.66f*r);
            Spine(l,root,top,across*(j*.044f),r*.125f,c,a,false,.84f);
            for(int h=-1;h<=1;h+=2)
            {
                var notch=block+d*(h*r*.39f);
                l.Line(notch-across*.124f,notch+across*.124f,.086f,c.Edge,a*.91f);
            }
        }
        if(t>.47f)
        {
            var tail=Binding(l,joint-along*.34f,across*(.51f*r),along*.116f,along*.61f,
                1.79f,Window(t,.47f,.84f),.107f,foot,Pigment.Jade,a);
            if(t>.74f)Knot(l,tail,.29f*r,Window(t,.74f,.91f),Pigment.Jade,a);
        }
    }

    /// <summary>拔毒先探入，再把已经解去的毒珠从穴位挑出。</summary>
    internal static void Lancet(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.11f,.84f),a=p.Working;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up;
        l.Part(q.y-1-p.Ground);
        var point=q+new Vector2(-.53f,.91f)*t;
        Needle(l,point,point+new Vector2(-.61f,.93f),.36f,c,a);
        if(t<=0)return;
        Strand(l,q,point,Vector2.left*.17f,.031f,p.Time,.093f,c.Lit,a);
        Gloss(l,point,.22f+.12f*t,.81f,c,a);
    }

    /// <summary>渡气双掌面向对方，收多少灵力便亮几分，回流一端不另算给付。</summary>
    internal static void BreathPassing(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+Vector2.up*.88f+p.X*.46f;
        Palm(l,q,p.X,.53f,.29f,1,c,a);
        if(t<=0)return;
        var end=p.At+p.Section+Vector2.up*.88f;
        float paid=Clamp01(p.Extrusion.x/12f);
        Channel(l,q,end,t,paid,c,a);
        Strand(l,q,end,p.Y*-.26f,.058f,p.Time,.058f,c.Fleck,.57f*a);
        l.Part(p.Section.y);
        Palm(l,end,-p.X,.52f,.74f-t*.41f,-1,c,a);
        Gloss(l,end,.37f*paid*t,.84f,c,a);
    }

    /// <summary>截脉沿合拢的两指倒刺，银针从腕外逆行，与普通飞针的离体轨迹分开。</summary>
    internal static void SeverPulse(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var root=p.At+Vector2.up*.89f;
        Palm(l,root,p.X,.71f,1-t,1,c,a);
        if(p.Section.sqrMagnitude<.01f)return;
        var end=root+p.Section;
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*(j*(.62f-.53f*Window(t,.01f,.46f)));
            Strand(l,root,end,d,.031f,p.Time,.083f,c.Base,a);
            Needle(l,end-d,end+d-p.X*.86f,.47f,c,a);
        }
        if(p.Extrusion.y>0)
            Channel(l,end,root,t,Clamp01(p.Extrusion.y/12),c,a);
    }

    /// <summary>悬壶随候倾倒，药圈由壶嘴洒下。实际疗效另取医治回执。</summary>
    internal static void SpringDraught(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        var q=p.At+Vector2.up*1.79f;
        var up=Turn(Vector2.up,2.14f*Sin(PI*t));
        l.Part(.32f);
        Flask(l,q,up,.81f,p.Time,Pigment.Bronze,a);
        var lip=q+up*1.13f;
        for(int i=0;i<5;i++)
        {
            var offset=Ray(i*1.257f+p.Time*.63f)*r*.79f;
            var end=p.At+offset;
            var bead=Vector2.Lerp(lip,end,Window(t,.14f,.87f));
            l.Part(offset.y*t);
            l.Spot(bead,.129f,c.Core,a);
            Arc(l,end,Vector2.right*.37f,Vector2.up*.17f,.27f,5.63f,.077f,c,Window(t,.57f,1)*a,true);
        }
    }

    /// <summary>药王负篓，银针按出诊、诸脉、回阳三层打开，最上境才揭开巨壶。</summary>
    internal static void HerbalGuardian(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;var q=p.At+Vector2.up*1.42f*r;
        l.Part(1);
        if(p.Seed==4)
        {
            Robe(l,q-Vector2.up*.79f*r,p.X,r*2.34f,Sin(p.Time*2)*.14f,.34f,c,a);
            Hat(l,q+Vector2.up*1.63f*r,p.X,.93f*r,p.Time,Pigment.Rock,a);
        }
        if(p.Seed>=3)
            Flask(l,q+new Vector2(1.44f,.73f)*r,Turn(Vector2.up,-.39f-p.Phase*.84f),r,p.Time,Pigment.Bronze,a);
        var fan=new RankLine(p,l.Detail<.25f?5:10);
        bool pair=p.Seed==4;
        int ribs=pair?(fan.Slots+1)/2:fan.Slots;
        float open=.29f+.17f*Window(p.Working,.32f,1);
        for(int i=0;i<fan.Slots;i++)
        {
            if(!fan.Present(i))continue;
            int side=pair&&i%2==1?1:-1;
            int index=pair?i/2:i;
            float angle=(index-.5f*(ribs-1))*open;
            var start=q+new Vector2(1.06f*side,pair?-.47f:0)*r;
            var d=Turn(Vector2.up,angle-side*(pair?.69f:.23f));
            if(fan.Slots>1)
            {
                var pin=start+d*(.28f*r);
                l.Line(start,pin,.097f,c.Mid,a);
                l.Spot(pin,.077f*r,Pigment.Bronze.Core,a);
                if(!fan.Waiting(i))continue;
            }
            Needle(l,start+d*r*(.74f+.32f*fan.Open(i)),start,.41f*r,c,a);
        }
    }

    internal static void RegainColour(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=.39f+.24f*Clamp01(p.Extrusion.x/17);
        var at=p.At+Vector2.up*t;
        for(int j=-1;j<=1;j+=2)
            Facet(l,at,at+new Vector2(j*.84f,.71f)*r,Vector2.right*.28f*r,c,1-t);
    }

    internal static void Acupoint(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Contents==(int)Core.Skills.Spells.SpellEventKind.Healed)
        { RegainColour(l,p,c);return; }
        var at=p.At+Vector2.up*1.21f;
        Needle(l,at,at+Vector2.up*.68f,.31f,c,1-p.Phase);
        Glint(l,at,.29f,p.Phase,c,1-p.Phase);
    }

    internal static void ExtractThorn(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.92f;
        Arc(l,q,Vector2.right*(.29f+p.Phase*.34f),Vector2.up*.26f,p.Phase*4,3.68f,.091f,c,1-p.Phase,false,true);
    }
}
