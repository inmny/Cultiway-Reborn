using System;
using UnityEngine;

namespace Cultiway.UI;

/// <summary>地图选点一次只由一个工具接管。地块合法性、预览和结算由各自的玩法负责。</summary>
internal sealed class UiMapTool
{
    private static UiMapTool current;
    private Action cancel;
    private int world;
    private int startFrame;
    private bool blocked;

    internal void Begin(Action onCancel)
    {
        if (current != this) current?.Cancel();
        current = this;
        cancel = onCancel;
        world = MapBox.current_world_seed_id;
        startFrame = Time.frameCount;
        blocked = Input.GetMouseButton(0);
    }

    /// <summary>从窗口开始的按压不能在地图上落笔。拖动相机也会取消本次按压。</summary>
    internal bool Poll(bool cancelOnRelease = false)
    {
        if (current != this) return false;
        if (world != MapBox.current_world_seed_id || Config.worldLoading || !Application.isFocused ||
            Input.GetKeyDown(KeyCode.Escape) || (cancelOnRelease ? InputHelpers.GetMouseButtonUp(1) : Input.GetMouseButtonDown(1)))
        {
            Cancel();
            return false;
        }
        // 来自菜单或拖动镜头的这一笔只拦到松手帧，下一帧应立即显示预览。
        if (!Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)) blocked = false;
        if (Input.GetMouseButtonDown(0)) blocked = World.world.isOverUI();
        if (MoveCamera.camera_drag_activated) blocked = true;
        return Time.frameCount != startFrame && !blocked && !World.world.isOverUI();
    }

    internal void Finish()
    {
        if (current == this) current = null;
        cancel = null;
    }

    private void Cancel()
    {
        var notify = cancel;
        Finish();
        notify?.Invoke();
    }
}
