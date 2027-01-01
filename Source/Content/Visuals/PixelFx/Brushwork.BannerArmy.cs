using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>旗锋、阵影、号令与合击分开呈现。旗枪的阵位并不充作真实的援兵。</summary>
internal static partial class Brushwork
{
    /// <summary>枪尖、杆、缨和下垂旗面均以两端投影确定。收枪时余劲只落在长缨上。</summary>
    private static void Spearhaft(InkLines l,Vector2 butt,Vector2 tip,float width,float t,
        in Pigment c,float a,bool flag=false,bool rear=false)
    {
        var delta=tip-butt;
        if(delta.sqrMagnitude<.001f)return;
        var d=delta.normalized;
        var n=Vector2.Perpendicular(d);
        float r=Min(width,delta.magnitude*.67f);
        var joint=tip-d*.61f*r;
        l.Line(butt,joint,.189f*r,c.Edge,a,rear);
        l.Line(butt+Vector2.up*.047f,joint+Vector2.up*.047f,.097f*r,c.Lit,a,rear);
        l.Between(T.LancerTip,joint,tip,.27f*r,a,0,rear);
        var flow=-d*r*(.69f+.11f*Sin(9*t));
        var drop=Vector2.down*r*.39f+n*.21f*r;
        if(flag)
            Drape(l,joint,flow*1.39f,drop,.19f*r,t,Blood,a,3,rear);
        else
            for(int j=-1;j<=1;j++)
                Spine(l,joint,joint+flow+drop*.43f+n*.11f*r*j,n*(.11f*r*Sin(t*7+j)),r*.059f,Blood,a,rear);
    }

    /// <summary>阵中军影按盾、枪、旗各就其位，低头的盔与迈步的腿反相起落。</summary>
    private static void Sergeant(InkLines l,Vector2 toe,Vector2 direction,float r,float t,
        in Pigment c,float a,int role,bool rear=false)
    {
        var up=Vector2.up*r;
        var side=Vector2.right*Sign(direction.x)*r;
        var head=toe+up*(1.03f+.076f*Cos(t*9));
        Shade(l,toe,.57f*r,a);
        for(int j=-1;j<=1;j+=2)
        {
            var hip=toe+up*.47f+side*.097f*j;
            var foot=toe+side*(j*(.11f+.19f*Sin(t*7)))+up*(.13f*Max(0,Sin(7*t)*j));
            l.Line(hip,foot,.14f*r,c.Edge,a,rear);
            l.Spot(foot,.113f*r,c.Mid,a,rear,.53f);
        }
        if(role==2)Pennon(l,toe-side*.27f,r*1.27f,-.13f*Sign(side.x),t,c,a);
        l.Picture(T.OathPlate,head-up*.39f,r*.73f,.073f*Sin(t*7),a,rear);
        l.Picture(T.OathHelm,head,r*.61f,.073f*Sign(side.x),a,rear);
        var grip=toe+up*.69f+side*.17f;
        if(role==0)l.Picture(T.WarShield,grip,r*.69f,.16f*Sign(side.x),a,rear);
        else if(role==1)Spearhaft(l,grip-side*.29f,grip+direction*r*1.21f+up*.19f,.61f*r,t,c,a,false,rear);
    }

    /// <summary>传令的旗头先挑起，旗尾遇风张开，始终跟着本枚投送走。</summary>
    internal static void LancerBanner(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Spearhaft(l,p.At-p.X*.97f*r,p.At+p.X*.97f*r,r,p.Time,c,p.Working,true,p.Behind);
        Trail(l,p,r*3.29f,.11f*r,Blood,p.Working*.81f,.19f);
    }

    /// <summary>冲阵踏进时旗杆向前倾，脚步带起实走过的尘带。</summary>
    internal static void StandardRush(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.59f;
        Spearhaft(l,q-p.X*.71f,q+Vector2.up*(1.39f-.73f*Sin(PI*t))+p.X*(.47f+.97f*Sin(PI*t)),1.03f,p.Time,c,a,true,true);
        Trail(l,p,3.47f,.27f,c,a,.19f);
    }

