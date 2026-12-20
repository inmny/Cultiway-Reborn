using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using strings;
using UnityEngine;

namespace Cultiway.Core.ActorAI;

/// <summary>主图和洞天共用的飞行动作。只读原有图集，由当地时钟驱动出手。</summary>
internal sealed class AerialAction
{
    /// <summary>原版预制体选择的帧表。</summary>
    public bool Undead;
    /// <summary>使用预制体自带的垂直光束，动画引用在恢复后重新取得。</summary>
    public bool Vertical;
    private SpriteAnimation hull, beam;
    /// <summary>离地载体坠毁时借用原有地形作用定义，落点由当次下落决定。</summary>
    internal TerraformOptions LandingEffect => Vertical ? AssetManager.terraform.get("ufo_explosion") : null;
    internal bool Projecting => Vertical && State == DragonState.LandAttack;
    /// <summary>从可用的运动及投送方式组装行为。</summary>
    internal CreatureAbility Abilities => CreatureAbility.Fly | (Vertical ? CreatureAbility.Project :
        CreatureAbility.Dive | (Undead ? CreatureAbility.None : CreatureAbility.Rest));
    /// <summary>飞行期间的目标记忆随所在空间失效。</summary>
    internal readonly CreatureMemory Memory = new();
    /// <summary>最近一次准备时锁定的方向。</summary>
    public bool Right;
    /// <summary>下次探测的当地时刻。</summary>
    internal double Reconsider;
    /// <summary>同一动作可以被两种宿主推进，时间来自宿主。</summary>
    internal double LastTick;
    /// <summary>受击和玩家点击可打断休息。</summary>
    internal bool Wake;
    private bool ordered;

    /// <summary>玩家点击只提交一次投送意图，实际攻击仍在光束跨过出手帧时发生。</summary>
    internal bool OrderProjection()
    {
        if (!Vertical || Projecting || ordered) return false;
        ordered = true;
        return true;
    }
    /// <summary>上一次发出的是哪一种作用。</summary>
    internal bool Diving => State == DragonState.Slide;
    /// <summary>覆盖的粗查半径，最终筛选用实际掩模。</summary>
    internal int Reach => Vertical ? 4 : Diving ? 41 : 9;
    /// <summary>身体的真实攻击材质。</summary>
    internal string Material => Vertical ? SpellV4Decorations.Lightning : Undead ? SpellV4Decorations.Poison : SpellV4Decorations.Fire;
    /// <summary>元素与地表材质来自同一攻击。</summary>
    internal ElementComposition Element => Vertical ? ElementComposition.Static.Lightning : Undead ? ElementComposition.Static.Wood : ElementComposition.Static.Fire;
    /// <summary>按当前能力取攻击力。</summary>
    internal float Force(Actor actor) => Mathf.Max(1, actor.stats[S.damage]);
    /// <summary>只在当地能量允许时发射。</summary>
    internal bool Attacking => State is DragonState.Slide or DragonState.LandAttack;
    /// <summary>获取纯数值决策输入。</summary>
    internal CreatureNeeds Observe(long id, float health, Vector2 foot, Vector2? enemy, bool land, bool searching) =>
        new(id, Memory.Turn, Abilities, health, Rest / 30f, enemy - foot, land, false, searching);

    /// <summary>根据目标方向给出追击、回头或撤离的实际位置。</summary>
    internal Vector2? Destination(long id, Vector2 foot)
    {
        if (!CanTurn) return null;
        switch (Memory.Intent)
        {
            case CreatureIntent.Approach:
            case CreatureIntent.Investigate: return Memory.Point;
            case CreatureIntent.Withdraw: return foot + (foot - Memory.Point).normalized * 9f;
            case CreatureIntent.Roam:
                float angle = (float)((id % 113 + Memory.Turn) * 2.39996);
                return foot + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 8;
            default: return null;
        }
    }
    internal Sprite BeamFrame => Projecting ? Sample(beam) : null;
    internal Sprite Sample(SpriteAnimation animation)
    {
        if (animation?.frames is not { Length: > 0 } frames) return null;
        return frames[(int)(Age / Mathf.Max(.001f, animation.timeBetweenFrames)) % frames.Length];
    }

    internal void Bind(Actor actor)
    {
        if (!Vertical) return;
        hull = actor.getSpriteAnimation();
        beam = actor.getActorComponent<UFO>()?.beamAnim;
        Height = actor.asset.default_height;
    }
    /// <summary>每个阶段只跨过一次出手帧。</summary>
    public DragonState State;
    public float Age, Rest, Height;
    public int Attacks;
    /// <summary>离地身体退场时沿本地高度下落，不能再启动攻击或复用原图死亡动画。</summary>
    public bool Falling;
    private float descent;

    internal bool Descend(float delta)
    {
        if (!Falling)
        {
            Falling = true;
            Begin(DragonState.Landing);
        }
        Age += delta;
        descent += 14f * delta;
        Height = Mathf.Max(0, Height - descent * delta);
        if (Height > 0) return false;
        if (Vertical) return true;
        if (State != DragonState.Death) Begin(DragonState.Death);
        return Age >= Clip.frames.Length * Mathf.Max(.001f, Clip.speed);
    }
    private DragonAssetContainer Clip => (Undead ? PrefabLibrary.instance.zombieDragonAsset :
        PrefabLibrary.instance.dragonAsset).getAsset(State);
    internal bool CanTurn => State == DragonState.Fly;
    internal bool Airborne => Vertical || State is DragonState.Fly or DragonState.Slide or DragonState.Up or DragonState.Landing;
    internal Sprite Frame
    {
        get
        {
            if (Vertical) return Sample(hull);
            var clip = Clip;
            return clip.frames[FrameIndex(clip.speed, clip.frames.Length)];
        }
    }

