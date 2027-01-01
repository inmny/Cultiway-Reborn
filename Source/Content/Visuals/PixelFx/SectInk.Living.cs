using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern RootTip=ThreadInk.Flight(T.Bud,4,2.12f);
    internal static readonly InkPattern Vine=ThreadInk.Eddy(T.Briar,2,4.2f,.13f);
    internal static readonly InkPattern FallBlossom=ThreadInk.Flight(T.Flower,5,2.57f,true);
    internal static readonly InkPattern ScoutEye=ThreadInk.Court(T.HawkEye,3,.52f,-2.8f);
    internal static readonly InkPattern PawStrike=ThreadInk.Flight(T.Paw,3,1.4f);
    internal static readonly InkPattern Chrysalis=ThreadInk.Flight(T.Carapace,4,1.68f,true);
    internal static readonly InkPattern Nectar=ThreadInk.Eddy(T.Bud,3,-3.36f,.21f);

    /// <summary>根须扎入土中，冠盖分高低向外初展。侧枝逐节拖后，冠叶各自迎风翻面。</summary>
    internal static void GreenPillar(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working,t=p.Time;
        var trunk=p.At;
        float rise=SmoothStep(0,1,Clamp01(t*1.3f));
        l.Spot(trunk,.53f*s,"#223334",a*.56f,true,.43f);
        for(int n=0;n<7;n++)
        {
            float r=n*PI*2/7;
            var last=trunk;
            for(int j=0;j<5;j++)
            {
                float f=(j+1)*.185f;
                var pos=Rim(p,r+.12f*Sin(j*2+n),f*SmoothStep(0,1,Clamp01((t-.12f*j)*2.4f)));
                l.Line(last,pos,s*(.138f-.108f*f),"#452936",a,true);
                l.Line(last,pos+Vector2.up*.046f*s,s*(.074f-.06f*f),"#ad7145",a,true);
                last=pos;
            }
            if(rise>.5f)l.Picture(T.Bud,last,s*.18f,Sin(t*2+n),rise*a,true);
        }
        var top=trunk+new Vector2(.074f*Sin(2*t),.69f*rise)*s;
        l.Part(.1f*s);
        l.Line(trunk,top,.32f*s,"#422b30",a);
        l.Line(trunk+Vector2.left*.044f*s,top,.168f*s,"#95603a",a);
        for(int j=0;j<8;j++)
        {
            float angle=PI*.25f*j;
            float open=Clamp01((t-.067f*j)*1.69f);
            float lift=SmoothStep(0,1,open);
            var joint=Vector2.Lerp(trunk,top,.39f+.05f*j);
            var leaf=joint+new Vector2((.59f-.027f*j)*Cos(angle)+.05f*Sin(2*t-j*.62f),.23f*Sin(angle)+.16f)*s*lift;
            l.Part(.18f*s*Sin(angle)-.008f*j);
            l.Line(joint,leaf,s*.087f,"#553530",a);
            l.Picture(T.Canopy,leaf,s*(.45f+.09f*Cos(j*4)),.12f*Sin(3*t-j),lift*a);
            l.Picture(T.Fruit,leaf+new Vector2(.017f*Cos(3*t-j),-.145f)*s,s*.13f,.17f*Sin(4*t-j),a*lift);
        }
        l.Part(-.27f*s);
        l.Picture(T.Canopy,top,s*.59f,-.12f*Sin(t*1.9f),a*rise);
    }

    /// <summary>奔兽以四爪支地。前足伸出时后腿折起，腰随步幅伸缩，尾梢落后于转身。</summary>
    private static void Hunter(InkLines l,Vector2 foot,Vector2 way,float t,float w,float alpha,bool rear)
    {
        float gait=t*11.8f,step=Sin(gait),lift=Max(0,Sin(gait-.51f));
        var along=way.normalized;
        var across=Vector2.Perpendicular(along);
        Vector2 Project(Vector2 v)=>foot+new Vector2(v.x,v.y*.7f)*w;
        var rump=Project(-along*(.24f+.06f*step))+Vector2.up*((.127f+.1f*lift)*w);
        var shoulder=Project(along*(.16f+.04f*step))+Vector2.up*((.156f+.12f*lift)*w);
        var head=shoulder+new Vector2(.28f*along.x,.19f*along.y+.065f+.04f*Cos(gait))*w;
        l.Spot(foot,w*.466f,"#292234",alpha*(.44f-.24f*lift),true,.49f);
        var last=rump;
        for(int j=1;j<=5;j++)
        {
            float f=j*.2f;
            var tail=rump+(-along*.53f+across*(.31f*Sin(t*5-3*f)+.19f)+Vector2.up*.24f)*(w*f);
            l.Line(last,tail,w*(.122f-.048f*f),j%2==1?"#552e2d":"#ed993c",alpha,rear);
            last=tail;
        }
        for(int j=0;j<4;j++)
        {
            float side=(j&1)==1?1:-1;
            float beat=gait+side*.68f+(j<2?0:2.56f);
            float reach=.23f*Sin(beat);
            var joint=j<2?shoulder:rump;
            var toe=Project(along*((j<2?.22f:-.23f)+reach)+across*(.17f*side));
            toe+=Vector2.up*w*(.15f*Max(0,Cos(beat))+.08f*lift);
            var knee=(joint+toe)*.5f+along*(j<2?-.072f:.072f)*w;
            l.Line(joint,knee,.15f*w,"#743d2d",alpha,rear);
            l.Line(knee,toe,.112f*w,"#d37b30",alpha,rear);
            l.Spot(toe,.066f*w,"#ffdea0",alpha,rear,.72f);
        }
        bool back=along.y>.57f;
        float tilt=Cos(gait)*.069f;
        if(back)l.Picture(T.HuntBack,head,.426f*w,tilt,alpha,rear);
        l.Between(T.Pelt,rump-(shoulder-rump)*.35f,shoulder+(shoulder-rump)*.36f,.366f*w,alpha,rear:rear);
        if(!back)
        {
            bool profile=Abs(along.x)>.56f;
            l.Picture(profile?T.HuntSide:T.Hunt,head,(profile?.49f:.445f)*w*Sign(along.x),tilt,alpha,rear);
        }
    }
    internal static void BeastRoar(InkLines l,in InkPose p,in Pigment c)
    {
        Hunter(l,p.At,p.X,p.Time,p.Scale*1.91f,p.Working,p.Behind);
        Ring(l,p,c,.53f+.73f*Repeat(p.Time*2,1),.76f);
    }
    internal static void Pack(InkLines l,in InkPose p,in Pigment c)
    {
        int count=l.Detail>.42f?5:3;
        for(int j=0;j<count;j++)
        {
            float t=p.Time+j*.27f,angle=j*PI*2/count+p.Time*1.73f+.11f*Sin(t*3);
            float leap=Pow(Max(0,Sin(t*3.24f)),3);
            float radius=.83f-.19f*p.Phase-.36f*leap+.061f*Cos(j*2);
            var at=Rim(p,angle,radius);
            var forward=Rim(p,angle+.19f,radius-.14f*Cos(t*3.24f))-at;
            l.Part(at.y-p.At.y);
            Hunter(l,at,forward,t,p.Scale*(.57f+.064f*Cos(j*3)),p.Working,Sin(angle)>0);
        }
    }

    /// <summary>横向拍翼与腹节起落错半拍，金黄腹带和花粉辨别驯虫与本命蛊。</summary>
    private static void Forager(InkLines l,Vector2 at,float t,float w,float a,bool rear)
    {
        float beat=Sin(t*29);
        var body=at+Vector2.up*(w*.052f*beat);
        for(int k=-1;k<=1;k+=2)
        {
            var wing=body+new Vector2(k*(.24f+.13f*Abs(beat)),.21f+.19f*beat)*w;
            l.Between(T.GlassWing,body,wing,w*.28f,a*.87f,rear:rear);
        }
        l.Picture(T.HoneyBody,body,.58f*w,.36f*Cos(t*8),a,rear);
        l.Spot(body+Vector2.down*.29f*w,.12f*w,"#ffe674",a,rear);
    }

    internal static void MessengerBee(InkLines l,in InkPose p,in Pigment c) =>
        Forager(l,p.At,p.Time,p.Scale*1.5f,p.Working,p.Behind);
    internal static void CloudOfBees(InkLines l,in InkPose p,in Pigment c)
    {
        int n=l.Detail>.5f?18:8;
        for(int j=0;j<n;j++)
        {
            float phase=p.Time*(j%2==0?2.63f:-1.49f)+j*2.39f;
            float height=.19f+.1f*Sin(8*p.Time-j);
            var at=Rim(p,phase,.61f+.28f*Cos(3*phase+j));
            l.Spot(at,p.Scale*.077f,c.Edge,p.Working*.38f,true,.51f);
            l.Part(at.y-p.At.y);
            Forager(l,at+Vector2.up*p.Scale*height,p.Time+j*.19f,p.Scale*.254f,p.Working,Sin(phase)>0);
        }
    }
    internal static void HiveScreen(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<14;j++)
        {
            float t=p.Time+j*.31f;
            var at=p.Point(.94f*Sin(t*1.37f),.5f+.4f*Cos(2*t));
            Forager(l,at,t,Min(.73f,p.Y.magnitude*.41f),1,at.y>p.At.y);
        }
    }
}
