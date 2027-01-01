using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>悬剑下方的坠线与剑格轻摆，地影不随剑锋抬高。</summary>
    internal static void Pendulum(InkLines l,in InkPose p,in Pigment c)
    {
        Vector2 ground=new(p.At.x,p.Ground);
        float a=p.Working;
        var q=p.At+Vector2.up*.58f;
        l.Spot(ground,.48f,c.Edge,a*.69f,true,.36f);
        for(int j=-1;j<=1;j+=2)
        {
            var v=q+new Vector2(.72f*j,.12f*Cos(p.Time*9+j));
            l.Between(T.BrassJoint,q,v,.24f,a);
            Strand(l,v,v+new Vector2(.18f*Sin(p.Time*11),-.96f),Vector2.right*.16f*j,.04f,p.Time*6,.089f,"#e3482d",a);
        }
        l.Line(ground,p.At,.078f,c.Core,a*.58f,true);
    }

    /// <summary>绳端先探出，人的脚点前进时余绳弯曲收回。</summary>
    internal static void Rope(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.61f;
        float t=p.ActionAge<0?p.Phase:1;
        var x=root+p.Section*t;
        Strand(l,root,x,Vector2.down*(1-t)*1.38f,.08f*(1-p.Phase),p.Time*24,.096f,"#ffdd86",p.Working);
        l.Between(T.HookNail,x-p.X*.54f,x+p.X*.26f,.46f,p.Working);
    }

    /// <summary>脊骨先立，肩胛顶开两臂，掌骨最后向内抱拢。背骨在人后，胸腔中间留空。</summary>
    internal static void Skeleton(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        float t=p.ActionAge<0?.63f*p.Phase:.63f+.37f*Window(p.ActionAge,0,.26f);
        float stand=Window(t,0,.57f);
        float spread=Window(t,.21f,.76f);
        float fold=Window(t,.57f,1);
        float breathe=Sin(PI*fold)*.13f-.04f*fold;
        var spine=p.At+Vector2.up*.21f;
        var neck=spine+Vector2.up*(1.19f*stand+breathe);
        l.Part(.25f);
        Bone(l,spine,neck,.161f,c,a*stand);
        for(int i=0;i<4;i++)
            l.Spot(Vector2.Lerp(spine,neck,i*.23f),.115f,c.Core,a*stand,false,.63f);
        for(int side=-1;side<=1;side+=2)
        {
            var x=Vector2.right*side;
            var shoulder=neck+x*(.21f+spread*.56f)+Vector2.up*(.17f*spread);
            var elbow=shoulder+x*(.43f*spread+.11f*breathe)-Vector2.up*(.72f*spread);
            var palm=elbow-x*(.21f+.26f*fold)-Vector2.up*(.59f-.42f*fold);
            Bone(l,neck,shoulder,.17f,c,a*spread);
            Bone(l,shoulder,elbow,.20f,c,a*spread);
            Gloss(l,shoulder,.24f,.77f,c,a*spread);
            l.Part(-.26f);
            for(int i=0;i<3;i++)
            {
                float tone=Window(t,.14f+.11f*i,.52f+.11f*i);
                var outer=neck+x*(.53f-.07f*i+breathe)-Vector2.up*(.18f+.24f*i);
                var inner=outer-x*(.42f*tone)+Vector2.down*.23f;
                l.Line(outer,inner,.14f,c.Base,tone*a);
                l.Line(outer+Vector2.up*.064f,inner,.074f,c.Core,tone*a);
            }
            Bone(l,elbow,palm,.16f,c,a*spread);
            Gloss(l,palm,.16f,.89f,c,a*spread);
            l.Part(.25f);
        }
        l.Part(0);
    }

    /// <summary>有正反面的软带。固定端先收紧，松弛沿带传至自由端，转折处只留一线布边。</summary>
    private static void BindingCloth(InkLines l,Vector2 anchor,Vector2 end,Vector2 slack,float width,
        float twist,float tension,in Pigment c,float a)
    {
        if(a<.01f)return;
        int count=l.Detail>.43f?7:4;
        var x=end-anchor;
        var n=Vector2.Perpendicular(x.normalized);
        var prior=anchor;
        var hem=anchor+n*width;
        var low=anchor-n*width;
        for(int i=1;i<=count;i++)
        {
            float u=i/(float)count;
            float turn=Cos(twist*u);
            var q=anchor+x*u+slack*(u*(1-u)*4*(1-tension*(1-u)));
            var lip=n*(width*(.14f+.86f*Abs(turn)));
            var high=q+lip;
            var bottom=q-lip;
            string tone=turn<0?c.Base:turn<.46f?c.Mid:c.Lit;
            l.Face(hem,low,bottom,tone,a);
            l.Face(hem,bottom,high,tone,a);
            l.Line(hem,high,.075f,c.Edge,a);
            l.Line(low,bottom,.069f,c.Edge,a);
            if(l.Detail>.23f)l.Line(prior,q,.069f,turn<.15f?c.Mid:c.Core,a);
            prior=q;hem=high;low=bottom;
        }
        l.Line(hem,low,.078f,c.Base,a);
    }

    /// <summary>铁布由腰际两头抄至肩后，前襟交叉。布头在腰侧打结前抖去余劲。</summary>
    internal static void Wrap(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?.54f*p.Phase:.54f+.46f*Window(p.ActionAge,0,.37f);
        float pull=Window(u,.25f,.89f);
        var dye=new Pigment("#24213d","#38465b","#6686a0","#b2c8c9","#fff0cb","#ced1bf");
        float a=p.Working;
        var knot=p.At+new Vector2(.43f,.39f);
        for(int i=-1;i<=1;i+=2)
        {
            float t=Window(u,i>0?.14f:0,i>0?.96f:.77f);
            var x=Vector2.right*i;
            var waist=p.At+x*.56f+Vector2.up*.29f;
            var clavicle=p.At-x*.59f+Vector2.up*1.24f;
            var bend=clavicle-x*(.72f*(1-pull));
            var tip=Vector2.Lerp(waist,bend,t)+new Vector2(-i*.62f,.64f)*Sin(PI*t);
            l.Part(.21f);
            BindingCloth(l,bend,waist,-x*(.65f-.45f*pull),.18f,3.37f,pull,dye,a*t);
            l.Part(-.21f);
            BindingCloth(l,waist,tip,Vector2.down*(.33f-.22f*pull),.21f,3.91f-2.86f*t,t,dye,a);
        }
        BindingCloth(l,p.At+new Vector2(-.63f,.38f),knot,Vector2.down*.079f,.18f,.22f,1,dye,a);
        float close=Window(u,.54f,1);
        for(int j=0;j<2;j++)
        {
            var turn=Turn(Vector2.right,(j*1.03f-.62f)+1.44f*(1-pull));
            var end=knot+turn*(1.43f-.92f*close);
            var offset=Vector2.up*(.29f*Sin(u*13-j*2.41f))*(1-.74f*close);
            BindingCloth(l,knot,end,offset,.118f,3.1f*Sin(u*6+.9f*j),pull,dye,a);
        }
        Gloss(l,knot,.19f,.83f,c,a*pull);
        l.Part(0);
    }

    /// <summary>脊背节节舒展，护法轮廓留在人物后层。</summary>
    internal static void Titan(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*(p.ActionAge<0?.32f+.68f*p.Phase:1+.05f*Sin(p.Phase*PI));
        var neck=p.At+Vector2.up*(2.56f*r);
        float a=p.Working*.85f;
        l.Between(T.Lamellar,p.At,neck,1.97f*r,a,rear:true);
        l.Picture(T.AsuraMask,neck+Vector2.up*(.37f*r),1.23f*r,0,a,true);
        for(int j=-1;j<=1;j+=2)
        {
            var x=neck+new Vector2(j*.91f,-.38f)*r;
            var end=x+new Vector2(j*.54f,-1.56f+.28f*Sin(7*p.Time+j))*r;
            l.Between(T.CloudCuff,x,end,.88f*r,a,rear:true);
            l.Picture(T.ScalePlate,x,1.27f*r,j*.43f,a,true);
            l.Picture(T.Gauntlet,end,1.03f*r,j*.22f,a);
        }
    }

    /// <summary>石肤从足踝分层结壳，保留膝、腰和颈部空隙。</summary>
    internal static void Crust(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?p.Phase:1;
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<4;i++)
        {
            float s=Window(t,i*.15f,i*.15f+.5f);
            var q=p.At+new Vector2(j*(.34f+i*.058f+.37f*(1-s)),s*(.14f+i*.34f));
            l.Picture(T.Crag,q,s*(.46f+.071f*i),j*(.28f-.66f*s),p.Working);
        }
    }

    /// <summary>只有本拍提供了真实的横扫手程时才展开刃影。数值都相对当前脚点。</summary>
    private static Vector2 SweptBack(in InkPose pose,int step) =>
        pose.Path is { Knots:5 } path ? (Vector2)path[step-1] : Joint(pose)-pose.At;

    /// <summary>与碰撞共用出手点。扫肘与直靠的主轴都取当拍的身体朝向。</summary>
    private static Vector2 Joint(in InkPose p)
        =>p.Stroke.sqrMagnitude>.000001f?p.At+p.Stroke:p.At+BeatShape.Hand(p.X,p.Y,p.Scale,p.ActionAge<0?0:p.Phase,
            ((int)p.Extrusion.x&1)==0?1:-1,(p.Contents&2)!=0);

    /// <summary>肩背缩紧，叠甲前压。足下扬尘落在身后。</summary>
    internal static void Ram(InkLines l,in InkPose p,in Pigment c)
    {
        var foot=Joint(p);
        var x=foot+Vector2.up*.73f;
        var root=p.At+Vector2.up*.47f;
        float a=p.Working;
        l.Between(T.Lamellar,root,x,1.14f,a);
        for(int i=-1;i<=1;i++)
        {
            var q=x+new Vector2(-.19f*Abs(i),i*.34f);
            l.Picture(T.ScalePlate,q,.92f,Atan2(-p.X.x,p.X.y)+i*.53f,a);
        }
        l.Spot(foot,.56f,c.Edge,a*.56f,true,.38f);
        if(p.ActionAge>=0)Fracture(l,p.At-p.X*.28f,.59f,p.Phase,c,a);
    }

    /// <summary>肘尖领势，屈臂贴胸，短袖迟半拍甩回。</summary>
    internal static void Crook(InkLines l,in InkPose p,in Pigment c)
    {
        var tip=Joint(p)+Vector2.up*.73f;
        var q=p.At+Vector2.up*.73f;
        var d=(tip-q).normalized;
        var hand=q+Turn(d,1.2f)*.67f;
        float a=p.Working;
        l.Between(T.CloudCuff,q,tip,.74f,a);
        l.Between(T.Lamellar,hand,tip,.53f,a);
        l.Picture(T.Gauntlet,hand,.56f,p.Phase*3,a);
        l.Face(tip+d*.31f,tip-d*.39f,tip+Vector2.Perpendicular(d)*.47f,c.Lit,a);
        Strand(l,tip,tip+Vector2.Perpendicular(d)*.84f,-d*.32f,.045f,p.Time*19,.15f,c.Core,a);
    }

    /// <summary>掌心先悬停，掌根下压，五指分节贴向受力面。</summary>
    internal static void Press(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.ActionAge<0?p.Phase:1;
        var q=p.At+Vector2.up*((1-s)*2.2f);
        float r=p.Scale*.55f,a=p.Working;
        l.Spot(p.At,r*.81f,c.Edge,.62f*a,true,.7f);
        l.Picture(T.Lamellar,q,r*1.47f,Atan2(-p.X.x,p.X.y),a);
        for(int i=-2;i<=2;i++)
        {
            var n=Turn(p.X,i*.39f);
            var k=q+n*r*.52f;
            var end=q+n*r*(1.6f-.13f*Abs(i));
            l.Between(T.Lamellar,k,end,.39f*r,a);
            l.Picture(T.BrassJoint,k,.34f*r,0,a);
        }
        if(p.ActionAge>=0)Fracture(l,q,r,p.Phase,c,a);
    }

    /// <summary>靴底沿足弓收窄，向前掌再摊开。不同朝向都只露出临近镜头一面的底缘。</summary>
    private static void IronSole(InkLines l,Vector2 heel,Vector2 toe,Vector2 side,float thickness,
        in Pigment metal,float a)
    {
        var up=Vector2.up*thickness;
        var outside=heel-side*.61f;
        var inside=heel+side*.61f;
        int steps=l.Detail>.34f?7:4;
        for(int i=1;i<=steps;i++)
        {
            float u=i/(float)steps;
            var centre=Vector2.Lerp(heel,toe,u)+up*(.54f*Sin(PI*u)+.72f*Pow(u,6));
            float girth=.81f+.21f*Cos(u*2*PI+.91f)-.31f*Window(u,.81f,1);
            var left=centre-side*girth;
            var right=centre+side*girth;
            if(heel.x>toe.x)
                Plane(l,inside,right,up,metal.Base,a);
            else
                Plane(l,outside,left,up,metal.Base,a);
            var near=outside.y<inside.y?outside:inside;
            var rim=left.y<right.y?left:right;
            l.Line(near,rim,.116f,metal.Edge,a);
            l.Face(outside+up,inside+up,left+up,metal.Mid,a);
            l.Face(inside+up,right+up,left+up,metal.Mid,a);
            l.Line(near+up,rim+up,.084f,metal.Lit,a);
            if(l.Detail>.35f)
                l.Line(near+up*.34f,Vector2.Lerp(near,rim,.74f)+up*.34f,.074f,metal.Edge,a);
            outside=left;inside=right;
        }
        if(toe.y<heel.y)Plane(l,inside,outside,up,metal.Base,a);
        l.Line(outside+up,inside+up,.1f,metal.Edge,a);
    }

    /// <summary>一列甲靴的搭片从趾尖压到足背。脊线和两侧的铆钉都随甲片屈伸。</summary>
    private static void Sabaton(InkLines l,Vector2 socket,Vector2 toe,Vector2 side,float height,
        float load,in Pigment metal,float a)
    {
        var gilt=Pigment.Bronze;
        var rise=Vector2.up*height;
        for(int i=0;i<4;i++)
        {
            float v=i*.25f;
            var seam=Vector2.Lerp(toe,socket,v)+rise*(.21f+v*.27f);
            var rear=Vector2.Lerp(toe,socket,v+.29f)+rise*(.29f+v*.49f);
            var width=side*(1-.21f*v);
            var crown=seam+rise*(.27f+.17f*v-.091f*load);
            var ridge=rear+rise*(.28f+.19f*v);
            var left=seam-width*.94f;
            var right=seam+width*.94f;
            l.Face(left,rear-width,ridge,metal.Base,a);
            l.Face(left,crown,ridge,metal.Mid,a);
            l.Face(right,rear+width,ridge,metal.Base,a);
            l.Face(right,ridge,crown,metal.Lit,a);
            l.Line(left,crown,.122f,metal.Edge,a);
            l.Line(right,crown,.119f,metal.Edge,a);
            var rim=i==0||i==3?gilt:metal;
            l.Line(right+rise*.069f,crown+rise*.069f,.079f,rim.Fleck,a);
            l.Line(crown,ridge,.127f,rim.Lit,a);
            if(l.Detail>.26f)
            {
                l.Spot(left+rise*.098f,.079f,gilt.Lit,a);
                l.Spot(right+rise*.093f,.076f,gilt.Core,a);
            }
        }
    }

    /// <summary>乌金履先以跟落地，前掌再压下。末拍甲缝合紧，绶带与尘土仍朝旧去势抖落。</summary>
    internal static void Heel(InkLines l,in InkPose p,in Pigment c)
    {
        int step=Clamp(RoundToInt(p.Stroke.x),0,3);
        float t=p.Phase,a=p.Working;
        float r=Min(p.Scale*.81f,3.31f);
        float hover=step>0?0:1-Pow(t,3);
        float drop=step==0?1:step==1?1-Window(t,.09f,.96f):0;
        float load=step==0?0:Sin(PI*Window(t,0,.69f));
        float lift=step==3?Window(t,.42f,1):0;
        var x=p.X.normalized;var y=Vector2.Perpendicular(x);
        var up=Vector2.up;
        var h=p.At-x*(.69f*r);
        var b=p.At+x*(.83f*r);
        float roll=step==2?.17f*load:0;
        float floated=2.17f*hover+.93f*lift;
        var heel=h+up*(floated+roll);
        var toe=b+up*(2.44f*hover+.59f*drop+.23f*lift);
        var ankle=Vector2.Lerp(heel,toe,.14f+.07f*roll)+up*(r*(.37f-.089f*load));
        var side=y*r*.47f;
        var tip=toe+up*r*.16f;
        var iron=Pigment.Steel;
        var gilt=Pigment.Bronze;
        var foot=step==1?h:step==2?b:p.At;
        for(int j=0;j<3;j++)
            Shade(l,Vector2.Lerp(h,b,j*.5f),r*(j==1?.47f:.61f),a,hover*2);
        l.Deck(floated+.083f);
        IronSole(l,heel,toe,side,.19f*r,iron,a);
        // 足弓和踝甲不共用一处地脚。转向正南时，足背从踝甲前伸出，踝甲上缘仍在其上。
        l.Deck(floated+.27f*r);
        Sabaton(l,ankle,tip,side,r*.64f,load,iron,a);
        l.Deck(floated+.34f*r);
        var rim=ankle+up*r*(.47f-.061f*load);
        for(int j=-1;j<=1;j+=2)
        {
            var knot=rim+Vector2.right*j*.27f*r;
            var wind=-x*r*(.57f+.17f*j+hover*.38f);
            var loose=knot+wind+side*j*.84f+up*(.21f+.12f*Sin(p.Time*8+j)+.46f*load-.48f*hover);
            var bow=up*r*(.24f*hover-.29f-.39f*load);
            Strand(l,knot,loose,bow,.082f,p.Time*8+j,.213f,"#672633",a);
            Strand(l,knot,loose,bow,.082f,p.Time*8+j,.113f,"#ea6943",a);
        }
        l.Deck(floated+.67f*r);
        Vessel(l,ankle-up*r*.27f,r*.418f,1.74f,.96f,.12f,iron,gilt,a);
        Gloss(l,rim,r*.43f,.53f,gilt,a);
        l.Spot(rim,r*.29f,iron.Edge,a,false,.51f);
        l.Spot(rim+up*.056f,r*.19f,c.Lit,a*.89f,false,.39f);
        Gloss(l,ankle,r*.28f,.89f,gilt,a);
        if(step>0)
        {
            l.Part(foot.y-p.Ground);
            Fracture(l,foot,r*(.62f+step*.13f),t,Pigment.Rock,a,p.Seed+step);
            if(l.Detail>.23f&&t<.83f)
            {
                float visible=a*(1-Window(t,.28f,.83f));
                float spread=p.Scale*(.51f+.42f*Window(t,0,.69f));
                for(int j=-1;j<=1;j+=2)
                    Arc(l,p.At,x*spread,y*spread*(.61f+.14f*step),j*1.61f-.66f,1.28f,
                        .101f,c,visible,true,true);
            }
        }
    }

    /// <summary>雷脚离地后垂电，电尾止于脚下当前的地面。</summary>
    internal static void Fork(InkLines l,in InkPose p,in Pigment c)
    {
        var last=p.At;
        for(int i=1;i<=7;i++)
        {
            var q=Vector2.Lerp(p.At,new Vector2(p.At.x,p.Ground),i/7f)+Vector2.right*(.22f*Sin(i*8+p.Time*47));
            l.Line(last,q,.21f,c.Mid,p.Working);
            l.Line(last,q,.089f,c.Core,p.Working);
            last=q;
        }
    }

    /// <summary>落步处压出交错石脊。</summary>
    internal static void Ridge(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<7;i++)
        {
            var x=Ray(i*2.4f);
            var start=p.At+x*.29f;
            var end=start+x*(.86f+.44f*Sin(i+p.Time*8));
            l.Line(start,end,.13f,c.Edge,p.Working,true);
            l.Between(T.Crag,end,end+Vector2.up*.64f,.47f,p.Working,rear:x.y>0);
        }
    }

    /// <summary>屈臂收焰，火舌沿肘节反向拉长。</summary>
    internal static void Embers(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.79f;
        for(int i=0;i<5;i++)
        {
            var x=Turn(-p.X,(i-2)*.39f);
            l.Between(T.FireQuill,q,q+x*(.94f+.28f*Sin(i+p.Time*21)),.47f,p.Working);
        }
    }

    /// <summary>掌前碎石逐块咬合，暗面跟着实际掌体。</summary>
    internal static void Knuckles(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=-2;i<=2;i++)
        {
            var x=p.At+p.Y*(.24f*i)+p.X*.58f;
            float s=p.ActionAge<0?1-p.Phase:0;
            l.Picture(T.Obsidian,x+Vector2.up*.67f+p.Y*(s*i*.28f),.49f+s*.18f,s*2+i*.37f,p.Working);
        }
    }

    /// <summary>掌心聚气，云气从指缝迸出。</summary>
    internal static void Draft(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.85f;
        for(int i=-2;i<=2;i++)
        {
            var n=Turn(p.X,i*.26f);
            var end=q+n*(.57f+p.Phase*1.24f);
            Strand(l,q,end,Vector2.Perpendicular(n)*i*.17f,.072f,p.Time*29,.106f,c.Core,p.Working);
        }
    }
}
