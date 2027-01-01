using Cultiway.Core.Visuals.Forms;
using System;
using Newtonsoft.Json;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Cultiway.Core.Visuals.ActorActions;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>可保存、可改造的身体动作；路径坐标按真实体高缩放。</summary>
public sealed class BodyActionDefinition
{
    /// <summary>本招的整身动作名，随创作底稿和变体一起保存。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string ActorAction;

    /// <summary>命名部位、支撑、步法及双方关系；旧资料缺省沿用原实际绑定。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyConstructionDefinition Construction;

    /// <summary>实际需要的身体部位，当前提供左右手、肘、肩、膝、足及头部。</summary>
    public string Effector = "hand.right";

    /// <summary>空值使用所选实际身体部位；非空时由手部借用实际持有器物，并描述握点及刃部。</summary>
    public string WeaponForm;

    /// <summary>没有直接触敌关系的动作可标明触地或运器挂点。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string MotionAnchor;

    /// <summary>本招借用器形的实际尺寸，以体高为单位。空值沿用器形的制作尺寸。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? WeaponScale;

    /// <summary>持械过程是否会被真正的墙面或摆放物挡住。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool WeaponObstacle;

    /// <summary>实际器物压到地表时转入收势，缺省不检查普通地面。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool WeaponGround;

    /// <summary>身体攻击只命中实际没有飞行的人物。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool GroundActorsOnly;

    /// <summary>持械动作的真实接触可作用于沿途敌方建筑。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool ContactHostileBuildings;

    /// <summary>器物上实际采用的握持挂点。</summary>
    public string Grip = "grip";

    /// <summary>同一段直杆上的另一真实握点，供姿态沿轴滑握。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string SlideGrip;

    /// <summary>按本次实际目标距离调整行程，仍由真实骨长夹紧；旧动作缺省保留原制作路径。</summary>
    public bool MatchDistance;
    /// <summary>从本步真实脚点朝原瞄准点送锋，脚路仍按起势方向走。</summary>
    public bool AimFromFootwork;

    /// <summary>明确的出手时点；旧资料缺省沿用有效窗口起点。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float? ReleaseAt;

    /// <summary>实际允许接触的开始时点。</summary>
    public float ActiveFrom;

    /// <summary>实际允许接触的结束时点。</summary>
    public float ActiveUntil;

    /// <summary>到这拍必须已经对选中目标施加真实上挑，否则从当前脚点收势。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public float RequireLiftAt;

    /// <summary>同一连续动作的实际作用阶段；缺省保留原单一窗口。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyActionStage[] Stages;

    /// <summary>本次动作显式暂停原版步行。实际步法和支撑也可以接管移动。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public bool StopMovement;

    /// <summary>身体实际接触的完整作用覆盖；空值继承整招，生成主体仍采用各自规则。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public ConstructionImpact Impact;

    /// <summary>有效站姿处理来力的有限规则，整个动作共享额度。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyForceResponse ForceResponse;

    /// <summary>实际手面或持物面拦截来招；空值只执行原动作。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyGuardDefinition Guard;

    /// <summary>实际攻击结果选择的收势规则；空值保留原有动作过程。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyResultResponse[] Responses;

    /// <summary>身体与同名body组共用的接触规则；缺省沿用每人一次。</summary>
    public ConstructionContactPolicy Contact;

    /// <summary>在原身体动作的有效阶段维持姿态；缺省没有额外维持。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public ConstructionHold Hold;

    /// <summary>真实接触后向肩点收回的体高比例，零表示没有接触回弹。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public float ImpactRecoil;

    /// <summary>一次接触回弹使用的动作秒数，随动作快慢一同缩放。</summary>
    public float RecoilSeconds = .09f;

    /// <summary>直接在战斗地图上生效的近身范围。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyStrike Strike;

    /// <summary>按原身体动作时钟排列的连续姿态关键点。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodyMotionKey[] Keys;

    /// <summary>统一读取整次动作的结束时点，维持的额外时间由编译器加入。</summary>
    internal float EndAt => Strike?.Seconds ?? Keys[Keys.Length - 1].At;
}

/// <summary>一项动作中的姿态关键点；各项均参与共同身体姿态计算。</summary>
public sealed class BodyMotionKey
{
    /// <summary>可选的同刻足底与离地过程；采用时须覆盖本动作全部关键点。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public BodySupportMotion Support;

    /// <summary>可供关系引用的姿态标记；时间仍由本关键点统一维护。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string Id;

    /// <summary>世界秒数。</summary>
    public float At;

    /// <summary>末端相对脚下的位置，依次为前方、侧方和高度，以体高为单位。</summary>
    public float[] Hand = new float[3];

    /// <summary>腿部动作的足底路径，依次为前、侧、高；膝点由真实骨长求出，手臂动作不填写。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float[] Foot;

    /// <summary>头部动作绕前、侧、竖直轴的三个转角，其他部位不填写。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float[] HeadRotation;

    /// <summary>实际器官或原骨段绕真实关节的三个局部转角，单位为度；其他部位不填写。</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public float[] PartRotation;

    /// <summary>肩及躯干相对站立姿态的位移。</summary>
    public float[] Torso = new float[3];

    /// <summary>围绕竖直支撑的转体角度。</summary>
    public float Turn;

    /// <summary>完整身体相对起势朝向的转角；足底仍按真实支撑移动。</summary>
    public float Heading;

    /// <summary>掌面或握持轴相对出手方向的三个旋转角度。</summary>
    public float[] Rotation = new float[3];

    /// <summary>沿原握点和另一个握点之间移动的比例。</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public float GripSlide;
}

/// <summary>从实际身体采集的数值输入，不持有人物、网格或外部模组对象。</summary>
public readonly struct BodyFrame
{
    /// <summary>真实脚下位置。</summary>
    public readonly Vector3 Foot;
    /// <summary>外部承托带来的身体位移。脚下仍按地形移动，双手和肩膀共同随支点移动。</summary>
    internal readonly Vector3 SupportOffset;


    /// <summary>受理时锁定的水平朝向。</summary>
    public readonly Vector3 Forward;

    /// <summary>本手实际瞄准方向；并行双手可不同，但仍共用身体朝向。</summary>
    public readonly Vector3 AimForward;

    /// <summary>实际体高。</summary>
    public readonly float Height;

    /// <summary>站立肩点，按体高归一化。</summary>
    public readonly Vector3 Shoulder;

    /// <summary>两段实际肢体长度。</summary>
    public readonly float UpperLength, LowerLength;

    /// <summary>确定肘部朝向的侧向系数。</summary>
    public readonly float BendSide;

    /// <summary>受理时确定的高低调整，按实际目标身体而非显示镜头计算。</summary>
    public readonly float AimHeight;

    /// <summary>本步脚下到锁定目标点的水平距离，负值表示没有距离输入。</summary>
    public readonly float AimDistance;

    /// <summary>其他实际身体呈现需要同时满足的固定安装及肢长，空值只有共同参考身体。</summary>
    public readonly BodyFit Fit;

    /// <summary>左手托握时另行采集的实际三维肩点及臂长。</summary>
    internal readonly BodyFit SupportFit;

    /// <summary>原版实际头图的几何，数值探针缺省采用共同参考。</summary>
    public readonly BodyHeadFit NativeHead;

    /// <summary>真实器官的本步安装与比例，其他动作为空。</summary>
    public readonly BodyOrganFrame? Organ;

    /// <summary>原身体真实骨段的冻结输入，不含人类手脚参考。</summary>
    public readonly BodyJointFrame Joint;

    /// <summary>实际地形及落脚锚点已经换算的本步支撑，空值采用制作路径。</summary>
    public readonly BodySupportPose? Support;

    /// <summary>已经确认的手部接触约束，空值采用自由动作。</summary>
    public readonly BodyHandConstraint? HandConstraint;

    /// <summary>肘、肩、膝、足、头或器官在真实接触后的原地姿态约束。</summary>
    public readonly BodyPoseConstraint? PoseConstraint;

    /// <summary>明确适配目标部位时对原出手路径的世界偏移，仍由真实骨长限制。</summary>
    public readonly Vector3 AimOffset;

    /// <summary>绑定已经由来源核对过的真实身体尺寸。</summary>
    /// <param name="foot">脚下位置。</param>
    /// <param name="forward">水平朝向。</param>
    /// <param name="height">体高。</param>
    /// <param name="shoulder">归一化肩点。</param>
    /// <param name="upperLength">第一段肢体实际长度。</param>
    /// <param name="lowerLength">第二段肢体实际长度。</param>
    /// <param name="bendSide">肘部外侧方向。</param>
    /// <param name="aimHeight">实际末端需要的高低调整。</param>
    /// <param name="fit">已经采集的另一套实际身体比例。</param>
    /// <param name="aimForward">本手路径的独立瞄准方向，缺省沿用身体朝向。</param>
    /// <param name="nativeHead">已经采集的原版实际头图。</param>
    /// <param name="organ">已采集的真实器官安装资料。</param>
    /// <param name="aimDistance">本步实际瞄准距离。</param>
    /// <param name="support">已经按地表和实际落脚换算的共同支撑。</param>
    /// <param name="handConstraint">真实连接的手部约束。</param>
    /// <param name="poseConstraint">其他实际部位的接触姿态约束。</param>
    /// <param name="aimOffset">原动作在真实目标部位上的适配偏移。</param>
    /// <param name="joint">原身体真实骨段输入。</param>
    /// <param name="supportFit">另一只手的真实三维骨架。</param>
    public BodyFrame(Vector3 foot, Vector3 forward, float height, Vector3 shoulder,
        float upperLength, float lowerLength, float bendSide, float aimHeight = 0f, BodyFit fit = null,
        Vector3? aimForward = null, BodyHeadFit nativeHead = null, BodyOrganFrame? organ = null,
        float aimDistance = -1f, BodySupportPose? support = null, BodyHandConstraint? handConstraint = null,
        BodyPoseConstraint? poseConstraint = null, Vector3 aimOffset = default, BodyJointFrame joint = null,
        BodyFit supportFit = null, Vector3 supportOffset = default)
    {
        Foot = foot;
        SupportOffset = supportOffset;
        Forward = forward;
        AimForward = aimForward ?? forward;
        Height = height;
        Shoulder = shoulder;
        UpperLength = upperLength;
        LowerLength = lowerLength;
        BendSide = bendSide;
        AimHeight = aimHeight;
        Fit = fit;
        SupportFit = supportFit;
        NativeHead = nativeHead;
        Organ = organ;
        Joint = joint;
        AimDistance = aimDistance;
        Support = support;
        HandConstraint = handConstraint;
        PoseConstraint = poseConstraint;
        AimOffset = aimOffset;
    }

    /// <summary>只追加已确认的连接，保持脚下、骨长及瞄准输入。</summary>
    /// <param name="constraint">本步连接或解除后的渐变。</param>
    public BodyFrame WithHandConstraint(BodyHandConstraint? constraint) => new(Foot, Forward, Height, Shoulder,
        UpperLength, LowerLength, BendSide, AimHeight, Fit, AimForward, NativeHead, Organ, AimDistance, Support,
        constraint, PoseConstraint, AimOffset, Joint, SupportFit, SupportOffset);

    /// <summary>保留真实接触姿态，仍使用当前脚下与骨长；外部搬移不能被旧姿态掩盖。</summary>
    /// <param name="constraint">本步维持或解除后的归还。</param>
    public BodyFrame WithPoseConstraint(BodyPoseConstraint? constraint) => new(Foot, Forward, Height, Shoulder,
        UpperLength, LowerLength, BendSide, AimHeight, Fit, AimForward, NativeHead, Organ, AimDistance, Support,
        HandConstraint, constraint, AimOffset, Joint, SupportFit, SupportOffset);

    /// <summary>带动已经取得的目标时保留抓住时的相对瞄准，不再反向追逐原世界点抵消自身移动。</summary>
    /// <param name="reference">实际抓住时的完整身体输入。</param>
    internal BodyFrame WithRelativeAim(in BodyFrame reference) => new(Foot, Forward, Height, Shoulder,
        UpperLength, LowerLength, BendSide, reference.AimHeight, Fit, AimForward, NativeHead, Organ,
        reference.AimDistance, Support, HandConstraint, PoseConstraint, AimOffset, Joint, SupportFit, SupportOffset);

    /// <summary>整身转向仍保留同一世界足底，瞄准与实际身体共同转动。</summary>
    /// <param name="angle">相对起势的转角。</param>
    internal BodyFrame WithHeading(float angle)
    {
        Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        BodySupportPose? support = Support;
        if (support.HasValue && support.Value.Parts == null)
        {
            var s = support.Value;
            support = new BodySupportPose(rotation * s.LeftFoot, rotation * s.RightFoot, s.Rise,
                s.LeftPlanted, s.RightPlanted);
        }

        return new BodyFrame(Foot, rotation * Forward, Height, Shoulder, UpperLength, LowerLength, BendSide,
            AimHeight, Fit, rotation * AimForward, NativeHead, Organ, AimDistance, support, HandConstraint,
            PoseConstraint, AimOffset, Joint, SupportFit, SupportOffset);
    }
}

