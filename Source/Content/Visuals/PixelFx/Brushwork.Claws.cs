using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>肩、爪腕、趾垫和爪尖沿实程分层。扑杀、勾回、横挠使用各自真正发力的时段。</summary>
internal static partial class Brushwork
{
    /// <summary>爪罡离身时三刃同根，外两刃迟半分，转弯时沿真速度偏转。</summary>
    internal static void TalonGale(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        Trail(l,p,r*2.97f,.121f*r,c,a,.17f);
        for(int j=-1;j<=1;j++)
        {
            var start=p.At-p.X*r*(.86f+.19f*Abs(j))+p.Y*j*.41f;
            var tip=p.At+p.X*r*(.97f-.24f*Abs(j))+p.Y*j*.76f;
            Spine(l,start,tip,p.Y*(.29f+.13f*Sin(p.Time*7+j)),r*.157f,c,a,p.Behind);
        }
        if(p.ActionAge<0)Paw(l,p.At-p.X*r,p.X,r,.69f,.71f,c,a,false,p.Behind);
    }

    /// <summary>爪腕沿真实接触路径伸出，肘略落后于指端，指节翻过时露爪尖。</summary>
    private static Vector2 WristOf(in InkPose p,Vector2 joint,float reach)
    {
        var along=(joint-p.At).normalized;
        return joint-along*Min(.57f*reach,Vector2.Distance(p.At,joint)*.44f);
    }

    /// <summary>撕裂以指端斜切，掌根回收时，三条短爪痕向外分离。</summary>
    internal static void HookedSwipe(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var end=Joint(p);
        var axis=(end-p.At).normalized;
        var q=WristOf(p,end,1.26f)+Vector2.up*.83f;
        l.Part(q.y-.83f-p.Ground);
        Spine(l,p.At+Vector2.up*.77f,q,-p.Y*.29f,.23f,c,a,false,.73f);
        Paw(l,q,axis,.79f,.81f,Window(t,.33f,.68f),c,a);
        if(t>.39f)for(int j=-1;j<=1;j++)
        {
            var root=end+Vector2.up*.73f+p.Y*j*.27f;
            l.Line(root,root-axis*.51f-p.Y*t,.097f,c.Lit,a*(1-t));
        }
    }

