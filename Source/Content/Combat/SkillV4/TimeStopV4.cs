using System;
using Cultiway.Content.Combat.BasicSpells;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>在指定位置短暂停住人物和行进中的法术。区域以原世界时钟各自结束。</summary>
internal static class TimeStopV4
{
    /// <summary>基础术的稳定编号。</summary>
    internal const string Id = "v4.time_stop";

    /// <summary>普通施放的半径，单位为地图格。</summary>
    private const float Radius = 3.6f;

    /// <summary>区域维持的世界秒数。</summary>
    private const float Duration = 2.4f;

    /// <summary>保留边缘的浮点余量，确保被截住的法术下一步仍停在圆边。</summary>
    private const float EdgeTolerance = .0001f;

    /// <summary>主线程在释放和收尾时换数组。原版人物更新可能并行，只读已发布的内容。</summary>
    internal sealed class Areas
    {
        /// <summary>一场内所有仍在作用的区域，工作线程只读已发布的数组。</summary>
        internal volatile Field[] Fields = Array.Empty<Field>();
    }

    /// <summary>技能栏指定地点后，通过四代入口施放。</summary>
    internal static BasicSpellDefinition Definition => SpellV4Content.Register(Id, "TimeStop", "entropy", Recipe, 16f, Radius);

    /// <summary>先画出范围，释放后才开始冻结。</summary>
    internal static SpellRecipe Recipe { get; } = new(new DialShape())
    {
        Gesture = SpellGesture.Stasis,
        Origin = GroundSlot,
        SingleActivation = true,
        Windup = .38f,
        Duration = Duration,
        PublicDecorations = [SpellV4Decorations.Time],
        Effects = [new(SpellEventKind.Released, Start, SpellRepeat.OncePerPart)],
    };

    /// <summary>一处区域对应唯一的实际法术实例、施术人物资料和地图。</summary>
    internal sealed class Field(SpellInstance part, object caster, SpellVolume area, double endsAt)
    {
        /// <summary>只有原始实例可以移除这片区域。</summary>
        internal readonly SpellInstance Part = part;
        /// <summary>被回收重用的编号不能继承豁免。</summary>
        internal readonly object Caster = caster;
        /// <summary>绘制与碰撞共用区域。</summary>
        internal readonly SpellVolume Area = area;
        /// <summary>到期时间来自发布时所在世界。</summary>
        internal readonly double EndsAt = endsAt;
    }

    /// <summary>按释放当刻的空间和剩余寿命建立领域，离开区域即恢复。</summary>
    private static void Start(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        var part = effect.Part;
        float age = Mathf.Max(0f, cast.Visuals.Clock - part.PausedSeconds - part.Step.Start);
        var areas = cast.Fields.Stops;
        var before = areas.Fields;
        var next = new Field[before.Length + 1];
        Array.Copy(before, next, before.Length);
        object identity = (object)cast.LocalCaster ?? cast.Caster.data;
        next[before.Length] = new Field(part, identity, part.Volume, cast.Now + Mathf.Max(0f, part.Duration - age));
        areas.Fields = next;
        if (cast.Local != null)
            foreach (var body in cast.LocalTargets(part.Volume.Centre, part.Volume.Half.x))
                if (Stops(areas, body, body.Foot, cast.Now))
                    effect.Emit(SpellOperations.Applied(body, "time", part.Duration));
        if (!part.IsFollowUp) cast.ReleaseCaster();
    }

    /// <summary>中断时只移除当前帧所属的区域。</summary>
    internal static void End(Areas areas, SpellInstance part)
    {
        var before = areas.Fields;
        int index = 0;
        while (index < before.Length && before[index].Part != part) index++;
        if (index == before.Length) return;
        var next = new Field[before.Length - 1];
        Array.Copy(before, next, index);
        Array.Copy(before, index + 1, next, index, next.Length - index);
        areas.Fields = next;
    }