/// <summary>一个已经确定的身体姿态，身体显示、持物及作用形状共同读取。</summary>
public readonly struct BodyPose
{
    /// <summary>脚下、肩、肘、手的实际地图空间位置。</summary>
    public readonly Vector3 Foot, Shoulder, Elbow, Hand;

    /// <summary>所选实际发力点，掌、肘与肩保持同一套完整臂链。</summary>
    public readonly Vector3 EffectorPoint;

    /// <summary>同一实际部位的方向，供附着形体读取。</summary>
    public readonly Quaternion EffectorRotation;

    /// <summary>共同站立支撑中的两侧落脚位置，不随躯干转体在地上打转。</summary>
    public readonly Vector3 LeftFoot, RightFoot;

    /// <summary>真实腿部动作，空值沿用固定站立。</summary>
    public readonly BodyLegPose? LeftLeg, RightLeg;

    /// <summary>共同头部姿态，空值保留原身体头部。</summary>
    public readonly BodyHeadPose? Head;

    /// <summary>实际器官的完成姿态，其他动作为空。</summary>
    public readonly BodyOrganPose? Organ;

    /// <summary>原身体实际骨段和共同作用面。</summary>
    public readonly BodyJointPose Joint;

    /// <summary>适配身体的真实显示高度，不依赖是否同时控制手臂。</summary>
    public readonly float BodyHeight;

    /// <summary>与肩肘掌同刻的身体承重点，供躯干和支撑显示读取。</summary>
    public readonly Vector3 CenterOfMass;

    /// <summary>已经确认的动作局部时间，维持期间不继续推进。</summary>
    public readonly float ActionAge;

    /// <summary>对应的施放世界时间；维持姿态时仍正常经过，用于真实关系的建立和解除。</summary>
    public readonly float WorldAge;

    /// <summary>连续的弯肘方向；伸直时仍保留，供下一步及回退使用。</summary>
    public readonly Vector3 Bend;

    /// <summary>另一套实际肩肘的同轮结果，与主身体共用同一个腕点。</summary>
    public readonly BodyArmPose? OtherArm;

    /// <summary>在同一件兵器上已经求出的另一处真实握持。</summary>
    internal readonly BodySupportingGrip? SupportingGrip;

    /// <summary>出手时锁定的水平前方，身体显示不从手掌旋转反推朝向。</summary>
    public readonly Vector3 Forward;

    /// <summary>本时刻的手部坐标系。</summary>
    public readonly Quaternion Rotation;

    /// <summary>本时刻握点在直杆上的滑动比例。</summary>
    public readonly float GripSlide;

    /// <summary>实际体高。</summary>
    public readonly float Height;

    /// <summary>躯干偏移及转角，用于人物及身体作用部位对齐。</summary>
    public readonly Vector3 Torso;

    /// <summary>本时刻的支撑转体角度。</summary>
    public readonly float Turn;

    /// <summary>记录一次完整姿态。</summary>
    /// <param name="foot">脚下位置。</param>
    /// <param name="shoulder">肩点。</param>
    /// <param name="elbow">肘点。</param>
    /// <param name="hand">手点。</param>
    /// <param name="rotation">手的朝向。</param>
    /// <param name="height">体高。</param>
    /// <param name="torso">躯干偏移。</param>
    /// <param name="turn">转体角度。</param>
    /// <param name="forward">身体锁定的水平前方。</param>
    /// <param name="actionAge">动作局部时间。</param><param name="bend">本次弯曲面。</param>
    /// <param name="otherArm">另一套身体已经解好的肩肘。</param>
    /// <param name="leftFoot">已构造的左足落点。</param><param name="rightFoot">已构造的右足落点。</param>
    /// <param name="centerOffset">实际承重点相对骨盆的偏移。</param>
    /// <param name="worldAge">实际施放时间，缺省与原动作时间相同。</param>
    /// <param name="contact">本次实际使用的身体部位。</param>
    /// <param name="leftLeg">完成的实际左腿。</param><param name="rightLeg">完成的实际右腿。</param>
    /// <param name="left">本次选择的身体侧。</param><param name="bodyHeight">适配身体的实际显示高度。</param>
    /// <param name="head">已经完成的头部姿态。</param>
    /// <param name="organ">同轮真实器官姿态。</param>
    /// <param name="joint">原身体真实骨段姿态。</param>
    /// <param name="gripSlide">实际握点的滑动比例。</param>
    /// <param name="supportingGrip">左手托握的同轮姿态。</param>
    internal BodyPose(Vector3 foot, Vector3 shoulder, Vector3 elbow, Vector3 hand,
        Quaternion rotation, float height, Vector3 torso, float turn, Vector3 forward, float actionAge, Vector3 bend,
        BodyArmPose? otherArm = null, Vector3? leftFoot = null, Vector3? rightFoot = null,
        Vector3 centerOffset = default, float? worldAge = null, BodyContactPart contact = BodyContactPart.Hand,
        BodyLegPose? leftLeg = null, BodyLegPose? rightLeg = null, bool left = false, float? bodyHeight = null,
        BodyHeadPose? head = null, BodyOrganPose? organ = null, BodyJointPose joint = null, float gripSlide = 0f,
        BodySupportingGrip? supportingGrip = null)
    {
        Foot = foot;
        Shoulder = shoulder;
        Elbow = elbow;
        Hand = hand;
        Forward = forward;
        Rotation = rotation;
        GripSlide = gripSlide;
        Vector3 actualShoulder = otherArm?.Shoulder ?? shoulder, actualElbow = otherArm?.Elbow ?? elbow;
        EffectorPoint = contact switch
        {
            BodyContactPart.Elbow => actualElbow, BodyContactPart.Shoulder => actualShoulder, _ => hand
        };
        EffectorRotation = contact == BodyContactPart.Hand
            ? rotation
            : Quaternion.FromToRotation(Vector3.forward,
                contact == BodyContactPart.Elbow ? hand - actualElbow : actualElbow - actualShoulder);
        Organ = organ;
        Joint = joint;
        if (joint != null) { EffectorPoint = joint.Point; EffectorRotation = joint.Rotation; }
        if (organ.HasValue)
        {
            EffectorPoint = organ.Value.Pivot;
            EffectorRotation = organ.Value.Rotation;
        }

        Head = head;
        if (head.HasValue)
        {
            EffectorPoint = (head.Value.A + head.Value.B) * .5f;
            EffectorRotation = head.Value.Rotation;
        }

        LeftLeg = leftLeg;
        RightLeg = rightLeg;
        BodyHeight = bodyHeight ?? otherArm?.BodyHeight ?? height;
        if (leftLeg.HasValue && rightLeg.HasValue && contact is BodyContactPart.Knee or BodyContactPart.Foot)
        {
            BodyLegPose leg = left ? leftLeg.Value : rightLeg.Value;
            EffectorPoint = contact == BodyContactPart.Knee ? leg.Knee : (leg.FootA + leg.FootB) * .5f;
            EffectorRotation = contact == BodyContactPart.Knee
                ? Quaternion.FromToRotation(Vector3.forward, leg.Foot - leg.Knee)
                : leg.FootRotation;
        }

        Height = height;
        Torso = torso;
        Turn = turn;
        ActionAge = actionAge;
        WorldAge = worldAge ?? actionAge;
        Bend = bend;
        OtherArm = otherArm;
        SupportingGrip = supportingGrip;
        Vector3 side = Vector3.Cross(forward, Vector3.forward);
        LeftFoot = leftLeg?.Foot ?? leftFoot ?? foot - side * height * CompiledBodyAction.FootSide;
        RightFoot = rightLeg?.Foot ?? rightFoot ?? foot + side * height * CompiledBodyAction.FootSide;
        CenterOfMass = joint?.Center ?? (foot + torso + Vector3.forward * height * CompiledBodyAction.HipHeight + centerOffset);
        if (joint != null) LeftFoot = RightFoot = foot;
    }

    /// <summary>为两个绘制端与实际部件查询提供独立的左手臂链。</summary>
    internal BodyPose SupportArm()
    {
        var grip = SupportingGrip.Value;
        return new BodyPose(Foot, grip.Arm.Shoulder, grip.Arm.Elbow, grip.Hand, grip.Rotation, Height,
            Torso, Turn, Forward, ActionAge, grip.Arm.Bend, grip.Adapted, worldAge: WorldAge);
    }

    /// <summary>记录直接在地图上采样的中心与方向，供接触、阶段和整身显示使用。</summary>
    /// <param name="frame">实际身体的位置和尺寸。</param><param name="age">当前动作时间。</param>
    /// <param name="start">起手位置。</param><param name="center">当前发力中心。</param>
    /// <param name="aim">身体朝向。</param><param name="contact">当前发力方向。</param>
    internal BodyPose(in BodyFrame frame, float age, Vector3 start, Vector3 center, Quaternion aim, Quaternion contact)
    {
        // 整身战技直接产出脚点和发力点。旧部件仍能在同一时点读取持物和站立挂点。
        Foot = frame.Foot;
        Forward = frame.Forward;
        Shoulder = Elbow = start;
        Hand = EffectorPoint = center;
        Rotation = aim;
        EffectorRotation = contact;
        Height = BodyHeight = frame.Height;
        WorldAge = ActionAge = age;
        Vector3 side = Vector3.Cross(Forward, Vector3.forward) * (Height * CompiledBodyAction.FootSide);
        LeftFoot = Foot - side;
        RightFoot = Foot + side;
        CenterOfMass = Foot + Vector3.forward * (Height * CompiledBodyAction.HipHeight);
    }
}