    /// <summary>协防。护肩护腕自两侧扣住一块胸甲，三片甲依次从持盾者身前递到受护人身上。</summary>
    internal static void ShieldRelay(InkLines l,in InkPose p,in Pigment c)
    {
        bool raised=p.ActionAge>=0;
        float t=raised?p.Phase:0,a=p.Working,r=Min(1.68f,p.Scale);
        var baseAt=p.At+Vector2.up*.93f;
        var hand=baseAt+p.X*.75f*r;
        l.Picture(T.WarShield,hand,(1.07f+.28f*Sin(PI*t))*r,-.23f*(1-t),a);
        for(int j=0;j<3;j++)
        {
            float u=raised?Window(t,.062f*j,.49f+j*.067f):0;
            float side=j==0?0:j==1?-1:1;
            float arch=Sin(PI*u);
            var step=p.Section*u+p.Y*(side*r*.83f*arch);
            var q=baseAt+step+Vector2.up*r*(.28f*Abs(side)+1.12f*arch);
            float open=1-Window(u,.61f,1);
            var spread=Vector2.right*side*r*(.43f+.78f*open);
            l.Part(step.y+spread.y);
            if(u<.9f)Shade(l,p.At+step+spread,r*.43f,a*.81f,arch);
            var raisedPlate=q+spread;
            if(side==0)
            {
                if(raised)l.Picture(T.OathPlate,raisedPlate,r*1.27f,.23f*arch,a);
                continue;
            }
            l.Picture(T.OathPlate,raisedPlate,r*(.67f+.19f*arch),side*(.24f+.67f*open),a,side>0);
            var wrist=raisedPlate+Vector2.down*r*(.47f+.23f*arch)+spread*.18f;
            Gloss(l,wrist,r*.169f,.84f,Pigment.Bronze,a);
            if(u>.79f)l.Line(raisedPlate,wrist,.13f,c.Lit,a);
        }
    }

    /// <summary>号令。铜角从腰际举至唇边，角口反光。真正受令后，三道短波才顺队列送到同袍。</summary>
    internal static void FieldCall(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=Min(1.59f,p.Scale),t=Max(0,p.ActionAge);
        float ready=p.ActionAge<0?p.Phase:1-Window(p.Phase,.67f,1);
        var root=p.At+Vector2.up*(.59f+.59f*ready);
        var forward=p.X.sqrMagnitude>.01f?p.X:Vector2.right;
        var bend=Vector2.down*r*.56f;
        var end=root+forward*(r*1.54f)+Vector2.up*r*(.33f+.42f*ready+.061f*Sin(t*21));
        Horn(l,end,root,bend,r*.33f,c,a);
        var axis=(end-root-bend*2).normalized;
        var side=Vector2.Perpendicular(axis);
        var bell=end+axis*(.26f*r);
        var lip=side*(.43f*r);
        l.Face(end-axis*(.42f*r),bell+lip,bell-lip,c.Mid,a);
        l.Line(bell+lip,bell-lip,.19f*r,c.Core,a);
        l.Line(bell+lip*.84f,bell-lip*.84f,.11f*r,c.Edge,a);
        Strand(l,end-bend*.13f,end+Vector2.down*.87f*r,-forward*.13f*r,.09f,8*p.Time,.11f,Blood.Mid,a);
        if(p.ActionAge<0)return;
        for(int i=0;i<3;i++)
        {
            float u=Window(p.Phase,i*.12f,.61f+.15f*i);
            float k=Sin(PI*u);
            if(k<=.025f)continue;
            var wave=Vector2.Lerp(bell,root+p.Section,u)+Vector2.up*(.47f*k);
            var width=(.61f+.57f*u)*r;
            l.Part(p.Section.y*u);
            Arc(l,wave,forward*width*.51f,p.Y*width,-1.36f,2.72f,.132f,c,a*k,false,true,width*p.Y.y);
        }
    }

