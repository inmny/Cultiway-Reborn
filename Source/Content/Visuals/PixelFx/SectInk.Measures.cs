using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>肩先转，肘沿拳路展开，前臂在接触后才收回。斜上出拳时拳背退到人物后层。</summary>
    internal static void Handwork(InkLines l,in InkPose p,in Pigment c)
    {
        bool giant=(p.Contents&1)!=0,sweep=(p.Contents&2)!=0;
        int striking=((int)p.Extrusion.x&1)==0?1:-1;
        float r=p.Scale, a=p.Working, phase=p.ActionAge<0?0:p.Phase;
        float size=(giant?r*.45f:r*.35f)*(1+.12f*p.Tension);
        if(p.ActionAge>=0 && phase>.33f && phase<.75f)
        {
            var fist=p.At+BeatShape.Hand(p.X,p.Y,r,phase,striking,sweep);
            Brushwork.Chips(l,new InkPose(fist,p.X,p.Y,0,(phase-.33f)/.42f,size,p.Seed),c);
        }
        var torso=p.At+Vector2.up*(giant?size*.9f:.61f)-p.X*(size*.14f);
        float twist=Sin(phase*PI*2-.62f);
        var axis=Vector2.Lerp(p.Y,new Vector2(p.Y.x<0?-1:1,.12f*p.X.y),.64f).normalized;
        if (giant)
        {
            var belt=torso-Vector2.up*size*.67f;
            l.Spot(p.At,size*.82f,c.Edge,.37f*a,true,.36f);
            l.Between(T.Lamellar,belt,torso+Vector2.up*size*.22f,size*.98f,.92f*a,rear:true);
            var head=torso+Vector2.up*size*.36f+p.X*(size*.04f*twist);
            for(int j=-1;j<=1;j+=2)
            {
                var tail=head+Vector2.right*(j*size*.19f);
                for(int i=1;i<=6;i++)
                {
                    var point=tail+new Vector2(j*(.07f+.03f*Sin(p.Time*7+i)),.058f)*size;
                    l.Line(tail,point,size*(.105f-i*.012f),c.Lit,a*.77f,true);
                    tail=point;
                }
            }
            l.Picture(T.Visor,head,size*.68f,twist*.093f,a,true);
        }
        for (int hand=-1;hand<=1;hand+=2)
        {
            if (!giant && hand!=striking) continue;
            var root=torso+axis*(size*.44f*hand)+p.X*(size*twist*.17f*hand*striking);
            var end=hand==striking?p.At+BeatShape.Hand(p.X,p.Y,r,phase,hand,sweep)+Vector2.up*.56f:
                root+p.X*size*.58f-Vector2.up*size*.37f;
            var joint=(root+end)*.5f+p.Y*(hand*size*(.2f+.3f*Cos(phase*PI*2)))-Vector2.up*size*.18f;
            bool behind=end.y>p.At.y+.79f||hand!=striking;
            l.Between(T.ScalePlate,root,joint,size*.42f,a,rear:true);
            l.Picture(T.Gauntlet,root,size*.48f,twist*.3f,a,true);
            l.Between(T.CloudCuff,joint,end,size*.43f,a,rear:behind);
            if(hand==striking)
            {
                var fistAxis=(end-joint).normalized;
                for(int finger=-1;finger<=2;finger++)
                {
                    var knuckle=end+Vector2.Perpendicular(fistAxis)*(finger-.5f)*size*.199f;
                    l.Between(T.BrassJoint,knuckle-fistAxis*size*.47f,knuckle+fistAxis*size*.32f,.29f*size,a,rear:behind);
                }
            }
            else l.Picture(T.Gauntlet,end,size*.67f,Atan2((end-joint).y,(end-joint).x),a,behind);
            if (phase<.22f||phase>.65f||hand!=striking)continue;
            for (int j=-1;j<=1;j+=2)
            {
                var next=end+p.Y*(size*.31f*j);
                l.Line(next-p.X*size*.68f,next,.073f,c.Lit,.83f*a,behind);
                l.Line(next,next+p.X*size*.19f-p.Y*size*.14f*j,.065f,c.Core,.9f*a,behind);
            }
        }
    }

    /// <summary>按相邻格开口画接岸、水沫与零落花瓣。已经断掉的支流不会继续留下水纹。</summary>
    internal static void Stream(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time;
        if (p.ActionAge<0)
        {
            for (int j=0;j<6;j++)
            {
                float theta=j*PI/3+t*2;
                var q=p.At+new Vector2(Cos(theta),Sin(theta))*(1.15f-.61f*p.Phase);
                l.Picture(T.BloodPetal,q,.48f,theta,a);
            }
            return;
        }
        int sides=p.Contents&15;
        float d=p.Extrusion.x;
        float alpha=a*Clamp01(.7f+.4f*(p.Extrusion.y-d+p.Phase));
        float curl=Sin(p.Seed*1.43f+t*3.27f);
        // 河心在相邻格共用一对顶点。只在露出的河岸收口，避免每格都画成一滴血。
        var centre=p.At;
        float bank=.113f+.081f*Sin(t*5.3f+d*2+p.Seed);
        if(d==p.Extrusion.y)
        {
            float splash=Sin(p.Phase*PI);
            var tip=centre+p.X.normalized*.32f+Vector2.up*(splash*.53f);
            l.Between(T.BloodPetal,centre,tip,.52f,alpha*splash);
            l.Picture(T.RedPearl,tip,.28f,0,alpha*splash);
        }
        float west=(sides&1)==0?.538f:.48f-bank;
        float east=(sides&2)==0?.538f:.48f-bank;
        float south=(sides&4)==0?.538f:.48f-bank;
        float north=(sides&8)==0?.538f:.48f-bank;
        var sw=centre+new Vector2(-west,-south);
        var ne=centre+new Vector2(east,north);
        l.Face(sw,centre+new Vector2(east,-south),ne,c.Base,.94f*alpha,true);
        l.Face(sw,ne,centre+new Vector2(-west,north),c.Base,.94f*alpha,true);

        // 水纹由世界坐标的连续曲线裁进当前河床。速度、亮斑和浪脊沿流向贯通。
        var direction=Abs(p.X.x)>Abs(p.X.y)?Vector2.right*Sign(p.X.x):Vector2.up*Sign(p.X.y);
        var across=Vector2.Perpendicular(direction);
        float along=Vector2.Dot(centre,direction),cross=Vector2.Dot(centre,across);
        for(int j=-1;j<=1;j++)
        {
            float lane=cross+j*.25f;
            float q=lane*2.5f-t*4.3f;
            float light=SmoothStep(0,1,Clamp01(.42f+.59f*Cos(along*1.77f+lane*6-t*7)));
            var prev=centre;
            for(int k=0;k<=2;k++)
            {
                float x=k*.5f-.5f;
                float u=along+x;
                var spot=centre+direction*x+across*(j*.25f+.12f*Sin(u*1.23f+q)+.068f*Sin(u*2.14f-lane+t*3));
                if(k>0)
                {
                    l.Line(prev,spot,.24f,c.Mid,alpha*(.28f+.34f*light),true);
                    if(light>.23f)l.Line(prev,spot,.081f,c.Lit,alpha*light*.72f,true);
                }
                prev=spot;
            }
        }
        for(int i=0;i<4;i++)
        {
            if ((sides & (1<<i))==0) continue;
            var n=i==0?Vector2.left:i==1?Vector2.right:i==2?Vector2.down:Vector2.up;
            var axis=Vector2.Perpendicular(n);
            var rim=centre+n*(.41f+.063f*Sin(t*6+p.Seed+i*2.5f));
            l.Spot(rim,.27f+.072f*curl,c.Base,alpha,true,.78f);
            l.Line(rim-axis*.39f,rim+axis*.39f,.18f,c.Mid,alpha,true);
            l.Line(rim-axis*.32f,rim+axis*.34f,.108f,c.Lit,alpha,true);
            l.Spot(rim+axis*(curl*.26f)+n*.09f,.084f+.045f*curl,c.Fleck,alpha*.86f,true,.62f);
        }
        if ((p.Contents&16)!=0 && (p.Seed%17==0||d==0))
        {
            for(int k=0;k<6;k++)
            {
                float angle=k*PI/3+.19f*Sin(t);
                l.Picture(T.BloodPetal,centre+new Vector2(Cos(angle),.78f*Sin(angle))*.24f,.42f,angle,alpha,true);
            }
            l.Spot(centre,.12f,c.Core,alpha,true,.7f);
        }
    }

}
