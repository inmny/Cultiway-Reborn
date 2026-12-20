using Cultiway.Content.Combat;

namespace Cultiway.Core.Combat;

/// <summary>人物携带的护持。绝对时点只在当前世界解释，换层时换算一次。</summary>
internal sealed class PersonalProtection
{
    /// <summary>同类护持共用一份有效容量。</summary>
    public sealed class Charge
    {
        /// <summary>实际剩余防御。</summary>
        public float Remaining;
        /// <summary>按所在空间计时的实际失效时间，独立于破裂余势。</summary>
        public double Until;
        /// <summary>同一击按正式受击顺序抵扣一次。</summary>
        internal float Absorb(ActorExtend owner, double now, ref float damage) => now < Until
            ? CombatDamageEffects.AbsorbDamage(ref damage, ref Remaining, owner) : 0f;
    }

    /// <summary>沿用护身罡和陶盾的正式先后顺序。</summary>
    public Charge Spirit, Clay;

    /// <summary>生效中的护持随人物换层，旧画面停止时不再持有它。</summary>
    internal void Shift(double delta)
    {
        if (Spirit != null) Spirit.Until += delta;
        if (Clay != null) Clay.Until += delta;
    }

    /// <summary>只为仍受保护的人物写档。</summary>
    internal static PersonalProtection Capture(ActorExtend owner)
    {
        var protection = owner.Protection;
        if (protection == null) return null;
        var now = ModClass.I.SubWorldManager.TimeOf(owner.Base);
        return protection.Available(now) != null ? protection : null;
    }

    /// <summary>不能由陶盾吸收反伤，沿用原技能的限制。</summary>
    internal Charge Available(double now)
    {
        if (Spirit is { Remaining: > 0 } && now < Spirit.Until) return Spirit;
        if (Clay is { Remaining: > 0 } && now < Clay.Until) return Clay;
        return null;
    }
}
