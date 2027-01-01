using System.Runtime.CompilerServices;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using Friflo.Engine.ECS;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class RecipientSpellV4
{
    /// <summary>解法只对起手取到的那一道约束有效。换人、替换状态或退场都不能从画面重新选取。</summary>
    private sealed class HeldMark
    {
        internal Entity Binding;
        internal Status Slow;
        internal long SlowId;
    }
    private static readonly ConditionalWeakTable<SpellInstance,HeldMark> marks=new();

    /// <summary>随真实接触点落下的手法。命中后的余势取决于实际结果，阵位、远近与笔画数不能改变判定。</summary>
    private abstract class PressedShape(InkPattern touch,Pigment tint,SpellEventKind success,
        float finish,float linger,float dry,float lead,TrajectoryRule path,bool settleAtEnd,
        OriginRule origin=null,bool chooseAtSlot=false,InkPattern lasting=null)
        : ContactShape(lead,path,settleAtEnd,origin,chooseAtSlot),IInkBody,ISpellShadowArt
    {
        public override void DrawPreparation(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,true);
        public override void Draw(in SpellFrame frame,ISpellBrush brush)=>Paint(frame,brush,false);

        private void Paint(in SpellFrame frame,ISpellBrush brush,bool prep)
        {
            if(brush is not WorldSpellBrush world)return;
            Vector2 offset=VisualOffset(world.Cast,frame.Seed,prep?0:frame.Progress);
            Vector3 site=frame.Position+new Vector3(offset.x,0,offset.y);
            float u=prep?Brushwork.Wind(frame.Progress,frame.Tension):frame.Progress;
            float size=Breadth(frame);
            var pose=new InkPose(InkPose.Project(site),frame.Forward,frame.Side,frame.Age,u,size,
                world.Seed+frame.Seed,new(frame.ContactSize.x,frame.DetailScale),behind:frame.Behind,
                actionAge:prep?-1:frame.Age,ground:site.y,working:prep?SmoothStep(0,1,u*1.94f):1,
                section:(Vector2)frame.Aim-(Vector2)site,tension:frame.Tension);
            world.Paint(touch,pose,tint,3*size);
        }

        /// <summary>贴耳、贴足等细小受力点不会横向扩大成墙。其余体量交给关节、枝杈和外环。</summary>
        private static float Breadth(in SpellFrame frame)=>Clamp(Sqrt(frame.DetailScale),.79f,2.95f);

        public override void DrawFeedback(in SpellFrame frame,in SpellEvent result,ISpellBrush brush)
        {
            if(brush is not WorldSpellBrush world)return;
            bool landed=(result.Kind&success)!=0;
            if(!landed&&result.Kind is not (SpellEventKind.Expired or SpellEventKind.Intercepted or
                SpellEventKind.Interrupted or SpellEventKind.Obstacle))return;
            float size=Breadth(frame);
            float end=landed?Lerp(finish,linger,InverseLerp(1,2.46f,size)):dry;
            var axis=result.DirectionOr(frame.Forward);
            if(landed&&lasting!=null)
            {
                world.FollowStatus(frame,result,lasting,tint,axis,end);
                return;
            }
            Vector2 baseAt=result.RecipientFoot??(Vector2)result.Point;
            var spot=new InkPose(InkPose.Project(result.Point),axis,Vector2.Perpendicular(axis),0,0,size,
                world.Seed+frame.Seed,new(frame.ContactSize.x,frame.DetailScale),ground:baseAt.y,
                working:landed?1:frame.Progress,section:baseAt-InkPose.Project(result.Point),
                contents:landed?1:-1,tension:frame.Tension);
            world.After(touch,spot,tint,end,3*size,world.FeedbackAge);
        }
    }
}
