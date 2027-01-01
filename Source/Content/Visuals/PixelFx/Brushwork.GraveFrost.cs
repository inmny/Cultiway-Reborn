using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>骨节、石椁与寒歌都取在场指向。腐土逐格取样，消散后不能隔着墙续生。</summary>
internal static partial class Brushwork
{
    /// <summary>石椁横截面肩宽足窄，虚抬的棺盖下方留出一道墨色内腔。</summary>
    private static void Sarcophagus(InkLines l,Vector2 foot,float r,float raise,float opening,
        in Pigment c,float a,bool rear=false)
    {
        var h=Vector2.up*(r*raise);
        var x=Vector2.right*r;
        var shoulder=foot+h*.73f;
        var tip=foot+h;
        Shade(l,foot,r*.71f,a);
        Slab(l,foot,x*.43f,Vector2.up*r*.21f,h*.17f,c,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var edge=foot+x*(.31f*j);
            var corner=shoulder+x*(.53f*j);
            l.Face(foot,edge,corner,c.Edge,a,rear);
            l.Face(foot,corner,tip,c.Base,a,rear);
            l.Line(edge,corner,.113f,c.Mid,a,rear);
            l.Line(corner,tip,.13f,c.Lit,a,rear);
        }
        var lid=foot+x*(.59f*opening)+h*.043f;
        var crown=lid+h;
        for(int j=-1;j<=1;j+=2)
        {
            var seam=lid+x*(.27f*j);
            var side=lid+h*.73f+x*(.43f*j);
            l.Face(lid,seam,side,c.Base,a,rear);
            l.Face(lid,side,crown,j<0?c.Mid:c.Base,a,rear);
            l.Line(seam,side,.081f,c.Lit,a,rear);
            l.Line(side,crown,.097f,c.Fleck,a,rear);
        }
        l.Picture(T.AncientSkull,lid+h*.67f,r*.49f,.073f,a,rear);
    }

    /// <summary>尖刺离体前内侧骨节抵住前端。离体后疏开的横刺沿旋转的脊轴自行伏下。</summary>
    internal static void RibLance(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var toe=p.At-p.X*r;
        var needle=p.At+p.X*.97f*r;
        Trail(l,p,r*2.67f,r*.08f,c,a);
        Bone(l,toe,p.At,.16f*r,c,a,p.Behind);
        Spine(l,p.At-p.X*r*.36f,needle,p.Y*.17f,.27f*r,c,a,p.Behind);
        for(int i=0;i<3;i++)
        {
            var root=toe+p.X*(r*(.26f+.41f*i));
            float phase=Sin(9*t+1.13f*i);
            Horn(l,root,root+p.Y*phase*.51f-p.X*.39f*r,-p.X*.097f*r,.123f*r,c,a);
        }
    }

    /// <summary>露出的指骨先扒住墓沿，给真正升起的骷髅留出位置。</summary>
    internal static void TombBreak(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase,r=p.Scale;
        float f=p.ActionAge<0?p.Phase:1-t;
        Shade(l,p.At,r,a);
        var toe=p.At+new Vector2(.53f,.09f)*r;
        Sarcophagus(l,toe,.71f*r,1.27f,f,c,a,true);
        var hand=p.At-Vector2.right*.47f;
        for(int j=-1;j<=1;j++)
        {
            var joint=hand+new Vector2(.17f*j,f*(.67f-.11f*Abs(j)));
            Bone(l,hand+Vector2.right*.14f*j,joint,.071f,c,a*f);
            Bone(l,joint,joint+Vector2.down*.13f+Vector2.left*.071f,.061f,c,a*f);
        }
    }

