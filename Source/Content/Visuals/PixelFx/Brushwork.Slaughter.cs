using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>煞刃取材残兵，冲阵以马身、旌旗、枪尖区分，杀阵按实际阵面落刃。</summary>
internal static partial class Brushwork
{
    /// <summary>傩面分出两颊、眉棱、齿与冲天短角。抬头时看见底部的黑齿槽。</summary>
    private static void Oni(InkLines l,Vector2 at,float r,float open,in Pigment c,float a)
    {
        var h=Vector2.up*r;
        var n=Vector2.right*r;
        var brow=at+h*.56f;
        var chin=at-h*(.64f+.25f*open);
        l.Face(at-n*.61f,brow,at+n*.61f,c.Edge,a);
        l.Face(at-n*.61f,at+n*.61f,chin,c.Base,a);
        for(int j=-1;j<=1;j+=2)
        {
            var ear=at+n*(j*.59f);
            var horn=brow+n*(j*.61f)+h*.42f;
            Spine(l,ear,horn,n*(j*.19f),r*.22f,Pigment.Bronze,a);
            l.Face(ear,at,chin,j<0?c.Lit:c.Mid,a);
            l.Line(ear+h*.23f,at+h*.07f,r*.19f,c.Edge,a);
            l.Line(ear*.56f+at*.44f+h*.12f,at+n*(j*.14f),r*.101f,c.Core,a);
            Facet(l,ear-h*.16f,chin+n*(j*.31f),n*.14f,c,a);
        }
        l.Line(chin+h*.31f-n*.22f,chin+h*.31f+n*.22f,r*(.08f+.17f*open),c.Edge,a);
    }

    /// <summary>锈刃缺了一截，伤口处露出新芒，疾行时铁屑往后甩开。</summary>
    internal static void RustScimitar(InkLines l,in InkPose p,in Pigment c)
    {
        var d=p.X*p.Scale;
        var n=p.Y;
        var root=p.At-d*.87f;
        var tip=p.At+d*1.4f-n*.39f;
        Dao(l,root,tip,p.Scale*.34f,-.73f,p.Working,c,p.Behind);
        for(int i=0;i<3;i++)
        {
            var at=p.At+d*(.37f*i);
            l.Face(at,at+n*.19f,at+d*.19f,c.Edge,p.Working,p.Behind);
            var off=(at-d*Repeat(p.Time*3+i*.33f,1))+n*(i*.23f);
            l.Spot(off,.092f,c.Fleck,p.Working*.77f,p.Behind);
        }
    }

    /// <summary>破旗在阵中鼓动，随着两次鼓点侧向发力。</summary>
    internal static void TornBanner(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        var d=new Vector2(.31f*Sin(t*PI*2),1);
        var top=p.At+d*1.89f;
        l.Line(p.At,top,.16f,c.Edge,a);
        Drape(l,top,Vector2.right*(1.41f+.42f*Sin(t*PI)),Vector2.down*.81f,.43f,p.Time,c,a,2);
        if(p.ActionAge>=0)
        {
            float q=r*Sqrt(t);
            Arc(l,p.At,Vector2.right*q,Vector2.up*q,.32f,5.69f,.18f,c,a*(1-t),true);
        }
    }

