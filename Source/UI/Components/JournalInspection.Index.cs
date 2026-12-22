using System;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Skills.Wanfa;
using UnityEngine;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.Components;

internal sealed partial class JournalInspection
{
    /// <summary>仅万法阁提供的试排和收藏操作，仍只占用一场演武。</summary>
    private Tab rhythm, mark, groundMode, replay;
    /// <summary>当前演武的登记编号和切换收藏的回调。</summary>
    private Action bookmark;
    /// <summary>正在浏览的原术编号和试排演示名称。</summary>
    private string recordKey, trialLabel;
    private bool showGround;
    /// <summary>切换节拍只编译试排副本，不产生已学术式。</summary>
    private CompiledSpellV4 trial;

    /// <summary>复用卷内按钮，避免切换法术重复订阅。</summary>
    private void BuildIndexControls()
    {
        rhythm = new Tab(stage, "Rhythm", 147, 6, 58, 25, null, ChangeCadence);
        groundMode = new Tab(stage, "Terrain", 208, 6, 48, 25, null, () =>
        {
            showGround = !showGround;
            spell.SetPaper(!showGround);
            groundMode.Select(showGround);
        });
        replay = new Tab(stage, "Replay", 259, 6, 42, 25, null, () => Control(4));
        mark = new Tab(stage, "Bookmark", 304, 6, 52, 25, null, () =>
        {
            bookmark?.Invoke();
            if (isActiveAndEnabled) MarkLabel();
        });
    }

    /// <summary>当目录定位到另一术时，原有世界对象和临时节拍都由原查看页释放。</summary>
    internal void IndexControls(string id, bool canArrange, Action toggle)
    {
        recordKey = id;
        bookmark = toggle;
        MarkLabel();
        groundMode.Text.text = T("TerrainView");
        groundMode.Select(showGround, spell != null);
        replay.Text.text = T("Replay");
        replay.Select(false, spell != null);
        bool together = SpellV4Creations.DesignOf(id)?.Cadence?.Together ?? true;
        trial = canArrange && spell != null ? SpellV4Catalog.PreviewCadence(id, !together) : null;
        RhythmLabel();
    }

    /// <summary>显示当前可执行的试排方式。</summary>
    private void RhythmLabel()
    {
        rhythm.Button.gameObject.SetActive(trial != null);
        if (trial != null) rhythm.Text.text = T(trial.Design.Cadence.Value.Together ? "TryTogether" : "TrySequence");
    }

    /// <summary>连同地块和生命条重新开始，只替换演武内部的那份术。</summary>
    private void ChangeCadence()
    {
        if (trial == null || spell == null) return;
        var candidate = SpellRehearsal.TryCreate(trial.Recipe);
        if (candidate == null) return;
        if ((spell.Blocked || spell.PersonalShield) && !candidate.Restart(spell.Blocked, spell.PersonalShield))
        {
            candidate.Dispose();
            return;
        }
        ClearArena();
        spell.Dispose();
        spell = candidate;
        picture.texture = spell.Image;
        paused = false;
        clock = 0;
        spell.Advance(0);
        BindArena();
        Controls();
        bool together = trial.Design.Cadence.Value.Together;
        catalogTitle.Text.text = trialLabel = title.text + " · " + T(together ? "Together" : "Sequence") + " ×" + trial.Recipe.Count;
        DescribeSequence(trial.Design);
        trial = SpellV4Catalog.PreviewCadence(recordKey, !together);
        RhythmLabel();
    }

    /// <summary>收藏标记随实际写回结果刷新。</summary>
    private void MarkLabel()
    {
        bool marked = WanfaPavilionService.Instance.Marked(recordKey);
        mark.Text.text = T(marked ? "Bookmarked" : "Marked");
        mark.Select(marked);
    }
}
