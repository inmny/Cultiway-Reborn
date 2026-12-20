using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.SubWorlds.Runtime;

/// <summary>原版龙类任务的空间适配。只保存动作进度，图集和地格来自当前游戏。</summary>
internal sealed class NativeFlight
{
    /// <summary>原版预制体选择的帧表。</summary>
    public bool Undead;
    /// <summary>使用预制体自带的垂直光束，动画引用在恢复后重新取得。</summary>
    public bool Vertical;
    private SpriteAnimation hull, beam;
    internal bool Projecting => Vertical && State == DragonState.LandAttack;
    internal float PursuitDistance => Vertical ? 2.5f : 8f;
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
            return clip.frames[(int)(Age / Mathf.Max(.001f, clip.speed)) % clip.frames.Length];
        }
    }

    /// <summary>按原版组件识别，其他飞行者保持自己的运动规则。</summary>
    internal static NativeFlight Create(Actor actor)
    {
        if (actor.getActorComponent<UFO>() != null) return new NativeFlight { Vertical = true };
        return actor.getActorComponent<Dragon>() == null ? null :
            new NativeFlight { Undead = actor.hasTrait("zombie"), State = DragonState.Fly, Height = 1.8f };
    }

    internal NativeFlight Copy() => new()
    {
        Vertical = Vertical, Undead = Undead, Age = Age, Rest = Rest,
        State = State, Height = Height, Attacks = Attacks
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
    internal bool Advance(float delta, Vector3 foot, SubWorldCombat.Fighter target, SubWorldCombat.Fighter self,
        bool canLand, bool right)
    {
        if (Vertical)
        {
            float old = Age;
            Age += delta;
            if (beam?.frames is not { Length: > 4 } frames) return false;
            if (!Projecting)
            {
                if (target != null && Age >= .6f && Vector2.Distance(foot, target.Foot) <= PursuitDistance)
                    Begin(DragonState.LandAttack);
                return false;
            }
            float beat = Mathf.Max(.001f, beam.timeBetweenFrames);
            bool emits = old < beat * 4 && Age >= beat * 4;
            if (emits) Attacks++;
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
            if (target != null && Age > .35f)
            {
                Vector2 gap = target.Foot - foot;
                if (Mathf.Abs(gap.y) <= 1f && Mathf.Abs(gap.x) >= 6 && Mathf.Abs(gap.x) <= 38)
                    Begin(DragonState.Slide);
                else if (canLand && gap.sqrMagnitude <= 64) Begin(DragonState.Landing);
            }
            else if (target == null && Rest >= 30 && canLand) Begin(DragonState.Landing);
        }
        else if (State == DragonState.SleepLoop)
        {
            if (target != null || Age >= 20 || self != null && self.LastHit >= 0 && self.Alive && self.Health < self.Maximum)
                Begin(DragonState.SleepUp);
        }
        else if (Age >= duration)
        {
            switch (State)
            {
                case DragonState.Landing:
                    Begin(!canLand ? DragonState.Up : target == null ? DragonState.SleepStart : DragonState.LandAttack);
                    break;
                case DragonState.SleepStart: Begin(DragonState.SleepLoop); break;
                case DragonState.SleepUp: Rest = 0; Begin(DragonState.Up); break;
                case DragonState.LandAttack: Begin(DragonState.Up); break;
                default: Begin(DragonState.Fly); break;
            }
        }
        return false;
    }

    private void Begin(DragonState state)
    {
        State = state;
        Age = 0;
    }
}