    /// <summary>清场期间卸下已发布的区域。</summary>
    internal static void Clear() => SpellFieldIndex.Main.Stops.Fields = Array.Empty<Field>();

    /// <summary>原版行动只受本世界领域约束。</summary>
    internal static bool StopsActor(Actor actor) => actor?.data != null && actor.isAlive() &&
        SpellFieldIndex.Main.Stops.Fields.Length > 0 && ModClass.I.SubWorldManager?.IsAway(actor) != true &&
        Stops(SpellFieldIndex.Main.Stops, actor.data, actor.current_position, World.world.getCurWorldTime());

    /// <summary>每个区域仅豁免自己的施术者。</summary>
    internal static bool Stops(Areas areas, object identity, Vector3 position, double now)
    {
        foreach (var field in areas.Fields)
        {
            if (now >= field.EndsAt || identity == field.Caster) continue;
            position.z = field.Area.Centre.z;
            if (field.Area.SweepPoint(position, position, 0f, out _)) return true;
        }
        return false;
    }

    /// <summary>按轨迹进入的第一道边缘截断本次飞行，保留其余行程。</summary>
    internal static float TravelFraction(Areas areas, Vector3 from, Vector3 to, double now)
    {
        float first = 1f;
        foreach (var field in areas.Fields)
        {
            if (now >= field.EndsAt) continue;
            var area = field.Area;
            from.z = to.z = area.Centre.z;
            if (area.SweepPoint(from, from, EdgeTolerance, out _)) return 0f;
            if (area.SweepPoint(from, to, 0f, out float at)) first = Mathf.Min(first, at);
        }
        return first;
    }

    /// <summary>把瞄点放到地表，保留它的水平坐标。</summary>
    private static Vector3 GroundSlot(in CastAim aim, Vector3 slot) => (Vector2)slot;

    /// <summary>暗色表盘环绕实际作用区，亮边在释放后依次退去。</summary>
    private sealed class DialShape : SpellShape, IWorldSpellContactFollow
    {
        /// <summary>为区域判定和画笔提供同一个实际圆边。</summary>
        public override SpellVolume Measure(in SpellFrame frame) => WorldSpellEffects.GroundVolume(frame, Radius);

        /// <summary>蓄势只用虚亮刻度标出随后会冻结的位置。</summary>
        public override void DrawPreparation(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, true);

        /// <summary>释放后画出闭合的圆边，并用刻度显示剩余时间。</summary>
        public override void Draw(in SpellFrame frame, ISpellBrush brush) => Paint(frame, brush, false);

        /// <summary>真实范围从接触尺寸读取，视觉进度仅改变亮度和刻度。</summary>
        private void Paint(in SpellFrame frame, ISpellBrush brush, bool preparing)
        {
            var real = new SpellFrame(frame.Position, frame.Forward, frame.ContactSize, frame.Age, frame.Progress, frame.Seed);
            SpellVolume area = Measure(real);
            float edge = preparing ? Mathf.Lerp(.2f, .6f, frame.Progress) : 1f;
            float remaining = preparing ? 1f : 1f - frame.Progress;
            const int segments = 48;
            const float turn = 2f * Mathf.PI / segments;
            for (int index = 0; index < segments; index++)
            {
                Vector3 from = area.Rim(index * turn, 0f);
                Vector3 to = area.Rim((index + 1) * turn, 0f);
                if (!preparing)
                    brush.Line(from, to, .15f, "#232139", .92f);
                if ((!preparing || index % 2 == 0) && index < segments * remaining)
                    brush.Line(from, to, .064f, "#c5b5eb", edge);
                if (index % 4 != 0) continue;
                Vector3 inner = Vector3.Lerp(from, area.Centre, index % 12 == 0 ? .17f : .095f);
                brush.Line(from, inner, .085f, "#5e5586", edge);
                if (!preparing && index < segments * remaining)
                    brush.Disc(inner, Vector2.one * .055f, "#ede7ff", .92f);
            }
        }
    }
}
