using System;
using System.Linq;
using Cultiway.Content.Knowledge;
using Cultiway.Content.UI.Atlas;
using Cultiway.Core.Chronicles;
using Cultiway.Core.Knowledge;
using Cultiway.Core.Language;
using Cultiway.UI;
using Cultiway.Utils.Extension;
using UnityEngine;
using UnityEngine.UI;
using static Cultiway.Content.Knowledge.BookVoices;
using static Cultiway.UI.UiJournal;

namespace Cultiway.Content.UI.CreatureInfoPages;

/// <summary>仍在人物志右页阅读。卷首、书话与编辑共用左边的选书和翻页状态。</summary>
internal sealed partial class BookPage
{
    private enum View { Pages, Preface, Notes, Reviews, Ask, Editor }
    private enum DraftMode { Automatic, Personal, Omit }
    private View view;
    private DraftMode draftMode;
    private int noteIndex;
    private bool precise;
    private Tab voices, editPreface, back, sectHistory, question, olderNote, newerNote;
    private readonly Tab[] readings = new Tab[4], options = new Tab[3];
    private RectTransform commentary;
    private Text prose, signature;
    private InputField personal;

    /// <summary>右页按当前入口复用内容，退出时恢复原有阅读位置。</summary>
    private void BuildVoices()
    {
        voices = new Tab(Paper, "Voices", 418, 238, 70, 28, null, () => OpenView(View.Preface));
        editPreface = new Tab(Paper, "EditPreface", 365, 238, 86, 28, null, () => OpenView(View.Editor));
        commentary = Block(Paper, "Commentary", 274, 101, 302, 167, Color.clear).rectTransform;
        prose = Label(commentary, "Passage", 7, 2, 288, 86, 12, Style.Ivory, TextAnchor.MiddleLeft);
        prose.supportRichText = false;
        prose.raycastTarget = true;
        prose.horizontalOverflow = HorizontalWrapMode.Wrap;
        Rule(commentary, 8, 93, 285);
        signature = Label(commentary, "Signature", 33, 99, 236, 24, 10, Style.Jade, TextAnchor.MiddleCenter);
        signature.supportRichText = false;
        olderNote = new Tab(commentary, "OlderNote", 0, 99, 32, 24, null, () => { noteIndex++; Refresh(); });
        newerNote = new Tab(commentary, "NewerNote", 270, 99, 32, 24, null, () => { noteIndex--; Refresh(); });
        olderNote.Text.text = "<";
        newerNote.Text.text = ">";
        back = new Tab(commentary, "BackToText", 246, 137, 56, 28, null, () => OpenView(View.Pages));
        sectHistory = new Tab(commentary, "SectHistory", 195, 137, 48, 28, null, () =>
        {
            if (person?.GetExtend().sect is { } sect && !sect.isRekt())
                WindowChronicle.Open(new Witness("sect:" + sect.id, sect.name));
        });
        question = new Tab(commentary, "Question", 200, 99, 100, 24, null, () => { precise = !precise; Refresh(); });
        for (int i = 0; i < readings.Length; i++)
        {
            var choice = (View)(i + 1);
            readings[i] = new Tab(commentary, choice.ToString(), 49 * i, 137, 46, 28, null, () => OpenView(choice));
        }
        for (int i = 0; i < options.Length; i++)
        {
            var choice = (DraftMode)i;
            options[i] = new Tab(commentary, choice.ToString(), i * 81, 137, 78, 28, null, () =>
            {
                draftMode = choice;
                Refresh();
            });
        }
        personal = UiElements.CreateInput(commentary, "Autograph", "", Term("Input"), 298, 24);
        Place((RectTransform)personal.transform, 2, 99, 298, 24);
        StyleSearch(personal);
        personal.characterLimit = Imprint.Limit;
        personal.textComponent.supportRichText = false;
        personal.onValueChanged.AddListener(_ =>
        {
            if (view == View.Editor && draftMode == DraftMode.Personal) SetPassage(personal.text);
        });
        commentary.gameObject.SetActive(false);
    }

    private void OpenView(View nextView)
    {
        if (nextView != View.Notes && nextView != View.Reviews) noteIndex = 0;
        precise = false;
        view = nextView;
        Refresh();
    }

    private void ClearPreface()
    {
        view = View.Pages;
        draftMode = DraftMode.Automatic;
        personal.SetTextWithoutNotify("");
        noteIndex = 0;
    }

    private void SetPassage(string text)
    {
        prose.text = string.IsNullOrWhiteSpace(text) ? Term("NoWords") : text;
        FitParagraph(prose, 288, 12, true);
        UiTooltip.Set(prose.gameObject, title.text, prose.text);
    }

