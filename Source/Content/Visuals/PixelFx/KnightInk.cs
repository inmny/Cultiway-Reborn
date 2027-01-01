using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>盔甲、肩胛、武器和披风共用已确认的腕路。这里不读角色，不为影身建立第二份伤害。</summary>
internal static class KnightInk
{
    internal static readonly InkPattern
        AtRest=Armed(default,0,0,idle:true),
        Sword=Armed(T.Broadsword,.36f,1.16f),
        Pike=Armed(T.LancerTip,.19f,1.34f,longGrip:true),
        Shield=Armed(T.WarShield,.89f,.68f,wall:true),
        Axe=Armed(T.Hatchet,.67f,1.09f),
        Hammer=Armed(T.MaulHead,.79f,1.02f),
        Bow=Armed(T.ArrowHead,.23f,.76f,bow:true);

    /// <summary>以握点和受力端的投影决定兵器朝向。抬手到收势只有披风与盔缨允许晚半拍。</summary>
    private static InkPattern Armed(PixelImage steel,float width,float length,bool wall=false,bool longGrip=false,bool bow=false,bool idle=false) =>
        (InkLines l,in InkPose p,in Pigment c)=>
        {
            // 站定、出手和收势都用同一副肩腕。常驻主形按本人的身高定尺，旁修的短暂影身用招式尺。
            bool main = idle || p.Flow.Carries;
            int rank = idle ? 9 : p.Contents & 15;
            float size = main ? p.Scale * 3.15f : p.Scale;
            float charge = idle ? p.Flow.Ready * .13f : p.Flow.Gather * p.Flow.Ready;
            float a = idle ? 1 : p.Working;
            Vector2 dir = idle ? (p.Flow.Clearance.x < -.05f ? Vector2.left : Vector2.right) : p.Section;
            float forward = dir.x < 0 ? -1 : 1;
            float wind = Sin(p.Time * 3.86f) * .016f;
            // 同场贴身时将躯干留在外侧，拳锋仍然找本人的手。脚点和命中部位不作偏移。
            float lean = main ? Lerp(forward, p.Flow.Clearance.x, p.Flow.Clearance.y) : forward;
            var shoulder = p.At + new Vector2(-lean * (.24f - charge * .057f), .535f + wind - charge * .041f) * size;
            var rest = shoulder + new Vector2(.31f * forward, -.19f + wind) * size;
            // 挥动时用实物投影。手腕两端按各自离地高度投影，迎面而来的刃会自然缩短。
            var wrist = p.At + p.X * (main ? 2.08f : 1.51f) + new Vector2(-forward * .068f, .271f) * size;
            if (main) wrist.x += p.Flow.Clearance.x * .86f;
            var fist = main ? Vector2.Lerp(rest, wrist, idle ? 0 : SmoothStep(0, 1, charge * 2.8f)) : wrist;
            var axis = idle ? dir : p.Y.normalized;
            if (axis.sqrMagnitude < .001f) axis = dir;
            var reach = Clamp(p.Y.magnitude * (main ? 2.88f : 1.93f), .225f * size, length * size);
            var tip=fist+axis*reach;
            float swing=Atan2(axis.y,axis.x);
            float strength=Clamp01((charge-.19f)*1.33f);
            bool back=p.Behind;
            if(rank>=5)
            {
                l.Part(.21f);
                KnightBody(l,shoulder,dir,size,p.Time,a*(main ? .87f+strength*.09f : .66f+strength*.28f),charge,c,rank);
                var anchor=shoulder+new Vector2(.22f*forward,-.09f)*size;
                var elbow=Vector2.Lerp(anchor,fist,.5f)+new Vector2(-.094f*forward,-.14f+.035f*charge)*size;
                l.Line(anchor,elbow,size*.22f,c.Edge,.83f*a,true);
                l.Line(elbow,fist,size*.153f,c.Edge,a,true);
                l.Line(elbow,fist,size*.096f,c.Lit,a,true);
                l.Picture(T.OathPlate,anchor,size*.34f,swing*.16f,a,true);
                l.Picture(T.OathPlate,elbow,size*.23f,swing-.24f,a,back);
                l.Picture(T.Knob,fist,size*.17f,swing,a,back);
                l.Picture(T.WarShield,shoulder+new Vector2(-.26f*forward,-.17f)*size,
                    (.24f+.09f*strength)*size,.2f*forward,a*.87f,true);
            }
            if (idle) return;
            if (main) a *= SmoothStep(0, 1, charge * 3.4f);
            l.Part(-.07f);
            if(wall)
            {
                l.Picture(steel,tip,width*size,-.18f*dir.y,a*.87f,back);
                l.Spot(tip,.09f*size,c.Core,.87f*a,back);
            }
            else if(bow)
            {
                var across=Vector2.Perpendicular(dir)*size*.55f;
                var draw=fist-dir*size*(.14f+.36f*charge);
                for(int j=-1;j<=1;j+=2)
                {
                    var joint=fist+across*j*.61f;
                    var horn=fist+across*j-dir*size*.19f;
                    l.Line(fist,joint,.067f*size,"#48273d",a,true);
                    l.Line(fist,joint,.034f*size,"#ffdb77",a,true);
                    l.Between(T.HookNail,joint,horn,.121f*size*j,a,0,true);
                    l.Line(horn,draw,.016f*size,c.Lit,.94f*a,true);
                }
                if(p.ActionAge<0)l.Between(steel,draw,fist+dir*size*.37f,.24f*size,a,0,back);
                else l.Spot(fist,size*.12f,c.Core,a*charge,back);
            }
            else
            {
                var root=fist-axis*(size*(longGrip?.52f:.16f));
                var head=longGrip?Vector2.Lerp(fist,tip,.53f):root;
                if(longGrip)
                {
                    l.Line(root,tip,.079f*size,c.Edge,a,back);
                    l.Line(root,tip,.042f*size,c.Lit,a,back);
                }
                float wide=Min(width*size,Vector2.Distance(head,tip)*.78f);
                l.Between(steel,head,tip,wide,a,0,back);
                l.Line(tip,tip+axis*.14f*size,.037f*size,c.Lit,a,back);
                l.Spot(tip,.043f*size,c.Core,a,back);
            }
            // 刃纹依附这副手和刃，不再从影身脚下制造第二条步法、地裂或接触火星。
            if (rank >= 5 && l.Detail >= .16f && a > .06f && p.Token.Edge != null)
            {
                float art = Clamp(size*.68f, 1.07f, 2.37f);
                var flow = p.Flow;
                flow.Carries = true;
                flow.Train = Vector2.ClampMagnitude(flow.Train*1.47f, 34f);
                flow.Reach *= art;
                flow.Follow *= art;
                l.Part(back ? .13f : -.11f);
                var stamp = new InkPose(p.At,fist-p.At,tip-p.At,p.Time,p.Phase,art,p.Seed,behind:back,
                    flow:flow,ground:p.At.y,actionAge:p.ActionAge,working:a*.93f,section:dir,contents:p.Contents);
                p.Token.Edge(l,stamp,c);
            }
            if(rank>6 && p.ActionAge>=0)
                for(int j=0;j<3;j++)
                {
                    float t=Repeat(p.ActionAge*2.11f+j*.28f,1);
                    var offset=Vector2.Perpendicular(axis)*(.075f*size*Sin(p.Time*7+j*2));
                    l.Spot(Vector2.Lerp(fist,tip,t)+offset,size*.036f,c.Fleck,a*Sin(t*PI),back);
                }
        };

