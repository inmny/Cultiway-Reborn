using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>地足、承力柱、顶饰和最后闭合的中心各有升程。四面或六面的位置与受击面取同一角度。</summary>
    private static InkPattern Arcade(int columns,PixelImage baseStone,PixelImage pier,PixelImage crown,
        float height,float sway,float hanging,InkPattern middle,bool fan=false) =>
        (InkLines l,in InkPose p,in Pigment c)=>
        {
            int built=(int)p.Extrusion.x;
            float s=p.Scale,span=p.Extrusion.y*s,t=p.Time,a=p.Working;
            Vector2 first=default,previous=default;
            bool linked=false,close=false;
            int live=0;
            for(int i=0;i<columns;i++)
            {
                float u=PI*2*(i+.5f)/columns;
                Vector2 normal=new(Cos(u),Sin(u));
                var basePoint=p.At+normal*span;
                bool far=normal.y>0;
                l.Part(basePoint.y-p.Ground);
                if((p.Contents&(1<<i))!=0)
                {
                    // 已碎的边只留断屑，邻塔之间也不再有光桥。
                    l.Picture(baseStone,basePoint,s*.17f,u,.36f*a,true);
                    linked=false;
                    continue;
                }
                if(i>=built)
                {
                    if(i==built)
                    {
                        float beat=Clamp01(p.Phase);
                        l.Spot(basePoint,s*(.21f-.11f*beat),c.Lit,beat*a*.51f,true,.58f);
                        l.Picture(crown,basePoint+Vector2.up*s*(.33f-.22f*beat),s*.17f,beat*PI,a*beat,far);
                    }
                    continue;
                }
                live++;
                float pulse=Sin(4.53f*t-1.81f*i),lift=SmoothStep(0,1,Clamp01((built-i-1+p.Phase)*1.67f));
                float tilt=pulse*sway;
                var deck=basePoint+Vector2.up*(s*hanging*(.78f+.14f*pulse)*lift);
                var tip=deck+new Vector2(tilt,height*(1+.11f*pulse)+.053f*Cos(u*2))*s*lift;
                var left=tip+Vector2.Perpendicular(normal)*(s*.21f);
                var shadow=basePoint+new Vector2(.047f,-.051f)*s;
                l.Spot(shadow,.201f*s,"#241942",.43f*a,true,.55f);
                if(hanging>.01f)l.Line(shadow,deck,s*.026f,c.Mid,a*.51f,true);
                if(linked)
                {
                    SendLight(l,previous,tip,t,far,s,c,a*lift);
                }
                if(i==0){first=tip;close=true;}
                previous=tip;
                linked=true;
                if(i==columns-1 && close)SendLight(l,tip,first,t,far,s,c,a*lift);
                l.Picture(baseStone,deck,s*(.23f+.17f*lift),tilt*.39f,a,far,basePoint.y-deck.y);
                if(lift>.03f)
                {
                    l.Between(pier,deck,tip,s*(.16f+.08f*lift),a,0,far);
                    if(fan)
                    {
                        float stretch=.67f+.31f*pulse;
                        var wing=Vector2.Lerp(tip,left,stretch);
                        l.Between(baseStone,tip,wing,.15f*s,a*lift,0,far);
                        l.Between(baseStone,tip,2*tip-wing,-.15f*s,a*lift,0,far);
                    }
                    l.Picture(crown,tip,.235f*s,tilt*1.5f,a*lift,far,basePoint.y-tip.y);
                    l.Spot(tip+Vector2.up*s*.03f,.038f*s,c.Core,a*lift,far);
                }
            }
            if(live==0)return;
            l.Part(0);
            float scale=Clamp01((built-1+p.Phase)/columns);
            var pose=new InkPose(p.At,p.X,p.Y,t,scale,s*(.27f+.45f*scale),p.Seed,p.Extrusion,
                actionAge:p.ActionAge,working:a*Clamp01(scale*2.4f)*live/columns,contents:p.Contents);
            middle(l,pose,c);
        };

    /// <summary>拱桥中传递的亮点依桥跨前行，远近半段分别受人物遮挡。</summary>
    private static void SendLight(InkLines l,Vector2 start,Vector2 end,float t,bool far,float size,in Pigment color,float a)
    {
        var mid=.5f*(start+end)+Vector2.up*size*.12f;
        l.Line(start,mid,size*.039f,color.Mid,a*.8f,far);
        l.Line(mid,end,size*.039f,color.Mid,a*.8f,far);
        l.Line(start,end,size*.017f,color.Core,a*.63f,far);
        float phase=Repeat(t*1.48f,1);
        var moving=Vector2.Lerp(start,end,phase)+Vector2.up*size*(.23f*Min(phase,1-phase));
        l.Spot(moving,size*.038f,color.Core,a,far);
    }

    /// <summary>石台先离地，塔楼随后升出。背坡与塔尖沿同一竖轴投影，留出下方通行空间。</summary>
    private static void Turret(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working,v=SmoothStep(0,1,Clamp01(p.Phase*1.48f));
        var centre=p.At+Vector2.up*s*(.17f+.21f*v+.061f*Sin(3.42f*p.Time));
        l.Spot(p.At,s*.52f,c.Edge,a*.33f,true,.46f);
        l.Picture(T.Isle,centre,s*1.38f,0,a,true,p.At.y-centre.y);
        var deck=centre+Vector2.up*(s*.29f);
        for(int j=-1;j<=1;j++)
        {
            var root=deck+new Vector2(.41f*j,-.11f*Abs(j))*s;
            float rise=SmoothStep(0,1,Clamp01(p.Phase*1.72f-.47f*Abs(j)));
            var top=root+Vector2.up*(s*(1.17f-.57f*Abs(j))*rise);
            if(rise<.04f)continue;
            l.Between(T.Belfry,root,top,s*(.56f-.22f*Abs(j)),a,0,j==0);
            l.Spot(top,s*.047f,"#fffcc2",a,j==0);
        }
    }

    /// <summary>瞳孔追着绕行的光环开阖。中心保留暗部，虹膜与眼皮分开移位。</summary>
    private static void Gaze(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale, a=p.Working;
        float open=1-Pow(Max(0,Cos(p.Time*3.4f)),12);
        var centre=p.At+Vector2.up*s*.28f;
        Vector2 direction=new(Sin(2.52f*p.Time),.53f*Cos(3.81f*p.Time));
        l.Spot(centre,s*.65f,"#361749",a,true,.16f+.55f*open);
        l.Spot(centre+Vector2.up*s*.05f,s*.56f,"#efd1ff",a,true,.11f+.54f*open);
        l.Spot(centre+direction*(.18f*s),.28f*s,"#60318b",a*open,true);
        l.Spot(centre+direction*(.21f*s),.13f*s,"#251b40",a*open,true);
        l.Spot(centre+direction*(.21f*s)+new Vector2(-.09f,.08f)*s,.063f*s,"#fff5b5",a*open,true);
    }

    internal static readonly InkPattern
        Tempest=Arcade(6,T.Crag,T.Glacier,T.Cinder,.41f,.11f,0,ThreadInk.Eddy(T.Cinder,4,5.5f,.81f)),
        FluxFloor=Arcade(4,T.ManaGem,T.ShardViolet,T.StarCore,.24f,.042f,.08f,ThreadInk.Eddy(T.ShardViolet,2,-5.64f,.25f,true)),
        Aqueduct=Arcade(6,T.ShardViolet,T.ManaGem,T.Knob,.51f,.08f,.12f,ThreadInk.Court(T.ManaGem,7,.71f,4.51f,true)),
        Citadel=Arcade(6,T.MagicBrick,T.Obelisk,T.WhiteLock,.62f,.01f,0,ThreadInk.Court(T.WhiteLock,4,.61f,.36f,true)),
        Gallery=Arcade(6,T.MagicBrick,T.Arch,T.PortalBolt,.66f,.05f,.14f,ThreadInk.Eddy(T.PortalBolt,4,-4.35f,.47f,true)),
        BoneChoir=Arcade(6,T.BoneRune,T.Marrow,T.Skull,.33f,.14f,0,ThreadInk.Court(T.BoneRune,7,.62f,2.7f,false,true),true),
        ChangingGrove=Arcade(6,T.Pinion,T.SapGlass,T.Basilisk,.49f,.12f,.1f,ThreadInk.Eddy(T.Basilisk,3,4.61f,.34f),true),
        HallOfEyes=Arcade(6,T.DreamPetal,T.MoonLens,T.Iris,.34f,.073f,.18f,Gaze,true),
        Aerie=Arcade(6,T.Isle,T.Belfry,T.ManaGem,.53f,.014f,.33f,Turret);
}
