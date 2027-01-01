using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>魂魄只从真实魂幡和其已确认的召唤处显现。灯芯、游魂、幡布分别受力。</summary>
internal static partial class Brushwork
{
    /// <summary>幡、布告和袖面的布骨。上缘沿木杆，褶皱从固定端传到自由端，末缘有缺口。</summary>
    private static void Drape(InkLines l,Vector2 head,Vector2 axis,Vector2 drop,float billow,float time,
        in Pigment c,float a,int splits=0,bool rear=false)
    {
        int count=l.Detail>.51f?8:5;
        var side=Vector2.Perpendicular(drop.normalized);
        var prior=head;var loose=head+drop;
        for(int j=1;j<=count;j++)
        {
            float u=j/(float)count;
            float curl=Sin(u*7-time*7);
            float slant=Sin(time*4+u*6.31f)*billow;
            var joint=head+axis*u+side*(curl*billow*.28f*u);
            var edge=joint+drop*(1-((splits>0 && j%splits==0)?.18f:0)-.07f*curl)+side*(slant*u);
            string tone=curl<-.34f?c.Base:curl>.49f?c.Lit:c.Mid;
            l.Face(prior,loose,joint,tone,a,rear);
            l.Face(joint,loose,edge,curl>.24f?c.Mid:c.Base,a,rear);
            l.Line(prior,joint,.094f,c.Edge,a,rear);
            l.Line(loose,edge,.078f,c.Fleck,a,rear);
            if(j==count)l.Line(joint,edge,.087f,c.Edge,a,rear);
            if(splits>0 && j%splits==0)l.Line(edge,edge+drop*.33f,.062f,c.Lit,a,rear);
            prior=joint;loose=edge;
        }
    }

    /// <summary>肩胛处先冒两缕魂火，残影从中间挣脱。尾部沿空气中真实运动方向拖长。</summary>
    private static void Ghost(InkLines l,Vector2 at,Vector2 x,float r,float time,in Pigment c,float a,bool rear=false)
    {
        var n=Vector2.Perpendicular(x);
        var face=at+x*r*.33f;
        for(int j=-1;j<=1;j+=2)
        {
            var shoulder=at+n*(j*.39f*r);
            var tip=at-x*(1.84f*r)+n*((j*.24f+.35f*Sin(time*8+j))*r);
            Spine(l,shoulder,tip,n*(.42f*r*Sin(j+time*9)),r*.21f,c,a*.77f,rear);
            l.Line(shoulder,at,.39f*r,c.Base,a,rear);
        }
        Gloss(l,face,r*.46f,.96f,c,a,rear);
        for(int j=-1;j<=1;j+=2)
            l.Line(face+n*(r*.22f*j),face+n*(.07f*r*j)+x*(r*.16f),.148f*r,c.Edge,a,rear);
    }

    /// <summary>悬灯的上下盖、三条铜骨和透火灯芯。</summary>
    private static void Lantern(InkLines l,Vector2 at,float r,float t,in Pigment c,float a,bool thin=false)
    {
        var n=Vector2.right*r*(thin?.28f:.42f);
        var h=Vector2.up*r*.53f;
        Shade(l,at-h*1.43f,.49f*r,a);
        Gloss(l,at,.40f*r,1.26f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            l.Line(at+n*j+h*.89f,at+n*j-h*.89f,.08f*r,c.Edge,a);
            l.Spot(at+h*j,.48f*r,c.Edge,a,false,.31f);
            l.Line(at+h*j-n,at+h*j+n,.096f*r,Pigment.Bronze.Lit,a);
        }
        Spine(l,at-h*.62f,at+h*.76f,n*(.29f*Sin(t*14)),.19f*r,Pigment.Bronze,a);
        Strand(l,at-h,at-h*1.68f+n*(.69f*Sin(7*t)),n*.21f,.043f,t,.086f,c.Lit,a);
    }

