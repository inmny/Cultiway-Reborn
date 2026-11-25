#!/usr/bin/env python3
"""用原已学入口复验重做的外观，并在同一施放姿态下拍摄两个视角。"""
import argparse
from pathlib import Path
from tempfile import TemporaryDirectory

from verify_legacy_variants import run

SKILLS = (
    "RockProjectile", "IceShard", "StoneCone", "IceLance", "FallingRock", "Icefall", "FlyingSword",
)
BLADES = ("SwordQi", "WindBlade", "WaterBlade", "FireBlade", "YinBlade")
BOLTS = ("WaterArrow", "WaterOrb", "SpiritBolt", "YinBolt", "YangBolt", "ChaosOrb")


def verify(skills, case, variant, photos):
    """借用旧索引与镜头助手。照片只附加在选定术式已经有真实形体的时点。"""
    directory = Path(__file__).parent
    body = (directory / "verify_projectile_variants.script").read_text()
    if photos:
        recording = (directory / "record_shared_shapes.script").read_text()
        camera = recording.split("Type external =", 1)[1].split("/// <summary>命中胶囊", 1)[0]
        camera = "Type external =" + camera
        camera = camera.replace("var reports = new List<object>();", "").replace(">= version + 2, 1200", ">= version + 2, 320")
        pair = '''
async Task SharedPhoto(string name, FormVisualInstance form, bool sky)
{
    Vector3 point = form.Transform.GetColumn(3);
    Vector2 centre = new Vector2(point.x, point.y + (sky ? .4f : 0f));
    float zoom = sky ? 4.7f : 2.6f;
    float distance = sky ? 6.8f : 5.2f;
    try
    {
        World.world.console.Hide();
        foreach (var loading in Resources.FindObjectsOfTypeAll<LoadingScreen>()) loading.gameObject.SetActive(false);
        threeDimensional = true;
        Call("ViewForTest", false);
        Call("SetGodView", true);
        await Game.WaitUntil(() => (bool)Read(mod, "GodShown") && (float)Read(mod, "GodAlpha") >= .999f, 1800);
        timeMode.SetValue(settings, 1);
        SetCamera(centre, zoom, distance, .61f);
        await Game.NextFrame();
        await Capture(Path.Combine(folder, name + "-worldfall.png"), centre, zoom);
    }
    finally
    {
        Call("SetGodView", false);
        timeMode.SetValue(settings, oldTimeMode);
        threeDimensional = false;
        await Game.WaitUntil(() => !(bool)Read(mod, "GodShown") && !(bool)Read(mod, "IsFirstPerson") &&
            MapBox.isRenderGameplay(), 1800);
    }
    // 原版把离地高度投到屏幕纵轴，飞行截帧跟随实际投影位置。
    float ground = form.Terrain?.Sample(point.x, point.y) ?? 0f;
    Vector2 projection = new Vector2(point.x, point.y + point.z - ground);
    SetCamera(projection, zoom, distance, .61f);
    typeof(WorldTilemap).GetMethod("redrawTiles", F).Invoke(World.world.tilemap, new object[] { true });
    await Game.NextFrame();
    await Capture(Path.Combine(folder, name + "-native.png"), projection, zoom);
}
'''
        body = "bool threeDimensional = false;\n" + camera + pair + "\n" + body
        body = body.replace(
            "    if (cancelled)\n    {\n        cast.Cancel();",
            '    if (model is "rock_projectile" or "ice_shard" or "flying_sword" or "flying_sword_1" or "icefall_rain" ||\n'
            '        new[] { "sword_qi", "wind_blade", "water_blade", "fire_blade", "yin_blade", "water_arrow", "water_orb",\n'
            '                "spirit_bolt", "yin_bolt", "yang_bolt", "chaos_orb" }.Any(model.StartsWith))\n'
            '        await SharedPhoto(model, Views(cast).Single(v => v.Resource.Description.Id == model), sky);\n'
            "    if (cancelled)\n    {\n        cast.Cancel();",
            1)
        body = body.replace(
            "        impact = pulse.Transform.GetColumn(3);",
            "        impact = pulse.Transform.GetColumn(3);\n"
            '        if (icefall || fallingRock) await SharedPhoto(impactForm, pulse, true);',
            1)
        body += "\n"
        insert = body.rfind("\nfinally\n{")
        if insert < 0:
            raise RuntimeError("旧索引复验缺少最后的资源回收")
        body = body[:insert] + body[insert:].replace(
            "\nfinally\n{", "\nfinally\n{\n    viewport.Release();\n"
            "    UnityEngine.Object.Destroy(viewport);\n    UnityEngine.Object.Destroy(pixels);", 1)
    with TemporaryDirectory(prefix="cultiway-shape-rework-") as temporary:
        script = Path(temporary) / "shared_shape_rework.script"
        script.write_text(body)
        run(tuple("Cultiway." + skill for skill in skills), script, [variant], case)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--skill", choices=SKILLS + BLADES + BOLTS, nargs="+", default=SKILLS)
    parser.add_argument("--variant", type=int, choices=(0, 1, 2), default=0)
    parser.add_argument("--case", choices=("hit", "miss", "landing"), default="hit")
    parser.add_argument("--photos", action="store_true")
    options = parser.parse_args()
    verify(options.skill, options.case, options.variant, options.photos)


if __name__ == "__main__":
    main()
