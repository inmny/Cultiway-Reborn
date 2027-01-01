using UnityEngine;
using Intake = Cultiway.Content.Combat.SkillV4.ImmortalArts;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class RiteInk
{
    private static readonly Pigment Rust=new("#291d2a","#591d26","#ae3927","#ff953c","#ffeb9d","#be3d21");
    private static readonly Pigment Night=new("#0c0b1c","#201739","#452c75","#886cea","#cdeefe","#7848da");
    private static readonly Pigment SilkDye=new("#301939","#622355","#b64288","#ff92c5","#ffe5dc","#a850d0");
    private static readonly Pigment JadeGold=new("#293131","#23514a","#bb722a","#ffc856","#fffad4","#7cc7ae");

    /// <summary>战刃压低刀背再甩出，残旗沿走过的弧线滞后。</summary>
    internal static void Scar(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Rust,2);
        float r=p.Scale,t=p.Time;
        var v=(p.X+p.Y.normalized*(.38f*Cos(9*t+p.Seed))).normalized;
        l.Between(T.RuinEdge,p.At-v*r,p.At+v*r*1.3f,r*.87f,p.Working,rear:p.Behind);
        l.Spot(p.At+v*r,.115f*r,Rust.Core,p.Working,p.Behind);
    }

    internal static void Pennon(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Rust,1);
        var v=p.Y.normalized;
        l.Between(T.WarSilk,p.At-p.X*p.Scale+v*Sin(p.Time*12)*.28f,p.At+v*.31f,p.Scale,p.Working,rear:p.Behind);
        l.Between(T.RuinEdge,p.At-p.X*p.Scale*.5f,p.At+p.X*p.Scale,p.Scale*.49f,p.Working,rear:p.Behind);
    }

    /// <summary>三股螺旋向内收缩，尾端的光点越过暗核后熄灭。</summary>
    internal static void VoidPearl(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Night,2);
        float r=p.Scale;
        l.Spot(p.At,r*.61f,Night.Edge,p.Working,p.Behind);
        l.Picture(T.Jaw,p.At,r*1.47f,-5*p.Time,p.Working,p.Behind);
        for(int j=0;j<3;j++)
        {
            float a=p.Time*7+j*2.0944f;
            var q=Ground(p,a,.94f);
            l.Between(T.VoidTooth,q,Ground(p,a+.96f,.67f),r*.31f,p.Working,rear:p.Behind);
        }
    }

    internal static void Fang(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,Night,1);
        float r=p.Scale;
        for(int j=-1;j<=1;j+=2)
            l.Between(T.VoidTooth,p.At-p.X*r*.73f+p.Y*j*.67f,p.At+p.X*r*.82f+p.Y*j*(.3f+.26f*Sin(13*p.Time)),
                j*r*.7f,p.Working,rear:p.Behind);
        l.Spot(p.At,r*.22f,Night.Lit,p.Working,p.Behind);
    }

    internal static void Cinder(InkLines l,in InkPose p,in Pigment c)
    {
        Fang(l,p,c);
        l.Spot(p.At,p.Scale*.39f,Rust.Mid,p.Working,p.Behind);
        l.Spot(p.At+Vector2.up*p.Scale*.13f,p.Scale*.21f,Rust.Core,p.Working,p.Behind);
    }

    internal static void Sigh(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,SilkDye,3);
        float r=p.Scale,t=p.Time;
        var q=p.At+Vector2.up*(.16f*r*Sin(t*10));
        for(int j=-1;j<=1;j+=2)
            l.Between(T.Silk,q-p.X*r+p.Y*j*(.7f+.46f*Cos(t*9+j)),q+p.Y*j*.21f,r*.51f*j,p.Working,rear:p.Behind);
        l.Picture(T.Masque,q,1.02f*r,.29f*Sin(7*t),p.Working,p.Behind);
    }

    internal static void Gaze(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,SilkDye,1);
        EyeAt(l,p.At,p.Scale,p.Time,p.Working,p.Behind);
    }

    private static void EyeAt(InkLines l,Vector2 at,float r,float t,float a,bool rear)
    {
        float open=.13f+.87f*SmoothStep(0,1,Abs(Sin(t*3.2f)));
        var h=Vector2.up*(open*r*.36f);
        l.Between(T.SilkEye,at-h,at+h,r*1.46f,a,rear:rear);
        l.Spot(at+Vector2.right*(.12f*r*Sin(5*t)),.1f*r,SilkDye.Edge,a,rear,open);
    }

    internal static void Seed(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,SilkDye,2);
        l.Picture(T.Silk,p.At,p.Scale*.77f,7*p.Time,p.Working,p.Behind);
        l.Spot(p.At,p.Scale*.19f,SilkDye.Core,p.Working,p.Behind);
    }

    internal static void Obol(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,JadeGold,1);
        float r=p.Scale;
        CoinAt(l,p.At,r*1.31f,p.Time*9+p.Seed,p.Working,p.Behind);
    }

    private static void CoinAt(InkLines l,Vector2 at,float size,float t,float a,bool rear)
    {
        var y=new Vector2(.27f*Sin(t),1)*size*.47f;
        l.Between(T.Cash,at-y,at+y,size*(.21f+.79f*Abs(Cos(t))),a,rear:rear);
    }

    internal static void Pointer(InkLines l,in InkPose p,in Pigment c)
    {
        Tail(l,p,JadeGold,2);
        l.Between(T.Sundial,p.At-p.X*p.Scale,p.At+p.X*p.Scale,.81f*p.Scale,p.Working,rear:p.Behind);
    }

    /// <summary>七个实际落拍共用脚点。战旌后倾，鬼面从后排起身，斩锋依次压地。</summary>
    internal static void WarCourt(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var foot=Ground(p,PI*.5f,.57f);
        var head=foot+Vector2.up*(r*(.34f+.27f*SmoothStep(0,1,4*t)+.043f*Sin(t*6)));
        l.Spot(p.At,r*.94f,Rust.Edge,.41f*a,true,.68f);
        for(int j=0;j<7;j++)
        {
            float f=j*PI*2/7+.24f;
            float swing=Repeat(t/.29f-j+7,7);
            float hit=1-Clamp01(swing*1.23f);
            var point=Ground(p,f,.91f);
            var raised=point+new Vector2(.28f*Cos(f+.36f),.76f+.17f*Sin(6*t+j))*r;
            var tip=Vector2.Lerp(raised,Ground(p,f-.41f,.29f),hit*hit);
            bool back=Sin(f)>0;
            l.Between(T.RuinEdge,point,tip,.34f*r,a,point.y-tip.y,back);
            if(hit>0)
            {
                l.Line(raised,tip,r*.13f*hit,Rust.Mid,a*hit,back);
                l.Line(raised,tip,r*.042f*hit,Rust.Core,a*hit,back);
                l.Spot(tip,.26f*r*(1-hit),Rust.Lit,a*hit,back,.4f);
            }
        }
        for(int s=-1;s<=1;s+=2)
        {
            var edge=head+new Vector2(.59f*s,.17f)*r;
            l.Between(T.WarSilk,edge+new Vector2(s*.12f*Sin(7*t+s),-.69f)*r,edge,r*.36f*s,a,rear:true);
        }
        l.Picture(T.AsuraMask,head,.99f*r,.056f*Sin(4*t),a,true,foot.y-head.y);
    }

    internal static void WarDrum(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<10;j++)
        {
            float angle=j*.62832f;
            var q=Ground(p,angle,.63f+.24f*Sin(p.Time*6));
            l.Between(T.WarSilk,q,q+Vector2.up*p.Scale*.63f,.35f*p.Scale,p.Working,rear:Sin(angle)>0);
        }
    }

    /// <summary>暗核离地，内外两层吸积带在球前后交错，弯牙只露出受光的侧面。</summary>
    internal static void Eclipse(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        float ball=Min(r,4.15f);
        var core=p.At+Vector2.up*ball*(.56f+.07f*Sin(t*5));
        var glow=(p.Contents&Intake.Ember)!=0?Pigment.Flame:(p.Contents&Intake.Ore)!=0?Pigment.Steel:
            (p.Contents&Intake.Earth)!=0?Pigment.Rock:(p.Contents&Intake.Wisp)!=0?Pigment.Spirit:Night;
        l.Spot(p.At,r*.96f,Night.Edge,a*.54f,true,.64f);
        int n=l.Detail<.45f?3:5;
        for(int j=0;j<n;j++)
        {
            var last=Vector2.zero;
            for(int k=0;k<=14;k++)
            {
                float u=k/14f,b=t*2.9f+j*PI*2/n+u*2.82f;
                var q=Ground(p,b,1.12f-.77f*u)+Vector2.up*(core.y-p.At.y)*u;
                if(k>0)
                {
                    l.Line(last,q,ball*(.043f+u*.136f),Night.Base,a,true);
                    l.Line(last,q,ball*(.019f+u*.042f),glow.Lit,a*.92f,true);
                    if (p.Contents!=0 && Repeat(t*1.3f+j*.31f-u,1)<.12f)
                        l.Spot(q,.055f*ball,glow.Core,a,Sin(b)>0);
                }
                last=q;
            }
        }
        float size=ball*(.43f+.033f*Sin(t*9));
        l.Spot(core,size+.23f,glow.Mid,a*.61f,true);
        l.Spot(core,size+.09f,glow.Core,a,true);
        l.Spot(core,size,Night.Edge,a,true);
        l.Spot(core+Vector2.up*ball*.045f,size*.89f,"#0a0815",a,true);
        for(int j=0;j<16;j++)
        {
            float b=j*PI*.125f-t*2.24f;
            float tilt=.31f*Cos(b)+.23f*Sin(b);
            var edge=core+new Vector2(Cos(b)*.83f,tilt)*ball;
            var tip=core+new Vector2(Cos(b+.41f)*.83f,.31f*Cos(b+.41f)+.23f*Sin(b+.41f))*ball;
            if(Sin(b)<0)
            {
                l.Line(edge,tip,.10f*ball,glow.Base,a*.79f,false);
                l.Line(edge,tip,.032f*ball,glow.Lit,a,false);
            }
            if ((j&1)==0)l.Between(T.VoidTooth,edge,tip,.185f*ball,a,rear:Sin(b)>0);
            if((p.Contents&Intake.Ore)!=0 && j%4==1)l.Picture(T.RuinEdge,edge,.24f*ball,-b,a,Sin(b)>0);
        }
    }

    /// <summary>真身由唤灵系统落位，五面薄纱轮流显出眼与面具。</summary>
    internal static void Masquerade(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        l.Spot(p.At,r*.94f,SilkDye.Base,.34f*a,true,.71f);
        for(int j=0;j<5;j++)
        {
            float f=j*1.256637f+t*1.76f;
            var foot=Ground(p,f,.77f);
            var brow=foot+Vector2.up*r*(.45f+.18f*Sin(t*5+j));
            bool rear=Sin(f)>0;
            float strength=a*(.67f+.26f*Cos(f));
            var last=foot;
            for(int k=1;k<=5;k++)
            {
                float b=f-k*.26f;
                var q=Ground(p,b,.78f)+Vector2.up*r*(.08f+.12f*Sin(8*t+j+k*.7f));
                l.Between(T.Silk,last,q,r*(.28f-.034f*k),strength,rear:Sin(b)>0);
                last=q;
            }
            l.Picture(T.Masque,brow,.56f*r,.23f*Sin(t*5+j),strength,rear,foot.y-brow.y);
        }
        EyeAt(l,p.At+Vector2.up*r*.87f,.74f*r,t,a,true);
    }

    /// <summary>命盘压在地上，外钱翻转，内针停走相间。钱影先行，坠星沿真实脉冲收束。</summary>
    internal static void Orrery(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        l.Spot(p.At,r*.96f,JadeGold.Base,.39f*a,true,.71f);
        float beat=t/.57f,turn=(Floor(beat)+SmoothStep(0,1,Repeat(beat,1)*2))*PI*.5f;
        for(int j=0;j<12;j++)
        {
            float f=j*PI/6+t*.61f;
            var q=Ground(p,f,.87f);
            var inner=Ground(p,-f,.57f);
            l.Line(q,Ground(p,f+.5236f,.87f),r*.037f,JadeGold.Lit,a,true);
            l.Line(inner,Ground(p,-f-.33f,.57f),r*.074f,JadeGold.Mid,a,true);
            l.Line(inner,Ground(p,-f,.37f),r*.023f,JadeGold.Core,a,true);
            float drop=Repeat(beat+j/3f,1);
            var at=q+Vector2.up*r*(.11f+.23f*Sin(PI*drop));
            l.Spot(q,.16f*r,JadeGold.Edge,a*.66f,true,.47f);
            CoinAt(l,at,r*.31f,5*t+j,a,Sin(f)>0);
            if(drop>.69f)l.Line(at,q,r*.048f,JadeGold.Core,a,true);
        }
        var tip=Ground(p,turn,.79f);
        l.Between(T.Sundial,Ground(p,turn+PI,.43f),tip,r*.39f,a,rear:true);
        l.Spot(p.At,.098f*r,JadeGold.Core,a,true);
    }
}
