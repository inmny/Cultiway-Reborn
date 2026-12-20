using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>演武和实战分别提供自己的阵主、可见敌人和调遣回执。</summary>
internal interface ISpellFormationWorld
{
    /// <summary>从仍能驾驭的载体取回阵中心。</summary>
    bool Home(SpellInstance part, out Vector3 centre);
    /// <summary>只在真正归位后重新分敌。</summary>
    bool Redeploy(SpellInstance part, int round, out CastAim target);
}

/// <summary>可回收的飞行段。法体本身始终持有碰撞、穿行、付款和剩余威力。</summary>
internal sealed partial class SpellSortie
{
    /// <summary>折回与跟随施术者换阵的总秒数。</summary>
    internal const float ReformSeconds = .65f;
    /// <summary>当场世界与已编译的队形。</summary>
    private readonly ISpellFormationWorld world;
    private readonly SpellSwarm swarm;
    /// <summary>每轮前进时间和本轮起点。</summary>
    private readonly float flight;
    private float start;
    /// <summary>已完成的回阵次数。</summary>
    private int round;
    /// <summary>折返前的终点和动态阵心。</summary>
    private Vector3 turn, home;
    /// <summary>施术者出手时的阵心，整批在此与目标之间会合。</summary>
    private Vector3 anchor;
    /// <summary>只保留最近一段实际经过的位置。按距离采样，慢速时也不会堆叠。</summary>
    private readonly Vector3[] history = new Vector3[18];
    /// <summary>最近一次确实移动到的采样位置。</summary>
    private int head;
    /// <summary>可供画面读取的历史样本数。</summary>
    internal int Samples { get; private set; }

    /// <summary>从本份真正脱手开始计时。</summary>
    internal SpellSortie(SpellInstance part, ISpellFormationWorld world)
    {
        this.world = world;
        swarm = part.Recipe.Swarm;
        flight = (part.Duration - ReformSeconds * swarm.Returns) / (swarm.Returns + 1);
        home = anchor = part.OpeningAnchor;
        Record(part.Frame.Position);
    }

    /// <summary>该次追击无合格目标或失去驾驭权时，消散且不触发假落地。</summary>
    internal bool Advance(SpellInstance part, float age)
    {
        if (round == swarm.Returns || age < start + flight) return true;
        if (!world.Home(part, out home)) return false;
        if (part.Frame.Age < start + flight) turn = Outbound(part, 1f);
        if (age < start + flight + ReformSeconds) return true;
        if (!world.Redeploy(part, ++round, out var aim)) return false;
        start += flight + ReformSeconds;
        anchor = home;
        part.Reassign(aim);
        return true;
    }

    /// <summary>运动和扫掠读取同一条路径。回收途中仍能被拦截。</summary>
    internal Vector3 At(SpellInstance part, float age)
    {
        float elapsed = age - start;
        if (elapsed <= flight || round == swarm.Returns) return Outbound(part, Mathf.Clamp01(elapsed / flight));
        float t = Mathf.Clamp01((elapsed - flight) / ReformSeconds);
        var step = part.Step;
        var offset = swarm.Offset(step.FormationIndex, age + part.Step.Start, step.CastForward);
        Vector3 station = home + offset;
        float side = (step.FormationIndex & 1) == 0 ? 1f : -1f;
        return SpellFlight.At(SpellFlightRoute.Flank, turn, station, default, -step.Forward,
            Mathf.SmoothStep(0f, 1f, t), 1f, side);
    }

    /// <summary>并锋在阵心前收束，合围先分赴对面外圈，游龙沿同一条波形按原节拍跟进。</summary>
    private Vector3 Outbound(SpellInstance part, float t)
    {
        var step = part.Step;
        int index = step.FormationIndex;
        float side = (index & 1) == 0 ? 1f : -1f;
        Vector3 path = swarm.Path.Length > 0 ? swarm.Travel(step, t, 1f, side) : Vector3.Lerp(step.Origin, step.Aim, t);
        if (swarm.Bond == SwarmBond.Independent) return path;
        Vector3 axis = (step.Aim - anchor).normalized;
        Vector3 cross = new Vector3(-axis.y, axis.x).normalized;
        float radius = swarm.Extent * .25f;
        float phase = (index + .5f) * (2f * Mathf.PI / part.Recipe.Count);
        Vector3 ring = new(Mathf.Cos(phase), Mathf.Sin(phase));
        float raw = t;
        if (swarm.Bond == SwarmBond.Train)
        {
            // 同拍成员也沿弯道依次经过，首尾保持一段距离，两端平滑接回真实出手点和瞄点。
            float rank = (index % swarm.Wave) / (float)Mathf.Max(1, swarm.Wave - 1);
            t -= rank * .23f * Mathf.Sin(Mathf.PI * t);
        }
        Vector3 centre = Vector3.Lerp(anchor, step.Aim, t);
        if (swarm.Path.Length > 0)
        {
            // 统一合流的位置仍继承该轮的俯冲、侧绕高度与弯曲方向。
            Vector3 deviation = path - Vector3.Lerp(step.Origin, step.Aim, raw);
            centre += deviation * (swarm.Bond == SwarmBond.Train ? .5f : .22f);
        }
        float wave = Mathf.Sin(t * Mathf.PI);
        switch (swarm.Bond)
        {
            case SwarmBond.Wheel:
                // 进入目标周边后沿环切过，再收向瞄点。每个阵位沿同一实际路径参与扫掠。
                float angle = phase + t * Mathf.PI * 2f;
                float reach = Mathf.Min(radius, Vector2.Distance(step.Origin, step.Aim) * .65f);
                var arc = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach;
                float close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, 1f, t));
                var turn = step.Aim + (arc + Vector3.forward * .48f) * (1f - close);
                return Vector3.Lerp(path, turn, Mathf.SmoothStep(0f, 1f, t / .36f));
            case SwarmBond.Enclose:
                return path + (ring * radius + Vector3.forward * .65f) * wave + axis * (wave * t * radius);
            case SwarmBond.Train:
                centre += (cross * (Mathf.Sin(t * Mathf.PI * 2f) * radius * .68f) + Vector3.forward * 1.18f) * wave;
                break;
            default:
                centre += (ring * .12f + Vector3.forward * 1.65f) * wave;
                break;
        }
        float merge = Mathf.SmoothStep(0f, 1f, t / .42f);
        if (swarm.Bond == SwarmBond.Converge && t > .68f)
            centre += ring * (Mathf.Sin((t - .68f) * Mathf.PI / .32f) * radius * .45f);
        return Vector3.Lerp(path, centre, merge);
    }

    /// <summary>取得刚经过的第几处轨迹。</summary>
    internal Vector3 Past(int index) => history[(head + history.Length - index) % history.Length];

    /// <summary>推进后记下实际位置，落空和受阻绝不向前补画。</summary>
    internal void Record(Vector3 point)
    {
        if (Samples > 0 && (point - Past(0)).sqrMagnitude < .0324f) return;
        head = (head + 1) % history.Length;
        history[head] = point;
        Samples = Mathf.Min(Samples + 1, history.Length);
    }
}