    /// <summary>瘴斑只铺在本拍连通的病土上。虫群从边缘升起，不能在墙后另起一片。</summary>
    internal static void MouldBed(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time;
        if(p.ActionAge<0)
        {
            l.Picture(T.AncientSkull,p.At+Vector2.up*1.21f,1.13f,.11f*Sin(6*t),a);
            return;
        }
        // 四边取本拍连通表。内部接齐到格边，露在外侧的雾缘退开半个叶尖。
        int edges=p.Contents&15;
        float front=Clamp01(p.Extrusion.x+1-p.Extrusion.y);
        float haze=.11f+.19f*front;
        Vector2 q=p.At;
        float west=(edges&1)==0?-.51f:-.37f, east=(edges&2)==0?.51f:.37f;
        float south=(edges&4)==0?-.51f:-.34f, north=(edges&8)==0?.51f:.37f;
        var lo=q+new Vector2(west,south);var high=q+new Vector2(east,north);
        var lowRight=q+new Vector2(east,south);var highLeft=q+new Vector2(west,north);
        l.Face(lo,lowRight,high,c.Edge,a*.33f,true);
        l.Face(lo,high,highLeft,c.Edge,a*.33f,true);
        float u=Repeat(t*.94f+p.Seed*.31f,1);
        var wind=Oval(p.Seed*.73f+t*1.17f,.87f)*.31f;
        var puff=q+wind+Vector2.up*(u*.49f);
        l.Spot(puff,.49f+.33f*Sin(PI*u),c.Base,a*(.13f+haze),true,.69f);
        l.Spot(puff+wind,.34f+.27f*u,c.Lit,a*.27f*Sin(u*PI),true,.61f);
        if(edges!=0)
        {
            for(int j=0;j<4;j++)
            {
                if((edges&(1<<j))==0)continue;
                var normal=j<2?Vector2.right:Vector2.up;
                if((j&1)==0)normal=-normal;
                var tangent=Vector2.Perpendicular(normal);
                var lip=q+normal*.37f;
                l.Line(lip-tangent*.39f,lip+tangent*.39f,.093f,c.Mid,a*.71f,true);
                l.Spot(lip+tangent*.37f*Sin(t*5+p.Seed),.16f,c.Fleck,a*.37f,true,.61f);
            }
            if(p.Seed%3==0)Beetle(l,puff+Vector2.up*.33f,Ray(p.Seed+4*t),.23f,t,c,a,true);
        }
        if(l.Detail>.39f&&p.Seed%5==1)
            Bone(l,q+Vector2.left*.23f,q+Vector2.right*.21f+Vector2.up*.17f,.061f,Pigment.Rock,a*.87f,true);
    }

    /// <summary>一枚骨令亮起两角，让召来的同伴知道攻击落在哪里。</summary>
    internal static void DreadOrder(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*1.41f;
        l.Picture(T.BoneRune,q,.77f,.19f*Sin(t*5),a);
        if(p.Section.sqrMagnitude<.01f)return;
        var at=q+p.Section;
        for(int j=-1;j<=1;j+=2)
        {
            var offset=p.Y*(.26f*j);
            l.Line(q+offset,at+offset,.087f,c.Mid,a*.73f);
            Horn(l,at+offset,at+p.X*.41f,offset,.121f,c,a);
        }
    }

    /// <summary>只有实伤触发的骨令才留追猎记号，追到与否仍由亡灵自行判断。</summary>
    internal static void DreadSign(InkLines l,in InkPose p,in Pigment c) =>
        l.Picture(T.AncientSkull,p.At+Vector2.up*(1.53f+.31f*p.Phase),.61f,.1f,1-p.Phase);

    /// <summary>长骨充作窄管。只有这次施法确实夺回气血，才出现逆向髓珠。</summary>
    internal static void MarrowThread(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.91f;
        if(p.Section.sqrMagnitude<.01f)
        {
            Bone(l,q-p.Y*.41f,q+p.Y*.41f,.17f,c,a);
            return;
        }
        int n=Clamp(CeilToInt(p.Section.magnitude*1.37f),2,11);
        var prev=q;
        for(int k=1;k<=n;k++)
        {
            float u=k/(float)n;
            var next=q+p.Section*u+Vector2.up*(.57f*Sin(u*PI));
            Bone(l,prev,next,.103f,c,a);
            prev=next;
        }
        if(p.Extrusion.y<=0)return;
        float s=1-Window(t,.29f,.87f);
        Gloss(l,q+p.Section*s+Vector2.up*.57f*Sin(s*PI),.31f,.91f,Blood,a);
    }

