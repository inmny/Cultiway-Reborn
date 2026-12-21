using System;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.UI.UiJournal;

namespace Cultiway.UI.CreatureInfoPages;

/// <summary>全幅共用同一对淡墨远景、卷首和分隔线。画面在纸面内裁边，轴头尺寸不参与缩放。</summary>
internal abstract class JournalSpread : MonoBehaviour, IWorldBoundCreatureInfoPage, IJournalReading
{
    /// <summary>画卷左上留出人物返回签，右侧容纳各页的筛选。</summary>
    private Text title;
    protected RectTransform Paper => (RectTransform)transform;
    protected static UiJournalStyle Ink => UiTheme.Current.Ink;

    /// <summary>画心从左向右淡出，右侧沿用演武石台和竹影。</summary>
    protected void BuildPaper()
    {
        var landscape = Block(Paper, "Wash", 7, 7, 586, 270, Color.clear).rectTransform;
        landscape.gameObject.AddComponent<RectMask2D>();
        Art(landscape, "Sky", 0, 0, 338, 270, UiInk.Folder + "actor_sky").color = new Color(1, 1, 1, .16f);
        Art(landscape, "Pine", 0, 0, 338, 270, UiInk.Folder + "actor_front").color = new Color(1, 1, 1, .09f);
        var distant = Art(landscape, "Valley", 158, 0, 428, 270, UiInk.Folder + "spells_front");
        distant.color = new Color(1, 1, 1, .12f);
        title = Label(Paper, "Heading", 25, 12, 221, 31, UiJournalStyle.Title, Style.Gold);
        title.supportRichText = false;
        Rule(Paper, 22, 48, 556);
        Rule(Paper, 22, 230, 556);
    }

    /// <summary>翻回上一次查看的人物时保留系统提供的返回按钮。</summary>
    protected void BindHeading(Actor actor, string key)
    {
        BindHeading(actor.getName(),key,WindowNewCreatureInfo.HasParent);
    }

    /// <summary>历史人物无需生成在场演员也能署名。</summary>
    protected void BindHeading(string name, string key, bool back)
    {
        int left = back ? 99 : 25;
        Place(title.rectTransform, left, 12, 236 - left, 31);
        title.text = name + "  ·  " + ActorOverview.T(key);
    }

    /// <summary>只保存卷内的位置。</summary>
    public abstract Action Remember();
    /// <summary>换人和清场时归还当前世界资料。</summary>
    public abstract void ClearWorldBinding();
}