    /// <summary>后掌蹬地，前掌按下。腾空时身体的高度与落在原路的趾印分开。</summary>
    internal static void LeapingPaws(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.X*(.46f+.53f*t)+p.Y*j*(.31f+.29f*Sin(PI*t));
            l.Part(q.y-p.At.y);
            Paw(l,q,p.X,.57f,Sin(PI*t),t,c,a);
            if(p.Path==null)continue;
            var heel=p.Path.Behind(.41f+1.61f*t,out float gap);
            if(gap<=0)Paw(l,(Vector2)heel+p.Y*.34f*j,p.X,.63f,.41f,.11f,c,a,true);
        }
        Shade(l,new(p.At.x,p.Ground),.83f,a,p.Extrusion.y);
    }

    /// <summary>擒爪等到回腕才发力，双掌内扣。爪尖仍以当拍的钳位为准。</summary>
    internal static void GatherClaw(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        float close=Window(t,.31f,.64f);
        var joint=Joint(p);var x=(joint-p.At).normalized;
        var side=Vector2.Perpendicular(x);
        for(int j=-1;j<=1;j+=2)
        {
            var wrist=joint-x*.43f+side*j*(.84f-.41f*close);
            l.Part(wrist.y-p.Ground);
            var raised=wrist+Vector2.up*.76f;
            Spine(l,p.At+Vector2.up*.77f,raised,side*.43f*j,.18f,c,p.Working,false,.69f);
            Paw(l,raised,Turn(x,-j*(.23f+.61f*close)),.59f,1-close,close,c,p.Working);
        }
    }

    /// <summary>挠背时肘从身后抡起，翻掌的外刃比回身更慢一拍。</summary>
    internal static void OverShoulder(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var tip=Joint(p);
        var x=(tip-p.At).normalized;
        var elbow=p.At-p.X*.31f+p.Y*(.53f*Cos(PI*t))+Vector2.up*.93f;
        var wrist=WristOf(p,tip,1.27f)+Vector2.up*(.61f+.31f*Sin(PI*t));
        l.Part(tip.y-p.Ground);
        Bone(l,elbow,wrist,.183f,c,a);
        Paw(l,wrist,Turn(x,.13f*Sin(9*t)),.81f,.91f,.43f,c,a);
        var y=Vector2.Perpendicular(x);
        if(t>.23f&&t<.83f)
            for(int j=0;j<3;j++)Spine(l,wrist+x*(.23f*j),wrist-y*.81f+x*(.29f*j),x*.21f,.054f,c,a);
    }

    /// <summary>磨爪两掌交错，接触时只扬火星，不产生对敌的假伤口。</summary>
    internal static void HoneNails(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up;
        float gap=.71f+.27f*Cos(4*PI*t);
        for(int j=-1;j<=1;j+=2)
        {
            var wrist=q+new Vector2(j*gap,.29f*Sin(t*PI*4+j*1.57f));
            Paw(l,wrist,-Vector2.right*j,.81f,.41f,.29f,c,a);
        }
        if(gap<.62f)Glint(l,q,.47f,t*9,Pigment.Bronze,a);
    }

    /// <summary>辨踪沿走过的路印出带淡色的趾痕，目标没有被勘破时绝不描出其位置。</summary>
    internal static void BrokenScent(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var x=p.X;
        if(p.Path!=null)for(int i=0;i<5;i++)
        {
            var mark=p.Path.Behind(p.Scale*i*1.31f,out float rest);
            if(rest>0)break;
            Paw(l,(Vector2)mark+p.Y*(i%2==0?.41f:-.41f),x,.41f,.71f,0,c,a*(1-.17f*i),true);
        }
        for(int j=-1;j<=1;j+=2)
            Strand(l,p.At,p.At-x*.91f+p.Y*j,p.Y*.24f*j,.079f,p.Time,.087f,c.Lit,a,p.Behind);
        Gloss(l,p.At,.24f,.73f,c,a,p.Behind);
    }

    /// <summary>裂云四趾由高处错拍压下，暗爪投地，根部关节朝向同一掌心。</summary>
    internal static void TalonField(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var pad=p.At+Vector2.up*(1.51f*r-.31f*p.Phase);
        l.Part(r*.47f);
        l.Picture(T.PawBack,pad,r*1.27f,.19f,a);
        for(int j=0;j<4;j++)
        {
            float f=Window(p.Extrusion.x+p.Phase,j+.13f,j+1);
            var d=Ray(.37f+j*1.57f)*r;
            var knuckle=pad+d*.59f;
            var toe=p.At+d*(.97f-.29f*f);
            var tip=toe+Vector2.up*((1-f)*r);
            l.Part(d.y);
            Shade(l,toe,.47f,a,1-f);
            Bone(l,pad,knuckle,.16f*r,c,a);
            Spine(l,knuckle,tip,d*.29f,.147f*r,c,a);
        }
    }

    /// <summary>裂天巨爪以腕根为轴，一掌、双掌、三次错抓到云上展趾。</summary>
    internal static void RendingSky(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        int n=p.Seed==1?1:p.Seed==3?3:2;
        for(int j=0;j<n;j++)
        {
            float side=j-(n-1)*.5f;
            var toe=p.At+new Vector2(side*1.89f,1.83f+.63f*Sin(PI*t+j))*r;
            l.Part(1.31f+side*.37f);
            var axis=Turn(Vector2.down,-side*.61f);
            Paw(l,toe,axis,p.Seed==4?r*1.63f:r*.89f,1-t,t,c,a);
        }
    }

    internal static void FurCuts(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j++)
        {
            var q=p.At+Vector2.up*.91f+p.Y*j*.19f;
            var d=Turn(p.X,-.61f);
            Facet(l,q-d*(.61f-.41f*t),q+d*(.61f+.21f*t),Vector2.Perpendicular(d)*.071f,c,1-t);
        }
    }
}