    /// <summary>两排肋骨从两边向内咬合。屏障立起后，撞上的肋骨局部发白。</summary>
    internal static void RibFence(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X;
        int n=Clamp(RoundToInt(x.magnitude*3.41f),5,13);
        if(p.Y.magnitude<.03f)return;
        for(int j=0;j<n;j++)
        {
            var d=x*(j/(n-1f)*2-1);
            var foot=p.At+d;
            float s=j%2==0?1:-1;
            var mid=foot+p.Y*.39f+s*Vector2.right*.13f;
            float hit=p.Working*Clamp01(1-(p.Section-d).magnitude);
            var end=foot+p.Y*(.81f+.11f*Sin(j)-hit*.11f)-Vector2.right*.19f*s;
            l.Part(d.y);
            Bone(l,foot,mid,.13f,c,1);
            Horn(l,mid,end,Vector2.right*.34f*s,.17f,c,1);
            if(hit>0)l.Line(mid,end,.19f,c.Core,hit);
        }
        l.Part(0);
        if(p.Y.magnitude>.63f)l.Picture(T.AncientSkull,p.At+p.Y*.67f,.91f,.07f,1);
    }

    /// <summary>续骨按受伤同伴的位置合拢，远处的施术者不自疗。</summary>
    internal static void KnitMarrow(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up*.89f;
        float gap=.43f*(1-Window(t,.13f,.63f));
        for(int j=-1;j<=1;j+=2)
            Bone(l,q+new Vector2(.061f*j,gap*j),q+new Vector2(.31f*j,(gap+.41f)*j),.13f,c,p.Working);
        if(t>.53f)Glint(l,q,.37f,3*t,c,p.Working);
    }

    /// <summary>寒歌只从落定而未毁的灵柩传出，开棺与召来援军是两个独立的时刻。</summary>
    internal static void CairnSong(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            if(!b.Live(j))continue;
            var toe=b.Foot(j);
            l.Part(toe.y-b.At.y);
            b.Edge(l,j,c.Mid);
            float ring=Repeat(p.Time*1.29f-j*.31f,1);
            Sarcophagus(l,toe,b.Size*1.43f,1.71f-b.Press(j)*.31f,ring,c,b.A);
            var q=toe+Vector2.up*ring;
            Arc(l,q,Vector2.right*.67f*ring,Vector2.up*.31f*ring,j,4.87f,.081f,c,b.A*(1-ring),false,true);
        }
        if(b.Landed==0)l.Picture(T.AncientSkull,b.At+Vector2.up*.81f,1.13f,.11f*Sin(p.Time*7),b.A);
    }

    /// <summary>处于腐败中的目标身侧有短暂黑虫。</summary>
    internal static void GnawingMoths(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            var d=Ray(p.Phase*7+j*1.57f);
            Moth(l,p.At+Vector2.up*.71f+d*.51f,d,.19f,p.Time+j,c,1-p.Phase);
        }
    }

    /// <summary>骨节反冲后断开。</summary>
    internal static void SplinteredBone(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            var d=Ray(j*1.57f+.3f);
            var q=p.At+Vector2.up*Sin(PI*p.Phase)+d*.81f*p.Phase;
            Bone(l,q,q+Turn(d,p.Phase*7)*.27f,.073f,c,1-p.Phase);
        }
    }

    /// <summary>从两根骨刺到五指森罗，再到行柩与亡灵天灾。遇到拦截时只剩在场的部分。</summary>
    internal static void MarchOfDust(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var q=p.At+Vector2.up*.31f*r;
        var ranks=new RankLine(p,p.Seed);
        int n=ranks.Slots;
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float u=n==1?0:j*2f/(n-1)-1;
            var toe=q+new Vector2(u*1.81f,.31f*Cos(t*2+j))*r;
            l.Part(toe.y-p.At.y);
            if(p.Seed>=7)Sarcophagus(l,toe,.71f*r,1.79f,.51f+.49f*Sin(t*4+j),c,a,true);
            else
            {
                var joint=toe+Turn(Vector2.up,-.41f*u)*r*(1.09f-.31f*Abs(u));
                var tip=joint+Turn(Vector2.up,.13f*Sin(t*4+j))*r*.71f;
                Bone(l,toe,joint,.147f*r,c,a,true);
                Horn(l,joint,tip,-Vector2.right*.31f*r,.19f*r,c,a);
            }
        }
        if(p.Seed>=5)
            l.Picture(T.AncientSkull,q+Vector2.up*(r*(1.79f+.13f*Sin(3*t))),r*(p.Seed==9?1.94f:1.07f),.087f*Sin(t*3),a);
    }
}