    /// <summary>从两肋举起的锈色札甲先旋后扣。</summary>
    internal static void MaliceCoat(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<3;i++)
        for(int j=-1;j<=1;j+=2)
        {
            float t=p.ActionAge<0?0:Window(p.Phase,.11f*i,.39f+.09f*i);
            float angle=j*(1-t)*1.44f;
            var toe=p.At+new Vector2(j*(.37f+(1-t)*.59f),i*.18f);
            var tip=toe+Turn(Vector2.up,angle)*.57f;
            l.Part(-.14f);
            Facet(l,toe,tip,Vector2.right*.24f,c,p.Working);
            l.Spot(tip,.093f,Pigment.Bronze.Lit,p.Working);
        }
    }

    /// <summary>引煞以长旒试探，实有收获才把红丝卷回手心。</summary>
    internal static void RecallSpoils(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var at=p.At+Vector2.up*.71f;
        float u=p.ActionAge<0?0:Window(t,0,.29f);
        var end=at+p.Section*u;
        float pull=p.Extrusion.y>0?Window(t,.29f,.89f):0;
        Strand(l,at,end,p.Y*.31f,.13f,p.Time*8,.119f,c.Base,a);
        var knot=Vector2.Lerp(end,at,pull);
        Drape(l,knot,-p.X*.46f,Vector2.down*.47f,.21f,p.Time,c,a,2);
        if(pull>0)Gloss(l,knot,.22f,.93f,c,a);
    }

    /// <summary>各骑的前蹄在振幅最高处折起。旗杆、长矛和前胸随躯干前后起落。</summary>
    internal static void Vanguard(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X;var n=p.Y.normalized;float r=p.Scale,a=p.Working;
        float gallop=p.Time*18+p.Seed*PI*.5f;
        var torso=p.At+Vector2.up*(Abs(Sin(gallop))*.16f);
        Shade(l,new(p.At.x,p.Ground),r,a);
        for(int i=-1;i<=1;i+=2)
        for(int j=-1;j<=1;j+=2)
        {
            var leg=torso+(x*i*.48f+n*j*.19f)*r;
            var hoof=leg+x*(Sin(gallop+j+i)*r*.41f)+Vector2.down*(r*(.44f+.21f*Cos(gallop+j+i)));
            l.Part(p.Ground-l.Ground+leg.y-torso.y);
            Spine(l,leg,hoof,x*(i*r*.13f),.12f*r,c,a,p.Behind);
        }
        l.Part(p.Ground-l.Ground);
        Facet(l,torso-x*r,torso+x*r,Vector2.up*r*.39f,c,a,p.Behind);
        Spine(l,torso+x*r*.39f,torso+x*r*1.14f+Vector2.up*.41f,Vector2.up*.36f,.26f*r,c,a,p.Behind,.42f);
        Gloss(l,torso+Vector2.up*.52f,.18f,.97f,Pigment.Steel,a,p.Behind);
        var pole=torso+Vector2.up*1.34f-x*.29f;
        l.Line(torso,pole,.097f,c.Edge,a,p.Behind);
        Drape(l,pole,-x*.71f,Vector2.down*.48f,.23f,p.Time,c,a,2,p.Behind);
        l.Line(torso+Vector2.up*.39f,torso+x*1.39f,.09f,c.Lit,a,p.Behind);
    }

    /// <summary>散铁从四周聚到兵脊，两瓣戟耳后合，飞旋时能看见夹缝与铆钉。</summary>
    internal static void Weld(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X*p.Scale;
        var n=p.Y*p.Scale;
        float q=p.ActionAge<0?.79f*p.Phase:.79f+.21f*Window(p.ActionAge,0,.14f);
        float spin=p.ActionAge<0?0:p.ActionAge*9;
        float spread=.75f+.25f*Cos(spin);
        float a=p.Working;
        bool rear=p.Behind;
        var ferrule=p.At-x*.27f;
        var butt=ferrule-x*(.96f+.41f*(1-q));
        l.Line(butt,ferrule,.19f,c.Edge,a,rear);
        l.Line(butt,ferrule,.089f,c.Lit,a,rear);
        var toe=p.At+x*(.03f+.29f*(1-q));
        Facet(l,toe-x*.41f,toe+x*1.42f,n*.28f,c,a,rear,.44f);
        for(int side=-1;side<=1;side+=2)
        {
            float align=Window(q,.11f+side*.09f,.87f+side*.09f);
            var flight=Ray(side*1.43f+q*3.52f)*((1-align)*1.21f);
            var root=ferrule+flight;
            var eave=root-x*.24f+n*(spread*side*.68f);
            var horn=eave+x*(.93f-.11f*side*Sin(spin))+n*(side*.14f);
            Facet(l,root,eave,x*.24f,c,a,rear);
            Facet(l,eave,horn,n*(side*.194f),c,a,rear,.26f);
            if(l.Detail>.34f)
                l.Line(root,eave,.078f,c.Core,a*(1-q*.69f),rear);
        }
        Gloss(l,ferrule,.23f*p.Scale,.71f,Pigment.Flame,a,rear);
        if(p.ActionAge>=0)Trail(l,p,p.Scale*2.6f,.23f,c,a);
    }

    /// <summary>修罗变先耸肩，第三目从护甲上缘睁开。</summary>
    internal static void WarAspect(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        l.Part(1);
        var neck=p.At+Vector2.up*(r*1.42f);
        for(int i=-1;i<=1;i+=2)
        {
            var elbow=neck+new Vector2(i*r*.89f,-.36f);
            var hand=elbow+new Vector2(i*r*.26f,.89f*t);
            Spine(l,neck,elbow,Vector2.up*.26f,.27f,c,a);
            Facet(l,elbow,hand,Vector2.right*.24f,c,a);
            Palm(l,hand,Vector2.up,.43f,.91f,i,c,a);
        }
        Oni(l,neck+Vector2.up*.44f,r*.67f,t,c,a);
        Pupil(l,neck+Vector2.up*.81f,Vector2.up,.32f,t,0,Pigment.Bronze,a);
    }

    /// <summary>七方各落一刃，已落的扎在地上，未落的只见影。</summary>
    internal static void SevenAxes(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        float a=p.Working;
        float h=Clamp(Sqrt(p.Scale)*.79f,.78f,1.77f);
        for(int j=0;j<rim.Total;j++)
        {
            var toe=rim.Foot(j);
            if(j>=rim.Landed){Shade(l,toe,.33f*h,a);continue;}
            if(!rim.Live(j))continue;
            rim.Track(l,j,c);
            float settle=j+1==rim.Landed?p.Phase:1;
            float toss=1-Window(settle,0,.36f);
            float recoil=Sin(PI*Window(settle,.32f,.71f));
            var x=rim.Normal(j);
            var offset=Vector2.Perpendicular(x);
            var tip=toe+Vector2.up*(h*(.05f+1.21f*toss));
            var angle=Turn(Vector2.up,-x.x*(.49f+recoil*.24f)+x.y*.31f+toss*1.18f);
            var haft=tip+angle*(h*1.21f)+offset*.136f;
            l.Part(toe.y-p.Ground);
            Dao(l,haft,tip,.149f*h,.38f,a,c);
            if(recoil>0)
            {
                var skid=toe-offset*h*.46f;
                ChippedLip(l,skid,tip,x*h*.13f,x*h*.24f,c,recoil,1,a*recoil);
                l.Line(skid,tip,.083f,c.Core,a*recoil,true);
            }
        }
        l.Part(.57f);
        Oni(l,p.At+Vector2.up*1.36f,.74f,p.Phase,c,a);
    }

    /// <summary>军煞的主相，随着七锋离阵逐个收起背后的残兵。</summary>
    internal static void RedBattalion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var ranks=new RankLine(p,7);
        int n=ranks.Slots;
        var at=p.At+Vector2.up*1.46f;
        l.Part(1.14f);
        for(int i=0;i<n;i++)
        {
            if(!ranks.Present(i))continue;
            var d=Turn(Vector2.up,(i-(n-1)*.5f)*.45f);
            var end=at+d*(r*1.72f);
            Dao(l,at+d*.57f,end,.18f,.73f,a,c);
        }
        if(p.Seed>2)Oni(l,at,r*.94f,Sin(PI*p.Phase),c,a);
        else Drape(l,at+Vector2.up*.69f,Vector2.right*.96f,Vector2.down*.57f,.14f,p.Time,c,a,2);
    }

    /// <summary>实际收回的煞结在手心。</summary>
    internal static void FlareKnot(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var at=p.At+Vector2.up*.68f;
        for(int i=0;i<3;i++)
        {
            var off=Ray(t*4+i*2.09f);
            Spine(l,at+off*(1-t),at,Vector2.Perpendicular(off)*.27f,.088f,c,1-t);
        }
    }
}