/// <summary>编译后只保存数值关键点，不在每步读取或修改原始资料。</summary>
public sealed partial class CompiledBodyAction
{
    /// <summary>这份底稿选定的整身动作，各作用段可以单独覆盖。</summary>
    internal ActorActionId? ActorAction { get; }

    /// <summary>直接在地图上作用的范围，使用整身显示。</summary>
    internal CompiledBodyStrike? Strike { get; }

    /// <summary>已经复制的连续支撑过程，空值保留原固定站立。</summary>
    private readonly CompiledBodySupportMotion supportMotion;

    /// <summary>是否实际接管足底及本体离地高度。</summary>
    public bool HasSupportMotion => supportMotion != null;

    /// <summary>此动作使用本身体的实际命名足过程。</summary>
    internal bool HasNamedSupportMotion => supportMotion?.Parts != null;

    /// <summary>平面移动、腾起及整身转向的控制预算，只影响新建或明确重算的费用。</summary>
    public double MovementWork { get; }

    /// <summary>给定施放时点前的本体包络，命中仍使用实际身体和落脚位置。</summary>
    /// <param name="until">共同世界时间。</param>
    public float FootworkExtent(float until) => Construction.FootworkExtent(hold.Local(until));

    /// <summary>校验上挑的共同动作时点，零表示无需前置上挑。</summary>
    internal float RequireLiftAt { get; }

    /// <summary>读取同一身体时钟的足底及本体高度，维持期间两者一起停止。</summary>
    /// <param name="worldAge">本次施放已过世界秒数。</param>
    public BodySupportPose Support(float worldAge) => supportMotion?.Sample(hold.Local(worldAge)) ??
                                                      new BodySupportPose(Construction.LeftFoot, Construction.RightFoot,
                                                          0f);

    /// <summary>本体平面位移与动作采用同一维持规则。</summary>
    /// <param name="age">共同世界时间。</param><param name="position">单位体高位移。</param>
    /// <param name="velocity">单位体高速度。</param>
    public void Footwork(float age, out Vector3 position, out Vector3 velocity) =>
        Construction.SampleFootwork(hold.Local(age), out position, out velocity);

    /// <summary>承托只排除同刻实际发力转动的足，读取与动作相同的连续姿态。</summary>
    /// <param name="age">共同世界时间。</param><param name="response">已经确认的结果恢复。</param>
    internal Vector3 PartAngles(float age, BodyResponseState? response = null) =>
        (response.HasValue ? ResponseKey(age, response.Value) : KeyAt(hold.Local(age))).PartRotation;

    /// <summary>平面步法在共同维持期间停止，其他时段按实际曲线拆步。</summary>
    /// <param name="age">共同世界时间。</param>
    internal float FootworkStep(float age) => age >= HoldAt && age < HoldUntil
        ? float.PositiveInfinity
        : Construction.FootworkStep(hold.Local(age));

    /// <summary>腾起进度遵守共同维持，落地端读取平面路径的同刻位置。</summary>
    /// <param name="age">共同世界时间。</param><param name="progress">腾起段局部进度。</param>
    /// <param name="until">对应的落地世界时点。</param>
    internal void Flight(float age, out float progress, out float until)
    {
        supportMotion.Flight(hold.Local(age), out progress, out until);
        if (until > hold.At) until += hold.Seconds;
    }

    /// <summary>共同动作时刻的完整身体朝向。</summary>
    /// <param name="age">共同世界时间。</param>
    public float Heading(float age)
    {
        if (Strike.HasValue) return 0f;
        age = hold.Local(age);
        int next = 1;
        while (next < keys.Length - 1 && age > keys[next].At) next++;
        Key a = keys[next - 1], b = keys[next];
        return Curve(a.Heading, b.Heading, tangents[next - 1].Heading, tangents[next].Heading, b.At - a.At,
            Mathf.InverseLerp(a.At, b.At, age));
    }

    /// <summary>步法可达检查使用同刻躯干转体，不另造姿态时钟。</summary>
    /// <param name="age">共同世界时间。</param>
    internal float StanceTurn(float age)
    {
        if (Strike.HasValue) return 0f;
        age = hold.Local(age);
        int next = 1;
        while (next < keys.Length - 1 && age > keys[next].At) next++;
        Key a = keys[next - 1], b = keys[next];
        return Curve(a.Turn, b.Turn, tangents[next - 1].Turn, tangents[next].Turn, b.At - a.At,
            Mathf.InverseLerp(a.At, b.At, age));
    }

    /// <summary>按目标距离调整的动作标记，不在工作线程读取创建请求。</summary>
    public bool MatchDistance { get; }
    /// <summary>短兵追刺可以随本次落脚角度调整来向。</summary>
    public bool AimFromFootwork { get; }

    /// <summary>制作姿态中最远的前向行程，用于距离换算。</summary>
    private readonly float referenceForward;

    /// <summary>已经解析且不可变的身体部位、支撑及双方关系。</summary>
    public CompiledBodyConstruction Construction { get; }

    /// <summary>姿态、控制、接触和显示共同使用的真实部位选择。</summary>
    public BodyPartSelection Part { get; }

    /// <summary>臂段共同显示宽度；接触半径读取同一网格截面。</summary>
    public const float UpperWidth = .06f, LowerWidth = .05f;

    /// <summary>肩肘实际网格截面的半径，按体高归一化。</summary>
    public float JointRadius { get; }

    /// <summary>关系建立与解除的共同世界时点，短于一帧的接触也必须拆步处理。</summary>
    public IReadOnlyList<float> RelationMarkers { get; }

    /// <summary>当前真实手部绑定采用的模型与体高比例。</summary>
    public const float HandScale = .7f;

    /// <summary>本次已编译资源的真实器物尺寸，空手不使用。</summary>
    public float WeaponSize { get; }

    private readonly Matrix4x4 heldWeaponLocal;

    /// <summary>把编译得到的同一握点还原到当前腕点、朝向与实际身体尺寸。</summary>
    internal Matrix4x4 HeldWeaponMatrix(in BodyPose pose) =>
        Matrix4x4.TRS(pose.Hand, pose.Rotation, Vector3.one * pose.Height) *
        (pose.GripSlide == 0f ? heldWeaponLocal : Matrix4x4.Translate(gripSlideOffset * pose.GripSlide) * heldWeaponLocal);

    /// <summary>所选接触部位相对手腕的中心，按体高归一化，用于实际触达适配。</summary>
    public Vector3 WeaponContactPoint { get; }

    /// <summary>当前人形肩点到中线的体高比例。</summary>
    public const float ShoulderSide = .16f;

    /// <summary>当前真实上臂与体高之比。</summary>
    public const float UpperArm = .24f;

    /// <summary>当前真实前臂与体高之比。</summary>
    public const float LowerArm = .27f;

    /// <summary>当前人形站立资料中的骨盆高度，与共同承重点保持一致。</summary>
    internal const float HipHeight = .46f;

    /// <summary>当前站立资料中两侧足底离中线的距离。</summary>
    internal const float FootSide = .1f;

    /// <summary>当前人形站立资料中的双段腿总长，保留少量屈膝空间。</summary>
    internal const float LegReach = .49f;

    /// <summary>当前站立资料允许的最低骨盆高度，避免把身体折进地面。</summary>
    private const float MinimumHip = LegReach * .25f;

    /// <summary>实际手路和躯干构成的单位体高可达包络。</summary>
    public float HandReach { get; }

    /// <summary>手路加真实掌面或握持器物作用形状的单位体高可达包络。</summary>
    public float ContactReach { get; }

    /// <summary>实际末端部位。</summary>
    public string Effector { get; }

    /// <summary>动作是否控制实际步伐或支撑。</summary>
    public bool ControlsStance { get; }

    /// <summary>已经编译的出手时点，与有效和收势采用同一世界时钟。</summary>
    public float ReleaseAt { get; }

    /// <summary>作用开始和结束的世界秒数。</summary>
    public float ActiveFrom { get; }

    /// <summary>作用结束的世界秒数。</summary>
    public float ActiveUntil { get; }

    /// <summary>身体完成收势的时点，之后独立形体仍可继续。</summary>
    public float Duration { get; }

    /// <summary>需要借用的器物形体。</summary>
    public string WeaponForm { get; }

    /// <summary>动作声明的非接触阶段采样点。</summary>
    public string MotionAnchor { get; }

    /// <summary>是否扫掠本次实际持械的环境接触。</summary>
    internal bool WeaponObstacle { get; }

    /// <summary>是否用所持器物的完整表面检查触地。</summary>
    internal bool WeaponGround { get; }

    internal bool GroundActorsOnly { get; }
    internal bool ContactHostileBuildings { get; }

    /// <summary>空手拳击共用的闭指与指根形状。其余手部动作仍采用原形体接触。</summary>
    internal BodyFist Fist { get; }

    /// <summary>实际握点。</summary>
    public string Grip { get; }

    /// <summary>已复制的身体作用覆盖；空值由同次施放提供整招默认。</summary>
    public CompiledConstructionImpact Impact { get; }

    /// <summary>已编译的有限承力规则，空值不处理来力。</summary>
    public CompiledBodyForceResponse ForceResponse { get; }

    /// <summary>由姿态关键点推导的最大角速度，用于高速持物动作拆步。</summary>
    public float MaximumAngularRate { get; }

    /// <summary>重心相对脚下的最大归一化位移，供真实运动的空间筛选使用。</summary>
    public float MaximumTorsoOffset { get; }

