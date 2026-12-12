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
    private static volatile Field[] fields = Array.Empty<Field>();

    /// <summary>技能栏指定地点后，通过四代入口施放。</summary>
    internal static BasicSpellDefinition Definition => SpellV4Content.Register(Id, "TimeStop", "entropy", Recipe, 16f, Radius);

    /// <summary>先画出范围，释放后才开始冻结。</summary>
    internal static SpellRecipe Recipe { get; } = new(new DialShape())
    {
        Origin = GroundSlot,
        SingleActivation = true,
        Windup = .38f,
        Duration = Duration,
        PublicDecorations = [SpellV4Decorations.Time],
        Effects = [new(SpellEventKind.Released, SpellOperations.Bind(Start, SpellOperations.Freeze), SpellRepeat.OncePerPart)],
    };

    /// <summary>一处区域对应唯一的实际法术实例、施术人物资料和地图。</summary>
    private sealed class Field(SpellInstance part, MapBox map, ActorData caster, SpellVolume area, double endsAt)
    {
        /// <summary>只有该实例的收尾可以移除本条记录。</summary>
        internal readonly SpellInstance Part = part;

        /// <summary>同一人物对象被回收换人后，旧资料不会给新人物豁免。</summary>
        internal readonly ActorData Caster = caster;

        /// <summary>真实冻结边界的平面截面。</summary>
        internal readonly SpellVolume Area = area;

        /// <summary>原地图和本次区域的到期时点。</summary>
        internal bool Active(MapBox current, double now) => map == current && now < endsAt;
    }

    /// <summary>每次实际释放后登记对应区域，并交还施术者的下一次出手。</summary>
    private static void Start(SpellEffectContext effect)
    {
        var cast = (WorldSpellCast)effect.World;
        MapBox map = World.world;
        SpellInstance part = effect.Part;
        float age = Mathf.Max(0f, cast.Visuals.Clock - part.PausedSeconds - part.Step.Start);
        double endsAt = map.getCurWorldTime() + Mathf.Max(0f, part.Duration - age);
        Field[] before = fields;
        var next = new Field[before.Length + 1];
        Array.Copy(before, next, before.Length);
        next[before.Length] = new Field(part, map, cast.Caster.data, part.Volume, endsAt);
        fields = next;
        if (!part.IsFollowUp) cast.ReleaseCaster();
    }

    /// <summary>结束或中止一份区域后，其他区域仍按原来的时点维持。</summary>
    internal static void End(SpellInstance part)
    {
        Field[] before = fields;
        int index = 0;
        while (index < before.Length && before[index].Part != part) index++;
        if (index == before.Length) return;
        var next = new Field[before.Length - 1];
        Array.Copy(before, 0, next, 0, index);
        Array.Copy(before, index + 1, next, index, next.Length - index);
        fields = next;
    }

    /// <summary>清图时立即释放所有区域，等待普通施放清理回收画面和实例。</summary>
    internal static void Clear() => fields = Array.Empty<Field>();

    /// <summary>按人物此刻的位置判断。只免除本区域的施术者。</summary>
    internal static bool StopsActor(Actor actor)
    {
        Field[] snapshot = fields;
        if (snapshot.Length == 0 || actor?.data == null || !actor.isAlive()) return false;
        MapBox map = World.world;
        double now = map.getCurWorldTime();
        foreach (Field field in snapshot)
        {
            if (!field.Active(map, now) || actor.data == field.Caster) continue;
            SpellVolume area = field.Area;
            Vector3 point = new(actor.current_position.x, actor.current_position.y, area.Centre.z);
            if (area.SweepPoint(point, point, 0f, out _)) return true;
        }
        return false;
    }

    /// <summary>返回真实路径上最早的入圈位置。区域从地面向上作用，不受飞行高度限制。</summary>
    internal static float TravelFraction(Vector3 from, Vector3 to)
    {
        Field[] snapshot = fields;
        if (snapshot.Length == 0) return 1f;
        MapBox map = World.world;
        double now = map.getCurWorldTime();
        float first = 1f;
        foreach (Field field in snapshot)
        {
            if (!field.Active(map, now)) continue;
            SpellVolume area = field.Area;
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
