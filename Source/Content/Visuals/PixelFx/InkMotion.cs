using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>同一具身体上传递的力。只保存本场近景的数值，离镜即丢弃。</summary>
internal struct InkMotion
{
    /// <summary>蓄势、发力、对敌、受力与破境。</summary>
    internal float Gather, Drive, Ready, Recoil, Rise;
    /// <summary>当前向前探出的方向和稍迟跟上的末端，均已计入力度。</summary>
    internal Vector2 Reach, Follow;
    /// <summary>行进时根部先动，长袖与飞羽稍后跟上。</summary>
    internal Vector2 Train;
    /// <summary>持物主形共用身体运动。横轴指向身边的主形，纵轴是让开的程度。</summary>
    internal Vector2 Clearance;
    internal bool Carries;

    /// <summary>本拍沿动作方向收拢或送出。动作撤销后沿原方向卸力。</summary>
    internal void Advance(float dt, Vector2 wake, Vector2 direction, float gather, float drive, bool ready, float recoil)
    {
        float arm = 1 - Exp(-dt * 19);
        float tip = 1 - Exp(-dt * 8);
        Gather = Lerp(Gather, gather, arm);
        Drive = Lerp(Drive, drive, arm);
        Ready = Lerp(Ready, ready ? 1 : 0, tip);
        Recoil = Lerp(Recoil, recoil, arm);
        Reach = Vector2.Lerp(Reach, direction * (drive - .42f * gather), arm);
        Follow = Vector2.Lerp(Follow, Reach, tip);
        Train = Vector2.Lerp(Train, wake, tip);
    }
}