    /// <summary>由完整手路测得的关节转向包络，用于连续约束，不增加碰撞拆步。</summary>
    private float jointAngularRate;

    /// <summary>由完整手路测得的单位体高伸缩速度，随动作历时同步变化。</summary>
    private float handSpeed;

    /// <summary>完整手路的腕点速度，用于多套身体同时约束时的实际位移上界。</summary>
    private float handMoveSpeed;

    /// <summary>从编辑资料复制的连续取样点。</summary>
    private readonly Key[] keys;

    /// <summary>每处姿态的共同切线，创建时计算；取样时不再分配或解读资料。</summary>
    private readonly Key[] tangents;

    /// <summary>只由真实接触启动的回弹幅度及历时。</summary>
    private readonly float impactRecoil, recoilSeconds;

    /// <summary>独立于动作快慢的姿态维持。</summary>
    private readonly CompiledConstructionHold hold;

    /// <summary>原动作的作用结束，用于相同姿态上的高低调整。</summary>
    private readonly float actionUntil;

    /// <summary>身体开始维持的世界时点。</summary>
    internal float HoldAt => hold.At;

    /// <summary>身体结束维持的世界时点。</summary>
    internal float HoldUntil => hold.At + hold.Seconds;

    /// <summary>在资料边界检查动作时段、部位和完整姿态。</summary>
    /// <param name="definition">要编译的动作。</param>
    /// <param name="lifetime">能力总时长。</param>
    internal CompiledBodyAction(BodyActionDefinition definition, float lifetime)
    {
        if (string.IsNullOrWhiteSpace(definition.Effector)) throw new InvalidDataException("Body/Effector：缺少实际发力部位编号");
        if (!Finite(definition.ActiveFrom) || !Finite(definition.ActiveUntil) ||
            definition.ActiveFrom < 0 || definition.ActiveFrom >= definition.ActiveUntil ||
            definition.ActiveUntil > lifetime)
            throw new InvalidDataException("Body/ActiveFrom / ActiveUntil：有效时段须在整次寿命内递增");
        hold = new CompiledConstructionHold(definition.Hold, lifetime, "body/Hold");
        if (definition.Hold != null && (hold.At < definition.ActiveFrom || hold.At > definition.ActiveUntil))
            throw new InvalidDataException("Body/Hold：维持时点须位于实际有效阶段内");
        ReleaseAt = definition.ReleaseAt ?? definition.ActiveFrom;
        if (!Finite(ReleaseAt) || ReleaseAt < 0f || ReleaseAt > definition.ActiveFrom)
            throw new InvalidDataException("Body/ReleaseAt：出手时点须从零开始且不晚于有效窗口起点");
        ActiveFrom = definition.ActiveFrom;
        actionUntil = definition.ActiveUntil;
        ActiveUntil = actionUntil + hold.Seconds;
        Impact = definition.Impact == null ? null : new CompiledConstructionImpact(definition.Impact, "Body/Impact");
        ActorAction = ActorActionClips.Resolve(definition.ActorAction, "Body/ActorAction");
        stages = CompileStages(definition);
        stageBoundaries = stages.SelectMany(stage => new[] { stage.From, stage.Until }).Distinct().OrderBy(at => at).ToArray();
        stageStarts = stages.Select(stage => stage.From).ToArray();
        stageView = Array.AsReadOnly(stages);

        if (definition.Strike != null)
        {
            if (definition.Keys != null || definition.Construction != null || definition.WeaponForm != null ||
                definition.MatchDistance || definition.Guard != null || definition.ForceResponse != null ||
                definition.Responses?.Length > 0 || definition.Hold != null || definition.ImpactRecoil != 0f ||
                definition.WeaponObstacle || definition.WeaponGround || definition.ContactHostileBuildings ||
                definition.SlideGrip != null || definition.WeaponScale.HasValue ||
                !Finite(definition.Strike.Seconds) || definition.Strike.Seconds <= ActiveUntil || definition.Strike.Seconds > lifetime)
                throw new InvalidDataException("Body/Strike：近身范围须覆盖完整收势，并采用独立的徒手范围资料");
            Construction = new CompiledBodyConstruction(definition, hold.At, hold.Seconds);
            Part = new BodyPartSelection(Construction.Effector);
            if (!Part.IsArm && !Part.IsLeg) throw new InvalidDataException("Body/Strike：需要常用徒手或腿部战技的出手方式");
            Strike = new CompiledBodyStrike(definition.Strike);
            Duration = definition.Strike.Seconds;
            Effector = Construction.Effector;
            ContactReach = Strike.Value.Reach;
            MaximumAngularRate = Mathf.Abs(Strike.Value.Arc) / stages.Min(stage => stage.Until - stage.From);
            ControlsStance = definition.StopMovement;
            GroundActorsOnly = definition.GroundActorsOnly;
            RelationMarkers = Array.Empty<float>();
            responses = Array.Empty<CompiledBodyResponse>();
            return;
        }

        if (definition.Keys == null || definition.Keys.Length < 2 || definition.Keys.Length > 128)
            throw new InvalidDataException("Body/Keys：需要2至128个实际动作关键点");
        keys = new Key[definition.Keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            BodyMotionKey source = definition.Keys[i];
            if (source == null || !Finite(source.Heading) ||
                !Finite(source.At) ||
                !Finite(source.Turn) || source.At < 0 || source.At > lifetime ||
                i > 0 && source.At <= keys[i - 1].At)
                throw new InvalidDataException("Body/Keys[" + i + "]/At：姿态时间须为有限数且严格递增");
            if (!Finite(source.GripSlide) || source.GripSlide < 0f || source.GripSlide > 1f ||
                source.GripSlide != 0f && definition.SlideGrip == null)
                throw new InvalidDataException("Body/Keys[" + i + "]/GripSlide：沿真实握点的比例须在0至1之间");
            keys[i] = new Key
            {
                At = source.At,
                Hand = Vector(source.Hand, "Body/Keys[" + i + "]/Hand"),
                Foot = source.Foot == null ? Vector3.zero : Vector(source.Foot, "Body/Keys[" + i + "]/Foot"),
                HeadRotation = source.HeadRotation == null
                    ? Vector3.zero
                    : Vector(source.HeadRotation, "Body/Keys[" + i + "]/HeadRotation"),
                Torso = Vector(source.Torso, "Body/Keys[" + i + "]/Torso"),
                Rotation = Vector(source.Rotation, "Body/Keys[" + i + "]/Rotation"),
                PartRotation = source.PartRotation == null ? Vector3.zero : Vector(source.PartRotation, "Body/Keys[" + i + "]/PartRotation"),
                Turn = source.Turn, Heading = source.Heading, GripSlide = source.GripSlide
            };
            if (i > 0)
                for (int axis = 0; axis < 3; axis++)
                    keys[i].Rotation[axis] = keys[i - 1].Rotation[axis] +
                                             Mathf.DeltaAngle(keys[i - 1].Rotation[axis], keys[i].Rotation[axis]);
            if (i > 0)
                for (int axis = 0; axis < 3; axis++)
                    keys[i].HeadRotation[axis] = keys[i - 1].HeadRotation[axis] +
                                                 Mathf.DeltaAngle(keys[i - 1].HeadRotation[axis],
                                                     keys[i].HeadRotation[axis]);
        }

        for (int i = 1; i < keys.Length; i++)
            for (int axis = 0; axis < 3; axis++)
                keys[i].PartRotation[axis] = keys[i - 1].PartRotation[axis] +
                    Mathf.DeltaAngle(keys[i - 1].PartRotation[axis], keys[i].PartRotation[axis]);

        if (!Finite(definition.ImpactRecoil) || definition.ImpactRecoil < 0 || definition.ImpactRecoil > .25f ||
            !Finite(definition.RecoilSeconds) || definition.RecoilSeconds <= 0)
            throw new InvalidDataException("Body/ImpactRecoil / RecoilSeconds：回弹须为0至四分之一体高，历时须为正有限数");
        impactRecoil = definition.ImpactRecoil;
        recoilSeconds = definition.RecoilSeconds;
        tangents = BuildTangents();
        Duration = keys[keys.Length - 1].At + hold.Seconds;
        if (keys[0].At != 0f || Duration <= 0f || definition.ActiveUntil > keys[keys.Length - 1].At ||
            Duration > lifetime)
            throw new InvalidDataException("Body/Keys：动作必须从起势覆盖至有效阶段结束和收势，且不超过Lifetime");
        Construction = new CompiledBodyConstruction(definition, hold.At, hold.Seconds);
        Part = new BodyPartSelection(Construction.Effector);
        if (definition.Keys.Any(key => key.Support != null))
        {
            supportMotion =
                new CompiledBodySupportMotion(definition.Keys, Construction.LeftFoot, Construction.RightFoot,
                    Part.HasPartRotation, Construction.RiseInWorldUnits);
            if (Part.IsLeg && definition.Keys.Any(key => key.Foot == null ||
                                                         !key.Foot.SequenceEqual(Part.Left
                                                             ? key.Support.LeftFoot
                                                             : key.Support.RightFoot)))
                throw new InvalidDataException("Body/Keys/Support：腿部动作的发力足须与同刻支撑足底一致");
        }

        if ((Construction.HasFootwork || keys.Any(key => key.Heading != 0f)) && !HasSupportMotion)
            throw new InvalidDataException("Body/Keys/Support：移动和整身转向须提供同刻足底及接地过程");

        Guard = new CompiledBodyGuard(definition.Guard, !Part.HasPartRotation && Part.Contact == BodyContactPart.Hand);
        MatchDistance = definition.MatchDistance;
        AimFromFootwork = definition.AimFromFootwork;
        if (Part.HasPartRotation && MatchDistance)
            throw new InvalidDataException("Body/MatchDistance：当前独立器官仍使用实际根部转角，不能静默伸缩到目标");
        referenceForward = Part.IsHead
            ? .3f
            : Mathf.Max(.05f,
                keys.Max(key => Part.IsLeg ? key.Foot.x : key.Hand.x));
        if (definition.Keys.Any(key => Part.IsLeg ? key.Foot == null || key.Foot[2] < 0f : key.Foot != null))
            throw new InvalidDataException("Body/Keys/Foot：腿部动作须逐点提供地面以上的足底路径，手臂动作不能夹带腿部路径");
        if (definition.Keys.Any(key => Part.IsHead ? key.HeadRotation == null : key.HeadRotation != null))
            throw new InvalidDataException("Body/Keys/HeadRotation：头部动作须逐点提供头关节转角，其他部位不能夹带头部动作");
        if (definition.Keys.Any(key => Part.HasPartRotation ? key.PartRotation == null : key.PartRotation != null))
            throw new InvalidDataException("Body/Keys/PartRotation：器官动作须逐点提供三轴根部转角，其他动作不能夹带器官转角");
        if (Part.HasPartRotation && (Construction.HasSupport || keys.Any(key => key.Torso != Vector3.zero || key.Turn != 0f)))
            throw new InvalidDataException("Body/Keys：独立器官不能套用人形支撑或夹带未接入的全身动作");
        if (!Part.IsArm && keys.Any(key => key.Hand != Vector3.zero || key.Rotation != Vector3.zero))
            throw new InvalidDataException("Body/Keys：此动作不控制手腕，不能夹带未执行的手路与掌面转角");
        RelationMarkers = Array.AsReadOnly(Construction.Relations.SelectMany(relation =>
                new[] { relation.FromWorldTime, relation.UntilWorldTime })
            .Concat(HasSupportMotion
                ? keys.Select(key => key.At + (key.At >= hold.At ? hold.Seconds : 0f))
                : Array.Empty<float>())
            .Distinct().OrderBy(marker => marker)
            .ToArray());
        Effector = Construction.Effector;
        ControlsStance = definition.StopMovement || Part.IsJoint || Part.IsLeg || Part.Contact == BodyContactPart.Shoulder || Construction.HasSupport ||
            Construction.HasControlRelations || Construction.HasFootwork || HasSupportMotion ||
            definition.ForceResponse != null || keys.Any(key => key.Torso != Vector3.zero || key.Turn != 0f);
        if (definition.ForceResponse != null)
        {
            ForceResponse = new CompiledBodyForceResponse(definition.ForceResponse);
        }

        WeaponForm = definition.WeaponForm;
        MotionAnchor = definition.MotionAnchor;
        if (MotionAnchor != null && (WeaponForm == null ||
            !FormResources.Load(WeaponForm).Anchors.Any(a => a.Id == MotionAnchor)))
            throw new InvalidDataException("Body/MotionAnchor：持物上找不到挂点 " + MotionAnchor);
        WeaponObstacle = definition.WeaponObstacle;
        WeaponGround = definition.WeaponGround;
        GroundActorsOnly = definition.GroundActorsOnly;
        ContactHostileBuildings = definition.ContactHostileBuildings;
        if (ContactHostileBuildings && WeaponForm == null)
            throw new InvalidDataException("Body/ContactHostileBuildings：需要实际持械接触");
        if ((WeaponObstacle || WeaponGround) && WeaponForm == null)
            throw new InvalidDataException("Body/WeaponObstacle：障碍接触需要实际借用器物");
        if (definition.SlideGrip != null && WeaponForm == null)
            throw new InvalidDataException("Body/SlideGrip：滑握需要实际杆兵");
        if (definition.WeaponScale.HasValue && (WeaponForm == null || !Finite(definition.WeaponScale.Value)))
            throw new InvalidDataException("Body/WeaponScale：尺寸须为有限数且需要实际器形");
        if (WeaponForm != null && (Part.Contact != BodyContactPart.Hand || Part.IsFist))
            throw new InvalidDataException("Body/WeaponForm：实际借用器物需要手部握持，不能把肘肩当作握点");
        Grip = Construction.Grip;
        float maximum = 0f;
        for (int i = 1; i < keys.Length; i++)
            maximum = Mathf.Max(maximum, PoseTurn(keys[i-1],keys[i])/(keys[i].At-keys[i-1].At));
        if (!Finite(maximum) || maximum > MaxPoseTurn) throw new InvalidDataException("身体姿态超过每秒7200度的动作预算");
        MaximumAngularRate = Mathf.Max(maximum, supportMotion?.MaximumRate ?? 0f);
        float travelScale = Mathf.Max(1f, Construction.FootworkTargetDistance);
        MovementWork = Construction.FootworkTravel * travelScale * (1d + Construction.FootworkSpeed * travelScale) * .1d +
                       (supportMotion?.MovementWork ?? 0d);
        for (int i = 1; i < keys.Length; i++)
        {
            double rotation = Math.Abs(keys[i].Heading - keys[i - 1].Heading) / 360d;
            MovementWork += rotation * (1d + rotation / (keys[i].At - keys[i - 1].At)) * .25d;
        }

        foreach (Key key in keys) MaximumTorsoOffset = Mathf.Max(MaximumTorsoOffset, key.Torso.magnitude);
        MaximumTorsoOffset = Mathf.Min(MaximumTorsoOffset, LegReach +
                                                           Mathf.Max(Construction.LeftFoot.magnitude,
                                                               Construction.RightFoot.magnitude));
        MaximumTorsoOffset += supportMotion?.MaximumRise ?? 0f;
        responses = CompileResponses(definition);
        if (definition.RequireLiftAt != 0f)
        {
            if (!Finite(definition.RequireLiftAt) || definition.RequireLiftAt <= definition.ActiveFrom ||
                definition.RequireLiftAt >= definition.ActiveUntil ||
                !responses.Any(response => response.Result == BodyActionResult.Missed))
                throw new InvalidDataException("Body/RequireLiftAt：需要作用内的确认时点和落空收势");
            RequireLiftAt = definition.RequireLiftAt +
                (definition.RequireLiftAt > hold.At ? hold.Seconds : 0f);
        }
        // 手路采用保守三维包络，夹紧骨长的最小半径余量也包含在内；器物范围读取真实握点。
        HandReach = Mathf.Max(keys.Max(key => new Vector2(key.Hand.x, key.Hand.y).magnitude),
                        keys.Max(key => new Vector2(key.Torso.x, key.Torso.y).magnitude) + ShoulderSide) +
                    Math.Abs(UpperArm - LowerArm);
        HandReach = Mathf.Min(HandReach,
            MaximumTorsoOffset + ShoulderSide + (UpperArm + LowerArm) * BodyJointSolver.Extension);
        if (MatchDistance && Part.Contact == BodyContactPart.Hand)
            HandReach = MaximumTorsoOffset + ShoulderSide + (UpperArm + LowerArm) * BodyJointSolver.Extension;
        if (Part.HasPartRotation)
        {
            // 实际器官包络由绑定边界提供，不能预设为某条人类手臂的长度。
            ContactReach = 0f;
            return;
        }

        if (Part.IsHead)
        {
            ContactReach = MaximumTorsoOffset + .5f;
            return;
        }

        if (Part.IsArm) MeasureJointMotion();
        if (Part.IsLeg)
        {
            for (int i = 1; i < keys.Length; i++)
            {
                Vector3 movement = keys[i].Foot - keys[i - 1].Foot;
                if (MatchDistance && Part.Contact == BodyContactPart.Foot)
                    movement.x *= Mathf.Max(1f, LegReach / referenceForward);
                MaximumAngularRate = Mathf.Max(MaximumAngularRate,
                    movement.magnitude * 540f / (keys[i].At - keys[i - 1].At));
            }

            if (MaximumAngularRate > MaxPoseTurn) throw new InvalidDataException("Body/Keys/Foot：足底路径超过动作预算");
            ContactReach = MaximumTorsoOffset + LegReach + .15f;
            return;
        }

        if (Part.Contact != BodyContactPart.Hand)
        {
            var limb = ConstructionReferences.Resolve("Body/Effector/limb",
                () => Cultiway.Core.Visuals.Forms.FormResources.Load("limb"), "Form", "limb");
            JointRadius = Enumerable.Range(0, limb.PartCount).SelectMany(i => limb.GeometryForPart(i).Positions)
                .Max(point => new Vector2(point.x, point.y).magnitude) * UpperWidth;
            ContactReach = MaximumTorsoOffset + ShoulderSide + JointRadius +
                           (Part.Contact == BodyContactPart.Elbow ? UpperArm : 0f);
            return;
        }

        var hand = ConstructionReferences.Resolve("Body/Effector/hand",
            () => Cultiway.Core.Visuals.Forms.FormResources.Load("hand"), "Form", "hand");
        if (Part.IsFist) Fist = new BodyFist(hand);
        var resource = WeaponForm == null
            ? hand
            : ConstructionReferences.Resolve("Body/WeaponForm",
                () => Cultiway.Core.Visuals.Forms.FormResources.Load(WeaponForm), "Form", WeaponForm);
        Matrix4x4 handMatrix =
            Matrix4x4.TRS(Vector3.zero, WeaponForm == null ? Quaternion.identity : Quaternion.Euler(0, -90, 0),
                Vector3.one * HandScale) * Matrix4x4.Translate(new Vector3(0, .04f, 0));
        Matrix4x4 contactMatrix = handMatrix;
        if (WeaponForm != null)
        {
            if (resource.Description.Held.Groups.Length == 0)
                throw new InvalidDataException("Body/WeaponForm：资源未声明实际装备类型：" + WeaponForm);
            WeaponSize = definition.WeaponScale ?? resource.Description.Held.Scale;
            int handAnchor = Array.FindIndex(hand.Anchors, anchor => anchor.Id == Construction.HandGrip);
            if (handAnchor < 0)
                throw new InvalidDataException("Body/Construction/Relations/Grip：手部缺少实际握点：" + Construction.HandGrip);
            Vector3 handGrip = hand.Anchors[handAnchor].Transform.GetColumn(3);
            var grip = ConstructionReferences.Resolve("Body/Grip", () => resource.Grip(Grip), "Grip", WeaponForm + " / " + Grip);
            if (definition.WeaponScale.HasValue && !grip.Fits(WeaponSize, .035f * HandScale, .08f * HandScale))
                throw new InvalidDataException("Body/WeaponScale：改变器形尺寸后，所选握点须保持可握持");
            var socket = Matrix4x4.TRS(handMatrix.MultiplyPoint3x4(handGrip), Quaternion.identity, Vector3.one);
            contactMatrix = grip.Align(socket, WeaponSize);
            if (definition.SlideGrip != null)
                gripSlideOffset = CompileGripSlide(resource, grip, definition.SlideGrip, socket, contactMatrix);
            if (UsesSupportingGrip)
                supportWristLocal = CompileSupportingGrip(resource, hand, grip, definition.SlideGrip, contactMatrix, handMatrix);
        }

        heldWeaponLocal = contactMatrix;
        var selectedContacts = (Fist?.Knuckles ?? resource.Contacts)
            .Where(contact => Construction.UsesContact(WeaponForm != null, contact.Id)).ToArray();
        if (WeaponForm != null && selectedContacts.Length > 0)
        {
            Vector3 center = Vector3.zero;
            float total = 0f;
            foreach (var contact in selectedContacts)
            {
                float weight = Mathf.Max(.0001f, Vector3.Distance(contact.A, contact.B) + contact.Radius * 2);
                center += contactMatrix.MultiplyPoint3x4((contact.A + contact.B) * .5f) * weight;
                total += weight;
            }

            WeaponContactPoint = center / total;
        }

        ContactReach = HandReach + ContactExtent(contactMatrix, selectedContacts, definition.SlideGrip != null);
    }

