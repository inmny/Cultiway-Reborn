using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>白金的门闩、拱卫和城防。镜片服从原挡面，城墙服从实有的阵边，施护服从真实受领者。</summary>
internal static partial class Brushwork
{
    /// <summary>上部的缺口随门闩开合，锁舌和钥柄贴在前壁。</summary>
    private static void Padlock(InkLines l,Vector2 at,float r,float opened,in Pigment c,float a)
    {
        var x=Vector2.right*r;var h=Vector2.up*r;
        var toe=at-x*.19f*opened;
        Arc(l,toe+h*(.24f+.13f*opened),x*.39f,h*.59f,opened*1.37f,PI-opened*1.37f,.163f*r,c,a);
        Slab(l,at-h*.39f,x*.51f,h*.17f,h*.61f,c,a);
        l.Spot(at-h*.09f,r*.139f,c.Edge,a);
        l.Line(at-h*.1f,at-h*.29f,.139f*r,c.Edge,a);
        l.Line(at-x*.43f,at-x*.19f,.071f*r,c.Core,a);
    }

    /// <summary>方塔依次叠砌。城垛顶面向上，箭窗只开在向前的那一面。</summary>
    private static void BeaconKeep(InkLines l,Vector2 toe,float width,float height,int floors,
        float kindled,in Pigment c,float a,bool back=false)
    {
        if(height<.06f)return;
        Vector2 x=new Vector2(.49f,-.11f)*width,z=new Vector2(.17f,.31f)*width;
        Vector2 up=Vector2.up*height;
        Shade(l,toe,width*.76f,a);
        Slab(l,toe,x*1.24f,z*1.23f,up*.16f,c,a,back);
        var deck=toe+up*.14f;
        float step=.69f/floors;
        for(int k=0;k<floors;k++)
        {
            var p=deck+up*(k*step);
            Slab(l,p,x,z,up*step,c,a,back);
            var slit=p-z+up*step*.19f;
            l.Line(slit,slit+up*step*.51f,.131f*width,c.Edge,a,back);
            if(kindled>.043f)l.Spot(slit+up*.41f*step,width*.081f,c.Core,a*kindled,back);
        }
        var top=toe+up*.83f;
        Slab(l,top,x*1.19f,z*1.19f,up*.09f,c,a,back);
        for(int j=-1;j<=1;j+=2)
        {
            var corner=top+up*.91f*.09f+x*.81f*j;
            Slab(l,corner,x*.31f,z,up*.13f,c,a,back);
        }
        if(kindled>.01f)
            Blaze(l,top+up*.17f,Vector2.up,.31f*width,kindled,c,a*kindled,back);
    }

    /// <summary>沿轴心正着押出的钥印，齿面先到，印环仍有余转。</summary>
    internal static void KeeperKey(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var h=p.At-p.X*.31f*r;
        var y=p.Y*(.51f+.19f*Sin(8*p.Time));
        Trail(l,p,r*1.73f,r*.071f,c,a);
        Arc(l,h,p.X*r*.49f,y,0,2*PI,.179f*r,c,a);
        var tip=p.At+p.X*.86f*r;
        l.Line(h,tip,.26f*r,c.Edge,a,p.Behind);
        l.Line(h,tip,.14f*r,c.Core,a,p.Behind);
        for(int j=0;j<3;j++)
        {
            var tooth=tip-p.X*(.17f*j*r);
            l.Line(tooth,tooth-y*(.71f-.41f*(j%2)),.11f*r,c.Lit,a,p.Behind);
        }
    }

    /// <summary>护盾只在掌前增加一片向外旋入的尖底小盾，真正承伤的一层不提前出现。</summary>
    internal static void ShrineShield(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*1.17f+p.X*(.61f+.29f*Sin(PI*t));
        var x=Vector2.right*r*(.39f+.11f*Sin(PI*t));
        var y=Vector2.up*r;
        var top=q+y*.57f;var tip=q-y*.61f;
        l.Face(top,q-x,tip,c.Lit,a*.83f);
        l.Face(top,q+x,tip,c.Mid,a*.97f);
        l.Line(top,tip,.091f,c.Core,a);
        l.Line(q-x,tip,.13f,c.Base,a);
        l.Line(q+x,tip,.13f,c.Edge,a);
        Gloss(l,q,r*.19f,1,Pigment.Glass,a);
    }

