using UnityEngine;

namespace Cultiway.Content.Visuals;

/// <summary>活动建筑只从已提交的主世界位置取样。两步之间的补帧不改变通行或承载判定。</summary>
internal static class WorksView
{
    private static void Place(QuantumSpriteAsset asset,string name, Vector3 foot,float angle,float size)
    {
        var sprite = SpriteTextureLoader.getSprite("cultiway/buildings/works/"+name);
        if (sprite == null) return;
        float scale = sprite.pixelsPerUnit*size*.25f;
        var euler = new Vector3(0,0,angle);
        foot -= Quaternion.Euler(euler)*new Vector3(sprite.bounds.center.x,sprite.bounds.min.y)*scale;
        var model = QuantumSpriteLibrary.drawQuantumSprite(asset,foot,pForceScaleTo:scale);
        model.setSprite(sprite);
        model.setLocalEulerAngles(euler);
        var white=Color.white;
        model.setColor(ref white);
    }

    internal static void Draw(QuantumSpriteAsset asset)
    {
        var worlds = ModClass.I?.SubWorldManager;
        if (worlds == null || worlds.FocusedInstanceId.HasValue) return;
        var camera = Camera.main;
        if (camera == null) return;
        var manager = World.world.buildings;
        var visible = manager.getVisibleBuildings();
        int count = manager.countVisibleBuildings();
        for (int i=0; i<count; i++)
        {
            var b = visible[i];
            if (b.asset!=Buildings.Conduit || !b.isUsable()) continue;
            b.data.get("cw.works.lit",out bool lit,false);
            if (!lit) continue;
            float x=b.current_tile.x+(manager.render_data.flip_x_states[i]?1.25f:-1.25f);
            Place(asset,"light",new Vector3(x,b.current_tile.y+10.75f,-2),0,.8f);
        }
        foreach (var room in worlds.Worlds)
        {
            if (room.Port is not { } p) continue;
            float progress = p.At < 0 ? 1 : Mathf.Clamp01((float)(room.Clock.LocalTime-p.At));
            float height = Mathf.Lerp(p.FromHeight,p.Height,progress);
            var point=new Vector3(Mathf.Lerp(p.FromX,p.X,progress),Mathf.Lerp(p.FromY,p.Y,progress),-1);
            if (Mathf.Abs(camera.transform.position.x-point.x)>camera.orthographicSize*camera.aspect+9 ||
                Mathf.Abs(camera.transform.position.y-point.y)>camera.orthographicSize+20) continue;
            Place(asset,"shade",point,0,.85f-.05f*height);
            point.y+=1.9f+height+Mathf.Sin((float)room.Clock.LocalTime*1.8f)*.12f;
            point.z=-2;
            Place(asset,"island",point,p.Tilt,1);
        }
    }
}