    /// <summary>取样连续手路与转体，再用真实骨长解出肘部；不会延长手臂追赶越界目标。</summary>
    /// <param name="age">能力世界时间。</param>
    /// <param name="frame">来源身体本步输入。</param>
    /// <param name="contactAt">首个真实接触时点，负值表示没有接触。</param>
    /// <param name="previous">本次动作的前次确认姿态；首次取样为空。</param>
    public BodyPose Sample(float age, in BodyFrame frame, float contactAt = -1f, BodyPose? previous = null)
    {
        if (Strike is { } strike)
        {
            CompiledBodyStage stage = stages[StageAt(age)];
            float progress = Mathf.InverseLerp(stage.From, stage.Until, age);
            return strike.Sample(in frame, progress, age);
        }
        float poseAge = frame.PoseConstraint?.Sample(age) ?? age;
        BodyFrame resolved = frame.WithHeading(Heading(poseAge));
        return SampleResolved(poseAge, in resolved, contactAt, previous, age);
    }

    /// <summary>在已经转向的同刻身体中完成四肢及躯干，不另推进时钟。</summary>
    /// <param name="age">共同世界时间。</param><param name="frame">实际朝向、脚下及地形支撑。</param>
    /// <param name="contactAt">首次接触时间。</param><param name="previous">上一确认姿态。</param>
    /// <param name="worldAge">实际施放时间，姿态维持也不停止有效窗口。</param>
    /// <param name="responseKey">结果转入时已经混合的同刻动作输入，空值沿原曲线。</param>
    private BodyPose SampleResolved(float age, in BodyFrame frame, float contactAt, BodyPose? previous, float worldAge,
        Key? responseKey = null)
    {
        float poseAge = age;
        if (!responseKey.HasValue) age = hold.Local(age);
        int next = 1;
        while (next < keys.Length - 1 && age > keys[next].At) next++;
        Key a = keys[next - 1], b = keys[next];
        float span = b.At - a.At, t = Mathf.InverseLerp(a.At, b.At, age);
        Key va = tangents[next - 1], vb = tangents[next];
        if (responseKey.HasValue)
        {
            a = b = responseKey.Value;
            va = vb = default;
            span = 1f;
            t = 0f;
        }
        if (Part.IsJoint)
        {
            float natural = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(actionUntil, RecoveryEnd, age));
            var joint = new BodyJointPose(frame.Joint, Curve(a.PartRotation, b.PartRotation, va.PartRotation, vb.PartRotation, span, t), natural);
            return new BodyPose(frame.Foot, frame.Foot, frame.Foot, frame.Foot, joint.Rotation, frame.Height,
                joint.Surface.Foot - frame.Foot, 0f, frame.Forward, age, Vector3.zero, worldAge: worldAge, contact: Part.Contact, joint: joint);
        }
        if (Part.IsOrgan)
        {
            if (!frame.Organ.HasValue) throw new InvalidOperationException("器官动作缺少真实绑定");
            BodyJointPose body = frame.Joint == null ? null : new BodyJointPose(frame.Joint, Vector3.zero,
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(actionUntil, RecoveryEnd, age)));
            BodyOrganFrame mount = frame.Organ.Value;
            var organ = new BodyOrganPose(mount, body == null ? frame.Foot : mount.BodyFoot,
                Curve(a.PartRotation, b.PartRotation, va.PartRotation, vb.PartRotation, span, t));
            if (body != null)
            {
                Matrix4x4 placement = body.Surface.Matrices[mount.BodyMatrix] * mount.BodyBind.Value.inverse;
                organ = new BodyOrganPose(organ, new BodySurfaceTransform(Vector3.zero, placement.GetColumn(3), placement.rotation));
            }
            return new BodyPose(frame.Foot, frame.Foot, frame.Foot, frame.Foot, organ.Rotation, frame.Height,
                body == null ? Vector3.zero : body.Surface.Foot - frame.Foot, 0f, frame.Forward, age, Vector3.zero, worldAge: worldAge,
                contact: Part.Contact, organ: organ, joint: body);
        }

        float turn = Curve(a.Turn, b.Turn, va.Turn, vb.Turn, span, t);
        float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / Mathf.Max(.0001f, ActiveFrom))) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((keys[keys.Length - 1].At - age) /
                                                           Mathf.Max(.0001f, keys[keys.Length - 1].At - actionUntil)));
        float distanceScale = 1f;
        float gripSlide = Curve(a.GripSlide, b.GripSlide, va.GripSlide, vb.GripSlide, span, t);
        Vector3 weaponAim = MatchDistance
            ? Quaternion.Euler(Curve(a.Rotation, b.Rotation, va.Rotation, vb.Rotation, span, t)) *
              (WeaponContactPoint + gripSlideOffset * gripSlide)
            : Vector3.zero;
        if (MatchDistance && frame.AimDistance >= 0f)
        {
            float maximum = Part.Contact == BodyContactPart.Hand
                ? (frame.UpperLength + frame.LowerLength) / frame.Height
                : Part.Contact == BodyContactPart.Foot
                    ? LegReach
                    : referenceForward;
            distanceScale = Mathf.Clamp(
                Mathf.Max(0, frame.AimDistance - weaponAim.z * frame.Height) / (frame.Height * referenceForward), .1f,
                Mathf.Max(1f, maximum / referenceForward));
        }

        Vector3 forward = frame.Forward.normalized;
        Vector3 side = Vector3.Cross(forward, Vector3.forward);
        Quaternion basis = Quaternion.LookRotation(forward, Vector3.forward);
        Vector3 aimForward = frame.AimForward.normalized, aimSide = Vector3.Cross(aimForward, Vector3.forward);
        Vector3 local = Curve(a.Hand, b.Hand, va.Hand, vb.Hand, span, t),
            torso = Curve(a.Torso, b.Torso, va.Torso, vb.Torso, span, t);
        BodySupportPose support = frame.Support ?? Support(poseAge);
        if (Part.IsLeg && HasSupportMotion)
        {
            Vector3 activeFoot = Part.Left ? support.LeftFoot : support.RightFoot;
            bool planted = Part.Left ? support.LeftPlanted : support.RightPlanted;
            if (!planted)
            {
                activeFoot.x *= Mathf.Lerp(1f, distanceScale, aim);
                float floor = activeFoot.z - (Part.Left ? Support(poseAge).LeftFoot.z : Support(poseAge).RightFoot.z);
                if (MatchDistance) activeFoot.z = Mathf.Max(floor, activeFoot.z + frame.AimHeight / frame.Height * aim);
                if (Part.Contact == BodyContactPart.Foot)
                    activeFoot += new Vector3(Vector3.Dot(frame.AimOffset, forward),
                        Vector3.Dot(frame.AimOffset, side), frame.AimOffset.z) / frame.Height * aim;
                activeFoot.z = Mathf.Max(floor, activeFoot.z);
            }

            support = new BodySupportPose(Part.Left ? activeFoot : support.LeftFoot,
                Part.Left ? support.RightFoot : activeFoot, support.Rise, support.LeftPlanted, support.RightPlanted);
        }

        local.x *= Mathf.Lerp(1f, distanceScale, aim);
        if (Part.IsHead) torso.x *= Mathf.Lerp(1f, distanceScale, aim);
        if (ControlsStance)
        {
            torso = ConstrainStance(torso, support);
            BodyFit stanceFit = frame.Fit ?? (HasSupportMotion ? BodyFit.NativeSupport : null);
            if (stanceFit != null)
                torso = stanceFit.Support(torso, turn, support.LeftFoot, support.RightFoot,
                    Part.IsLeg && !HasSupportMotion ? Part.Left : null, support.LeftPlanted, support.RightPlanted);
        }
        else
        {
            torso = Vector3.zero;
            turn = 0f;
        }

        Vector3 ToWorld(Vector3 value) => forward * value.x + side * value.y + Vector3.forward * value.z;
        Vector3 offset = ToWorld(torso) * frame.Height + frame.SupportOffset;
        BodyLegPose? supportLeft = null, supportRight = null;
        if (HasSupportMotion)
        {
            supportLeft = new BodyLegPose(frame.Fit?.LeftLegData ?? BodyLegFit.Native(true), in frame, offset, turn,
                frame.Foot + ToWorld(support.LeftFoot) * frame.Height, previous?.LeftLeg);
            supportRight = new BodyLegPose(frame.Fit?.RightLegData ?? BodyLegFit.Native(false), in frame, offset, turn,
                frame.Foot + ToWorld(support.RightFoot) * frame.Height, previous?.RightLeg);
        }

        if (Part.IsHead)
        {
            BodyHeadFit native = frame.NativeHead ?? BodyHeadFit.Reference;
            var head = new BodyHeadPose(frame.Fit?.HeadData ?? native, native, in frame, offset, turn,
                Curve(a.HeadRotation, b.HeadRotation, va.HeadRotation, vb.HeadRotation, span, t) *
                Mathf.Lerp(1f, distanceScale, aim));
            return new BodyPose(frame.Foot, frame.Foot, frame.Foot, frame.Foot, basis, frame.Height, offset, turn,
                forward, age, Vector3.zero,
                leftFoot: frame.Foot + ToWorld(Construction.LeftFoot) * frame.Height,
                rightFoot: frame.Foot + ToWorld(Construction.RightFoot) * frame.Height,
                centerOffset: ToWorld(Construction.CenterOffset) * frame.Height, worldAge: worldAge,
                contact: Part.Contact,
                bodyHeight: (frame.Fit?.HeightScale ?? 1f) * frame.Height, head: head,
                leftLeg: supportLeft, rightLeg: supportRight);
        }

        if (Part.IsLeg)
        {
            Vector3 foot = Curve(a.Foot, b.Foot, va.Foot, vb.Foot, span, t);
            foot.x *= Mathf.Lerp(1f, distanceScale, aim);
            if (MatchDistance) foot.z = Mathf.Max(0f, foot.z + frame.AimHeight / frame.Height * aim);
            Vector3 desiredFoot = frame.Foot + ToWorld(foot) * frame.Height;
            if (Part.Contact == BodyContactPart.Foot) desiredFoot += frame.AimOffset * aim;
            desiredFoot.z = Mathf.Max(frame.Foot.z, desiredFoot.z);
            Vector3 fixedLeft = frame.Foot + ToWorld(support.LeftFoot) * frame.Height;
            Vector3 fixedRight = frame.Foot + ToWorld(support.RightFoot) * frame.Height;
            var leftLeg = new BodyLegPose(frame.Fit?.LeftLegData ?? BodyLegFit.Native(true), in frame, offset, turn,
                Part.Left && !HasSupportMotion ? desiredFoot : fixedLeft, previous?.LeftLeg);
            var rightLeg = new BodyLegPose(frame.Fit?.RightLegData ?? BodyLegFit.Native(false), in frame, offset, turn,
                !Part.Left && !HasSupportMotion ? desiredFoot : fixedRight, previous?.RightLeg);
            return new BodyPose(frame.Foot, frame.Foot, frame.Foot, frame.Foot, basis, frame.Height, offset, turn,
                forward, age,
                Vector3.zero, centerOffset: ToWorld(Construction.CenterOffset) * frame.Height, worldAge: worldAge,
                contact: Part.Contact,
                leftLeg: leftLeg, rightLeg: rightLeg, left: Part.Left,
                bodyHeight: (frame.Fit?.HeightScale ?? 1f) * frame.Height);
        }

        Vector3 shoulderLocal = Quaternion.AngleAxis(turn, Vector3.forward) * ToWorld(frame.Shoulder);
        Vector3 shoulder = frame.Foot + offset + shoulderLocal * frame.Height;
        Vector3 desired = frame.Foot + frame.SupportOffset +
                          (aimForward * local.x + aimSide * local.y + Vector3.forward * local.z) * frame.Height;
        // 支撑抬得过高时，手腕只下压到可达位置。剩余高差由真实持物绕腕俯转。
        float drop = frame.SupportOffset.z > 0 && WeaponForm != null && !frame.HandConstraint.HasValue
            ? Mathf.Max(0, -frame.AimHeight - .3f * frame.Height) : 0;
        desired += (Vector3.forward * (frame.AimHeight + drop - weaponAim.y * frame.Height) -
                    aimSide * (weaponAim.x * frame.Height)) * aim;
        if (Part.Contact == BodyContactPart.Hand) desired += frame.AimOffset * aim;
        float recoil = 0f;
        if (contactAt >= 0f && impactRecoil > 0f)
        {
            float contactAge = hold.Local(contactAt);
            float duration = Mathf.Min(recoilSeconds, Mathf.Max(.0001f, keys[keys.Length - 1].At - contactAge));
            float progress = Mathf.Clamp01((age - contactAge) / duration);
            float pulse = Mathf.Sin(Mathf.PI * progress);
            recoil = impactRecoil * frame.Height * pulse * pulse;
        }

        Vector3 requested = desired - shoulder;
        float requestedMagnitude = requested.magnitude;
        float requestedLength = Mathf.Min(requestedMagnitude,
            (frame.UpperLength + frame.LowerLength) * BodyJointSolver.Extension);
        if (requestedMagnitude > 0f)
            desired = shoulder + requested / requestedMagnitude * Mathf.Max(0f, requestedLength - recoil);
        Quaternion rotation = Quaternion.LookRotation(aimForward, Vector3.forward) *
                              Quaternion.Euler(Curve(a.Rotation, b.Rotation, va.Rotation, vb.Rotation, span, t));
        if (drop > 0)
        {
            float reach = Vector3.Dot(rotation * (WeaponContactPoint + gripSlideOffset * gripSlide), aimForward) * frame.Height;
            if (reach > .1f * frame.Height)
                rotation = Quaternion.AngleAxis(-Mathf.Min(35, Mathf.Atan2(drop, reach) * Mathf.Rad2Deg) * aim, aimSide) * rotation;
        }
        if (frame.HandConstraint.HasValue) desired = frame.HandConstraint.Value.Hand(desired, rotation);
        Vector3 pole = side * frame.BendSide - Vector3.forward * .2f;
        Vector3 previousDirection = forward;
        Vector3? previousBend = null;
        float previousReach = 0, elapsed = 0;
        Quaternion changedBasis = Quaternion.identity;
        if (previous.HasValue)
        {
            BodyPose before = previous.Value;
            changedBasis = basis * Quaternion.Inverse(Quaternion.LookRotation(before.Forward, Vector3.forward));
            if (frame.Fit != null)
                changedBasis = Quaternion.AngleAxis(turn - before.Turn, Vector3.forward) * changedBasis;
            // 固定接触点时，旧腕点仍在原世界位置，不能随躯干再次转走。
            Vector3 old = frame.HandConstraint.HasValue ? before.Hand - shoulder : before.Hand - before.Shoulder;
            previousDirection = frame.HandConstraint.HasValue ? old.normalized : changedBasis * (old / old.magnitude);
            previousBend = frame.HandConstraint.HasValue ? before.Bend : changedBasis * before.Bend;
            previousReach = frame.HandConstraint.HasValue
                ? old.magnitude
                : old.magnitude * frame.Height / before.Height;
            // 外来的真实接触点仍在世界时间中运动；维持制作姿态不能冻结跟随它的关节速度。
            elapsed = Mathf.Max(0f, frame.HandConstraint.HasValue && frame.PoseConstraint.HasValue
                ? worldAge - before.WorldAge : age - before.ActionAge);
        }

        BodyJointSolver.Solve(shoulder, desired, frame.UpperLength, frame.LowerLength, pole,
            previousDirection, previousBend, previousReach,
            jointAngularRate > 0f ? jointAngularRate * elapsed * Mathf.Deg2Rad : -1f,
            handSpeed > 0f ? handSpeed * frame.Height * elapsed : -1f, out Vector3 elbow, out Vector3 hand,
            out Vector3 bend);
        BodyArmPose? otherArm = null;
        BodySupportingGrip? supportingGrip = null;
        if (UsesSupportingGrip)
        {
            Vector3 opposite = Quaternion.AngleAxis(turn, Vector3.forward) * ToWorld(new Vector3(0f, -ShoulderSide, .62f));
            Vector3 leftShoulder = frame.Foot + offset + opposite * frame.Height;
            Vector3 fittedLeft = frame.SupportFit == null ? leftShoulder : frame.Foot + offset +
                Quaternion.AngleAxis(turn, Vector3.forward) * ToWorld(frame.SupportFit.Shoulder) * frame.Height;
            Vector3 fittedRight = frame.Fit == null ? shoulder : frame.Foot + offset +
                Quaternion.AngleAxis(turn, Vector3.forward) * ToWorld(frame.Fit.Shoulder) * frame.Height;
            Vector3 gripDelta = rotation * (supportWristLocal + gripSlideOffset * gripSlide) * frame.Height;
            // 双手的可达范围和本步移动上限一起求。先夹一次右手再回推左手，会让固定姿势持续漂移。
            Vector3? oldWrist = previous.HasValue ? previousDirection * previousReach : null;
            if (ProjectGrip(in frame, desired, shoulder, fittedRight, leftShoulder, fittedLeft, gripDelta, pole,
                    oldWrist, handMoveSpeed * elapsed, out Vector3 wrist))
            {
                BodyJointSolver.Solve(shoulder, wrist, frame.UpperLength, frame.LowerLength, pole, previousDirection,
                    previousBend, previousReach, -1f, -1f, out elbow, out hand, out bend);
                if (frame.Fit != null)
                    otherArm = FitArm(frame.Fit, fittedRight, hand, pole, forward, changedBasis, frame.Height,
                        previous?.Hand, previous?.OtherArm);
                supportingGrip = SolveSupportingGrip(in frame, leftShoulder, fittedLeft, hand + gripDelta,
                    rotation, -side - Vector3.forward * .2f, changedBasis, previous?.SupportingGrip);
            }
        }
        else if (frame.Fit != null)
        {
            BodyFit fit = frame.Fit;
            Vector3 otherShoulder = frame.Foot + offset +
                                    Quaternion.AngleAxis(turn, Vector3.forward) * ToWorld(fit.Shoulder) * frame.Height;
            Vector3? oldHand = previous.HasValue ? previousDirection * previousReach / frame.Height : null;
            float maximumMove = handMoveSpeed * elapsed;
            if (oldHand.HasValue)
            {
                float nearest = Mathf.Min(oldHand.Value.magnitude,
                    Vector3.Distance(oldHand.Value, (otherShoulder - shoulder) / frame.Height));
                float angle = Mathf.Min(Mathf.PI * .5f, jointAngularRate * elapsed * Mathf.Deg2Rad);
                maximumMove = Mathf.Min(maximumMove, nearest * Mathf.Sin(angle));
            }

            if (!BodyReachProjector.TryProject((hand - shoulder) / frame.Height,
                    (otherShoulder - shoulder) / frame.Height, frame.UpperLength / frame.Height,
                    frame.LowerLength / frame.Height, fit.Upper, fit.Lower, bend, oldHand, maximumMove,
                    out Vector3 common))
                throw new InvalidDataException("身体安装点没有共同可达的腕点");
            hand = shoulder + common * frame.Height;
            BodyJointSolver.Solve(shoulder, hand, frame.UpperLength, frame.LowerLength, pole, previousDirection,
                previousBend, previousReach, -1f, -1f, out elbow, out hand, out bend);
            otherArm = FitArm(fit, otherShoulder, hand, pole, forward, changedBasis, frame.Height,
                previous?.Hand, previous?.OtherArm);
        }

        return new BodyPose(frame.Foot, shoulder, elbow, hand, rotation, frame.Height, offset, turn, forward, age,
            bend, otherArm, frame.Foot + ToWorld(Construction.LeftFoot) * frame.Height,
            frame.Foot + ToWorld(Construction.RightFoot) * frame.Height,
            ToWorld(Construction.CenterOffset) * frame.Height, worldAge, Part.Contact,
            leftLeg: supportLeft, rightLeg: supportRight, gripSlide: gripSlide, supportingGrip: supportingGrip);
    }

    /// <summary>足底不移动的站立动作，以两条腿的共同可达区域约束重心；原地动作不能凭空伸长腿。</summary>
    /// <param name="torso">请求的单位体高位移。</param><param name="support">本时刻实际足底及接地情况。</param>
    private Vector3 ConstrainStance(Vector3 torso, BodySupportPose support)
    {
        Vector3 left = support.LeftFoot, right = support.RightFoot;
        bool lp = support.LeftPlanted && (!Part.IsLeg || HasSupportMotion || !Part.Left),
            rp = support.RightPlanted && (!Part.IsLeg || HasSupportMotion || Part.Left);
        if (!lp && !rp) return torso;
        float top = lp && rp ? Mathf.Min(Top(left), Top(right)) : Top(lp ? left : right);
        if (top < MinimumHip) throw new InvalidDataException("Body/Construction/Support：双足没有共同可达的站立高度");
        float minimum = Mathf.Max(MinimumHip, lp ? left.z + MinimumHip : MinimumHip,
            rp ? right.z + MinimumHip : MinimumHip);
        float hip = Mathf.Clamp(HipHeight + torso.z, minimum, Mathf.Max(minimum, top));
        float planar = torso.x * torso.x + torso.y * torso.y, progress = 1f;
        if (lp) Limit(left);
        if (rp) Limit(right);
        torso.x *= progress;
        torso.y *= progress;
        torso.z = hip - HipHeight;
        return torso;

        // 从共同可站立的中线向请求位移推进，双足分别限制进度。
        float Top(Vector3 foot) => foot.z + Mathf.Sqrt(Mathf.Max(0f,
            LegReach * LegReach - foot.x * foot.x - foot.y * foot.y));

        void Limit(Vector3 foot)
        {
            float remaining = Mathf.Max(0f,
                LegReach * LegReach - (hip - foot.z) * (hip - foot.z) - foot.x * foot.x - foot.y * foot.y);
            float dot = -torso.x * foot.x - torso.y * foot.y;
            if (planar + 2f * dot <= remaining) return;
            float root = Mathf.Sqrt(Mathf.Max(0f, dot * dot + planar * remaining));
            // 非对称站姿允许沿支撑圆向内移动；边界上不能把这一段错误算成零。
            float allowed = dot < 0f ? (-dot + root) / planar : remaining / Mathf.Max(.00000001f, dot + root);
            progress = Mathf.Min(progress, Mathf.Clamp01(allowed));
        }
    }

    /// <summary>在创建边界按三种允许的高低瞄准测量完整手路，不在每帧重新分析关键点。</summary>
    private void MeasureJointMotion()
    {
        float angular = 0f, speed = 0f, movement = 0f, side = Part.Left ? -1f : 1f;
        foreach (float aim in new[] { -.3f, 0f, .3f })
        foreach (float distance in MatchDistance ? new[] { .1f, .4f, 2f } : new[] { -1f })
        {
            var frame = new BodyFrame(Vector3.zero, Vector3.right, 1f, new Vector3(0, side * ShoulderSide, .62f),
                UpperArm, LowerArm, side, aim, aimDistance: distance);
            BodyPose? before = null;
            for (int key = 1; key < keys.Length; key++)
            for (int part = key == 1 ? 0 : 1; part <= 8; part++)
            {
                float local = Mathf.Lerp(keys[key - 1].At, keys[key].At, part / 8f);
                float world = local + (local >= hold.At ? hold.Seconds : 0f);
                BodyPose pose = Sample(world, in frame, previous: before);
                if (before.HasValue)
                {
                    BodyPose old = before.Value;
                    float delta = pose.ActionAge - old.ActionAge;
                    if (delta > 0)
                    {
                        float near = BodyJointSolver.MinimumReach(UpperArm, LowerArm) * 1.05f;
                        if (Vector3.Distance(old.Hand, old.Shoulder) > near &&
                            Vector3.Distance(pose.Hand, pose.Shoulder) > near)
                            angular = Mathf.Max(angular,
                                Vector3.Angle(old.Hand - old.Shoulder, pose.Hand - pose.Shoulder) / delta);
                        speed = Mathf.Max(speed,
                            Mathf.Abs(Vector3.Distance(pose.Hand, pose.Shoulder) -
                                      Vector3.Distance(old.Hand, old.Shoulder)) / delta);
                        movement = Mathf.Max(movement, Vector3.Distance(pose.Hand, old.Hand) / delta);
                    }
                }

                before = pose;
            }
        }

        jointAngularRate = Mathf.Max(angular * 2f, 360f / keys[keys.Length - 1].At);
        handSpeed = Mathf.Max(speed * 2f, (UpperArm + LowerArm) * 4f / keys[keys.Length - 1].At);
        handMoveSpeed = Mathf.Max(movement * 2f, (UpperArm + LowerArm) * 4f / keys[keys.Length - 1].At);
        if (!Finite(jointAngularRate) || !Finite(handSpeed)) throw new InvalidDataException("Body/Keys：关节运动超过可表示的数值范围");
    }

    /// <summary>读取有限的三维姿态参数。</summary>
    /// <param name="values">外部坐标。</param>
    /// <param name="path">关键点的具体字段。</param>
    internal static Vector3 Vector(float[] values, string path)
    {
        if (values?.Length != 3 || values.Any(value => !Finite(value)))
            throw new InvalidDataException(path + "：需要三个有限坐标");
        var result = new Vector3(values[0], values[1], values[2]);
        if (!Finite(result.sqrMagnitude)) throw new InvalidDataException(path + "：向量超过可表示的姿态范围");
        return result;
    }

    /// <summary>拒绝会污染整份姿态的无效外部数值。</summary>
    /// <param name="value">外部数值。</param>
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>三轴转角的保守变化总量，避免复合转动抵消后低估拆步预算。</summary>
    /// <param name="value">相邻姿态差。</param>
    private const float MaxPoseTurn=7200f;

    /// <summary>起手改拍和最终编译使用同一段身体、手、头的转动量。</summary>
    private static float PoseTurn(in Key from,in Key to)=>3f*(Mathf.Abs(to.Turn-from.Turn)+
        Mathf.Abs(to.Heading-from.Heading)+SumAbs(to.Rotation-from.Rotation)+
        SumAbs(to.HeadRotation-from.HeadRotation)+SumAbs(to.PartRotation-from.PartRotation));

    /// <summary>按实际变化的时间段计算可提前的毫秒数。跨出手点的一段只压缩起手部分。</summary>
    internal int LimitAdvance(float release,int milliseconds)
    {
        if(release<=0 || milliseconds<=0)return 0;
        for(int i=1;i<keys.Length;i++)
        {
            ref readonly var from=ref keys[i-1];
            ref readonly var to=ref keys[i];
            if(from.At>=release)break;
            float flexible=Mathf.Min(to.At,release)-from.At;
            if(flexible<=0)continue;
            float minimum=PoseTurn(from,to)/MaxPoseTurn;
            if(minimum<=0)continue;
            float slack=to.At-from.At-minimum;
            // 预留浮点位移重算误差。原动作恰好满额时不能再加快。
            milliseconds=Mathf.Min(milliseconds,Mathf.FloorToInt((slack-1e-6f)*release*1000f/flexible));
            if(milliseconds<=0)return 0;
        }
        return milliseconds;
    }

    private static float SumAbs(Vector3 value) => Mathf.Abs(value.x) + Mathf.Abs(value.y) + Mathf.Abs(value.z);

    /// <summary>相邻段同向时保留连续速度，真正反向或平台处才停下，不超出关键点包络。</summary>
    private Key[] BuildTangents()
    {
        var result = new Key[keys.Length];
        for (int i = 1; i < keys.Length - 1; i++)
        {
            float before = keys[i].At - keys[i - 1].At, after = keys[i + 1].At - keys[i].At;
            result[i].HeadRotation = Slope(keys[i - 1].HeadRotation, keys[i].HeadRotation, keys[i + 1].HeadRotation,
                before, after);
            result[i].Foot = Slope(keys[i - 1].Foot, keys[i].Foot, keys[i + 1].Foot, before, after);
            result[i].Hand = Slope(keys[i - 1].Hand, keys[i].Hand, keys[i + 1].Hand, before, after);
            result[i].Torso = Slope(keys[i - 1].Torso, keys[i].Torso, keys[i + 1].Torso, before, after);
            result[i].Rotation = Slope(keys[i - 1].Rotation, keys[i].Rotation, keys[i + 1].Rotation, before, after);
            result[i].PartRotation = Slope(keys[i - 1].PartRotation, keys[i].PartRotation, keys[i + 1].PartRotation, before, after);
            result[i].Turn = Slope(keys[i - 1].Turn, keys[i].Turn, keys[i + 1].Turn, before, after);
            result[i].Heading = Slope(keys[i - 1].Heading, keys[i].Heading, keys[i + 1].Heading, before, after);
            result[i].GripSlide = Slope(keys[i - 1].GripSlide, keys[i].GripSlide, keys[i + 1].GripSlide, before, after);
        }

        return result;
    }

    /// <summary>按不等距姿态时刻计算不会越过两端的连续速度。</summary>
    /// <param name="a">前一点。</param><param name="b">本点。</param><param name="c">后一点。</param>
    /// <param name="before">前段秒数。</param><param name="after">后段秒数。</param>
    private static float Slope(float a, float b, float c, float before, float after)
    {
        float left = (b - a) / before, right = (c - b) / after;
        if (left == 0 || right == 0 || Mathf.Sign(left) != Mathf.Sign(right)) return 0f;
        float w1 = 2f * after + before, w2 = after + 2f * before;
        return (w1 + w2) / (w1 / left + w2 / right);
    }

    /// <summary>各轴使用相同时间和相同的单调切线规则。</summary>
    /// <param name="a">前一点。</param><param name="b">本点。</param><param name="c">后一点。</param>
    /// <param name="before">前段秒数。</param><param name="after">后段秒数。</param>
    private static Vector3 Slope(Vector3 a, Vector3 b, Vector3 c, float before, float after) => new(
        Slope(a.x, b.x, c.x, before, after), Slope(a.y, b.y, c.y, before, after),
        Slope(a.z, b.z, c.z, before, after));

    /// <summary>三次姿态曲线，两端的速度分别由相邻完整段共同决定。</summary>
    /// <param name="a">起点。</param><param name="b">终点。</param><param name="va">起点速度。</param>
    /// <param name="vb">终点速度。</param><param name="span">本段秒数。</param><param name="t">本段进度。</param>
    private static float Curve(float a, float b, float va, float vb, float span, float t)
    {
        float square = t * t, cube = square * t;
        return (2 * cube - 3 * square + 1) * a + (cube - 2 * square + t) * span * va +
               (-2 * cube + 3 * square) * b + (cube - square) * span * vb;
    }

    /// <summary>位置与转角均按同一段进度取样。</summary>
    /// <param name="a">起点。</param><param name="b">终点。</param><param name="va">起点速度。</param>
    /// <param name="vb">终点速度。</param><param name="span">本段秒数。</param><param name="t">本段进度。</param>
    private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 va, Vector3 vb, float span, float t) => new(
        Curve(a.x, b.x, va.x, vb.x, span, t), Curve(a.y, b.y, va.y, vb.y, span, t),
        Curve(a.z, b.z, va.z, vb.z, span, t));

    /// <summary>已经复制并解析的单个姿态。</summary>
    internal struct Key
    {
        /// <summary>世界时间。</summary>
        internal float At;

        /// <summary>末端路径及躯干偏移。</summary>
        internal Vector3 Hand, Torso, Foot, HeadRotation;

        /// <summary>转体角度。</summary>
        internal float Turn;

        /// <summary>完整身体的转向，不与躯干扭转混用。</summary>
        internal float Heading;

        /// <summary>实际器官根部的连续转角。</summary>
        internal Vector3 PartRotation;

        /// <summary>手部朝向。</summary>
        internal Vector3 Rotation;

        /// <summary>沿实际杆身的位置比例。</summary>
        internal float GripSlide;
    }
}