    /// <summary>六棱镜的折射随面法线改变。正面透出中心，侧面沿两道棱线流光，挡面和翻起角取自镜体。</summary>
    internal static void PrismaticGlass(InkLines l,in InkPose p,in Pigment c)
    {
        if (p.Y.sqrMagnitude < .001f || p.Phase <= .001f) return;
        var f = new Facing(p, true);
        float a = p.Phase, t = p.Time;
        // 镜坯六切，中央留一道折光脊。掠过侧面时仍能见两次折射，不将镜面转向观者。
        float normal = Abs(f.Across.normalized.x);
        if (normal > .027f) InkPatterns.GlassFace(l, p, .012f);
        var peak = f.At + f.Depth * 1.46f;
        var x = f.Across;
        var y = f.High;
        for (int j=0;j<6;j++)
        {
            float q = PI * (j / 3f + .5f);
            float q2 = q + PI / 3;
            var d = x * Cos(q) + y * Sin(q);
            var e = x * Cos(q2) + y * Sin(q2);
            var cut = f.At + d;
            var tip = f.At + e;
            float shine = Pow(.5f + .5f * Cos(t * 5.7f - q * 2), 3);
            l.Part(x.y * (Cos(q) + Cos(q2)) * .5f);
            l.Face(cut, tip, peak, j%2 == 1 ? c.Mid : Pigment.Arc.Mid, (.39f + .29f*shine) * a);
            var edge = f.Depth * (.68f + .18f * shine);
            l.Face(cut-edge, tip-edge, tip+edge, c.Base, a);
            l.Face(cut+edge, cut-edge, tip+edge, c.Lit, a);
            l.Line(cut-edge,tip-edge,.092f,c.Edge,a);
            l.Line(cut+edge,tip+edge,.086f,c.Core,a);
            l.Line(peak, cut+edge,.073f,c.Lit,a);
            if (l.Detail > .32f)
                l.Line(peak, f.At + e*.81f, .06f, Pigment.Arc.Fleck, shine*a);
        }
        // 侧棱从两枚尖端合入同一颗棱心。碎光在棱脊外轮流亮起。
        for (int j=-1;j<=1;j+=2)
        {
            float wave=.5f + .5f*Sin(6*t+j);
            var side = f.Depth * (1.92f - normal*.68f) * j;
            var line = f.Pin(l, j*.62f, 0, j) + side;
            var low = f.At - y + f.Depth * (.64f * j);
            var high = f.At + y + f.Depth * (.64f * j);
            l.Face(low, line, high,j>0 ? c.Fleck : Pigment.Arc.Base,(1-normal)*a*.69f);
            l.Line(low,line,.092f,j>0 ? c.Lit : c.Base,a);
            l.Line(line,high,.076f,c.Core,a);
            if (l.Detail>.22f)
                Glint(l,Vector2.Lerp(line, j>0 ? high : low, wave),.16f*p.Scale,t,c,a);
        }
    }

    /// <summary>同伴身上的锁先崩齿，锁梁随后抽出。</summary>
    internal static void OpenLock(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up*(1.39f+t*.61f);
        Padlock(l,q,.81f*p.Scale,Window(t,.03f,.47f),c,a*(1-t*t));
        if(t>.31f)for(int j=-1;j<=1;j+=2)
        {
            var toe=q+Vector2.right*t*j;
            Spine(l,toe,toe+Vector2.up*t,Vector2.right*.19f*j,.139f,c,a*(1-t));
        }
    }

    /// <summary>石柱之间留有通光面，真正被撞的位置才绽开金光。</summary>
    internal static void MarblePosts(InkLines l,in InkPose p,in Pigment c)
    {
        float span=p.X.magnitude,h=p.Y.magnitude;
        if(h<.037f)return;
        var x=p.X;
        l.Face(p.At-x,p.At-x+p.Y,p.At+x,c.Mid,.29f);
        l.Face(p.At+x,p.At-x+p.Y,p.At+x+p.Y,c.Lit,.26f);
        for(int j=0;j<=4;j++)
        {
            var d=x*(j*.5f-1);
            var q=p.At+d;
            float weight=Clamp01(1-(p.Section-d).magnitude*.73f)*p.Working;
            l.Part(d.y);
            BeaconKeep(l,q,Clamp(span*.21f,.44f,.91f),h*(j%2==0?1:.69f),1,weight,c,1);
            if(j>0)l.Line(q-x*.5f+p.Y*.73f,q+p.Y*.73f,.139f,c.Fleck,.97f);
        }
        if(p.Working>.01f)Glint(l,p.At+p.Section+p.Y*.41f,.53f,p.Time,c,p.Working);
    }

