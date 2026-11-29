using System;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>基础术为词条开放的作用、结果以及特效变化。</summary>
internal sealed class BasicSpellPattern(string color)
{
    /// <summary>整阵前兆的颜色。</summary>
    internal readonly string Color = color;

    /// <summary>实际范围与作用量、整阵去重、视觉放大及连续增长。</summary>
    internal bool Scale, Power, Once, Jump, VisualScale, VisualGrowth;

    /// <summary>自身术按拍次单独起手，能由实际结果支付的招式自行处理扣费。</summary>
    internal bool RepeatSelf, PayOnEffect;

    /// <summary>实际收势才开下一位，或限制同一格只可建立一份作用。</summary>
    internal bool Sequential, DistinctTiles, TileCentre;

    /// <summary>可让带有搜索词条的阵位瞄向敌人脚点，仍按原术核对瞄准。</summary>
    internal bool AimAtEnemies;
    internal Func<Actor, bool> CanSelectActor;

    /// <summary>同时能承载的阵位上限。独立传承的基础术可使用自己的领悟条件。</summary>
    internal int MaxParts = 16;
    internal Func<ActorExtend, bool> CanLearn;

    /// <summary>可预知的出手与作用时点，以及落地接续和其它已确认的结果。</summary>
    internal float? Release, Effect;
    internal bool GroundContact;
    internal SpellResultKind[] Results = [];

    /// <summary>矩形作用的半长与半宽，单位为地块。</summary>
    internal float HalfLength, HalfWidth;

    /// <summary>有特殊形状时按朝向检查，有位移时从给定脚点检查一整段。</summary>
    internal Func<Actor, ActiveAbilityTarget, Vector2, bool> CanPlace;
    internal Func<Actor, Vector2, ActiveAbilityTarget, bool> CanTraverse;
    internal Func<Actor, Vector2, ActiveAbilityTarget, int, bool> CanTraversePart;

    /// <summary>能递给其他人物的自身效果提供独立射程和专有准入。</summary>
    internal float TransferReach;
    internal Func<Actor, Actor, ActiveAbilityTarget, bool> CanTransfer;

    /// <summary>需要阵位资料时自定义创建方式，否则沿用基础术的原入口。</summary>
    internal Func<PixelWorldCastInput, ActiveAbilityTarget, SpellPatternPart, SpellAppearance,
        SpellPatternTargets, PixelWorldCast> Create;
}
