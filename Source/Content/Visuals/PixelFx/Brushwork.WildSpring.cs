using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>木生、折枝、结实、移根都按照原地物和已生效的阵脚入画。</summary>
internal static partial class Brushwork
{
    /// <summary>枝杈逐节舒展。先撑起主茎，叶腋随后出刺或抽出花梗。</summary>
    private static void Cane(InkLines l,Vector2 foot,Vector2 top,float r,float u,float sway,
        bool briar,in Pigment c,float a,bool back=false)
    {
        var x=(top-foot).normalized;
        var y=Vector2.Perpendicular(x);
        var last=foot;
        for(int j=0;j<5;j++)
        {
            float f=Window(u,.153f*j,.38f+.15f*j);
            if(f<=0)break;
            float z=(f+j)*.2f;
            int sign=(j&1)==0?1:-1;
            var joint=Vector2.Lerp(foot,top,z)+y*(r*.13f*Sin(PI*z)*Sin(z*6+sway));
            l.Line(last,joint,r*(.21f-.095f*z),c.Edge,a,back);
            l.Line(last,joint,r*(.132f-.069f*z),c.Mid,a,back);
            var d=(x*.34f+y*sign*.73f)*r*f;
            if(briar&&sign>0)
                Facet(l,joint,joint-d*.52f,x*r*.144f,c,a,back);
            else Leaf(l,joint,joint+d,.173f*r*f,sway*.87f+j,c,a,back);
            last=joint;
        }
    }

