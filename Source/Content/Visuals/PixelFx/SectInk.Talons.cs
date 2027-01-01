using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern ClawTrace=ThreadInk.Flight(T.HookNail,3,1.79f);
    internal static readonly InkPattern Scent=ThreadInk.Eddy(T.HawkEye,2,3.85f,.23f);
    internal static readonly InkPattern Swallow=ThreadInk.Court(T.ToothRoot,6,.63f,-2.36f,true,true);
    internal static readonly InkPattern Tusks=ThreadInk.Eddy(T.ToothRoot,2,4.62f,.37f);
    internal static readonly InkPattern Quill=ThreadInk.Flight(T.Pinion,3,2.76f,true);
    internal static readonly InkPattern GoldTalon=ThreadInk.Flight(T.HookNail,4,1.27f,true);

    /// <summary>趾根、趾节、弯爪按同一握力逐段收拢，指尖稍后着地。</summary>
    private static void Grasp(InkLines l,Vector2 pad,Vector2 forward,float size,float close,float a,bool rear,int digits=4)
    {
        var along=forward.normalized;
        var across=Vector2.Perpendicular(along);
        for(int j=0;j<digits;j++)
        {
            float spread=(j-.5f*(digits-1))*.62f;
            float bend=SmoothStep(0,1,Clamp01(close*1.29f-.18f*Abs(spread)));
            var socket=pad+across*(spread*.28f*size);
            var arm=along*(1-.17f*Abs(spread))+across*(spread*(.48f-.21f*bend));
            var knuckle=socket+arm*(size*(.34f-.06f*bend))+Vector2.up*(.087f*size);
            var nail=knuckle+arm*(size*(.32f-.099f*bend));
            var tip=nail+along*(size*(.33f-.38f*bend))-across*(size*.13f*spread)
                -Vector2.up*(size*(.061f+.174f*bend));
            l.Line(socket,knuckle,.22f*size,"#25253a",a,rear);
            l.Line(socket,knuckle,.14f*size,"#5580a6",a,rear);
            l.Line(knuckle,nail,.17f*size,"#163654",a,rear);
            l.Picture(T.Knob,knuckle,.237f*size,spread*.26f,a,rear);
            l.Between(T.HookNail,nail,tip,.173f*size*Sign(spread),a,rear:rear);
            l.Spot(tip,.033f*size,"#fff4b5",a,rear);
        }
        l.Picture(T.Knob,pad,.556f*size,Atan2(along.y,along.x)-PI*.5f,a,rear);
        for(int i=-1;i<=1;i++)
            l.Picture(T.HookNail,pad-along*.21f*size+across*i*.104f*size,.137f*size,
                Atan2(-along.x,along.y)+.38f+i*.21f,a,rear);
    }

    internal static void Talon(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Steel,2.13f,.137f,3);
        Grasp(l,p.At-p.X*.37f*p.Scale,p.X,p.Scale*1.32f,Clamp01(p.Phase*1.42f),p.Working,p.Behind);
    }

    internal static void SkyTalons(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working;
        float impact=SmoothStep(0,1,Clamp01(p.Phase*3.17f));
        float open=SmoothStep(0,1,Clamp01((p.Phase-.34f)*1.67f));
        float press=impact*(1-open);
        l.Spot(p.At,.67f*s,"#142c47",a*(.19f+.23f*press),true,.45f);
        for(int i=-1;i<=1;i+=2)
        {
            float angle=.16f*Sin(p.Time*2.3f);
            var dir=new Vector2(-i,.27f*i+angle);
            var claw=p.At+new Vector2(i*(.84f-.4f*press),.29f-.28f*press-.137f*i)*s;
            l.Part(-.18f*i*s);
            Grasp(l,claw,dir,s*.84f,press,a,i<0);
            for(int j=-1;j<=1;j++)
            {
                var point=p.At+new Vector2(i*.55f,j*.181f)*s;
                l.Line(point,point+dir*.47f*s,.042f*s,"#a7eafa",a*.8f*press,true);
            }
        }
    }

    /// <summary>上颌与下颌分别从近远两侧合拢。犬齿比普通齿更长，舌面藏在牙床之后。</summary>
    private static void Jaw(InkLines l,Vector2 centre,Vector2 right,float extent,float gape,float a,bool rear)
    {
        var side=right.normalized;
        var up=Vector2.Perpendicular(side);
        float half=.16f+.41f*gape;
        int teeth=l.Detail>.4f?9:5;
        for(int k=1;k>=-1;k-=2)
        {
            var last=centre;
            for(int j=0;j<teeth;j++)
            {
                float u=2f*j/(teeth-1)-1;
                float y=half*(1-.65f*u*u)*k;
                var seat=centre+(side*u*.88f+up*y)*extent;
                var start=centre+(side*u*.88f+up*(y*.31f))*extent;
                var tip=seat-(up*k+side*(.21f*u))*(.15f+.22f*(j==1||j==teeth-2?1:.13f))*extent;
                bool back=rear||k>0;
                l.Line(start,seat,.267f*extent,"#522136",a,back);
                if(j>0)
                {
                    l.Line(last,seat,.217f*extent,"#3d1929",a,back);
                    l.Line(last,seat,.142f*extent,"#ce4d43",a,back);
                }
                l.Between(T.ToothRoot,seat,tip,.15f*extent,a,rear:back);
                last=seat;
            }
        }
    }

    internal static void Bite(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Bronze,1.64f,.12f);
        Jaw(l,p.At,Vector2.Perpendicular(p.X),p.Scale,Sin(PI*Clamp01(p.Phase*1.31f)),p.Working,p.Behind);
    }
    internal static void BigJaw(InkLines l,in InkPose p,in Pigment c)
    {
        float gape=1-Pow(Sin(p.Phase*PI),6);
        for(int i=0;i<3;i++)
            l.Spot(p.At,p.Scale*(.86f-.14f*i),i==0?"#49112d":i==1?"#34172d":"#110d1c",p.Working*.86f,true,.3f+.36f*gape);
        for(int j=0;j<16;j++)
        {
            float v=j*PI/8;
            var at=p.At+new Vector2(.82f*Cos(v),(.29f+.341f*gape)*Sin(v))*p.Scale;
            l.Picture(T.Crag,at,.241f*p.Scale,.61f*Cos(v*3),p.Working,true);
        }
        Jaw(l,p.At,new Vector2(1,.16f*Cos(p.Time*2)),p.Scale,gape,p.Working,false);
        Ring(l,p,Pigment.Bronze,.96f-.56f*p.Phase,.68f*(1-p.Phase));
    }
    internal static void ToothWall(InkLines l,in InkPose p,in Pigment c)
    {
        for(int k=-3;k<=3;k++)
        {
            float x=k*.29f;
            l.Between(T.ToothRoot,p.Point(x,0),p.Point(x*.64f,.61f+.34f*Abs(x)),.37f,1);
        }
    }

    /// <summary>肩关节先提起，肘和腕稍后伸平。外侧飞羽比内侧慢半拍，翻面时变窄不换向。</summary>
    private static void FanWing(InkLines l,Vector2 shoulder,int side,float s,float wave,float a,bool dark)
    {
        float angle=.24f+.58f*Sin(wave);
        var elbow=shoulder+new Vector2(side*.29f*Cos(angle),.27f*Sin(angle))*s;
        var wrist=elbow+new Vector2(side*.27f,.28f*Sin(wave-.57f))*s;
        var tile=dark?T.SunPinion:T.Pinion;
        int count=l.Detail>.42f?10:6;
        for(int i=count-1;i>=0;i--)
        {
            float f=i/(count-1f),t=wave-f*1.27f;
            var grip=f<.54f?Vector2.Lerp(shoulder,elbow,f/.54f):Vector2.Lerp(elbow,wrist,(f-.54f)/.46f);
            float spread=.21f+.37f*f;
            var tip=grip+new Vector2(side*spread*(.8f+.18f*Cos(t)),.37f*Sin(t)-.31f*(1-f))*s;
            l.Between(tile,grip,tip,s*(.13f+.043f*Cos(t))*side,a,rear:Sin(t)>.69f);
            if(i%2==0)l.Between(tile,grip,Vector2.Lerp(grip,tip,.67f),s*.118f*side,a);
        }
        l.Line(shoulder,elbow,.096f*s,dark?"#6d3826":"#5278a2",a);
        l.Line(elbow,wrist,.092f*s,dark?"#c84e26":"#87b9e3",a);
        l.Line(elbow,wrist,.038f*s,dark?"#ffe768":"#e8ffff",a);
    }

    internal static void WingBeat(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale;
        for(int k=-1;k<=1;k+=2)FanWing(l,p.At,k,s,p.Time*9,p.Working,false);
    }
    internal static void GreatWings(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working,beat=p.Time*2*PI/.71f;
        float drift=.15f+.073f*Sin(beat-.38f);
        l.Spot(p.At,.72f*s,"#1a2f4b",.29f*a,true,.32f);
        for(int k=-1;k<=1;k+=2)
        {
            var at=p.At+Vector2.up*s*drift;
            FanWing(l,at,k,s,beat,a,false);
            for(int i=0;i<6;i++)
            {
                float u=Repeat(p.Time*1.2f+i*.159f,1);
                var fleck=Rim(p,i*2.41f+u*k*1.87f,.42f+.57f*u);
                l.Picture(T.Pinion,fleck,s*.112f,k*(i*2+4*u),a*Sin(PI*u),i%2==0);
            }
        }
        Ring(l,p,Pigment.Glass,.28f+.72f*p.Phase,1-p.Phase);
    }
}
