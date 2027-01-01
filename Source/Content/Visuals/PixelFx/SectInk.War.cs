using UnityEngine;
using PixelFx;
using static UnityEngine.Mathf;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern
        LongLight=Spire(T.Broadsword,T.GlassWing,2.43f,.57f,2,4.47f),
        Riposte=Spire(T.Broadsword,T.HookNail,2.84f,.4f,2,-5.23f),
        CometPike=Spire(T.LancerTip,T.FireQuill,3.31f,.41f,3,6.35f),
        RankedPikes=ThreadInk.Flight(T.LancerTip,3,2.56f,true),
        TwoEdges=Spire(T.Hatchet,T.HookNail,2.66f,.77f,2,5.72f),
        BlackMaul=Spire(T.MaulHead,T.Crag,2.24f,.64f,4,-6.32f),
        Goshawk=Spire(T.ArrowHead,T.Pinion,2.88f,.81f,2,5.38f),
        VelvetBolt=ThreadInk.Flight(T.ArrowHead,3,2.72f,true),
        WarPennant=Spire(T.WarFlag,T.SunPinion,2.32f,.54f,2,4.33f),
        HorseFlag=ThreadInk.Flight(T.WarFlag,3,1.78f),
        Commands=ThreadInk.Court(T.WarFlag,5,.72f,3.91f,true,true),
        FlareWing=ThreadInk.Flight(T.SunPinion,4,2.3f,true),
        Staked=Palisade(T.Obelisk,T.WarShield,6,.21f,.03f),
        DrumPulse=ThreadInk.Court(T.WarDrum,4,.39f,3.92f,true),
        GoldenShout=ThreadInk.Eddy(T.WarDrum,3,-4.14f,.46f),
        FlameFist=Spire(T.Gauntlet,T.Cinder,1.77f,.67f,4,7.2f),
        BreathLion=Spire(T.OathHelm,T.SunPinion,1.54f,.83f,5,6.19f),
        SwordDescent=Descent(T.Broadsword,1,.49f,1.61f,.13f),
        PikesDown=Descent(T.LancerTip,3,.29f,1.44f,.55f),
        StarShafts=Descent(T.ArrowHead,7,.15f,.91f,.76f),
        AxeDescent=Descent(T.Hatchet,1,.94f,1.21f,.28f),
        HammerWave=Descent(T.MaulHead,1,.85f,1.44f,.11f),
        BucklerWave=ThreadInk.Court(T.WarShield,5,.37f,4.16f,true),
        RallyShields=ThreadInk.Court(T.WarShield,4,.63f,-1.49f,true,true),
        IronRing=Arcade(6,T.MagicBrick,T.WarShield,T.WarFlag,.52f,.035f,0,RallyShields);

    /// <summary>刃身带重的一侧先走，木柄追上。轮周有缺口，用它看清前后转向。</summary>
    internal static void WarWheel(InkLines l,in InkPose p,in Pigment c)
    {
        float angle=p.Time*15.6f,s=p.Scale,fade=p.Working;
        var a=new Vector2(Cos(angle),Sin(angle)*.71f);
        for(int i=0;i<8;i++)
        {
            float u=angle-.34f*i;
            var b=new Vector2(Cos(u),Sin(u)*.71f);
            l.Line(p.At+a*s,p.At+b*s,s*(.12f-.01f*i),i<3?c.Core:c.Lit,fade*(1-i*.106f),p.Behind||b.y>0);
            a=b;
        }
        a=new Vector2(Cos(angle),Sin(angle)*.71f);
        l.Between(T.Hatchet,p.At-a*s*.64f,p.At+a*s,s*.82f,fade,0,p.Behind);
        l.Spot(p.At,.081f*s,c.Core,fade,p.Behind);
    }

    /// <summary>每拍都有一个触地、卸劲、再起的过程。槊杆的远端和地面裂痕分别投影。</summary>
    private static InkPattern Descent(PixelImage head,int count,float width,float reach,float spread) =>
        (InkLines l,in InkPose p,in Pigment c)=>
        {
            float s=p.Scale,a=p.Working;
            float beat=p.Phase;
            int stamp=(int)p.Extrusion.x;
            float braced=stamp==0?0:1-SmoothStep(0,1,Clamp01((beat-.14f)*1.54f));
            float swing=stamp==0?1-beat:SmoothStep(0,1,Clamp01((beat-.18f)*2));
            float drop=stamp==0?1:braced;
            for(int i=0;i<count;i++)
            {
                float u=2.4f*(i+stamp)+p.Seed*.1f;
                var delta=new Vector2(Cos(u),.82f*Sin(u))*s*(spread*Sin((i+1)*1.73f));
                var ground=p.At+delta;
                float offset=count==1?0:Repeat(i*.69f,1);
                var tip=ground+Vector2.up*(s*(1.22f+.24f*offset)*swing);
                var edge=tip+new Vector2(-.31f*p.X.x-.24f*Sin(u)*swing,1)*s*reach;
                bool back=delta.y>0;
                float dissolve=a*Clamp01(1.18f-swing);
                l.Part(delta.y);
                l.Spot(ground,.47f*width*s,c.Edge,a*(.31f+.48f*drop),true,.41f);
                l.Line(tip,edge,.135f*width*s,c.Lit,dissolve,back);
                l.Between(head,edge,tip,s*width,dissolve,0,back);
                if(stamp==0)continue;
                l.Spot(ground,width*s*.24f,c.Core,a*braced,back,.66f);
                if(i>0&&l.Detail<.46f)continue;
                for(int z=-1;z<=1;z+=2)
                {
                    var grain=ground+new Vector2(z*(.12f+beat*.52f),.31f*Sin(PI*beat)+.08f*Cos(u))*s*width;
                    l.Picture(T.Shale,grain,.149f*width*s,u+z*beat*6,a*braced,back);
                }
            }
            if(stamp!=0)Furrow(l,p,c,s,beat,Min(9,4+count));
        };

    private static void Furrow(InkLines l,in InkPose p,in Pigment c,float s,float beat,int n)
    {
        float dust=SmoothStep(0,1,Clamp01(beat*3.8f));
        for(int i=0;i<n;i++)
        {
            float theta=p.Seed*.34f+i*2*PI/n;
            var dir=new Vector2(Cos(theta),Sin(theta));
            var turn=Vector2.Perpendicular(dir)*s*(Sin(i*3.57f)*.091f);
            var a=p.At+dir*s*.11f;
            var b=p.At+dir*s*(.14f+.36f*dust)+turn;
            var end=p.At+dir*s*(.21f+.73f*dust);
            float fade=p.Working*(1-beat);
            l.Line(a,b,.045f*s,c.Edge,fade,true);
            l.Line(b,end,.032f*s,c.Edge,fade,true);
            l.Line(a,b+Vector2.up*.026f*s,.016f*s,c.Lit,fade,true);
            l.Spot(end,.046f*s,c.Core,fade,true,.67f);
        }
    }

    internal static void Fault(InkLines l,in InkPose p,in Pigment c)
    {
        Furrow(l,p,c,p.Scale,p.Phase,12);
        for(int i=0;i<7;i++)
        {
            float angle=(i+.33f)*PI*2/7;
            float r=p.Scale*(.37f+.38f*p.Phase);
            var g=p.At+new Vector2(Cos(angle),.78f*Sin(angle))*r;
            var top=g+Vector2.up*(p.Scale*(.22f+.15f*Sin(angle*3))*Sin(PI*p.Phase));
            l.Part(g.y-p.Ground);
            l.Spot(g,p.Scale*.14f,c.Edge,p.Working*.59f,true,.52f);
            l.Picture(i%2==0?T.Crag:T.Shale,top,p.Scale*(.26f-.17f*p.Phase),p.Phase*3-angle,p.Working*(1-p.Phase),Sin(angle)>0,g.y-top.y);
        }
    }

    internal static void AncientHost(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,q=Sin(PI*p.Phase),a=p.Working;
        Vector2 origin=p.At+Vector2.up*s*(.4f+.09f*q);
        KnightInk.KnightBody(l,origin,p.X,s*1.44f,p.Time,a,p.Phase,c,9);
        for(int i=-1;i<=1;i+=2)
        {
            bool strike=i==(((int)p.Extrusion.x&1)==1?1:-1);
            var at=origin+new Vector2(.33f*i,-.07f)*s;
            var fist=p.At+new Vector2((.38f+.16f*q)*i,(strike?.57f*q:.41f)-.14f)*s;
            l.Line(at,fist,.16f*s,c.Edge,a,true);
            l.Between(T.Gauntlet,at,fist,.353f*s,a,0,!strike);
        }
        Furrow(l,p,c,s,p.Phase,8);
    }

    /// <summary>军旗先到，随后两侧各队跨步合拢。前后排按自己的脚点让开。</summary>
    internal static void WallOfMen(InkLines l,in InkPose p,in Pigment c)
    {
        int count=Clamp((int)p.Extrusion.x,1,6);
        float s=p.Scale,a=p.Working;
        for(int j=0;j<count;j++)
        {
            int side=(j&1)==0?1:-1;
            var lateral=Vector2.Perpendicular(p.X);
            var foot=p.At+p.X*(s*.42f*(j/2-1))+lateral*(side*s*(1-.44f*Clamp01((count-j-1+p.Phase)*.75f)));
            bool far=foot.y>=p.At.y;
            float lift=.028f*Sin(p.Time*9+j*4);
            l.Part(foot.y-p.Ground);
            l.Spot(foot,.16f*s,c.Edge,a*.56f,true,.41f);
            var grip=foot+Vector2.up*(s*(.22f+lift));
            var tip=grip+p.X*s*.28f-lateral*(s*.41f*side);
            l.Line(grip,tip,.038f*s,c.Lit,a,far);
            l.Between(T.LancerTip,Vector2.Lerp(grip,tip,.48f),tip,.116f*s,a,0,far);
            l.Picture(T.WarShield,grip,.224f*s,.26f*side,.95f*a,far);
            l.Picture(T.OathHelm,grip+Vector2.up*s*.157f,.172f*s,-.1f*side,a,far);
            if(j<2)l.Picture(T.WarFlag,foot+Vector2.up*s*.56f,.35f*s,.072f*Sin(5*p.Time),a,true);
        }
    }
}