    /// <summary>阴魂箭用两缕反向拖长的魂翼作翎，箭簇单独加速。</summary>
    internal static void ShadowFletch(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var x=p.X*r;var n=p.Y;
        Trail(l,p,3.7f*r,.16f,c,a,.09f);
        Facet(l,p.At-x*.4f,p.At+x*1.61f,n*.41f,c,a,p.Behind,.37f);
        for(int j=-1;j<=1;j+=2)
            Spine(l,p.At-x*.52f,p.At-x*1.74f+n*(j*.84f),n*(j*.33f*Sin(11*p.Time)),.15f*r,c,a,p.Behind);
        Glint(l,p.At+x*.21f,.21f*r,p.Time,c,a,p.Behind);
    }

    /// <summary>御魂诀从一角旧幡里脱出有面目的旧念。</summary>
    internal static void HauntStandard(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At;float a=p.Working;
        if(p.ActionAge<0){
            var root=at+Vector2.up*(p.Phase*.77f);
            Drape(l,root,p.Y.normalized*.87f,Vector2.down*(.72f+p.Phase*.56f),.4f,p.Time,c,a,2,p.Behind);
        }
        Trail(l,p,p.Scale*3.4f,.39f,c,a*.58f,.32f);
        Ghost(l,at,p.X,p.Scale,p.Time,c,a,p.Behind);
        Shade(l,new(at.x,p.Ground),p.Scale,a,at.y-p.Ground);
    }

    /// <summary>离掌时先张开四根勾指，扣住这一拍命中的肩头；受力者真的被拉动后，拇指再合拢。</summary>
    internal static void SoulTalon(InkLines l,in InkPose p,in Pigment c)
    {
        bool ready=p.Section.sqrMagnitude>.003f;
        bool held=ready&&(p.Contents&16)!=0;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float cast=ready?Window(t,.21f,.34f):0;
        float grip=held?Window(t,.29f,.51f):0;
        float clasp=held&&p.Extrusion.y>0?1:0;
        float sign=(p.Seed&1)==0?1:-1;
        var x=ready?p.Section.normalized:p.X;
        var n=Vector2.Perpendicular(x);
        var root=p.At+Vector2.up*.76f;
        float unfold=Window(t,0,.33f);
        var wrist=root+Vector2.Lerp(x*(.39f+.47f*unfold),p.Section-x*.49f,cast);
        var curl=n*sign*(.61f-.39f*grip);
        if(ready)
        {
            Strand(l,root,wrist,curl,.046f,p.Time*9,.23f,c.Base,a*.86f);
            Strand(l,root,wrist,curl,.046f,p.Time*9,.091f,c.Lit,a);
            if(l.Detail>.32f)
                Strand(l,root,wrist,-curl,.17f,p.Time*14,.12f,c.Mid,a*.61f);
        }
        float r=.59f+.62f*unfold;
        l.Part(wrist.y-p.Ground-.76f);
        var heel=wrist-x*(r*.54f);
        Spine(l,heel,wrist+x*.36f,curl*.17f,.44f*r,c,a,false,.74f);
        for(int i=0;i<4;i++)
        {
            float side=i-1.5f;
            float fold=Window(grip,.061f*i,.76f+.061f*i);
            var baseJoint=wrist+n*(side*r*.27f);
            var joint=wrist+n*(side*r*(.57f-.13f*fold))+x*r*(.61f-.12f*Abs(side));
            var tip=wrist+n*(side*r*(.63f-.49f*fold))+x*r*(1.24f-.88f*fold-.14f*Abs(side));
            l.Part(joint.y-p.Ground-.76f);
            Bone(l,baseJoint,joint,.137f*r,c,a);
            Spine(l,joint,tip,x*r*(.29f+.19f*fold),.143f*r,c,a);
            Gloss(l,joint,.117f*r,.81f,c,a);
        }
        var thumb=wrist-n*sign*r*(.83f-.46f*clasp);
        Spine(l,heel,thumb,-n*sign*r*.26f,.151f*r,c,a);
        Spine(l,thumb,wrist+x*(r*.42f)-n*sign*r*(.68f-.46f*clasp),x*.27f,.11f*r,c,a);
    }

