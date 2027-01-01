using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>环水穿云，龙身迟于龙首抬高。须、分叉角与前爪各跟随所在身节的走向。</summary>
    internal static void FloodDragon(InkLines l,in InkPose p,in Pigment c)
    {
        int m=l.Detail>.45f?26:16;
        float s=p.Scale,t=p.Time,a=p.Working;
        float angle=1.77f*t+p.Seed%7;
        var prev=p.At;
        Ring(l,p,Pigment.Jade,.83f+.14f*p.Phase,1-p.Phase);
        l.Spot(p.At,.71f*s,"#123565",a*.28f,true,.74f);
        for(int j=m;j>=0;j--)
        {
            float f=(float)j/m;
            float phi=angle-f*5.37f;
            var drop=Rim(p,phi,.74f+.16f*Sin(phi*3+f*3)) + Vector2.right*s*.092f*Sin(t*2.37f-f*7);
            var at=drop+Vector2.up*(s*(.27f+.28f*Sin(t*3.87f-f*10.95f)+.16f*(1-f)));
            l.Part(drop.y-p.At.y);
            var dir=(at-prev).normalized;
            if(j<m)
            {
                l.Spot(drop,s*.115f,"#122a44",.32f*a,true,.45f);
                Vertebra(l,at,prev,s*(.238f-.147f*f*f),a,j==m-1,Sin(phi)>0);
                if(j==m/4||j==m*2/3)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        var palm=at+Vector2.Perpendicular(dir)*(.196f*s*side)+dir*(.05f*s);
                        l.Line(at,palm,.078f*s,"#156153",a);
                        Grasp(l,palm,dir,.116f*s,.5f+.5f*Sin(t*5+f),a,false,3);
                    }
                }
            }
            if(j==0)
            {
                float head=Atan2(dir.x,-dir.y);
                for(int k=-1;k<=1;k+=2)
                {
                    var side=Vector2.Perpendicular(dir)*k;
                    var cheek=at+side*s*.085f;
                    l.Between(T.Antler,cheek,cheek+(-dir*.31f+side*.139f)*s,s*.24f*k,a);
                    var last=cheek;
                    for(int i=1;i<=7;i++)
                    {
                        float u=i/7f;
                        var whisker=cheek+((.14f-u*.43f)*dir+side*(.08f*Sin(t*4-u*5)+.29f*u))*s;
                        l.Line(last,whisker,s*.016f,"#edeeab",a);
                        last=whisker;
                    }
                }
                l.Part(-.78f*s);
                l.Picture(T.DragonBrow,at,.56f*s,head,a);
                l.Picture(T.GoldCore,at+dir*s*(.39f+.036f*Cos(t*6)),.14f*s,t,a);
            }
            prev=at;
        }
    }

    /// <summary>九尾从腰后同根生出，先伸再扬，摆动由根部逐段传到尾尖。</summary>
    internal static void MoonCourt(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working,t=p.Time;
        var waist=p.At+Vector2.up*.097f*s;
        l.Spot(p.At,.53f*s,"#392059",.55f*a,true,.52f);
        for(int i=-4;i<=4;i++)
        {
            float fan=i*.51f;
            float length=SmoothStep(0,1,Clamp01(t*1.8f-Abs(i)*.173f));
            float spread=(.89f+.076f*Sin(4*t+i))*length;
            int count=l.Detail>.41f?7:4;
            var last=waist;
            l.Part(.022f*(5-Abs(i))*s);
            for(int j=1;j<=count;j++)
            {
                float u=(float)j/count;
                float phi=fan+u*.224f*Sin(t*3.21f+fan*2-u*3.94f)+.134f*Cos(fan-u*4.7f);
                var at=waist+new Vector2(Sin(phi),.84f*Cos(phi))*s*u*spread;
                float width=(.076f+.184f*Sin(u*2.79f))*s;
                l.Line(last,at,width,"#713c9f",a*length,true);
                l.Line(last,at+Vector2.up*s*.021f,width*.73f,"#b48ce7",a*length,true);
                var offset=new Vector2(Cos(phi),-Sin(phi))*(width*.11f);
                l.Line(last+offset,at+offset,width*.32f,"#f4dfff",a*length,true);
                if(j==count-1) l.Picture(T.MoonFur,at,s*.211f,-phi,a*length,true);
                if(j==count)l.Picture(T.MoonFur,at,s*.236f,-phi,a*length,true);
                last=at;
            }
            var spark=last+Vector2.up*s*(.123f+.051f*Sin(i+6*t));
            l.Spot(spark,s*.034f,"#cbfff4",a*length);
        }
        l.Part(-.17f*s);
        var head=p.At+new Vector2(.059f*Sin(t*3),.041f*Cos(2*t))*s;
        l.Picture(T.MoonEar,head,.55f*s,.116f*Sin(t*2.31f),a);
        for(int k=-1;k<=1;k+=2)
            l.Picture(T.Paw,head+new Vector2(k*.13f,-.196f)*s,.136f*s,k*.19f,a);
    }

    internal static void DawnBird(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working,beat=t*2*PI/.64f;
        var body=p.At+Vector2.up*(.36f+.087f*Sin(beat-.62f))*s;
        var disk=body+Vector2.up*.113f*s;
        l.Spot(p.At,.73f*s,"#582131",a*.38f,true,.45f);
        l.Spot(disk,s*.53f,"#ce3c17",a*.49f,true);
        l.Spot(disk,s*.44f,"#ffba37",a*.82f,true);
        l.Spot(disk,s*.343f,"#fff19a",a*.93f,true);
        for(int j=0;j<11;j++)
        {
            float angle=j*2*PI/11+t*.71f;
            var flame=Rim(p,angle,.88f);
            l.Picture(T.Fire,flame,.15f*s,.32f*Sin(t*7-j),a,Sin(angle)>0);
        }
        for(int j=-1;j<=1;j++)
        {
            var hock=body+new Vector2(j*.161f,-.16f)*s;
            var foot=hock+new Vector2(j*.077f,-.2f+.052f*Cos(beat-j))*s;
            l.Line(body,hock,.097f*s,"#342336",a);
            l.Line(hock,foot,.053f*s,"#ffbc46",a);
            for(int k=-1;k<=1;k++)
                l.Line(foot,foot+new Vector2(k*.061f,-.06f)*s,.026f*s,"#ffd755",a);
        }
        for(int k=-1;k<=1;k+=2)FanWing(l,body,k,s,beat,a,true);
        l.Part(-.08f*s);
        l.Picture(T.DawnCrow,body,.452f*s,.094f*Sin(t*3),a);
    }
}