    /// <summary>合击只有一个真正锁定的受力点，战友是否响应和兵器为何仍由本场邀请决定。</summary>
    internal static void SignalRush(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*1.11f;
        var end=q+p.Section;
        l.Picture(T.WarFlag,q,.91f,.33f*Sin(t*6),a);
        if(p.Section.sqrMagnitude<.01f)return;
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*(j*.34f);
            var toe=Vector2.Lerp(q,end,Window(t,.27f,.71f))+d;
            l.Line(q+d,toe,.091f,c.Lit,a);
            Facet(l,toe-p.X*.47f,toe+p.X*.21f,d*.53f,c,a);
        }
    }

    /// <summary>粗木横梁扣住交叉桩，铁尖与绑绳随受击的一节回压，侧面也能看到木脚前后落地。</summary>
    internal static void Caltrops(InkLines l,in InkPose p,in Pigment c)
    {
        var f = new Facing(p);
        if (f.High.y < .037f) return;
        int count = Clamp(RoundToInt(f.Across.magnitude*1.82f),4,10);
        var span = f.Across/count;
        var timber = Pigment.Rock;
        for (int i=0;i<count;i++)
        {
            int j=f.Across.y>0?count-1-i:i;
            float u = (2*j+1f)/count-1;
            float hit=f.Dent(u);
            var toe=f.Pin(l,u,0);
            var post = toe+f.High*.37f-f.Depth*hit*.61f;
            var reach = f.Depth*.94f+span*(j%2==0?.37f:-.37f);
            Slab(l,post,span,f.Depth*.43f,f.High*.11f,timber,1);
            for (int k=-1;k<=1;k+=2)
            {
                var shift = reach*k;
                var tip = toe+shift+f.High*(k==1?.91f:.78f)-f.Depth*hit;
                var butt=toe-shift;
                var head=Vector2.Lerp(butt,tip,.79f);
                l.Part((butt-f.At).y);
                l.Line(butt,head,.243f,timber.Edge,1);
                l.Line(butt,head,.15f,timber.Mid,1);
                Spearhaft(l,butt,tip,.68f,p.Time,timber,1);
                l.Line(head,tip,.067f,c.Core,.87f);
            }
            var tie = post + f.Depth*.82f;
            l.Part((tie-f.At).y-f.High.y*.37f);
            var rope = Vector2.up*.136f;
            l.Line(tie-rope-span*.24f,tie+rope+span*.24f,.102f,c.Core,.82f);
            l.Line(tie-rope+span*.24f,tie+rope-span*.24f,.106f,c.Lit,.93f);
            if (hit>0) Glint(l,tie,.28f,p.Time,c,hit);
        }
    }

    /// <summary>疾风旗在受术者处展开，旗绸取身前到身后的斜向。</summary>
    internal static void SpeedStandard(InkLines l,in InkPose p,in Pigment c)
    {
        bool raised=p.ActionAge>=0;
        float a=p.Working,r=Min(1.67f,p.Scale),t=p.Time;
        float u=raised?Window(p.Phase,0,.34f):0;
        var foot=p.At+p.Section*u+p.X*r*.62f;
        l.Part(foot.y-p.Ground);
        var heel=foot+Vector2.up*r*(.34f+.89f*Sin(PI*u));
        var head=heel+Vector2.up*(r*(1.47f+.29f*u))+p.X*(.4f+.22f*Sin(t*8))*r;
        Shade(l,foot,r*.81f,a);
        l.Line(heel,head,.137f,c.Edge,a);
        l.Line(heel+Vector2.right*.079f,head+Vector2.right*.079f,.089f,c.Lit,a);
        Facet(l,head,head+(head-heel)*.29f,Vector2.right*r*.13f,Pigment.Bronze,a);
        float run=Sign(p.X.x);
        var streamer=Vector2.left*run*r*(1.51f+.63f*u);
        Drape(l,head,streamer,Vector2.down*r*.83f,.44f*r,t*1.33f,c,a,3);
        for(int j=0;j<3;j++)
        {
            var root=head-Vector2.up*j*.32f*r;
            var bow=Vector2.up*(r*(.13f+.079f*j));
            var edge=root+streamer*(1.49f-j*.21f)+bow*Sin(t*9+j);
            Strand(l,root,edge,bow,r*.17f,t*13-j,.103f*r,j==1?c.Lit:c.Fleck,a);
            if(u>=.94f)
            {
                float wind=Repeat(p.Time*1.97f+j*.34f,1);
                var track=foot-p.X*r*(wind*2.48f)+p.Y*((j-1)*.29f*r);
                l.Line(track,track+p.X*.71f,.116f,c.Lit,a*Sin(PI*wind),true);
            }
        }
    }

    /// <summary>鼓槌击实鼓面时风浪离开鼓腹，在地上推进到实际判定的位置。</summary>
    internal static void MusterDrum(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.21f;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),half=Acos(Clamp(p.Section.x,-1,1));
        l.Picture(T.WarDrum,q,1.13f+.19f*Cos(t*11),.03f,a);
        var left=q-Vector2.right*.71f+Vector2.up*.89f;
        var top=q+Vector2.up*(.31f+.63f*Sin(PI*t));
        Mallet(l,left,top,.41f,c,a);
        if(r<.17f)return;
        Arc(l,p.At,p.X*r,p.Y*r,-half,half*2,.27f,c,a,true,true);
        for(int i=-4;i<=4;i++)
        {
            var d=Turn(p.X,half*i*.21f);
            var toe=p.At+d*r;
            var high=toe+Vector2.up*(.19f+.31f*Abs(Sin(9*t+2*i)));
            Facet(l,toe-d*.21f,high,Vector2.Perpendicular(d)*.11f,c,a*.79f);
        }
    }

    /// <summary>左右军魂从阵边夹击，人物仅为阵内虚像。实际应召的同伴从各自所在的位置出发。</summary>
    internal static void Phalanx(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var front=p.X;
        var n=p.Y.normalized;
        float press=Clamp01((p.Extrusion.x+p.Phase)/6);
        for(int j=-1;j<=1;j+=2)
        for(int i=-1;i<=1;i++)
        {
            var delta=n*(i*.49f*r)+front*(j*r*(.79f-.49f*press));
            var q=p.At+delta;
            l.Part(delta.y);
            Sergeant(l,q,-front*j,Min(1.06f,r*.31f),p.Time+.23f*i,c,a,i+1,delta.y>0);
        }
    }

    /// <summary>折损的军旗向两边飘开。</summary>
    internal static void SlitPennon(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+Vector2.up*(.87f+.41f*Sin(p.Phase*PI))+p.Y*j*p.Phase;
            Fold(l,q,q-p.X*.41f,p.Y*.13f*j,p.Phase*4,Blood,1-p.Phase);
        }
    }

    /// <summary>受令者抬起一缕盔缨。</summary>
    internal static void Salute(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*(1.27f+.31f*p.Phase);
        Feather(l,q,q+new Vector2(-.31f,.47f),.19f,.26f,c,1-p.Phase);
    }

    /// <summary>命令的标记只在受伤的敌人头顶短暂出现。</summary>
    internal static void AssemblyPoint(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*(1.31f+.37f*Sin(PI*p.Phase));
        for(int i=-1;i<=1;i+=2)l.Line(q,q+new Vector2(.31f*i,.39f),.113f,c.Lit,1-p.Phase);
    }

    /// <summary>两骑、围旗、前军、轮换、成营。实有多少阵位就派几面小旗，末阶才起主帅。</summary>
    internal static void WarHost(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var ranks=new RankLine(p,p.Seed==9?12:p.Seed+1);
        int n=ranks.Slots;
        for(int i=n-1;i>=0;i--)
        {
            if(!ranks.Present(i))continue;
            float place=(i%4-(Min(n,4)-1)*.5f);
            int row=i/4;
            var delta=p.Y.normalized*place*r*.87f-p.X*r*row*.71f;
            float shift=p.Phase*PI;
            if(p.Seed==4)
                delta=Oval(i*PI*.5f+.23f*Sin(shift),.79f)*r*1.34f;
            else if(p.Seed==5)
                delta+=p.X*(r*.53f*(1-Abs(place)*.49f)*Window(p.Phase,0,.46f));
            else if(p.Seed==6)
                delta=Oval(2*shift+i*2*PI/5,.82f)*r*1.64f;
            var q=p.At+delta;
            l.Part(delta.y);
            if(p.Seed is 1 or 4)
                Pennon(l,q,r,.13f*Sin(t*5+i),t,c,a);
            else if(p.Seed==2)
            {
                // 双骑共用冲阵的马身、蹄、缰和矛，左右错开一段步频。
                var rider=new InkPose(q+Vector2.up*.36f,p.X,p.Y,t,p.Phase,r*.74f,i,
                    behind:delta.y>=0,ground:q.y,working:a);
                Vanguard(l,rider,c);
            }
            else if(p.Seed==7)
            {
                var top=q+Vector2.up*(.69f*r);
                float lift=Abs(Sin(t*6-i*.59f));
                l.Picture(T.WarDrum,top,r*.84f,.087f*Sin(t*6-i),a,delta.y>0);
                Mallet(l,top+new Vector2(-.53f,.64f)*r,top+Vector2.up*r*(.14f+lift*.51f),
                    .29f*r,c,a,delta.y>0);
            }
            else
            {
                Sergeant(l,q,p.X,r*.81f,t+.19f*i,c,a,(i+row)%3,delta.y>=0);
                if(p.Seed==3 && i==0)
                {
                    var lip=q+Vector2.up*(r*.83f);
                    var bell=lip+p.X*(r*.71f)+Vector2.up*(.39f*r);
                    Horn(l,bell,lip,Vector2.down*r*.24f,r*.19f,Pigment.Bronze,a);
                }
                if(p.Seed==8)Pennon(l,q-p.X*.31f*r,r*1.19f,.14f*Cos(t*5+i),t,c,a);
            }
        }
        l.Part(1.12f);
        if(p.Seed==9)Champion(l,p.At+Vector2.up*r*.73f,r*1.49f,.21f,t,p.Phase,c,a,true);
        if(p.Seed==9)Drape(l,p.At+Vector2.up*r*2.67f,Vector2.left*r*2.39f,Vector2.down*r,.43f*r,t,Blood,a,4,true);
    }
}