    /// <summary>连节锁链。纵环露出暗孔，横环只见亮边，摆动波从持链的一端传向链锤。</summary>
    private static void ChainLink(InkLines l,Vector2 at,Vector2 axis,float span,float depth,bool turned,
        in Pigment c,float a)
    {
        var d=axis*span;
        var n=Vector2.Perpendicular(d)*(turned?.14f:.44f);
        var up=Vector2.up*.061f;
        l.Part(depth);
        if(turned||l.Detail<.31f)
        {
            l.Line(at-d,at+d,span*.53f,c.Edge,a);
            l.Line(at-d+up,at+d+up,span*.29f,c.Fleck,a);
            return;
        }
        var start=at-d;var end=at+d;
        for(int j=-1;j<=1;j+=2)
        {
            var lip=at+n*j;
            l.Line(start,lip,.138f,c.Edge,a);
            l.Line(lip,end,.143f,c.Edge,a);
            l.Line(start+up,lip+up,.072f,j<0?c.Mid:c.Lit,a);
            l.Line(lip+up,end+up,.079f,j<0?c.Base:c.Core,a);
        }
    }

    /// <summary>起势先盘古锁，掷出后才沿本拍实有的通路展开，锁首铜兽咬向远端。</summary>
    internal static void OathChain(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        float unroll=Window(t,.21f,.36f);
        var step=p.Section*unroll;
        bool open=step.sqrMagnitude>.16f;
        int count=open?Clamp(CeilToInt(step.magnitude*1.67f),3,17):6;
        var origin=p.At+Vector2.up*.78f;
        var start=origin+p.X*.37f;
        float arc=1-Window(t,.58f,.91f);
        float winding=p.Time*4;
        for(int i=1;i<=count;i++)
        {
            float u=i/(float)count;
            var part=open?origin+step*u+p.Y*Sin(PI*u)*(.18f+.34f*arc)*Sin(9*u-13*p.Time):
                origin+Oval(winding+5.61f*u,.67f)*.77f;
            var v=part-start;
            var direction=v.sqrMagnitude<.0001f?p.X:v.normalized;
            ChainLink(l,(part+start)*.5f,direction,Clamp(v.magnitude*.68f,.16f,.43f),
                (part.y+start.y)*.5f-p.Ground-.78f,(i&1)!=0,c,p.Working);
            start=part;
        }
        var face=start-p.X*.23f;
        l.Part(start.y-p.Ground-.78f);
        Facet(l,face-p.X*.4f,face+p.X*.34f,p.Y*.31f,Pigment.Bronze,p.Working);
        for(int j=-1;j<=1;j+=2)
        {
            var horn=face+p.Y*j*.27f;
            Spine(l,horn,horn+p.X*.49f-p.Y*j*.16f,p.Y*j*.11f,.107f,Pigment.Bronze,p.Working);
            l.Spot(face+p.Y*(j*.114f),.094f,c.Core,p.Working);
        }
    }

    /// <summary>魂灯逐拍巡行，灯底反光始终在地上。</summary>
    internal static void LanternMarch(InkLines l,in InkPose p,in Pigment c)
    {
        var direction=Ray(2.094f*(p.Extrusion.x+p.Phase));
        var foot=p.At+direction*(p.Scale*.84f);
        var at=foot+Vector2.up*(.73f+.13f*Cos(p.Time*8));
        l.Part(foot.y-p.Ground);
        Lantern(l,at,.86f,p.Time,c,p.Working);
        l.Face(at,p.At+p.Y.normalized*.31f,p.At-p.Y.normalized*.31f,c.Fleck,.21f*p.Working,true);
        Arc(l,p.At,Vector2.right*p.Scale,Vector2.up*p.Scale,p.Time*3,2.77f,.15f,c,p.Working,true,true);
    }