    /// <summary>穿枝把细枝扳成弓形，回弹时叶片先出，木刺随后穿过。</summary>
    internal static void SwitchBend(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.07f);
        float snap=Window(m.Out,0,.38f);
        var a=m.Hand-m.Y*.77f*m.Size;
        var b=m.Hand+m.Y*.74f*m.Size;
        var mid=m.Hand+m.X*(.59f*(snap+.2f-m.Open));
        Spine(l,a,mid,-m.X*.13f,.139f,c,m.Amplitude);
        Spine(l,b,mid,-m.X*.15f,.133f,c,m.Amplitude);
        Leaf(l,a,a-m.Y*.57f-m.X*.3f,.24f,m.Angle*PI,c,m.Amplitude);
        Leaf(l,b,b+m.Y*.57f-m.X*.3f,.23f,m.Angle*PI,c,m.Amplitude);
        Facet(l,mid,mid+m.X*(.26f+.56f*m.Open),m.Y*.17f,Pigment.Rock,m.Amplitude);
    }

    /// <summary>木笼四叶并指朝内扣，荆箍只在缚住以后出现。</summary>
    internal static void BudTrap(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.17f);
        for(int j=0;j<4;j++)
        {
            float v=j*PI*.5f+m.Angle;
            var d=Oval(v,.73f);
            var toe=m.Hand+d*(.34f+.21f*m.Open);
            l.Part(toe.y-m.Hand.y);
            Leaf(l,toe,toe+Vector2.up*(.47f+.44f*m.Open)+d*(.38f-.65f*m.Open-.22f*m.Out),
                .247f*m.Size,v-m.Open,c,m.Amplitude);
        }
    }

    /// <summary>木箍受力后两截从脚踝缠到肩头。</summary>
    internal static void ThornLock(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=1.13f-.49f*Window(t,.01f,.43f),a=1-t*t;
        var previous=p.At+Oval(-.14f)*r;
        for(int j=1;j<=14;j++)
        {
            float s=j*Min(1,t*2.8f);
            var d=Oval(s*.64f-.14f);
            var at=p.At+d*r+Vector2.up*(.08f*s+.21f);
            l.Part(d.y*r);
            l.Line(previous,at,.153f,c.Base,a);
            l.Line(previous,at,.069f,c.Lit,a);
            if(j%3==0)Facet(l,at,at-d*.39f,Vector2.Perpendicular(d)*.11f,Pigment.Rock,a);
            previous=at;
        }
    }

    /// <summary>回春将花蕊托向天，旋出的花瓣被原术的叶流接走。</summary>
    internal static void HerbFlower(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.12f,.34f,.34f);
        Blossom(l,m.Hand,.65f*m.Size,m.Open,m.Angle*3,m.Amplitude);
        for(int j=0;j<3;j++)
        {
            var at=m.Hand+Oval(j*2.09f+6*m.Angle)*(.63f*m.Open+.52f*m.Out)+Vector2.up*m.Out;
            l.Spot(at,.121f,c.Core,m.Amplitude);
        }
    }

    /// <summary>踩在上升的风眼外缘，弯叶顺着走过的脚路翻出灰面。</summary>
    internal static void WillowWake(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        if(p.Path==null)
        {
            for(int j=-1;j<=1;j+=2)
                Arc(l,p.At,new(.85f,0),new(0,.48f),t*3.8f+(j+1)*PI*.5f,1.8f,.139f,c,a,true,true);
            return;
        }
        for(int i=0;i<9;i++)
        {
            var last=(Vector2)p.Path.Behind(.54f*i,out float unused);
            if(unused>.01f)break;
            float fade=(1-.093f*i)*a;
            int s=i%2==0?1:-1;
            float lean=t*6-i*.36f;
            var at=last+p.Y*(s*(.28f+.09f*Cos(lean)))+Vector2.up*(.07f*i);
            var q=at-p.X*(.64f+.37f*i*.14f)+p.Y*.34f*s;
            l.Part(last.y-p.Ground);
            Spine(l,at,q,p.Y*.18f*s,.104f,c,fade,true);
            if(i%3==0)Leaf(l,q,q+Turn(-p.X,.79f*s)*.63f,.19f,lean,c,fade);
        }
    }

    /// <summary>引枝将两截老梢收成一段，叶柄末尾带出水珠。</summary>
    internal static void GraftTip(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.13f);
        for(int j=-1;j<=1;j+=2)
        {
            var root=m.Hand+m.Y*j*(.64f-.41f*m.Open)-m.X*.39f;
            var q=m.Hand+m.X*(.48f+.31f*m.Out);
            Spine(l,root,q,m.Y*j*.27f,.14f,Pigment.Rock,m.Amplitude);
            Leaf(l,q,q+(m.X*.37f+m.Y*j*(.31f+.19f*m.Open)),.22f,j*m.Angle,c,m.Amplitude);
            Gloss(l,root+Vector2.down*.11f,.12f,1.2f,Pigment.Glass,m.Amplitude);
        }
    }

    /// <summary>铺叶不再补出另一层地皮。薄叶从掌缘相继滑到旧术的地毯上。</summary>
    internal static void LeafFan(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.23f,-.26f);
        for(int j=-2;j<=2;j++)
        {
            float s=Window(m.Out,(j+2)*.12f,.48f+(j+2)*.12f);
            var d=Turn(m.X,j*(.12f+.41f*m.Open));
            var q=m.Hand+(d*.93f+Vector2.down*.37f)*s;
            Leaf(l,q,q+d*(.73f+.15f*Cos(j)),.27f,s*4+j*.51f,c,m.Amplitude);
        }
    }

    /// <summary>新地表的叶柄沿风向倒伏。断层、未改的格子保持空白。</summary>
    internal static void LaidLeaf(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var d=Turn(p.X,(p.Seed%7-3)*.42f);
        var q=p.At-d*.33f;
        Leaf(l,q,q+d*.84f+Vector2.up*.61f*(1-t),.31f,2*PI*t,c,1-t*t,true);
        l.Spot(p.At,.12f,c.Core,(1-t)*.69f,true,.47f);
    }

    /// <summary>催实掌上保留白花，结出的朱果只能长在真实收获点。</summary>
    internal static void PollenPouch(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.23f);
        Cane(l,m.Root-m.X*.21f,m.Hand+Vector2.up*.36f,.64f,m.Open,m.Angle,false,c,m.Amplitude);
        for(int j=0;j<5;j++)
        {
            float f=Clamp01(m.Angle*1.36f-j*.101f);
            var q=m.Hand+Vector2.up*(.23f+.73f*f)+p.X*(f+.19f*Sin(11*f+j));
            l.Spot(q,.099f,Pigment.Bronze.Lit,m.Amplitude*(1-.43f*f));
        }
    }

    /// <summary>果实逐颗沉下，结果才点红。</summary>
    internal static void RedBerries(InkLines l,in InkPose p,in Pigment c)
    {
        var joint=p.At+Vector2.up*1.31f;
        for(int j=-1;j<=1;j++)
        {
            float t=Window(p.Phase,(j+1)*.14f,.44f+(j+1)*.14f);
            var q=joint+new Vector2(j*.37f,.17f*Abs(j)-.53f*t);
            l.Line(joint,q,.072f,c.Base,1-p.Phase*p.Phase);
            Gloss(l,q,.252f*t,1.16f,Pigment.Flame,1-p.Phase*p.Phase);
        }
    }

    /// <summary>藤头尚未到，掌后两圈已依次抽直。</summary>
    internal static void CoiledCane(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.37f);
        for(int j=0;j<2;j++)
        {
            float r=(.34f+.11f*j)*m.Size;
            float slip=Window(m.Open+.97f*m.Out,.41f*j,1.29f+.38f*j);
            var q=m.Hand-m.X*(.27f+.47f*j);
            Arc(l,q,m.X*r,m.Y*.72f*r,m.Angle*4+j,PI*(2-.97f*slip),.119f,c,m.Amplitude,false,true);
            Leaf(l,q,q-m.Y*r*1.29f,.147f,slip*2,c,m.Amplitude);
        }
    }

    /// <summary>露从穗尖滚到掌心。实得灵气另行点亮。</summary>
    internal static void ReedPearl(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f);
        var d=Turn(Vector2.up,p.X.x*.84f);
        var end=m.Hand+d*(1.17f-.21f*m.Open);
        Leaf(l,m.Hand,end,.33f,.67f+m.Angle,c,m.Amplitude);
        var at=Vector2.Lerp(end,m.Hand,m.Open*m.Open)+Vector2.up*(.71f*m.Out);
        Gloss(l,at,.19f+.09f*m.Open,1.15f,Pigment.Glass,m.Amplitude);
    }

    /// <summary>树皮在前臂上依次扣紧，护成以后才见整叶悬盖。</summary>
    internal static void CorkBracer(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=0;i<3;i++)
        {
            float u=Window(m.Open,.17f*i,.63f+.17f*i);
            var pin=m.Hand-p.X*(.21f*i)+p.Y*(.38f-.23f*u);
            Lamina(l,pin,-p.Y,.37f,m.Angle+i,Pigment.Rock,m.Amplitude);
            l.Line(pin,pin-p.Y*u*.5f,.081f,c.Lit,m.Amplitude);
        }
    }

    /// <summary>移株保留原树，法术只呈现从旧穴到新穴的土球与包根的草索。</summary>
    internal static void RootBall(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){GraftTip(l,p,c);return;}
        float t=Window(p.Phase,0,.88f),a=p.Working;
        var foot=p.At+p.Section*t;
        var q=foot+Vector2.up*(.37f+t*(1-t)*4.18f);
        l.Part(foot.y-p.Ground);Shade(l,foot,.67f,a*.81f);
        Crag(l,q-Vector2.up*.39f,.58f,1,Pigment.Rock,a);
        for(int i=-1;i<=1;i++)
        {
            var strand=q+new Vector2(i*.23f,.26f);
            Spine(l,strand,strand+Vector2.down*(.87f+.16f*Sin(i+t*6)),p.Y*.23f,.099f,c,a);
        }
        Knot(l,q+Vector2.up*.35f,.19f,t,c,a);
    }

    /// <summary>荆种的四条倒刺随壳旋转，种皮开口沿弹道留下撕裂的细线。</summary>
    internal static void ThornKernel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.ActionAge<0?p.Phase*.43f:p.Time*3+.43f;
        Gloss(l,p.At,.77f*r,1.06f,Pigment.Rock,a,p.Behind);
        for(int j=0;j<4;j++)
        {
            float theta=t*4+j*PI*.5f;
            var d=Turn(p.X,theta);
            var q=p.At+d*(.37f*r);
            Facet(l,q,q+d*(.65f+.28f*Cos(theta))*r-p.X*.36f*r,Vector2.Perpendicular(d)*.31f*r,c,a,p.Behind);
        }
        if(p.Path==null)return;
        for(int j=1;j<=3;j++)
        {
            var last=p.Path.Behind(j*.83f*r,out float left);
            if(left>.02f)break;
            var q=InkPose.Project(last);
            Leaf(l,q,q-(p.X*.77f+p.Y*Sin(t*6+j))*r,.24f*r,t*3+j,c,a*(1-.21f*j),p.Behind);
        }
    }

    /// <summary>荆棘成林逐边生长，断掉的根段不参与篱笆。</summary>
    internal static void HedgeThicket(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            var at=b.Foot(i);var d=b.Normal(i);
            if(!b.Live(i))
            {
                if(i==b.Landed)Gloss(l,at,b.Size*.43f,.61f,Pigment.Rock,b.A,true);
                continue;
            }
            l.Part(at.y-p.Ground);
            b.Edge(l,i,c.Edge);
            float sway=Sin(i+p.Time*3);
            var top=at+Vector2.up*b.Size*(2.1f+.33f*sway+.43f*b.Press(i))-d*b.Size*.36f;
            Cane(l,at,top,b.Size*1.2f,.97f,sway,true,c,b.A);
            var h=b.Bar(i);
            Spine(l,at-h,at+h,Vector2.up*b.Size,.16f,c,b.A);
        }
    }

    /// <summary>万木法冠。问路时仅伸出一枝，结篱时分叉，锁春时相交，最后簇生垂根。</summary>
    internal static void Banyan(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,turn=p.Time*1.7f;
        int forks=Min(p.Seed*2-1,Min(7,p.Contents+2));
        for(int j=0;j<forks;j++)
        {
            float s=(j-(forks-1)*.5f)*.52f;
            var root=p.At+new Vector2(s*.42f,.19f);
            var top=p.At+new Vector2(s+.23f*Sin(turn+j),2.79f-.41f*Abs(s)+.22f*Cos(turn+s))*r*a;
            Cane(l,root,top,r*.88f,Min(1,a*1.64f),turn+j,p.Seed==3,c,a,true);
            if(p.Seed==4&&j%2==0)
            {
                var tip=top+new Vector2(Sin(turn+j)*.19f,-1.47f)*r;
                Spine(l,top,tip,Vector2.right*.23f*r,.091f*r,c,a,true);
                Blossom(l,top,.33f*r,a,turn,a,true);
            }
        }
    }
}
