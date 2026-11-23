using System;
using System.Collections.Generic;
using Cultiway.Core.Visuals.Forms;
using UnityEngine;

namespace Cultiway.Core.Skills;

/// <summary>多形状部位的世界几何只在制作姿态或实际材料变化时重新换算。</summary>
public sealed partial class AbilityCast
{
    /// <summary>同一施放独占的几何缓冲。只保存上一次取样，不参与预测撤回。</summary>
    private ContactProjection[] contactProjections;

    /// <summary>把已经取得作用资格的部位按制作形状依次换算到世界。</summary>
    /// <param name="output">接触形状接收表。</param><param name="contacts">实际制作形状。</param>
    /// <param name="node">部位编号。</param><param name="pose">本轮骨架及成形进度。</param>
    /// <param name="matrix">本轮世界变换。</param><param name="state">实际部位状态。</param>
    /// <param name="until">本段材料持续有效的末端。</param>
    private static void AppendContactGeometry(List<AbilityCapsule> output, FormContactBinding[] contacts, int node,
        FormPose pose, Matrix4x4 matrix, in NodeState state, float until)
    {
        var frame = new FormContactBinding.ContactFrame(pose, matrix);
        for (int shape = 0; shape < contacts.Length; shape++)
            if (contacts[shape].WorldInFrame(ref frame, node, shape, state.Revision, state.Matter, until,
                    out AbilityCapsule sampled)) output.Add(sampled);
    }

    /// <summary>比较同一部位的全部投影输入。接触资格仍由每次调用重新决定。</summary>
    private sealed class ContactProjection
    {
        /// <summary>上一次换算所用的实际控制矩阵及产出的不可变形状。</summary>
        private readonly Matrix4x4[] skin;

        /// <summary>保持资源中的原顺序，包括有成形限制而尚未进入作用范围的形状。</summary>
        private readonly List<AbilityCapsule> shapes;

        /// <summary>其余实际输入。部位材料对象始终来自本次施放所属的资源版本。</summary>
        private Matrix4x4 world;
        private float build;
        private int revision;
        private AbilityMatter matter;

        /// <summary>只按这一部位实际用到的骨架大小和形状数分配。</summary>
        /// <param name="controls">已有骨架的控制数量。</param><param name="contacts">制作形状数。</param>
        internal ContactProjection(int controls, int contacts)
        {
            skin = controls == 0 ? Array.Empty<Matrix4x4>() : new Matrix4x4[controls];
            shapes = new List<AbilityCapsule>(contacts);
        }

        /// <summary>两段共享同一端点时直接复用；提前命中回退后也只接受完全相同的输入。</summary>
        /// <param name="output">该步结果表。</param><param name="contacts">实际制作形状。</param>
        /// <param name="node">部位编号。</param><param name="pose">本轮实际骨架。</param>
        /// <param name="state">本轮世界位置、材质及接触版本。</param>
        internal void Append(List<AbilityCapsule> output, FormContactBinding[] contacts, int node, FormPose pose,
            in NodeState state)
        {
            float progress = pose?.BuildProgress ?? 1f;
            bool same = ReferenceEquals(matter, state.Matter) && revision == state.Revision &&
                        build.Equals(progress) && world.Equals(state.Transform);
            for (int i = 0; same && i < skin.Length; i++) same = skin[i].Equals(pose.Skin[i]);
            if (!same)
            {
                world = state.Transform;
                build = progress;
                revision = state.Revision;
                matter = state.Matter;
                if (skin.Length > 0) Array.Copy(pose.Skin, skin, skin.Length);
                shapes.Clear();
                AppendContactGeometry(shapes, contacts, node, pose, world, in state, 1f);
            }

            output.AddRange(shapes);
        }
    }
}
