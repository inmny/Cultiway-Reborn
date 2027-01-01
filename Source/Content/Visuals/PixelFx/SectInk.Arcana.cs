using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>尖端沿实际飞行轴指向敌人。两侧薄片随推力翻转，后部绕过中心束。</summary>
    private static InkPattern Spire(PixelImage tip,PixelImage flank,float length,float width,int vanes,float spin) =>
        (InkLines l,in InkPose p,in Pigment c)=>
        {
            float a=p.Working, s=p.Scale;
            Vector2 head=p.At+p.X*(length*.42f*s),tail=head-p.X*length*s;
            float turn=p.Time*spin+p.Seed*.47f;
            for(int i=0;i<vanes;i++)
            {
                float theta=turn+i*(2*PI/vanes),x=Cos(theta),z=Sin(theta);
                var root=tail+p.X*((.36f+.16f*x)*length*s);
                var point=tail-p.X*((.18f+.13f*z)*s)+p.Y*(width*x);
                var wake=point-p.X*(.39f*s)+p.Y*(width*z*.17f);
                bool back=p.Behind||z<0;
                l.Line(wake,point,.071f*s,c.Lit,.58f*a,back);
                l.Between(flank,point,root,(.23f+.16f*Abs(z))*s,a,0,back);
                l.Spot(point,.061f*s,c.Core,a,back);
            }
            l.Line(tail,head,s*.24f,c.Base,a,p.Behind);
            l.Line(tail,head,s*.119f,c.Core,a,p.Behind);
            l.Between(tip,Vector2.Lerp(tail,head,.39f),head,s*.66f,a,0,p.Behind);
            l.Spot(head,s*.1f,c.Core,a,p.Behind);
        };

    internal static readonly InkPattern
        CoalTip=Spire(T.Cinder,T.FireQuill,2.42f,.57f,3,8.4f),
        FrostTip=Spire(T.Glacier,T.ManaGem,3.08f,.42f,2,-5.32f),
        Scoria=ThreadInk.Eddy(T.Crag,3,-4,.57f),
        Ether=Spire(T.ManaGem,T.ShardViolet,1.62f,.82f,3,-8.7f),
        ChargeOrb=ThreadInk.Eddy(T.ManaGem,4,6.2f,.27f),
        Gyre=ThreadInk.Eddy(T.ManaGem,3,-5.82f,.46f,true),
        Upflow=ThreadInk.Court(T.ShardViolet,6,.75f,5.9f,true),
        HolyFacet=Spire(T.WhiteLock,T.GlassWing,1.68f,.81f,2,5.31f),
        LockBurst=ThreadInk.Flight(T.Obelisk,4,1.45f,true),
        BellPeal=ThreadInk.Court(T.Lamp,5,.35f,4.6f,true),
        PortalKey=Spire(T.PortalBolt,T.BondLink,2.48f,.43f,2,6.1f),
        Doorway=ThreadInk.Court(T.PortalBolt,4,.73f,3.18f,true,true),
        Firefly=ThreadInk.Eddy(T.GlassWing,2,7.4f,.57f),
        MothLure=Spire(T.Lamp,T.PaperWing,1.63f,.89f,2,7.59f),
        Splinter=Spire(T.BoneRune,T.ToothRoot,2.65f,.61f,3,-5.32f),
        OssuaryGate=ThreadInk.Court(T.BoneRune,5,.66f,-2.48f,false,true),
        Mould=ThreadInk.Eddy(T.Skull,3,-4.37f,.23f,true),
        GraveToken=ThreadInk.Flight(T.BoneRune,2,1.71f),
        Marrow=ThreadInk.Eddy(T.Marrow,2,-6.42f,.35f),
        Quicksilver=ThreadInk.Eddy(T.SapGlass,3,5.55f,.74f),
        SeedDrop=ThreadInk.Eddy(T.Basilisk,2,-4.37f,.77f,true),
        FlySeed=ThreadInk.Flight(T.Pinion,3,2.41f),
        TinSpike=Spire(T.HotSteel,T.SapGlass,2.75f,.7f,3,7.3f),
        WakingEye=ThreadInk.Eddy(T.Iris,2,4.83f,.41f),
        Pendulum=ThreadInk.Court(T.MoonLens,4,.71f,-3.85f,true,true),
        Horror=ThreadInk.Eddy(T.SilkEye,3,-3.87f,.31f,true),
        Fetter=Spire(T.Iris,T.BondLink,2.18f,.66f,3,-5.86f),
        Survey=Spire(T.Grimoire,T.Vellum,1.98f,.85f,4,5.86f),
        StarKey=ThreadInk.Flight(T.PortalBolt,2,2.12f,true),
        TuningFork=Spire(T.StarCore,T.PortalBolt,2.54f,.75f,2,5.34f),
        SealBook=ThreadInk.Court(T.Vellum,5,.62f,4.25f,true,true),
        Prism=ThreadInk.Eddy(T.ManaGem,4,-5.25f,.23f,true);

    /// <summary>同一挡面有独立的底座、伸缩的承力件和顶棱。影子和脚点跟着挡面转向。</summary>
    private static InkPattern Palisade(PixelImage block,PixelImage finial,int n,float taper,float flex) =>
        (InkLines l,in InkPose p,in Pigment c)=>
        {
            float s=p.Scale;
            float fade=Clamp01(p.Y.magnitude*3)*p.Phase;
            if(fade<=.01f)return;
            for(int i=0;i<n;i++)
            {
                float u=i*2f/(n-1)-1;
                float lift=.85f-taper*u*u+flex*Sin(5.1f*p.Time+i*.92f);
                Vector2 foot=p.Point(u,0);
                Vector2 peak=p.Point(u*1.05f,lift);
                bool rear=foot.y>p.At.y;
                l.Part(foot.y-p.Ground);
                l.Spot(foot,.19f*s,c.Edge,fade*.63f,true,.47f);
                l.Between(block,foot,peak,(2.19f/n)*p.X.magnitude,fade,0,rear);
                l.Picture(finial,peak,.34f*s,.09f*u,fade,rear,foot.y-peak.y);
                l.Spot(peak+Vector2.up*(.077f*s),.048f*s,c.Core,fade,rear);
            }
        };
    internal static readonly InkPattern
        SnowRampart=Palisade(T.Glacier,T.ManaGem,7,.38f,.09f),
        Foil=Palisade(T.WhiteLock,T.MoonLens,5,.07f,.04f),
        PierWall=Palisade(T.MagicBrick,T.Obelisk,6,.12f,.02f),
        RibWall=Palisade(T.BoneRune,T.ToothRoot,7,-.12f,.13f),
        Absence=Palisade(T.RiftPanel,T.Vellum,5,.15f,.11f);
}
