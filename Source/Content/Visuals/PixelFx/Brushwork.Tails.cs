using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>尾根与末梢各受约束，根先动，尾端迟到。断尾时只剩没有额外判定的离体余势。</summary>
internal static partial class Brushwork
{
    /// <summary>柔性长身沿两根切线弯曲，摆动在根部小、尾梢前一节最大。末端固定在实际受力处。</summary>
    private static Vector2 TailPoint(Vector2 a,Vector2 u,Vector2 v,Vector2 b,float t)
    {
        float left=1-t;
        return a*(left*left*left)+3*left*t*(left*u+t*v)+b*t*t*t;
    }

    private enum Coat { Plain, Scute, Winter }

    /// <summary>翻过脊线的鳞片有叠压，向腹部变窄。冬毛的浅色尖从尾梢往回渐断。</summary>
    private static void SurfaceScales(InkLines l,Vector2 baseAt,Vector2 tip,Vector2 n,float w,
        float t,int band,Coat coat,in Pigment c,float a,bool rear)
    {
        var forward=(tip-baseAt).normalized;
        if(coat==Coat.Winter)
        {
            if(t>.71f)
            {
                float depth=Clamp01((t-.71f)*4.31f);
                var knee=baseAt-forward*(w*(.21f+depth));
                l.Face(knee+n*w*.43f,knee-n*w*.53f,tip+forward*w*.69f,c.Lit,a,rear);
                l.Line(tip+forward*w*.49f,knee+n*w*.081f,.077f,c.Core,a,rear);
            }
            if(band%2==1)
            {
                var knot=tip+n*w*.69f;
                var end=knot+forward*w*1.32f+n*w*.46f;
                l.Face(knot-n*w*.61f,baseAt+n*w*.63f,end,c.Lit,a,rear);
                l.Line(knot,end,.061f,c.Core,a*.87f,rear);
            }
        }
        if(coat!=Coat.Scute||w<.069f)return;
        // 鳞缘随曲率偏折。脊鬣从长边探出，逆光只在向阳的一片上闪。
        var fin=tip+n*w;
        var crest=fin+n*w*(band%2==0?.78f:.51f)-forward*w*.69f;
        l.Face(fin,crest,baseAt+n*w*.79f,c.Lit,a,rear);
        l.Line(fin,crest,.069f,"#ffde8a",a,rear);
        for(int k=0;k<3;k++)
        {
            var toe=tip+n*((k-1)*.58f*w);
            var bar=n*w*.33f;
            var peak=toe-forward*w*((band+k)%2==0?.41f:.64f);
            l.Face(toe-bar,toe+bar,peak,k==0?c.Base:c.Mid,a,rear);
            l.Line(toe+bar,peak,.066f,k==2?c.Core:c.Lit,a,rear);
        }
        l.Line(baseAt-n*w*.81f,tip-n*w*.76f,.087f,"#e8c88a",a,rear);
    }

    /// <summary>绒毛、短脊和硬节共享弧长分段。背光边、骨脊和尾毛保持前后次序。</summary>
    private static void LongBody(InkLines l,Vector2 root,Vector2 u,Vector2 v,Vector2 end,float width,
        float time,float sway,in Pigment c,float a,bool fur=true,bool rear=false,Coat coat=Coat.Plain)
    {
        var prev=root;
        float lastWidth=width;
        int n=l.Detail<.38f?7:12;
        for(int j=1;j<=n;j++)
        {
            float s=j/(float)n;
            var q=TailPoint(root,u,v,end,s);
            var axis=(q-prev).normalized;
            var normal=Vector2.Perpendicular(axis);
            q+=normal*(Sin(time*8-5*s)*sway*4*s*(1-s));
            float r=width*(fur?.61f+.53f*Sin(s*PI):1-.61f*s)*(1-.81f*s*s*s);
            var d=Vector2.Perpendicular((q-prev).normalized);
            var low=prev-d*lastWidth;var high=prev+d*lastWidth;
            var back=q+d*r;var front=q-d*r;
            l.Part(Lerp(root.y,end.y,s)-l.Ground);
            l.Face(low,prev,q,c.Base,a,rear);l.Face(low,q,front,c.Base,a,rear);
            l.Face(high,prev,q,c.Mid,a,rear);l.Face(high,q,back,c.Mid,a,rear);
            l.Line(low,front,.086f,c.Edge,a,rear);
            l.Line(high,back,.079f,j%2==0?c.Lit:c.Fleck,a,rear);
            if(fur&&j%2==0)
            {
                var tip=q+axis*r*1.71f+d*.71f*r;
                Facet(l,high,tip,d*.51f*r,c,a,rear);
            }
            else if(!fur)
            {
                l.Line(back,front,.083f,c.Edge,a*.87f,rear);
                l.Spot(q+d*.43f*r,.34f*r,c.Lit,a,rear);
            }
            if(coat!=Coat.Plain&&l.Detail>.35f)
                SurfaceScales(l,prev,q,d,(lastWidth+r)*.5f,s,j,coat,c,a,rear);
            prev=q;lastWidth=r;
        }
    }

