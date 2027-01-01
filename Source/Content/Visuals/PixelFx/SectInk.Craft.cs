using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>赤丹旋出炉口，内焰比外焰稍慢。</summary>
    internal static readonly InkPattern Censer=ThreadInk.Flight(T.Fire,3,1.63f,true);
    internal static readonly InkPattern Bitter=ThreadInk.Flight(T.Pill,4,1.81f);
    internal static readonly InkPattern Sprig=ThreadInk.Flight(T.Herb,3,2.83f);
    /// <summary>炉脚先触地，铜腹在上，内壁沿椭圆形口沿压暗。火从口沿后面冒出，不遮去整只鼎。</summary>
    internal static void Furnace(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,a=p.Working,s=p.Scale;
        float wide=Min(3.8f,s*(.64f+.052f*Sin(4*t)));
        float lift=SmoothStep(0,1,Clamp01(t*2.7f));
        var foot=p.At;
        var lip=foot+Vector2.up*(wide*(.61f+.14f*lift+.035f*Sin(5*t)));
        l.Spot(foot,wide,"#41263c",.48f*a,true,.46f);
        for(int k=0;k<3;k++)
        {
            float v=PI*(.5f+2*k/3f);
            var from=foot+new Vector2(.74f*Cos(v),.39f*Sin(v))*wide;
            var joint=Vector2.Lerp(from,lip,.44f);
            l.Line(from,joint,.22f*wide,"#472743",a,k==0);
            l.Line(from+Vector2.left*wide*.03f,joint,.115f*wide,"#ba6c2f",a,k==0);
            l.Picture(T.BrassJoint,from,wide*.22f,0,a,k==0);
        }
        for(int k=0;k<8;k++)
        {
            float phi=k*PI*.25f+t*.67f;
            var ember=Rim(p,phi,.84f);
            l.Picture(T.Fire,ember,s*.185f,Sin(phi+t)*.31f,a,Sin(phi)>0);
        }
        for(int j=0;j<2;j++)
        for(int i=0;i<14;i++)
        {
            float u=(i+14*j)*PI/14,v=u+PI/14;
            var first=new Vector2(Cos(u),Sin(u)*.43f)*wide;
            var last=new Vector2(Cos(v),Sin(v)*.43f)*wide;
            var lower=lip-Vector2.up*wide*.57f;
            var colour=i+j*2 is 1 or 2 or 3 ? "#c18d52" : i%4==0?"#89503a":i<6?"#855043":"#5a3836";
            l.Face(lower+first*.7f,lip+first,lip+last,colour,a,j==0);
            l.Face(lower+last*.7f,lower+first*.7f,lip+last,colour,a,j==0);
            l.Line(lower+first*.7f,lower+last*.7f,.097f*wide,"#442137",a,j==0);
            if(j==1 && i%3==1)
                l.Picture(T.BrassJoint,Vector2.Lerp(lip+first,lower+first*.7f,.59f),.212f*wide,-u,a);
        }
        l.Part(-.03f*s);
        l.Spot(lip,wide,"#f7b541",a,false,.43f);
        l.Spot(lip,wide*.88f,"#542635",a,false,.41f);
        l.Spot(lip+Vector2.down*wide*.062f,wide*.76f,"#c34729",a,false,.36f);
        for(int i=-1;i<=1;i+=2)
        {
            var ear=lip+new Vector2(i,.08f)*wide;
            l.Spot(ear,.236f*wide,"#6b3732",a,false,.79f);
            l.Spot(ear,.173f*wide,"#f4b956",a,false,.71f);
            l.Spot(ear,.101f*wide,"#713730",a,false,.72f);
        }
        l.Part(-.06f*s);
        for(int k=0;k<11;k++)
        {
            float u=Repeat(p.Time*1.61f+k*.213f,1);
            float q=t*2+k*1.48f;
            var root=lip+new Vector2(.64f*Cos(q),.17f*Sin(q)-.06f)*wide;
            var flame=root+new Vector2(.11f*Sin(u*6+k),u*.59f)*wide;
            l.Picture(T.Fire,flame,wide*(.43f-.23f*u),.29f*Sin(t*5+k),a*(1-u));
        }
        var centre=lip+Vector2.up*wide*(.38f+.11f*Sin(t*5));
        l.Spot(centre,wide*.22f,"#ffd16d",a*.43f);
        l.Picture(T.Pill,centre,.298f*wide,t*1.63f,a);
    }
    internal static void DrugCloud(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<15;i++)
        {
            float head=i*.91f+p.Time*.8f;
            float h=Repeat(.48f*p.Time+i*.37f,1);
            var v=Rim(p,head,.17f+.76f*h)+Vector2.up*.25f*h*p.Scale;
            float soft=Sin(h*PI)*p.Working;
            l.Spot(v,(.13f+.18f*h)*p.Scale,"#90da96",soft*.31f,Sin(head)>0,.75f);
            if(i%3==0)l.Picture(T.Herb,v,p.Scale*.22f,-head,soft,Sin(head)>0);
        }
    }

    /// <summary>针尾绛线绕颈，受力时向后绷直。针尖跟着弯曲的轨迹。</summary>
    internal static void Acu(InkLines l,in InkPose p,in Pigment c)
    {
        var tip=p.At+p.X*p.Scale*.73f;
        var heel=p.At-p.X*p.Scale*1.08f;
        l.Line(tip,heel,p.Scale*.145f,"#2f4059",p.Working,p.Behind);
        l.Line(tip+Vector2.up*.052f,heel+Vector2.up*.052f,p.Scale*.079f,"#ffffcf",p.Working,p.Behind);
        l.Spot(heel,.19f*p.Scale,"#edb251",p.Working,p.Behind);
        for(int i=1;i<=6;i++)
        {
            var next=p.Point(-p.Scale*(1.08f+.31f*i),.31f*Sin(i*1.13f-p.Time*14));
            l.Line(heel,next,.092f*p.Scale,"#e64754",p.Working*(1-.11f*i),p.Behind);
            heel=next;
        }
    }
    internal static void PulseNeedle(InkLines l,in InkPose p,in Pigment c)
    {
        Acu(l,p,c);
        l.Picture(T.BrassJoint,p.At,p.Scale*.44f,p.Time*8,p.Working,p.Behind);
    }

    /// <summary>悬壶送药。落下的珠子先入地，再从阵心漾开。</summary>
    internal static void Gourd(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,s=p.Scale,a=p.Working,b=Sin(t*3.7f);
        Vector2 feet=p.At, neck=feet+new Vector2(.19f*b,.53f+.08f*b)*s;
        l.Spot(feet,.44f*s,"#192d36",.53f*a,true,.44f);
        Ring(l,p,Pigment.Jade,.09f+.92f*p.Phase,1-p.Phase);
        l.Picture(T.MedicineFlask,neck,.62f*s,1.17f+b*.47f,a,true);
        for(int i=0;i<5;i++)
        {
            float u=Repeat(1.17f*t+.2f*i,1);
            var pt=neck+new Vector2(-.37f*(1-u),-.44f*u*u)*s;
            l.Picture(T.Drop,pt,s*.14f,-u*.5f,a,true);
        }
        for(int i=0;i<4;i++)
        {
            float h=i*PI/2+t;
            l.Picture(T.Needle,Rim(p,h,.72f),s*.23f,h,a,Sin(h)>0);
        }
    }

    internal static readonly InkPattern SpinRing=ThreadInk.Court(T.JadeSeal,3,.62f,5.4f);
    internal static readonly InkPattern Magnet=ThreadInk.Eddy(T.Serration,3,-5.6f,.17f,true);
    internal static readonly InkPattern Mallet=ThreadInk.Flight(T.ForgeHead,2,1.51f,true);
    internal static readonly InkPattern Cutting=ThreadInk.Flight(T.RuinEdge,4,2.2f);
    internal static void TreasureRiver(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<18;i++)
        {
            float t=i*.3491f+p.Time*2.77f;
            var at=Rim(p,t,.66f+.23f*Sin(t*3));
            var last=Rim(p,t-.31f,.66f+.23f*Sin((t-.31f)*3));
            float width=p.Scale*(.26f+.07f*Cos(t));
            l.Line(last,at,width*.23f,c.Lit,p.Working*.64f,true);
            var top=at+Vector2.up*width*(.63f+.5f*Sin(i+t*2));
            l.Spot(at,width*.4f,c.Edge,p.Working*.43f,true,.46f);
            l.Picture((i%4) switch{0=>T.Sword,1=>T.JadeSeal,2=>T.ForgeHead,_=>T.OilCup},top,width,t+PI*.5f,p.Working,Sin(t)>0);
        }
    }

    internal static readonly InkPattern FlyingSeal=ThreadInk.Flight(T.Writ,2,1.63f);
    internal static readonly InkPattern LoopSeal=ThreadInk.Court(T.Cinnabar,2,.44f,4.95f);
    internal static readonly InkPattern CinderLetter=ThreadInk.Eddy(T.Writ,3,-3.48f,.32f);
    internal static readonly InkPattern PaperGuard=ThreadInk.Flight(T.PaperMan,3,1.69f,true);
    internal static readonly InkPattern PaperFigures=ThreadInk.Court(T.PaperMan,5,.28f,2.51f);
    internal static void PaperGate(InkLines l,in InkPose p,in Pigment c)=>Posts(l,p,true);
    internal static void StandardWall(InkLines l,in InkPose p,in Pigment c)=>Posts(l,p,false);
    private static void Posts(InkLines l,in InkPose p,bool paper)
    {
        float h=p.Y.magnitude;
        if(h<.014f)return;
        for(int i=-3;i<=3;i++)
        {
            var foot=p.At+p.X*(i*.31f);
            bool rear=foot.y>p.At.y;
            float shiver=Sin(p.Time*5-i*.62f);
            var top=foot+p.Y*(.68f+.13f*shiver);
            l.Line(foot,top,paper?.048f:.14f,paper?"#f3b24b":"#65383b",Clamp01(h*2),rear);
            l.Picture(paper?T.Writ:T.BattleFlag,top,Min(h,.86f),.16f*shiver,Clamp01(h*2),rear);
        }
    }
    internal static void SealCanopy(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,s=p.Scale;
        for(int i=0;i<14;i++)
        {
            float h=PI*i/7+1.42f*t;
            var foot=Rim(p,h,.76f);
            var at=foot+Vector2.up*s*(.31f+.23f*Sin(h*2+t*5));
            l.Spot(foot,.13f*s,c.Edge,.38f*p.Working,true,.41f);
            l.Line(foot,at,.035f*s,c.Lit,p.Working*.54f,Sin(h)>0);
            l.Picture(i%3==0?T.Cinnabar:T.Writ,at,Min(s*.284f,1.89f),.16f*Sin(h*4),p.Working,Sin(h)>0);
        }
        Ring(l,p,c,.74f,.84f);
    }

    internal static readonly InkPattern FormLine=ThreadInk.Flight(T.BattleFlag,3,1.92f);
    internal static readonly InkPattern Wedge=ThreadInk.Flight(T.Pillar,2,2.08f,true);
    internal static readonly InkPattern ReturnFlag=ThreadInk.Eddy(T.BattleFlag,3,-4.26f,.38f,true);
    private static Vector2 Node(in InkPose p,int index)
    {
        float r=(index+.5f)*PI*.5f;
        return p.At+new Vector2(Cos(r),Sin(r))*(p.Extrusion.y*p.Scale);
    }

    /// <summary>旗脚就是实际受力点。断掉的边不连线，不显示还在完好的旗。</summary>
    internal static void FlagField(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time;
        for(int j=0;j<4;j++)
        {
            if((p.Contents&1<<j)!=0 || j>p.Extrusion.x)continue;
            float planted=j<p.Extrusion.x?1:p.Phase;
            var foot=Node(p,j);
            bool back=j<2;
            float a=p.Working*planted;
            if(j<p.Extrusion.x)
            {
                var side=Vector2.Perpendicular(foot-p.At).normalized*.43f*s;
                l.Line(foot-side,foot+side,s*.063f,c.Lit,a,true);
                l.Line(foot,p.At,s*.034f,c.Mid,a,true);
            }
            float wave=Sin(7*t-j);
            var top=foot+Vector2.up*(s*.6f*planted);
            l.Spot(foot,s*.15f,c.Edge,a*.53f,true,.48f);
            l.Line(foot,top,s*.052f,"#4f3931",a,back);
            l.Picture(T.BattleFlag,top+new Vector2(.12f,.014f*wave)*s,.44f*s,.13f*wave,a,back);
        }
    }

    internal static readonly InkPattern Tether=ThreadInk.Flight(T.BrassJoint,5,2.78f);
    internal static readonly InkPattern DollHead=ThreadInk.Flight(T.MaskGear,2,1.61f,true);
    internal static readonly InkPattern Joints=ThreadInk.Court(T.BrassJoint,3,.56f,3.79f);

    /// <summary>机枢先沉，铜肩后压，双臂按落子顺序扣合。被斩去的实际挂件从同一侧消失。</summary>
    internal static void Automaton(InkLines l,in InkPose p,in Pigment c)
    {
        int mounts=p.Contents>>16;
        float t=p.Time,s=p.Scale,a=p.Working,lean=.064f*Sin(3.8f*t);
        float shift=SmoothStep(0,1,Clamp01(t*.87f));
        Vector2 body=p.At+new Vector2(lean,.15f+.046f*Cos(t*4)+.068f*shift)*s;
        l.Spot(p.At,.51f*s,c.Edge,a*.62f,true,.54f);
        for(int i=0;i<4;i++)
        {
            if((p.Contents&1<<i)!=0||i>p.Extrusion.x)continue;
            var foot=Node(p,i);
            float phase=i<p.Extrusion.x?1:SmoothStep(0,1,p.Phase);
            int side=i is 0 or 3 ? 1 : -1;
            var joint=body+new Vector2((i<2?.28f:.155f)*side,i<2?.08f:-.135f)*s;
            if(i>=2)foot+=Vector2.up*(s*.11f*Abs(Sin(t*1.95f+i*PI*.5f)));
            else foot+=Vector2.up*s*(.036f+.131f*phase);
            var elbow=Vector2.Lerp(joint,foot,.51f)+new Vector2(.16f*side,.07f*Sin(t*6+i))*s;
            var end=Vector2.Lerp(joint,foot,phase);
            elbow=Vector2.Lerp(joint,elbow,phase);
            bool tool=i<2&&(mounts & 2<<i)!=0;
            l.Line(joint,elbow,.19f*s,"#302539",a,i<2);
            l.Line(joint,elbow,.088f*s,"#d18d4d",a,i<2);
            l.Line(elbow,end,.15f*s,c.Edge,a,i<2);
            l.Line(elbow,end,.071f*s,c.Lit,a,i<2);
            l.Picture(T.BrassJoint,elbow,.252f*s,t+i,a,i<2);
            l.Picture(i>=2?T.ScalePlate:tool?T.ForgeHead:T.Gauntlet,end,s*(tool?.5f:.3f),side*.4f,a*phase,i<2);
        }
        // 肩台有可见的顶面和前沿，错开脊柱与面甲，保留俯看时的进深。
        l.Part(-.045f*s);
        l.Spot(body+Vector2.down*.115f*s,.328f*s,"#302339",a,false,.78f);
        l.Spot(body,.36f*s,"#72432f",a,false,.58f);
        l.Spot(body+Vector2.up*.04f*s,.336f*s,"#d99a55",a,false,.57f);
        for(int j=-1;j<=1;j+=2)
        {
            var at=body+new Vector2(j*.258f,.041f+j*lean)*s;
            l.Picture(T.ScalePlate,at,.327f*s,j*.47f,a);
            l.Picture(T.BrassJoint,at+new Vector2(j*.009f,.039f)*s,.19f*s,t*j,a);
        }
        l.Part(-.09f*s);
        l.Picture(T.Lamellar,body-Vector2.up*.116f*s,.393f*s,lean,a);
        l.Picture(T.MaskGear,body+new Vector2(.041f,.083f)*s,.392f*s,-lean*1.6f,a);
        l.Picture(T.ScalePlate,body+new Vector2(.02f,.219f)*s,.346f*s,.27f-lean,a);
    }

    internal static void Fragments(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<13;i++)
        {
            float move=Clamp01(p.Time*2.4f);
            var point=Rim(p,PI*2*i/13,move)+Vector2.up*(move*(1-move)*p.Scale*(1+i%3));
            l.Picture(i%2==0?T.BrassJoint:T.ScalePlate,point,(.31f-.21f*move)*p.Scale,move*i,p.Working*(1-move*.7f));
        }
    }
}