    internal static void KnightBody(InkLines l,Vector2 shoulder,Vector2 dir,float size,float time,float a,float push,
        in Pigment c,int rank)
    {
        float side=dir.x<0?-1:1, turn=-.098f*side*(1-2*push);
        var head=shoulder+new Vector2(side*.04f,.175f+.034f*Sin(time*4.78f))*size;
        var hem=shoulder-new Vector2(side*.085f,.33f)*size;
        for(int j=-1;j<=1;j++)
        {
            float ripple=Sin(time*5.34f-.71f*j+push*1.3f);
            var pin=shoulder+new Vector2(j*.173f,.04f)*size;
            var end=hem+new Vector2((-.19f-.15f*push)*side+j*.22f,.063f*ripple-.059f*j)*size;
            l.Line(pin,end,size*.19f,c.Edge,.46f*a,true);
            l.Line(pin,end,size*.15f,c.Base,.74f*a,true);
            l.Line(pin,end,size*.025f,c.Lit,.71f*a,true);
        }
        if(rank>=7)
        {
            var start=head+Vector2.up*.15f*size;
            var end=start+new Vector2(-side*(.21f+.112f*push),.079f+.053f*Sin(time*6.1f))*size;
            l.Between(T.SunPinion,start,end,.133f*size*side,a,0,true);
            if(rank>=9)
                for(int i=0;i<3;i++)
                {
                    float angle=(i-1)*.5f+.12f*Sin(time*3.73f);
                    l.Spot(start+new Vector2(Sin(angle),Cos(angle))*.18f*size,size*.028f,c.Lit,a,true);
                }
        }
        l.Picture(T.OathPlate,shoulder-Vector2.up*.107f*size,.611f*size,turn,a,true);
        l.Picture(T.OathHelm,head,.398f*size,turn*.53f,a,true);
    }
}
