using Cultiway.Abstract;
using UnityEngine;

namespace Cultiway.UI.SubWorlds.Render;

/// <summary>建筑和生物共用的单帧精灵。克隆后从本对象重新取得渲染器。</summary>
internal sealed class SubWorldSpriteView : MonoBehaviour
{
    /// <summary>当前实例的精灵渲染器。</summary>
    private SpriteRenderer cachedRenderer;

    /// <summary>第一次使用后缓存。</summary>
    internal SpriteRenderer Renderer => cachedRenderer ??= GetComponent<SpriteRenderer>();

    /// <summary>绑定模板上已创建的精灵。</summary>
    internal void Bind(SpriteRenderer value) => cachedRenderer = value;

    /// <summary>沿用原版阴影的图层和材质，池的显示与回收由所属视图控制。</summary>
    internal static MonoObjPool<SubWorldSpriteView> CreateShadowPool(Transform parent)
    {
        var original = Resources.Load<QuantumSprite>("civ/p_shadow").GetComponent<SpriteRenderer>();
        GameObject template = new("SubWorldShadow", typeof(SpriteRenderer));
        template.SetActive(false);
        template.transform.SetParent(parent, false);
        var shadow = template.GetComponent<SpriteRenderer>();
        shadow.sortingLayerID = original.sortingLayerID;
        shadow.sortingOrder = original.sortingOrder;
        shadow.sharedMaterial = original.sharedMaterial;
        shadow.color = original.color;
        return new MonoObjPool<SubWorldSpriteView>(template.AddComponent<SubWorldSpriteView>(), parent);
    }
}