    /// <summary>借魂术仅送一盏封有契文的灯，后续所借的法术由它自身出手。</summary>
    internal static void LoanFlame(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        Trail(l,p,p.Scale*3,.22f,c,a,.21f);
        Lantern(l,p.At,p.Scale*1.52f,p.Time,c,a,true);
        var knot=p.At+Vector2.up*(p.Scale*.89f);
        Drape(l,knot,-p.X*.59f,Vector2.down*.36f,.13f,p.Time,Pigment.Bronze,a);
    }

    /// <summary>发令的幡只有一面。出幡数量、位置和敌我都交给真实召唤物。</summary>
    internal static void UnfurlFlags(InkLines l,in InkPose p,in Pigment c)
    {
        var top=p.At+Vector2.up*(2.28f*p.Working);
        Shade(l,p.At,1.1f,p.Working);
        l.Line(p.At,top,.16f,c.Edge,p.Working);
        Facet(l,top-Vector2.up*.37f,top+Vector2.up*.49f,Vector2.right*.19f,Pigment.Bronze,p.Working);
        Drape(l,top,Vector2.right*(1.16f+p.Phase*.39f),Vector2.down*1.51f,.32f,p.Time,c,p.Working,3);
        Pupil(l,top+new Vector2(.71f,-.62f),Vector2.right,.48f,p.Phase,0,c,p.Working);
    }

    /// <summary>门柱沿落区分开，门楣先开；每次成功请魂在本人的出现位置落光。</summary>
    internal static void YinGate(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        float open=p.ActionAge<0?p.Phase*.28f:.29f+.71f*Window(p.Time,0,.37f);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=p.At+Vector2.right*(j*r*.61f*open);
            var top=toe+Vector2.up*(r*.96f);
            l.Line(p.At,toe,.25f,c.Mid,a,true);
            l.Part(.37f);
            Spine(l,toe,top,Vector2.right*.063f,.183f,c,a,false,.83f);
            Spine(l,top-Vector2.up*.21f,p.At+Vector2.up*(r*1.17f),Vector2.down*.23f,.18f,c,a);
            Lantern(l,top+new Vector2(j*.24f,-.49f),.47f,p.Time,c,a);
            Drape(l,top,Vector2.left*(j*.41f),Vector2.down*(r*.74f),.14f,p.Time,c,.62f*a,3);
        }
    }

    /// <summary>幡上的印记分列，旧念的虚影只依实际阵位出现。</summary>
    internal static void DarkTribunal(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var top=p.At+Vector2.up*(r*2.26f);
        l.Part(1.23f);
        var ranks=new RankLine(p,l.Detail<.34f?3:7);
        int m=ranks.Slots;
        for(int i=0;i<m;i++){
            if(!ranks.Present(i))continue;
            float angle=1.57f+(i-(m-1)*.5f)*.51f;
            var end=top+Ray(angle)*r;
            Drape(l,end,Vector2.right*.43f,Vector2.down*(r*.88f),.21f,p.Time+i,c,.88f*a,2,true);
            l.Line(end,top,.09f,c.Base,a,true);
        }
        if(p.Seed>=3)
            Ghost(l,top,Vector2.up,r,p.Time,c,a);
        else Lantern(l,top,r*.72f,p.Time,c,a);
    }

    /// <summary>缚术成立后闭合的脚铐。</summary>
    internal static void Shackle(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j+=2)
            Arc(l,p.At+Vector2.up*.38f,Vector2.right*(.93f-t*.58f),Vector2.up*.29f,j*t*3.1f,2.53f,.12f,c,1-t*t,false,true,.33f);
    }

    /// <summary>真实出现位置翻开的幡角。</summary>
    internal static void LeaveFlag(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
            Spine(l,p.At,p.At+new Vector2(j*p.Phase,1.1f),new Vector2(j*.39f,0),.17f,c,1-p.Phase);
    }
}
