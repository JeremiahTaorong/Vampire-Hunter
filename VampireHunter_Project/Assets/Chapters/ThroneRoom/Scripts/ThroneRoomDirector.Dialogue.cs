using System.Collections;
using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector
{
    const string Elias = "Elias Voss";
    const string Hunter = "Hunter";
    static readonly (string speaker, string text, string cue)[] OpeningLines =
    {
        (Elias, "You still keep the torch low. Good. Your sword arm is free.", "Dialogue/Arrival01"),
        (Hunter, "I came looking for you. After all these months, I thought I'd find a grave.", "Dialogue/Arrival02"),
        (Elias, "Come to the altar when you're ready. We can talk then. The way back is still open.", "Dialogue/Arrival03")
    };

    static readonly (string speaker, string text, string cue)[] FinalLines =
    {
        (Elias, "You've used it, haven't you? Wounds that should have killed you closed. Enemies you couldn't beat fell.", "Dialogue/Altar01"),
        (Hunter, "And the missing villagers? Did you sacrifice them for the Blood Source?", "Dialogue/Altar02"),
        (Elias, "I did. I thought if I could command it, I could end this war. No more hunters would have to die for it.", "Dialogue/Altar03"),
        (Hunter, "You taught me that what sets us apart is knowing when to lay down the blade.", "Dialogue/Altar04"),
        (Elias, "With this power, you need never face the dark as a human again.", "Dialogue/Altar05"),
        (Elias, "Join me. Or draw your blade and stand by your oath.", "Dialogue/Altar06")
    };

    static readonly (string speaker, string text, string cue) FallenLine =
        (Elias, "Look at your hands. The cure can't take you back now. You can still decide what to do with the blood.",
            "Dialogue/Altar05Fallen");

    bool openingDialoguePending;
    bool openingShotStarted;
    Coroutine arrivalSequence;
    CinematicChapterReveal arrivalTitle;
    int dialogueLine;

    public bool IsOpeningDialogue => stage == ChapterStage.Preparation && openingDialoguePending;
    internal bool InArrivalFade => arrivalSequence != null;
    internal void AdvanceOpeningForProbe()
    {
        if (IsOpeningDialogue) AdvanceMentorDialogue();
    }
    public bool IsAwaitingStance => stage == ChapterStage.FinalDialogue && dialogueLine == FinalLines.Length - 1;
    (string speaker, string text, string cue) CurrentDialogueLine =>
        IsOpeningDialogue ? OpeningLines[dialogueLine]
        : FallenBeforeDialogue && dialogueLine == FinalLines.Length - 2 ? FallenLine : FinalLines[dialogueLine];
    public int EliasDialogueCue
    {
        get
        {
            if (IsOpeningDialogue && arrivalSequence == null && OpeningLines[dialogueLine].speaker == Elias) return dialogueLine;
            if (stage == ChapterStage.FinalDialogue && !StanceChosen && FinalLines[dialogueLine].speaker == Elias)
                return OpeningLines.Length + dialogueLine;
            return -1;
        }
    }

    void BeginPreparation()
    {
        openingDialoguePending = player != null && boss != null;
        if (!openingDialoguePending) ShowPreparationPrompt();
    }

    void ShowPreparationPrompt()
    {
        ShowMessage(entryGate != null
            ? "Approach the gate to reopen it, or inspect the altar when ready."
            : "The return route is open. Inspect the altar when you are ready.");
    }

    void EndOpeningDialogue()
    {
        StopChapterVoice();
        if (arrivalSequence != null)
        {
            StopCoroutine(arrivalSequence);
            arrivalSequence = null;
            if (arrivalTitle != null) Destroy(arrivalTitle);
            arrivalTitle = null;
            duelFade = 0f;
        }
        openingDialoguePending = false;
        dialogueLine = 0;
        if (chapterCamera != null) chapterCamera.EndMentorConversation();
    }

    IEnumerator PlayArrival()
    {
        bool showGate = chapterCamera != null && entryGate != null;
        if (showGate) chapterCamera.ShowEntryGate(entryGate, CinematicChapterReveal.Duration);
        else if (chapterCamera != null) chapterCamera.ShowArrivalConversation(boss.transform);

        arrivalTitle = CinematicChapterReveal.BeginOverScene(gameObject,
            CourtyardText.Get("THE THRONE ROOM", "王座大厅"), CourtyardText.Get("FINAL PART", "终章"));
        yield return new WaitUntil(() => arrivalTitle == null || arrivalTitle.Finished);
        arrivalTitle = null;

        if (showGate)
        {
            yield return new WaitForSecondsRealtime(0.21f);
            yield return entryGate.CloseForArrival();
            chapterCamera.ReactToEntryGateImpact();
            yield return new WaitForSecondsRealtime(0.35f);
            yield return FadeDuel(0f, 1f, 0.19f);
            chapterCamera.ShowArrivalConversation(boss.transform);
            yield return FadeDuel(1f, 0f, 0.27f);
        }

        interactionOpenedFrame = Time.frameCount;
        arrivalSequence = null;
        SpeakCurrentDialogue();
    }

    void FrameFinalDialogue()
    {
        finalShotStarted = true;
        if (chapterCamera != null && boss != null) chapterCamera.ShowMentorConversation(boss.transform, 42f);
        SpeakCurrentDialogue();
    }

    void UpdateMentorDialogue()
    {
        if (IsOpeningDialogue && !openingShotStarted)
        {
            openingShotStarted = true;
            arrivalSequence = StartCoroutine(PlayArrival());
            return;
        }
        if (arrivalSequence != null) return;
        if (stage == ChapterStage.FinalDialogue && !finalShotStarted)
        {
            FrameFinalDialogue();
            return;
        }

        if (IsAwaitingStance)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) ChooseStance(true);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) ChooseStance(false);
        }
        else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            AdvanceMentorDialogue();
        }
    }

    void AdvanceMentorDialogue()
    {
        if (arrivalSequence != null || Time.frameCount == interactionOpenedFrame || IsAwaitingStance
            || (!IsOpeningDialogue && stage != ChapterStage.FinalDialogue)) return;

        interactionOpenedFrame = Time.frameCount;
        if (IsOpeningDialogue && dialogueLine == OpeningLines.Length - 1)
        {
            EndOpeningDialogue();
            ShowPreparationPrompt();
            return;
        }

        dialogueLine++;
        SpeakCurrentDialogue();
        if (chapterCamera == null || boss == null) return;
        bool opening = IsOpeningDialogue;
        var lines = opening ? OpeningLines : FinalLines;
        if (lines[dialogueLine].speaker == Hunter) chapterCamera.ShowHunterConversation();
        else if (lines[dialogueLine - 1].speaker == Hunter)
            chapterCamera.ShowMentorConversation(boss.transform, opening ? 49f : 42f);
    }

    void DrawOpeningDialogue(string speaker, string text)
    {
        Matrix4x4 previousMatrix = GUI.matrix;
        int previousDepth = GUI.depth;
        float scale = Screen.width / 2048f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.depth = -20;

        Rect panel = StoryUi.ConversationPanel();
        float textX = panel.x + 36f;
        float optionsX = panel.xMax - 610f;
        float textWidth = optionsX - textX - 55f;
        GUI.Label(new Rect(textX, panel.y + 23f, textWidth, 30f),
            CourtyardText.Get(speaker, FinaleText.T(speaker)), StoryUi.Text(24, false, true));
        StoryUi.Rule(new Rect(textX, panel.y + 54f, 125f, 1f));
        var subtitle = new GUIContent(CourtyardText.Get(text, FinaleText.T(text)));
        GUIStyle textStyle = StoryUi.Text(42);
        while (textStyle.fontSize > 36 && textStyle.CalcHeight(subtitle, textWidth) > 116f)
            textStyle.fontSize--;
        GUI.Label(new Rect(textX, panel.y + 66f, textWidth, 116f), subtitle, textStyle);
        StoryUi.Rule(new Rect(optionsX - 25f, panel.y + 23f, 1f, 158f));

        string action = dialogueLine == OpeningLines.Length - 1
            ? CourtyardText.Get("Finish conversation    [ E ]", "结束对话    [ E ]")
            : CourtyardText.Get("Continue    [ E ]", "继续    [ E ]");
        bool advance = StoryUi.Choice(new Rect(optionsX, panel.y + 31f, 573f, 45f), action, true);
        GUI.matrix = previousMatrix;
        GUI.depth = previousDepth;
        if (advance) AdvanceMentorDialogue();
    }

    void DrawMentorDialogue()
    {
        var line = CurrentDialogueLine;
        if (IsOpeningDialogue)
        {
            DrawOpeningDialogue(line.speaker, line.text);
            return;
        }
        string text = line.text;
        if (IsAwaitingStance)
            text += "\nAccept to strengthen Blood Burst at a higher corruption cost. Refuse to strengthen your deflect counters.";
        if (finaleSaveError != null) text = finaleSaveError;
        Rect actions = DrawCaption(line.speaker, text, CaptionInset, IsAwaitingStance ? CaptionChoiceRows : 1);

        if (IsAwaitingStance)
        {
            DrawCaptionChoices(actions, "1  ·  Accept the power", "2  ·  Refuse the offer", out bool accept, out bool refuse);
            if (accept || refuse) ChooseStance(accept);
        }
        else
        {
            float width = Mathf.Min(CaptionButtonWidth, actions.width);
            if (DrawCaptionButton(new Rect(actions.center.x - width * 0.5f, actions.y, width, CaptionButtonHeight), "E  ·  Continue"))
                AdvanceMentorDialogue();
        }
    }
}
}