    /// <summary>主图和本地精灵共用动作时钟。一次性动作结束时保留末帧。</summary>
    internal int FrameIndex(float interval, int length)
    {
        int index = (int)(Age / Mathf.Max(.001f, interval));
        return State is DragonState.Fly or DragonState.SleepLoop ? index % length : Mathf.Min(index, length - 1);
    }

    /// <summary>按原版组件识别，其他飞行者保持自己的运动规则。</summary>
    internal static AerialAction Create(Actor actor)
    {
        if (actor.getActorComponent<UFO>() != null) return new AerialAction { Vertical = true, State = DragonState.Fly };
        return actor.getActorComponent<Dragon>() == null ? null :
            new AerialAction { Undead = actor.hasTrait("zombie"), Right = !actor.flip, State = DragonState.Fly, Height = 1.8f };
    }

    internal AerialAction Copy() => new()
    {
        Vertical = Vertical, Undead = Undead, Age = Age, Rest = Rest, Falling = Falling,
        State = State, Height = Height, Attacks = Attacks, Right = Right
    };

    /// <summary>原版掠袭以贴图朝向决定偏移，落地攻击沿屏幕下方展开。</summary>
    internal bool Covers(Vector2Int offset, bool right) => Vertical
        ? offset.x < 4 && offset.y < 4 && offset.sqrMagnitude <= 16
        : State == DragonState.Slide
        ? offset.y is >= -1 and <= 2 && (right ? offset.x is >= 5 and <= 39 : offset.x is >= -40 and <= -6)
        : offset.y <= 1 && offset.sqrMagnitude <= 81;

    /// <summary>人物与覆土共用相同的落区。</summary>
    internal IEnumerable<Vector2Int> Coverage(bool right)
    {
        int min = State == DragonState.Slide ? right ? 5 : -40 : -9;
        int max = State == DragonState.Slide ? min + 34 : 9;
        for (int y = State == DragonState.Slide ? -1 : -9; y <= (Vertical ? 3 : 2); y++)
        for (int x = min; x <= max; x++)
        {
            var delta = new Vector2Int(x, y);
            if (Covers(delta, right)) yield return delta;
        }
    }

    /// <summary>按本地时钟切换动作。跨帧时用前后区间判断，避免倍速漏掉掠袭。</summary>
    internal bool Advance(float delta, bool canLand)
    {
        if (Vertical)
        {
            float old = Age;
            Age += delta;
            if (beam?.frames is not { Length: > 4 } frames) return false;
            if (!Projecting)
            {
                if (ordered || Memory.Intent == CreatureIntent.Strike && Age >= .6f)
                {
                    ordered = false;
                    Begin(DragonState.LandAttack);
                }
                return false;
            }
            float beat = Mathf.Max(.001f, beam.timeBetweenFrames);
            bool emits = old < beat * 4 && Age >= beat * 4;
            if (emits) { Attacks++; return true; }
            if (Age >= frames.Length * beat) Begin(DragonState.Fly);
            return emits;
        }
        var clip = Clip;
        float interval = Mathf.Max(.001f, clip.speed);
        float duration = interval * clip.frames.Length;
        float before = Age;
        Age += delta;
        Rest += delta;
        float t = Mathf.Clamp01(Age / duration);
        Height = 1.8f * (State == DragonState.Landing ? 1 - t : State == DragonState.Up ? t : Airborne ? 1 : 0);
        if (State is DragonState.Slide or DragonState.LandAttack)
        {
            float strike = (State == DragonState.Slide ? 7 : 5) * interval;
            if (before < strike && Age >= strike)
            {
                Attacks++;
                return true;
            }
        }
        if (State == DragonState.Fly)
        {
            if (Age < .35f) return false;
            if (Memory.Intent == CreatureIntent.Dive) Begin(DragonState.Slide);
            else if (canLand && Memory.Intent is CreatureIntent.Strike or CreatureIntent.Rest) Begin(DragonState.Landing);
        }
        else if (State == DragonState.SleepLoop)
        {
            if (Wake || Memory.Target != 0 || Age >= 20 || !canLand) Begin(DragonState.SleepUp);
        }
        else if (Age >= duration)
        {
            switch (State)
            {
                case DragonState.Landing:
                    Begin(!canLand ? DragonState.Up : Memory.Intent == CreatureIntent.Rest
                        ? DragonState.SleepStart : Memory.Target != 0 ? DragonState.LandAttack : DragonState.Up);
                    break;
                case DragonState.SleepStart: Begin(DragonState.SleepLoop); break;
                case DragonState.SleepUp: Wake = false; Rest = 0; Begin(DragonState.Up); break;
                case DragonState.LandAttack: Begin(DragonState.Up); break;
                default: Begin(DragonState.Fly); break;
            }
        }
        return false;
    }

    private void Begin(DragonState state)
    {
        if (state == DragonState.SleepStart) Wake = false;
        State = state;
        Age = 0;
    }
}
