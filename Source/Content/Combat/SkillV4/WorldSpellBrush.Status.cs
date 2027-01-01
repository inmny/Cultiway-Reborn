using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class WorldSpellBrush
{
    /// <summary>余势只认本次施加的状态。在所属场景取实际脚点、身高和剩余时间，换人、消退或被新一次覆盖就收势。</summary>
    internal void FollowStatus(in SpellFrame frame,in SpellEvent result,InkPattern draw,Pigment ink,
        Vector2 side,float withdraw)
    {
        if(result.Kind!=SpellEventKind.StatusApplied||result.Amount<=0)return;
        var receipt=result.Status;
        var scene=Cast.Local;
        var unit=scene?.Find(result.Target);
        var effect=unit?.Status(receipt.Id);
        var until=effect?.Until??0;
        var target=receipt.Target;
        var identity=target?.data;
        if(scene==null?identity==null||receipt.Instance.IsNull:effect==null)return;

        int slot=frame.Seed;
        float size=Clamp(Sqrt(frame.DetailScale),.8f,2.78f);
        int tension=frame.Tension;
        float fade=-1,previous=0,height=1;
        float duration=result.Amount;
        Vector3 foot=result.RecipientFoot??(Vector2)result.Point;
        if(!pictures.TryGetValue(slot,out var picture))
            pictures.Add(slot,picture=new PartPicture(null));
        picture.TailStart=elapsed-FeedbackAge;
        picture.TailEnd=picture.TailStart+duration+withdraw;
        picture.Tail=age=>
        {
            if(fade<0)
            {
                bool present;
                if(scene!=null)
                {
                    present=unit.Alive&&unit.Status(receipt.Id)==effect&&effect.Until==until&&scene.Time<until;
                    if(present)
                    {
                        height=unit.Height;
                        foot=unit.Foot;
                    }
                }
                else
                {
                    present=target.data==identity&&StatusService.HeldBy(receipt.Instance,target)&&
                        !ModClass.I.SubWorldManager.IsAway(target)&&
                        receipt.Instance.TryGetComponent(out AliveTimer timer)&&timer.value>=previous;
                    if(present)
                    {
                        height=SpatialActorPose.Height(target);
                        foot=SpatialActorPose.Foot(target);
                        previous=receipt.Instance.GetComponent<AliveTimer>().value;
                    }
                }
                if(!present||age>=duration)
                {
                    fade=Min(age,duration);
                    picture.TailEnd=Min(picture.TailEnd,elapsed+withdraw);
                }
            }
            float opening=fade<0?1:1-Clamp01((age-fade)/withdraw);
            var pose=new InkPose(InkPose.Project(foot),side,Vector2.up,age,opening,size,Seed+slot,
                actionAge:age,ground:foot.y,working:opening,section:new(Clamp(height,.55f,2.25f),duration),
                contents:fade<0?1:-1,tension:tension);
            Paint(draw,pose,ink,2.42f*size);
        };
    }
}
