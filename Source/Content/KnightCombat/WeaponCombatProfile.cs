using System;
using Cultiway.Content.Visuals.PixelFx;
using System.Collections.Generic;
using Cultiway.Core.Visuals.ActorActions;

namespace Cultiway.Content.KnightCombat;

/// <summary>装备组决定可以学用的战技，打法决定如何观察、接步和表现。同一打法可供多个装备组使用。</summary>
internal sealed class WeaponCombatProfile(string art, float reach, params ActorActionId[] attacks)
{
    /// <summary>复用已有刃光和触点画稿。</summary>
    internal readonly string Art = art;
    internal InkPattern Echo { get; set; }
    /// <summary>近身观察距离，具体招式仍按自身范围判定。</summary>
    internal readonly float Reach = reach;
    /// <summary>常用交手距离。远距离突进的最大射程不参与日常站位。</summary>
    internal float FightingRange { get; set; } = 1.65f;
    /// <summary>以敌方来势决定侧移。</summary>
    internal bool Intercept { get; set; }
    /// <summary>根据敌人密度选择空侧。</summary>
    internal bool Flank { get; set; }
    /// <summary>远程需要从真正发射点判断弹道。</summary>
    internal bool Projectile { get; set; }
    /// <summary>长柄待机时保留倾角。</summary>
    internal bool LongGrip { get; set; }
    /// <summary>重击倾向利用对手失衡的空隙。</summary>
    internal bool Impact { get; set; }
    /// <summary>同类短动作的选择跟随人物自己的攻击顺序。</summary>
    private readonly ActorActionId[] strikes = attacks;
    private static readonly Dictionary<string, WeaponCombatProfile> groups = new(StringComparer.Ordinal);
    private static readonly WeaponCombatProfile empty = new(null, 2f, ActorActionId.Unarmed,
        ActorActionId.StraightPunch, ActorActionId.PalmPush);
    private static readonly WeaponCombatProfile standard = new("sword", 5f, ActorActionId.Slash, ActorActionId.SwordBackhand);

    static WeaponCombatProfile()
    {
        Register("spear", new("spear", 9.5f, ActorActionId.Thrust, ActorActionId.SpearCloseSweep,
            ActorActionId.LongSpearThrust) { Echo=KnightInk.Pike, LongGrip = true, FightingRange = 2.25f });
        Register("staff", new("spear", 6f, ActorActionId.Thrust, ActorActionId.Heavy) { LongGrip = true });
        Register("sword", new("sword", 5f, ActorActionId.Slash, ActorActionId.SwordBackhand,
            ActorActionId.SwordPress) { Echo=KnightInk.Sword, Flank = true });
        Register("shield", new("shield", 6.75f, ActorActionId.ShieldDrive, ActorActionId.ShieldParry,
            ActorActionId.ShieldSweep) { Echo=KnightInk.Shield, Intercept = true });
        Register("axe", new("axe", 5f, ActorActionId.Heavy, ActorActionId.AxeBackCut, ActorActionId.AxeCleave) { Echo=KnightInk.Axe });
        Register("hammer", new("hammer", 5f, ActorActionId.HammerShove, ActorActionId.Heavy,
            ActorActionId.HammerSweep) { Echo=KnightInk.Hammer, Impact = true });
        Register("bow", new("bow", 13.5f, ActorActionId.Shoot, ActorActionId.BowQuick) { Echo=KnightInk.Bow, Projectile = true, FightingRange = 7f });
    }

    /// <summary>扩展装备使用新组名登记，可直接沿用某个已有打法。</summary>
    internal static void Register(string group, WeaponCombatProfile profile)
    {
        if (string.IsNullOrWhiteSpace(group) || profile?.strikes is not { Length: > 0 } || profile.Reach <= 0)
            throw new ArgumentException("武器需要组名、观察距离和基础动作");
        groups.Add(group, profile);
    }

    /// <summary>未定义打法的装备仍可使用战技目录里为它登记的招式。</summary>
    internal static WeaponCombatProfile For(string group) => string.IsNullOrEmpty(group) ? empty :
        groups.TryGetValue(group, out var profile) ? profile : standard;

    /// <summary>近身动作不改变伤害、冷却或脚点。</summary>
    internal ActorActionId Attack(bool reverse, int beat) => reverse && !Projectile ? ActorActionId.Shoot :
        strikes[beat % strikes.Length];
}
