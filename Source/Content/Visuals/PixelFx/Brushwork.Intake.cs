using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>裂隙以两侧齿列咬合。只在实际挡下冲击或落拍时合口。</summary>
    private static void Bite(InkLines l,Vector2 q,Vector2 n,float r,float spread,float t,float a,in Pigment c)
    {
        var y=Vector2.Perpendicular(n);
        float gape=.065f+.41f*spread;
        for(int j=-1;j<=1;j+=2)
        {
            var prev=q-n*r;
            for(int i=1;i<=12;i++)
            {
                float f=i/12f;
                float high=Sin(f*PI);
                var root=q+n*((f*2-1)*r);
                var tip=root+y*(high*r*gape*j);
                bool rear=(tip-q).y>.04f;
                l.Face(prev,tip,q,"#160c24",a,true);
                l.Line(prev,tip,.32f,c.Base,a,rear);
                l.Line(prev,tip,.105f,c.Lit,a,rear);
                if(i<12&&i%2==1)
                {
                    var tooth=tip-y*(j*high*r*Min(.32f,gape*.8f))+n*(.13f*r*Cos(t+i));
                    l.Face(tip-n*r*.105f,tip+n*r*.105f,tooth,i%4==1?"#ffeca8":"#d7ab87",a,rear);
                    l.Line(tip,tooth,.094f,"#fff9dd",a,rear);
                }
                prev=tip;
            }
        }
    }

    /// <summary>迎击的口沿真实来向咬下，余焰向内收。</summary>
    internal static void Catch(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        float hit=Clamp01(p.Section.magnitude);
        var face=Vector2.Lerp(p.X,p.Section.normalized,hit).normalized;
        if(face.sqrMagnitude<.05f)face=p.X;
        var q=p.At+Vector2.up*.65f+face*(.32f*p.Scale);
        for(int i=0;i<9;i++)
        {
            var n=Ray(i*.698f);
            var x=p.At+n*p.Scale;
            var tip=Vector2.Lerp(x,q,.29f+.12f*Sin(p.Time*9));
            var bend=Turn(n,.21f)*p.Scale;
            Strand(l,p.At+bend,tip,Vector2.Perpendicular(n)*.34f,.035f,p.Time*6,.078f,c.Lit,a*.58f,true);
            l.Between(T.Jaw,x,tip,.68f,a*.93f,rear:true);
        }
        Bite(l,q,Vector2.Perpendicular(face),p.Scale*((p.Contents&1)!=0?.55f:.434f),1-hit,p.Time*6,a,c);
        if(hit>0)Fracture(l,q,.74f,hit,c,a);
    }

    /// <summary>从地面的臼座向内弯出一枚獠牙。根厚而稍伏，背光侧露出暗面，齿尖沿受力方向扣下。</summary>
    private static void HookTooth(InkLines l,Vector2 root,Vector2 direction,float length,float bite,
        float curl,in Pigment c,float a)
    {
        var side=Vector2.Perpendicular(direction);
        var elbow=root+length*(direction*.51f+Vector2.up*(.21f-.11f*bite));
        var nose=root+length*(direction*(.73f+.24f*bite)+side*curl+Vector2.up*.047f);
        var girth=side*length*.24f;
        var waist=girth*.55f;
        var knee=elbow+Vector2.up*(length*.076f);
        l.Spot(root,girth.magnitude*1.29f,c.Edge,a,true,.63f);
        l.Face(root-girth,root+girth,elbow+waist,"#633752",a,true);
        l.Face(root-girth,elbow+waist,elbow-waist,"#9d5970",a,true);
        l.Face(elbow-waist,elbow+waist,nose,"#b27680",a,true);
        l.Face(root-girth,knee,elbow-waist,"#feb397",a,true);
        l.Face(elbow-waist,knee,nose,"#ffe1b1",a,true);
        l.Line(knee,nose,Clamp(length*.053f,.048f,.116f),c.Core,a,true);
    }

    /// <summary>虚空之口。远岸深处的石壁先露出，齿根就地转向，每波收缩时长短两列相继咬合。</summary>
    internal static void Rift(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        if(a<.01f||r<.04f)return;
        var q=p.At;
        float opening=p.ActionAge<0?Window(p.Phase,.06f,.98f):1;
        float bite=p.ActionAge<0?0:1-Window(p.Phase,.02f,.69f);
        float fall=.31f*opening;
        var core=q-Vector2.up*(r*fall*.55f);
        // 黑处留在内沿之下。最外一层不超过本拍正在收紧的判定圈。
        BrokenBank(l,q,r,opening,fall,new Pigment("#130e28","#291933","#492044","#874061","#ee98ac","#f6c6ad"),a,p.Seed,p.Path);
        l.Spot(core,r*(.21f+.26f*opening),"#120d23",a*.79f,true,.84f);
        if(opening<.07f)return;
        float g=opening*a;
        for(int j=0;j<3;j++)
            SpiralWake(l,core,r*.58f,2*PI*j/3-t*1.72f,3.61f,.77f,.084f,.64f*g,t,c,null);
        int teeth=l.Detail<.27f?9:15;
        for(int i=0;i<teeth;i++)
        {
            float angle=(i+.091f*Sin(i*13.32f))*PI*2/teeth;
            var n=Ray(angle);
            float limit=FloorSpan(p.Path,angle,r);
            float scale=limit*(.78f+.041f*Sin(3.57f*i));
            var root=q+n*scale-Vector2.up*(n.y*.5f+.5f)*limit*fall*.38f;
            float press=Max(0,bite-.12f*Sin(i*5.51f));
            float reach=limit*((i&1)==0?.39f:.256f)*(.79f+.21f*Sin(t*4.7f+angle*3));
            l.Part(root.y-q.y);
            HookTooth(l,root,(core-root).normalized,reach*opening,press,(i%3-1)*.27f,c,g);
        }
        Bite(l,core,Turn(Vector2.right,.23f*Sin(t*2.1f)),r*.33f,1-bite,t,g,c);
    }

    /// <summary>先成星群，随后每颗星在同一个向心波面上留一条弯尾。</summary>
    internal static void Stars(InkLines l,in InkPose p,in Pigment c)
    {
        var edge=new FrontArc(p);
        int count=edge.Half>2?17:9;
        for(int i=0;i<count;i++)
        {
            float f=i/(float)(count-1);
            var q=edge.Point(f);
            float length=Min(p.Scale-edge.Radius,2.48f);
            var tail=q+Turn(edge.Normal(f),.43f)*length;
            Strand(l,tail,q,Vector2.Perpendicular(edge.Normal(f))*.21f,0,0,.103f,c.Lit,p.Working*.78f,true);
            l.Spot(q,.27f,c.Mid,p.Working);
            l.Spot(q,.17f,c.Core,p.Working);
            l.Line(tail,Vector2.Lerp(tail,q,.71f),.11f,c.Fleck,p.Working*.8f,true);
            l.Line(q-Vector2.up*.28f,q+Vector2.up*.28f,.071f,c.Core,p.Working);
            l.Line(q-Vector2.right*.21f,q+Vector2.right*.21f,.073f,c.Core,p.Working);
        }
    }

    /// <summary>以确认后的端点和交割量区分虚探与实收。</summary>
    private readonly struct Transfer(in InkPose p)
    {
        internal readonly Vector2 Root=p.At+Vector2.up*.66f,End=p.At+p.Section+Vector2.up*.66f;
        internal readonly float U=Window(p.Phase,.27f,.96f),A=p.Working;
        internal readonly bool Paid=p.Extrusion.y>0;
    }

    /// <summary>将灵雾由外向内梳成几股，再束成一缕。</summary>
    internal static void Breath(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Transfer(p);
        for(int j=-2;j<=2;j++)
        {
            float u=Clamp01(b.U*1.27f-.12f*Abs(j));
            var q=b.Paid?Vector2.Lerp(b.End,b.Root,u):b.Root+p.X*.71f;
            q+=p.Y*(j*.39f*(1-u));
            Strand(l,q,b.Root,p.Y*(j*.29f),.09f,p.Time*17+j,.089f,j%2==0?c.Lit:c.Fleck,b.A*.79f);
            if(b.Paid)l.Picture(T.Drop,q,.43f+.19f*Sin(u*PI),p.Time*5+j,b.A);
        }
    }

    /// <summary>火根在受术者处熄灭，火舌被拉长后从尾端卷入。</summary>
    internal static void Kindle(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Transfer(p);
        l.Picture(T.Cinder,b.Root,.73f,p.Time*3,b.A);
        if(!b.Paid)return;
        for(int i=0;i<11;i++)
        {
            float f=i*.09f;
            var x=Vector2.Lerp(b.End,b.Root,Clamp01(b.U*(1.5f-f*.5f)+.52f*(1-f)));
            var y=x-p.X*.96f+p.Y*(Sin(i*2+p.Time*22)*.31f);
            l.Between(T.FireQuill,x,y,(.44f+.53f*f)*(1-b.U*.64f),b.A);
            l.Line(x,y,.11f,c.Core,b.A*.84f);
        }
    }

    /// <summary>钳住器上灵光。只取下储灵，不画碎掉的实体法器。</summary>
    internal static void Gnaw(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Transfer(p);
        var q=b.Paid?b.End:b.Root+p.X*.54f;
        for(int i=-1;i<=1;i+=2)
        {
            var x=q+p.Y*(i*(.22f+.69f*(1-b.U)));
            l.Between(T.HookNail,x-p.X*.72f,x+p.X*.38f,.72f,b.A);
        }
        if(!b.Paid)return;
        for(int i=0;i<6;i++)
        {
            float t=Window(b.U,i*.082f,.58f+.083f*i);
            var bead=Vector2.Lerp(q,b.Root,t)+Vector2.up*(Sin(PI*t)*.92f);
            l.Picture(T.ShardViolet,bead,.45f,i+t*6,b.A*(1-t));
        }
    }

    /// <summary>来自实际消失山丘的岩片先拔起再沿弧线崩散压缩。</summary>
    internal static void Rubble(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)
        {
            l.Spot(p.At,.72f,c.Edge,p.Working*.62f,true,.42f);
            return;
        }
        for(int i=0;i<8;i++)
        {
            float t=Window(p.Phase,i*.038f,.69f+i*.04f);
            var from=p.At+Ray(i*2.4f)*.61f;
            var q=from+(p.At+p.Section-from)*t+Vector2.up*(.66f*t+(1.31f+.31f*(i%4))*Sin(PI*t));
            l.Picture(T.Crag,q,(1-t)*(.91f+.16f*(i%3)),i+t*5,p.Working);
        }
        Bite(l,p.At+p.Section+Vector2.up*.64f,Vector2.right,.86f,1-p.Phase,p.Time,p.Working,c);
    }

    /// <summary>丹腹中一对石磨反转，灵珠合成一点。</summary>
    internal static void Mill(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var q=p.At+Vector2.up*.61f;
        for(int j=-1;j<=1;j+=2)
        {
            var x=q+Vector2.up*(j*(.51f-.42f*t));
            l.Spot(x,.72f,c.Edge,p.Working,false,.31f);
            for(int i=0;i<6;i++)
            {
                var n=Ray(i*PI/3+p.Time*6*j);
                l.Picture(T.BrassJoint,x+new Vector2(n.x*.65f,n.y*.21f),.31f,t,p.Working,n.y>0);
            }
        }
        l.Spot(q,.14f+.24f*t,c.Core,p.Working);
    }
}
