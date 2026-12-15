using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector
{
    static readonly Color CaptionGold = new Color(0.91f, 0.75f, 0.50f);
    static readonly Color CaptionInk = new Color(0.035f, 0.022f, 0.021f, 0.94f);

    Texture2D captionShade;
    GUIStyle captionBody, captionSpeaker, captionButton, captionCue, endingTitleStyle;
    string messageSpeaker;

    static int CaptionSize(float at900, int minimum)
    {
        float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
        return Mathf.Max(minimum, Mathf.RoundToInt(at900 * scale));
    }

    void PrepareCaptions()
    {
        if (captionShade == null)
        {
            Font serif = FinaleText.ChineseFont;
            captionBody = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, wordWrap = true, font = serif, padding = new RectOffset()
            };
            captionSpeaker = new GUIStyle(captionBody) { wordWrap = false };
            endingTitleStyle = new GUIStyle(captionSpeaker);
            captionCue = new GUIStyle(captionBody) { font = serif, fontStyle = FontStyle.Bold };
            captionButton = new GUIStyle(captionCue);
            captionButton.normal.textColor = Ivory;
            captionButton.hover.textColor = CaptionGold;
            captionButton.active.textColor = CaptionGold;

            const int width = 96, height = 24;
            captionShade = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Caption edge fade", wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float edgeX = Mathf.Min(x, width - x - 1f) / 15f;
                float edgeY = Mathf.Min(y, height - y - 1f) / 5f;
                float alpha = Mathf.SmoothStep(0f, 1f, edgeX) * Mathf.SmoothStep(0f, 1f, edgeY);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255f * alpha));
            }
            captionShade.SetPixels32(pixels);
            captionShade.Apply(false, true);
        }

        captionBody.fontSize = CaptionSize(36f, 27);
        captionSpeaker.fontSize = CaptionSize(25f, 21);
        captionCue.fontSize = CaptionSize(23f, 19);
        captionButton.fontSize = CaptionSize(19f, 16);
        endingTitleStyle.fontSize = CaptionSize(66f, 32);
    }

    Rect DrawCaption(string speaker, string text, float bottom, int actionRows = 0)
    {
        speaker = FinaleText.T(speaker);
        text = FinaleText.T(text);
        PrepareCaptions();
        float panelWidth = Mathf.Min(Screen.width * 0.92f, captionBody.fontSize * 33f);
        float padding = Mathf.Clamp(panelWidth * 0.075f, 12f, 70f);
        float lineWidth = panelWidth - 2f * padding;
        float lineHeight = Mathf.Ceil(captionBody.CalcHeight(new GUIContent(text), lineWidth)) + 4f;
        float speakerHeight = string.IsNullOrEmpty(speaker) ? 0f : captionSpeaker.lineHeight + 5f;
        float actionHeight = actionRows == 0 ? 0f : actionRows * CaptionButtonHeight + (actionRows - 1) * 7f + 13f;
        float panelHeight = 30f + speakerHeight + lineHeight + actionHeight;
        var panel = new Rect((Screen.width - panelWidth) * 0.5f, Screen.height - bottom - panelHeight, panelWidth, panelHeight);
        TintTexture(panel, captionShade, CaptionInk);

        if (speakerHeight > 0f)
        {
            var name = new Rect(panel.x + padding, panel.y + 13f, lineWidth, speakerHeight);
            float halfName = captionSpeaker.CalcSize(new GUIContent(speaker)).x * 0.5f;
            float rule = Mathf.Clamp(lineWidth * 0.065f, 14f, 46f);
            float left = name.center.x - halfName - 12f;
            float right = name.center.x + halfName + 12f;
            Color softGold = new Color(CaptionGold.r, CaptionGold.g, CaptionGold.b, 0.57f);
            if (left - rule > name.x)
            {
                Fill(new Rect(left - rule, name.center.y, rule, 1f), softGold);
                Fill(new Rect(right, name.center.y, rule, 1f), softGold);
            }
            ShadowLabel(name, speaker, captionSpeaker, CaptionGold);
        }

        var body = new Rect(panel.x + padding, panel.y + 15f + speakerHeight, lineWidth, lineHeight);
        ShadowLabel(body, text, captionBody, Ivory);
        return new Rect(body.x, body.yMax + 13f, body.width, Mathf.Max(0f, actionHeight - 13f));
    }

    float CaptionButtonHeight => CaptionSize(38f, 31);
    float CaptionButtonWidth => Mathf.Max(235f, captionButton.fontSize * 14.5f);
    static int CaptionChoiceRows => Screen.width < 565 ? 2 : 1;

    bool DrawCaptionButton(Rect rect, string label)
    {
        label = FinaleText.T(label);
        bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        Color border = new Color(CaptionGold.r, CaptionGold.g, CaptionGold.b, hovered ? 0.85f : 0.44f);
        Fill(rect, hovered ? new Color(0.18f, 0.12f, 0.08f, 0.96f) : new Color(0.04f, 0.027f, 0.023f, 0.83f));
        Fill(new Rect(rect.x, rect.y, rect.width, 1f), border);
        Fill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
        return GUI.Button(rect, label, captionButton);
    }

    void DrawCaptionChoices(Rect row, string leftLabel, string rightLabel, out bool left, out bool right)
    {
        if (CaptionChoiceRows == 2)
        {
            float stackedWidth = Mathf.Min(CaptionButtonWidth, row.width);
            var button = new Rect(row.center.x - stackedWidth * 0.5f, row.y, stackedWidth, CaptionButtonHeight);
            left = DrawCaptionButton(button, leftLabel);
            button.y += button.height + 7f;
            right = DrawCaptionButton(button, rightLabel);
            return;
        }

        float width = Mathf.Min(CaptionButtonWidth, (row.width - 14f) * 0.5f);
        left = DrawCaptionButton(new Rect(row.center.x - width - 7f, row.y, width, CaptionButtonHeight), leftLabel);
        right = DrawCaptionButton(new Rect(row.center.x + 7f, row.y, width, CaptionButtonHeight), rightLabel);
    }

    static float CaptionInset => Mathf.Max(13f, Screen.height * 0.025f);

    internal string AltarReport()
    {
        var bag = UnifiedGameState.LoadCurrent();
        string line = CourtyardText.Get("Cure fragments  ", "解药碎片  ") + fragmentsCollected + "/3" +
            CourtyardText.Get("   ·   Ash  ×", "   ·   洁净圣灰  ×") + bag.purificationRelics;
        if (fragmentsCollected < 3 && CourtyardSave.HasSelectedRun)
            line += CourtyardText.Get("\nMissing   ", "\n尚缺   ") + bag.MissingVials();
        if (FallenBeforeDialogue)
            line += CourtyardText.Get("\nA permanent fall cannot be reversed.", "\n已永久堕落，无法再净化。");
        return line + CourtyardText.Get("\nSealing the altar ends all travel and ash use.",
            "\n封闭祭坛后，无法返回或使用洁净圣灰。");
    }

    void DrawAltarConfirmation()
    {
        Rect actions = DrawCaption("Final preparations",
            finaleSaveError ?? AltarReport(),
            CaptionInset, CaptionChoiceRows);
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && (chapterCamera == null || !chapterCamera.IsTransitioning);
        DrawCaptionChoices(actions, "E  ·  Seal the route", "Esc  ·  Keep preparing", out bool seal, out bool cancel);
        GUI.enabled = wasEnabled;
        if (seal) TryBeginFinale(player);
        else if (cancel) CancelAltarInspection();
    }

    void DrawFinaleEnding()
    {
        var fullScreen = new Rect(0f, 0f, Screen.width, Screen.height);
        if (endingCinematicQueued)
        {
            Fill(fullScreen, Color.black);
            return;
        }

        if (pendingVictory != null)
        {
            Fill(fullScreen, new Color(0.025f, 0.018f, 0.02f, 0.9f));
            Rect retry = DrawCaption("Victory", finaleSaveError, CaptionInset, 1);
            float retryWidth = Mathf.Min(CaptionButtonWidth, retry.width);
            if (DrawCaptionButton(new Rect(retry.center.x - retryWidth * 0.5f, retry.y, retryWidth, CaptionButtonHeight), "Retry saving"))
                SaveVictory();
            return;
        }

        if (endingCinematic == null || endingCinematic.ShowsEndingCard)
        {
            Fill(fullScreen, Color.black);
            float titleOpacity = endingCinematic == null ? 1f : endingCinematic.TitleOpacity;
            if(endingCinematic==null || !endingCinematic.IsPlaying)
            {
                DrawChronicle();
                return;
            }
            if (titleOpacity > 0f)
            {
                PrepareCaptions();
                ShadowLabel(fullScreen, FinaleText.T(endingTitle), endingTitleStyle, new Color(Ivory.r, Ivory.g, Ivory.b, titleOpacity));
            }
            return;
        }

        PrepareCaptions();
        float bar = Mathf.Max(49f, Screen.height * 0.104f);
        Fill(new Rect(0f, 0f, Screen.width, bar), Color.black);
        Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);

        string subtitle = FinaleText.T(endingCinematic.Subtitle);
        if (!string.IsNullOrEmpty(subtitle))
        {
            float width = Screen.width * 0.88f;
            float height = captionBody.CalcHeight(new GUIContent(subtitle), width);
            var line = new Rect((Screen.width - width) * 0.5f, Screen.height - 12f - height, width, height);
            ShadowLabel(line, subtitle, captionBody, Ivory);
        }

        if (endingCinematic.CanSkip)
        {
            var skip = new Rect(Screen.width - 126f, 9f, 112f, CaptionButtonHeight);
            if (DrawCaptionButton(skip, "Esc  ·  Skip")) endingCinematic.Skip();
        }
        if (endingCinematic.Fade > 0f)
            Fill(fullScreen, new Color(0f, 0f, 0f, endingCinematic.Fade));
    }

    void DrawAltarHint()
    {
        Camera view = Camera.main;
        if (view == null) return;
        Vector3 screen = view.WorldToScreenPoint(preparationAltar.position + Vector3.up * 1.6f);
        if (screen.z <= 0f) return;

        PrepareCaptions();
        DrawPrompt(NeedsMistLoadout ? CourtyardText.Get("L  ·  Equip Blood Mist Dash", "L  ·  装配血雾冲刺") : "E  ·  Final preparations", screen.x, Screen.height - screen.y, Ivory);
    }

    Rect DrawPrompt(string text, float centerX, float centerY, Color color)
    {
        text = FinaleText.T(text);
        var content = new GUIContent(text);
        float width = Mathf.Min(Screen.width - 20f, captionCue.CalcSize(content).x + 42f);
        float textWidth = width - 24f;
        float height = Mathf.Ceil(captionCue.CalcHeight(content, textWidth)) + 14f;
        var rect = new Rect(centerX - width * 0.5f, centerY - height * 0.5f, width, height);
        TintTexture(rect, captionShade, CaptionInk);
        ShadowLabel(new Rect(rect.x + 12f, rect.y + 7f, textWidth, height - 14f), text, captionCue, color);
        return rect;
    }
}
}