    /// <summary>尾根先收在身后，身段落后于甩出的梢端，余劲从尾尖回弹。</summary>
    internal static void WhippingTail(InkLines l,in InkPose p,in Pigment c)
    {
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var root=p.At-p.X*.29f+Vector2.up*.57f;
        var edge=Joint(p)+Vector2.up*.39f;
        var bend=p.Y*(side*p.Scale*.71f*Cos(PI*(t-.17f)));
        var u=root-p.X*.91f+bend;
        var v=edge-p.X*.51f+bend*.69f;
        LongBody(l,root,u,v,edge,.17f*p.Scale,p.Time,.079f,c,a);
        if(t>.23f&&t<.81f)
            Spine(l,edge,edge-.56f*bend,Vector2.up*.17f,.103f,c,a);
    }

    /// <summary>绞杀由一段长尾连续收成两道绳圈。回收时下圈先松，宽度只在真腕位附近改变。</summary>
    internal static void TighteningLoop(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var target=Joint(p);
        var root=p.At+Vector2.up*.49f;
        float loop=Window(t,.14f,.56f)*(1-Window(t,.68f,.96f));
        var q=target+Vector2.up*.46f;
        LongBody(l,root,root-p.Y*.93f,q-p.X*.69f,q,.26f,p.Time,.084f,c,p.Working,false);
        if(loop<=0)return;
        var prev=q;
        for(int j=1;j<=17;j++)
        {
            float u=j/17f;
            var offset=Oval(u*12.51f*loop)*(.98f-.39f*loop);
            var at=q+offset+Vector2.up*(.74f*u);
            l.Part(target.y+offset.y-p.Ground);
            l.Line(prev,at,.26f,c.Edge,p.Working);
            l.Line(prev,at,.164f,j%2==0?c.Lit:c.Mid,p.Working);
            prev=at;
        }
    }

    /// <summary>脱落的尾段从根部断开，留地抽动一次。离体角色的位置由原身法自行管理。</summary>
    internal static void CastOffTail(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var root=p.At-p.X*(.29f+Window(t,0,.69f)*.71f)+Vector2.up*.47f*(1-t);
        var bend=p.Y*(.84f*Sin(9*t)*(1-t));
        var end=root-p.X*1.41f+bend+Vector2.up*(.61f*(1-t));
        Shade(l,root,.71f,a);
        LongBody(l,root,root+p.Y*.81f,end-p.Y*.41f,end,.39f,p.Time,.14f*(1-t),c,a);
        if(t>0)Gloss(l,root,.14f,.63f,Pigment.Flame,a);
    }

    /// <summary>缠绕沿地面交替落下两个弯，真实测到的那条线就是两个弯的中线。</summary>
    internal static void SinuousTail(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.28f;
        var x=p.Section.sqrMagnitude>.001f?p.Section:p.X*.73f;
        var d=p.Y*(1.63f-.71f*p.Phase);
        LongBody(l,root,root+x*.31f+d,root+x*.73f-d,root+x,.31f,p.Time,.139f,c,p.Working,false);
        if(p.Section.sqrMagnitude>.01f)
        {
            var toe=root+x*.79f;
            Arc(l,toe,Vector2.right*.57f,Vector2.up*.26f,.39f,5.43f*p.Phase,.14f,c,p.Working,true);
        }
    }

