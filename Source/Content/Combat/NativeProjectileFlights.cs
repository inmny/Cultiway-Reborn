using System.Collections.Generic;
using Cultiway.Content.WeaponControl;

namespace Cultiway.Content.Combat;

/// <summary>由原版弹丸的实际出生和结束维护御器代理飞行，供发射容量检查使用。</summary>
internal static class NativeProjectileFlights
{
    private static readonly HashSet<Projectile> Active = new();

    /// <summary>原版每次启动都会重新确认。反弹复用同一对象，普通弹丸复用时立即解除旧登记。</summary>
    internal static void Started(Projectile projectile)
    {
        if (WeaponControlProjectileProxyLibrary.IsProxy(projectile.asset?.id)) Active.Add(projectile);
        else if (Active.Count != 0) Active.Remove(projectile);
    }

    /// <summary>保留还在原版飞行的实例。着地后留在地图上的箭也已经退出飞行。</summary>
    internal static int Prune()
    {
        Active.RemoveWhere(projectile => !IsFlyingProxy(projectile));
        return Active.Count;
    }

    internal static void Clear() => Active.Clear();

    private static bool IsFlyingProxy(Projectile projectile) => projectile != null && projectile.isAlive() &&
        !projectile.isFinished() && WeaponControlProjectileProxyLibrary.IsProxy(projectile.asset?.id);
}
