using UnityEngine;

namespace Cultiway.UI;

/// <summary>控件持有自己的数据和交互。换肤只重新绑定展示，关闭窗口时随宿主停止。</summary>
internal abstract class UiControlPart : MonoBehaviour
{
    protected UiPresentation Appearance { get; private set; }

    internal void Refresh()
    {
        var scope = GetComponentInParent<UiInkVolume>(true);
        Appearance = scope == null ? UiPresentations.Mountain : scope.Current;
        Render();
    }

    protected abstract void Render();
}
