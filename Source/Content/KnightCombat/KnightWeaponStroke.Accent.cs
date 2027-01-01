using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.KnightCombat;

/// <summary>一记真实战技只提交一套行笔。挡实和伤敌分开，落空不补命中。</summary>
internal sealed class WeaponAccent(InkPattern motion,Pigment color,InkPattern contact,InkPattern block,InkPattern flight)
{
    internal readonly InkPattern Motion=motion, Contact=contact, Block=block, Flight=flight;
    internal readonly Pigment Color=color;

    /// <summary>随战魂手臂显化的刃纹。只捕获登记时的行笔和颜色，不抄录来击与脚下的反应。</summary>
    internal readonly InkPattern Reflection=(InkLines lines,in InkPose pose,in Pigment _) => motion(lines,pose,color);
}

internal sealed partial class KnightWeaponStroke
{
    /// <summary>撤步、突进和回身共享的开步处。只在本次战技和本场内有效。</summary>
    private Vector2 departure,previousTip;
    private float previousTime=-1;
    private int previousStep=-1;

    /// <summary>从握点、锋端、实际步幅和当前段生成快照。画工不读取兵器、人物和地图。</summary>
    private InkMotion DrawAccent(WeaponAccent art,AbilityCast action,Vector3 hand,Vector3 tip,Vector2 facing,float time,Matrix4x4 held)
    {
        var body=action.Plan.Body;
        float age=action.Age;
        // 投出实物后空手归位，不能再把一件兵器系在手上。
        if(action.Plan.UsesHeldWeapon&&age>=body.ReleaseAt)return default;
        var at=InkPose.Project(local ? localFoot : (Vector3)foot+Vector3.forward*Height);
        float phase=Clamp01(age/Max(.01f,body.Duration));
        float arrive=Clamp01(age/Max(.04f,body.ActiveFrom));
        float settle=Clamp01((body.Duration-age)/Max(.047f,body.Duration-body.ActiveUntil));
        float strength=(.69f+.031f*grade)*Min(1,arrive*2.31f)*settle;
        if(strength<.034f)return default;
        float reach=.79f+.067f*grade;
        // 锋面升起时身后的主形稍收，持物影仍沿真实手腕运行。卸力由原来的让位时钟接回。
        if(grade>=3)Systems.Render.RealmDisplayRenderSystem.YieldSilhouette(local?localActor:Source,scene,
            strength*(.36f+.032f*grade));
        var localStart=at-departure;
        var head=InkPose.Project(tip);
        float dt=time-previousTime;
        var velocity=previousStep==action.BodyStage&&dt>.0001f&&dt<=.14f
            ? Vector2.ClampMagnitude((head-previousTip)/dt,31f):Vector2.zero;
        previousTime=time;
        previousStep=action.BodyStage;
        previousTip=head;
        var plane=new InkMotion
        {
            Reach=InkPose.Project(held.MultiplyVector(Vector3.right*.88f)),
            Follow=InkPose.Project(held.MultiplyVector(Vector3.up*1.16f)),
            Train=velocity,
            Gather=arrive,
            Drive=action.Phase==AbilityCastPhase.Active?1:0,
            Ready=settle
        };
        InkPose pose=new(at,InkPose.Project(hand)-at,InkPose.Project(tip)-at,time,phase,reach,(int)castId,
            localStart,behind:tip.y>hand.y+.08f,flow:plane,actionAge:age-body.ActiveFrom,ground:local?localFoot.y:foot.y,
            working:strength,section:facing,contents:(grade&15)|(Max(0,action.BodyStage)<<4));
        // 主体不能与碎屑共用限额。受击迸光另按装饰名额安排。
        InkBatch.Add(this,art.Motion,pose,art.Color,4.71f,false);
        return plane;
    }

    /// <summary>反震以真实格挡点为心。冲击短于已有的受击火星，不在结束后持有任何目标。</summary>
    private void DrawReceipt(WeaponAccent art,Vector3 point,Vector2 forward,float age,int stage,bool guard)
    {
        var response=guard?art.Block:art.Contact;
        if(response==null||age<0||age>=.235f)return;
        float t=age/.235f;
        var p=new InkPose(InkPose.Project(point),forward,Vector2.Perpendicular(forward),age,t,
            .67f+.053f*grade,(int)castId,actionAge:age,ground:point.y,working:1-t,contents:stage);
        InkBatch.Add(this,response,p,art.Color,1.61f,true);
    }
}