    /// <summary>不在翻动普通章节时检索史册。不具备实际研读记录的旧书保持空白。</summary>
    private void ShowVoices(Row row)
    {
        bool library = mode == Mode.Library && row?.Book != null;
        bool editing = mode == Mode.Compose && preview && Controlled && draft.Count > 0;
        if (!library && !editing) view = View.Pages;
        bool editor = view == View.Editor;
        bool open = view != View.Pages;
        commentary.gameObject.SetActive(open);
        voices.Button.gameObject.SetActive(!open && library);
        editPreface.Button.gameObject.SetActive(!open && editing);
        voices.Text.text = Term("Voices");
        editPreface.Text.text = Term("Edit");
        Place((RectTransform)secondary.Button.transform, 274, 238, library ? 78 : 92, 28);
        Place((RectTransform)trail.Button.transform, library ? 355 : 369, 238, library ? 60 : 86, 28);
        Place((RectTransform)primary.Button.transform, library ? 491 : 458, 238, library ? 86 : 119, 28);
        if (!open) return;
        foreach (var tab in new[] { directory, proof, primary, secondary, trail, revise, abandon, diagram, left, right })
            tab.Button.gameObject.SetActive(false);
        foreach (var label in new[] { body, notice, folio }) label.gameObject.SetActive(false);
        drawing.gameObject.SetActive(false);
        comment.gameObject.SetActive(false);
        nameField.gameObject.SetActive(false);
        byline.gameObject.SetActive(true);
        back.Text.text = Term("Back");
        sectHistory.Button.gameObject.SetActive(library && person.GetExtend().sect is { } order && !order.isRekt());
        sectHistory.Text.text = Term("Sect");
        for (int i = 0; i < readings.Length; i++)
        {
            var choice = (View)(i + 1);
            readings[i].Button.gameObject.SetActive(library);
            readings[i].Text.text = Term("Tab." + choice);
            readings[i].Select(choice == view);
        }
        for (int i = 0; i < options.Length; i++)
        {
            options[i].Button.gameObject.SetActive(editor);
            options[i].Text.text = Term(((DraftMode)i).ToString());
            options[i].Select((int)draftMode == i);
        }
        question.Button.gameObject.SetActive(false);
        olderNote.Button.gameObject.SetActive(false);
        newerNote.Button.gameObject.SetActive(false);
        bool handwriting = editor && draftMode == DraftMode.Personal;
        personal.gameObject.SetActive(handwriting);
        signature.gameObject.SetActive(!handwriting);
        Place(signature.rectTransform, 33, 99, 236, 24);
        if (editor)
        {
            var pages = Manuscript();
            var basis = parent > 0 ? World.world.books.get(parent) : null;
            if (pages.Length == 0 || parent > 0 && (basis == null || basis.isRekt()))
            {
                SetPassage(Term("Unavailable"));
                signature.text = "";
                return;
            }
            var edition = basis == null ? null : Editions.Describe(basis, person.id, comment.text, originals, pages);
            title.text = string.IsNullOrWhiteSpace(nameField.text) ? Title(pages, edition) : nameField.text;
            byline.text = Term("Author", person.getName());
            signature.text = Term(draftMode.ToString());
            SetPassage(handwriting ? personal.text : draftMode == DraftMode.Omit ? null :
                Preface(person.getName(), pages, Sign(person, pages), edition));
            return;
        }
        var book = row.Book;
        var imprint = Volume.Signature(book);
        if (view == View.Preface)
        {
            byline.text = Term("Author", book.data.author_name);
            signature.text = imprint == null ? "" : Credit(imprint.Role, book.data.author_name, imprint.Year);
            SetPassage(Preface(book.data.author_name, row.Chapters, imprint, Volume.Printing(book)));
            return;
        }
        var records = Notes(book);
        if (view == View.Ask)
        {
            var meeting = LastMeeting(person, row.Chapters);
            if (meeting != null)
            {
                byline.text = Term("Meeting", Words.Term("Cultiway.Talk." + meeting.Subject));
                signature.text = Credit(null, Words.Term("Cultiway.Talk." + meeting.Reason), meeting.At.Year);
                SetPassage(Term("Meeting." + meeting.Subject, meeting.Lead.Name, meeting.Role("peer").Name,
                    meeting.Role("work").Name));
                return;
            }
            var answer = Ask(person, book, row.Chapters, records, precise);
            byline.text = Term("Conversation");
            Place(signature.rectTransform, 2, 99, 194, 24);
            signature.text = Term("Simulation");
            question.Button.gameObject.SetActive(answer != null);
            question.Text.text = Term(precise ? "AskPurpose" : "AskMore");
            SetPassage(answer?.Text ?? Term("Unavailable"));
            return;
        }
        byline.text = Term(view == View.Reviews ? "ReadingReview" : "ReadingNote");
        if (records.Length == 0)
        {
            signature.text = "";
            SetPassage(Term("NoRecords"));
            return;
        }
        noteIndex = Mathf.Clamp(noteIndex, 0, records.Length - 1);
        var record = records[noteIndex];
        signature.text = Credit(record.Subject, record.Lead.Name, record.At.Year);
        olderNote.Button.gameObject.SetActive(records.Length > 1);
        newerNote.Button.gameObject.SetActive(records.Length > 1);
        olderNote.Select(false, noteIndex + 1 < records.Length);
        newerNote.Select(false, noteIndex > 0);
        SetPassage(Reflection(record, row.Chapters, Volume.Printing(book), view == View.Reviews));
    }

    private static string Credit(string role, string name, int year) => Words.Join("  ·  ",
        new[] { Role(role), name, Words.Current.Chinese ? Han.Year(year) : Term("Year", year) });
}