    /// <summary>卷回的尾梢扣住真正被牵住的位置，只有收到牵回结果才扬起足下尘烟。</summary>
    internal static void TailHook(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var start=p.At+Vector2.up*.53f;
        var d=p.Section.sqrMagnitude>.001f?p.Section:p.X*.89f;
        var q=start+d;
        var side=p.Y*(.91f-.87f*Window(t,.29f,.71f));
        LongBody(l,start,start+side-p.X*.61f,q+side-p.X*.81f,q,.21f,p.Time,.093f,c,a,false);
        l.Part(d.y);
        Arc(l,q,p.X*.47f,p.Y*.47f,.39f,2.41f+t*3.21f,.17f,c,a,false,true);
        Facet(l,q+p.X*.43f,q-p.Y*.46f,p.X*.164f,Pigment.Steel,a);
    }

    /// <summary>柔尾从身侧横拂至实际被护的同道，末梢散开，遮住来势一面。</summary>
    internal static void PlumeTail(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var start=p.At+Vector2.up*.51f;
        var at=start+p.Section*Window(t,.03f,.57f)+Vector2.up*.47f;
        LongBody(l,start,start+Vector2.up*.86f,at-p.Y*.87f,at,.46f,p.Time,.107f,c,p.Working);
        if(t<=0)return;
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(Vector2.up,.39f*j);
            Feather(l,at,at+d*(.83f+.36f*t),.26f,.49f,c,p.Working);
        }
    }

    /// <summary>尾刺高挑再前扎，硬节沿尾弓收拢，尾钩中只剩一滴未入体的毒。</summary>
    internal static void ScorpionTip(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var toe=p.At+Vector2.up*.49f;
        var tip=Joint(p)+Vector2.up*.76f;
        var hump=Vector2.up*(1.39f+.51f*Cos(7*t));
        var waist=tip-p.X*.43f+Vector2.up*.51f;
        LongBody(l,toe,toe-p.X*.89f+hump,waist+hump,waist,.36f,p.Time,.071f,c,a,false);
        Spine(l,waist,tip,p.X*.23f,.17f,Pigment.Rock,a);
        Gloss(l,tip,.104f,.91f,Pigment.Spirit,a);
    }

    /// <summary>盘山逐拍缠紧，螺旋的最后一节向内翻钩，阵边没有额外的假护墙。</summary>
    internal static void HeavyCoils(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        int n=l.Detail>.39f?27:17;
        var prev=p.At+Vector2.right*r;
        for(int i=1;i<=n;i++)
        {
            float u=i/(float)n;
            var d=Ray(PI*3.71f*u+t*u*2.31f)*r*(1-.71f*u);
            var q=p.At+d+Vector2.up*u*.63f;
            l.Part(d.y);
            l.Line(prev,q,.61f*(1-.51f*u),c.Edge,a);
            l.Line(prev,q,.49f*(1-.47f*u),i%2==1?c.Mid:c.Base,a);
            var tuft=Vector2.Lerp(prev,q,.47f)+d.normalized*.26f;
            l.Line(prev+Vector2.up*.13f,tuft,.107f,c.Lit,a);
            prev=q;
        }
    }

    /// <summary>从拂尘一尾分出两股，再立山骨，至高境尾端绕峰背落下。</summary>
    internal static void TailPeak(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var root=p.At+Vector2.up*.81f*r;
        if(p.Seed>=3)PaintedHill(l,root,r*1.87f,t,a,1,true);
        int n=p.Seed==1?1:p.Seed==4?4:2;
        for(int i=0;i<n;i++)
        {
            float side=(i%2==0?-1:1);
            var x=Vector2.right*side*r;
            var head=root+x*(.87f+.53f*Sin(t*3+i))+Vector2.up*r*(1.57f+i*.27f);
            LongBody(l,root,root+x*2.61f,head+x*(1.84f-.19f*i),head,r*.31f,t+i,.14f,c,a,i%2==0,i<2);
        }
    }
}