    /// <summary>钟口朝地，撞木抽离后几乎贴地的禁声带向前铺展。</summary>
    internal static void Belfry(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase,half=Acos(Clamp(p.Section.x,-1,1));
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        var q=p.At+Vector2.up*1.49f;
        Bell(l,q,.83f,.19f*Sin(t*9),c,a);
        var head=q+Vector2.right*(.57f+.51f*Sin(PI*t));
        l.Line(head,head+new Vector2(.81f,.13f),.23f,c.Edge,a);
        l.Line(head,head+new Vector2(.81f,.13f),.11f,c.Lit,a);
        if(r<.24f)return;
        for(int i=0;i<2;i++)
        {
            float z=r*(1-i*.093f);
            Arc(l,p.At+Vector2.up*.27f,p.X*z,p.Y*z,-half,half*2,.14f,c,a*(1-.57f*i),i==1,true);
        }
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(p.X,half*j*.37f);
            var toe=p.At+d*r;
            l.Part(toe.y-p.At.y);
            l.Line(toe,toe+Vector2.up*(.39f+.19f*Cos(j+t*11)),.093f,c.Core,a);
        }
    }

    /// <summary>掌印从侧面转正。近身拍下的时刻取真实手程。</summary>
    internal static void SignaturePress(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var edge=Joint(p);
        var q=edge+Vector2.up*(.71f+.66f*(1-Sin(PI*t)));
        var x=Vector2.right*(.26f+.41f*Sin(PI*t));
        var h=Vector2.up*.79f;
        var axis=(edge-p.At).normalized;
        var grip=p.At+Vector2.up*.87f;
        Spine(l,grip,q,-p.Y*.29f,.16f,c,a);
        l.Part(edge.y-p.At.y);
        Slab(l,q-h*.41f,x,new Vector2(.11f,.19f),h*.86f,c,a);
        l.Line(q-x*.69f,q+x*.69f,.095f,c.Core,a);
        l.Line(q-h*.26f,q+h*.21f,.095f,c.Core,a);
        for(int j=-1;j<=1;j+=2)
            l.Spot(q+x*(.63f*j)-axis*.031f,.13f,c.Base,a);
    }

    /// <summary>代守的几块塔砖沿交出者与受领者间的路飞抵，最后合在受术者前侧。</summary>
    internal static void CarryWall(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        for(int j=0;j<3;j++)
        {
            float u=Window(t,.091f*j,.51f+.091f*j);
            var delta=p.Section*u;
            var at=p.At+delta+Vector2.up*(.09f+j*.39f+.86f*Sin(PI*u));
            l.Part(delta.y);
            Slab(l,at,new(.61f,-.061f),new(.11f,.13f),Vector2.up*.37f,c,a);
            if(u>.9f)l.Spot(at+Vector2.up*.21f,.089f,c.Core,a);
        }
    }

    /// <summary>封音落到嘴边，只见两层短短的金栅。</summary>
    internal static void HushedLips(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var q=p.At+Vector2.up*1.31f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(Vector2.right,j*.26f)*(.21f+.16f*t);
            l.Line(q-d,q+d,.13f,c.Base,1-t);
            l.Spot(q+d,.103f,c.Core,1-t);
        }
    }

    /// <summary>镇压成功时留一瞬锁痕。</summary>
    internal static void LockFlash(InkLines l,in InkPose p,in Pigment c) =>
        Padlock(l,p.At+Vector2.up*.81f,.57f+.21f*Sin(p.Phase*PI),0,c,1-p.Phase);

    /// <summary>六座塔各守一边。石基、城垛和承击墙均不跨越已被夺去的位置。</summary>
    internal static void TowerFort(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);
            float s=b.Press(i);
            Panel(l,b,i,1.11f,c,s,b.A);
            BeaconKeep(l,q,b.Size*1.41f,1.79f-.47f*s,2,s,c,b.A);
        }
        if(b.Landed==0)BeaconKeep(l,b.At,.77f,1.56f*p.Phase,2,0,c,b.A);
    }

    /// <summary>低阶只见门印，中阶数座塔顶来回交接光脉，高阶结成有纵深的两圈城防。</summary>
    internal static void FirmamentBastion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var ranks=new RankLine(p,p.Seed+1);
        int n=ranks.Slots;
        if(p.Seed==1){Padlock(l,p.At+Vector2.up*r*1.41f,r,.11f,c,a);return;}
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float phase=.29f*t+j*2*PI/n;
            int floors=1+(p.Seed>4?1:0)+(p.Seed>=8 && j%2==0?1:0);
            var toe=p.At+Oval(phase)*(r*(p.Seed>=8&&j%2==0?2.14f:1.47f));
            l.Part(toe.y-p.At.y);
            float h=(1.09f+.37f*floors)*r;
            BeaconKeep(l,toe,.67f*r,h,floors,.43f+.39f*Cos(j+t*4),c,a,Sin(phase)>0);
            if(p.Seed>=5&&j>0&&ranks.Present(j-1))
            {
                var other=p.At+Oval(phase-2*PI/n)*(r*(p.Seed>=8&&j%2==1?2.14f:1.47f));
                l.Line(toe+Vector2.up*h*.71f,other+Vector2.up*h*.71f,.076f*r,c.Lit,a*.61f,true);
            }
        }
        if(p.Seed==9)BeaconKeep(l,p.At+Vector2.up*r*.71f,1.09f*r,2.91f*r,3,1,c,a,true);
    }
}
