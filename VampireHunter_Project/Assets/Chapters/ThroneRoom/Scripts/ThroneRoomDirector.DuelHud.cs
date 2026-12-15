using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector
{
    static readonly Color Gold = new Color(0.92f, 0.77f, 0.52f);
    static readonly Color Ivory = new Color(0.96f, 0.92f, 0.84f);
    static readonly Color Blood = new Color(0.60f, 0.09f, 0.15f);
    static readonly Color Steel = new Color(0.49f, 0.66f, 0.84f);
    static readonly Color Track = new Color(0.09f, 0.08f, 0.09f, 0.94f);

    GUIStyle duelTitle, duelSubtitle, duelVitals;
    Texture2D edgeShade;
    float fightViewStarted = -1f;
    float bossHealthTrail, trailDelay, damageShade;
    int lastBossHealth, lastPlayerHealth;
    ThroneRoomBoss.Phase lastPhase;
    bool DeflectPromptVisible => boss != null && boss.ParryFocusActive && player != null && player.CanParry;

    void LateUpdate()
    {
        if (stage != ChapterStage.BossFight || boss == null)
        {
            fightViewStarted = -1f;
            return;
        }

        bool entering = fightViewStarted < 0f;
        if (entering) fightViewStarted = Time.unscaledTime;
        if (entering || boss.CurrentPhase != lastPhase || boss.CurrentHealth > lastBossHealth)
            bossHealthTrail = boss.CurrentHealth;
        else if (boss.CurrentHealth < lastBossHealth)
            trailDelay = 0.22f;

        trailDelay -= Time.unscaledDeltaTime;
        if (trailDelay <= 0f)
            bossHealthTrail = Mathf.MoveTowards(bossHealthTrail, boss.CurrentHealth, 75f * Time.unscaledDeltaTime);
        lastBossHealth = boss.CurrentHealth;
        lastPhase = boss.CurrentPhase;

        if (player == null) return;
        if (entering || player.health > lastPlayerHealth) damageShade = 0f;
        else if (player.health < lastPlayerHealth)
            damageShade = Mathf.Clamp((lastPlayerHealth - player.health) / 36f, 0.24f, 0.68f);
        damageShade = Mathf.MoveTowards(damageShade, 0f, 2.8f * Time.unscaledDeltaTime);
        lastPlayerHealth = player.health;
    }

    void DrawDuelHud(float width, float height, float scale)
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureDuelHud();
        float middle = width * 0.5f;
        float age = Time.unscaledTime - fightViewStarted;
        bool bloodForm = boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening;
        var screen = new Rect(0f, 0f, width, height);
        TintTexture(screen, edgeShade, new Color(0.025f, 0.012f, 0.02f, 0.58f));
        if (damageShade > 0f)
            TintTexture(screen, edgeShade, new Color(0.83f, 0.06f, 0.10f, damageShade));

        float barWidth = Mathf.Min(630f, width - 80f);
        Rect healthRect = new Rect(middle - barWidth * 0.5f, 69f, barWidth, 12f);
        DrawCombatMeter(healthRect, boss.CurrentHealth, boss.MaximumHealth, Blood, bossHealthTrail);
        Fill(new Rect(healthRect.x - 4f, 67f, 2f, 16f), Gold);
        Fill(new Rect(healthRect.xMax + 2f, 67f, 2f, 16f), Gold);
        ShadowLabel(new Rect(middle - 230f, 24f, 460f, 38f), FinaleText.T("ELIAS VOSS"), duelTitle, Ivory);
        ShadowLabel(new Rect(middle - 215f, 84f, 430f, 23f),
            FinaleText.T(bloodForm ? "BLOOD SOURCE AWAKENING" : "HUNTER’S LEGACY"), duelSubtitle, Gold);
        Fill(new Rect(middle - 11f, 111f, 8f, 3f), bloodForm ? Track : Gold);
        Fill(new Rect(middle + 3f, 111f, 8f, 3f), bloodForm ? Gold : new Color(0.56f, 0.43f, 0.28f, 0.55f));

        if (chapterCamera != null && chapterCamera.IsLocked && age > 1f)
            DrawDuelReticle(scale);
    }

    void DrawCombatPrompts(float hudScale)
    {
        if (Event.current.type != EventType.Repaint) return;
        PrepareCaptions();
        if (DeflectPromptVisible)
        {
            DrawPrompt("RMB  ·  Deflect", Screen.width * 0.5f, Screen.height * 0.65f, CaptionGold);
            if (boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening) return;
        }

        float centerX = Screen.width * 0.5f;
        float centerY = 116f * hudScale + captionCue.lineHeight * 1.4f;
        if (boss.CurrentPhase == ThroneRoomBoss.Phase.BloodAwakening && player != null)
        {
            DrawBloodAwakeningGuide(centerX, centerY);
            return;
        }

        if (boss.IsVulnerable) DrawPrompt("LMB  ·  Attack now", centerX, centerY, CaptionGold);
    }

    void DrawBloodAwakeningGuide(float centerX, float centerY)
    {
        if (boss.PlayerInBloodRainWarning)
        {
            DrawPrompt("Space  ·  Dodge out of the red circle", centerX, centerY, CaptionGold);
            return;
        }

        if (boss.IsLocked)
        {
            if (player.blood < ThroneRoomPlayer.BloodDashCost)
            {
                int seconds = Mathf.CeilToInt(boss.BloodLockRechargeRemaining);
                DrawPrompt($"Blood Mist Dash recharges in {seconds}s", centerX, centerY, Ivory);
                return;
            }

            Vector3 position = player.transform.position;
            Vector3 marker = boss.BloodLockGuidePoint(position);
            Vector3 offset = Vector3.ProjectOnPlane(marker - position, Vector3.up);
            bool close = offset.sqrMagnitude < player.bloodDashDistance * player.bloodDashDistance * 0.68f;
            bool onLine = Mathf.Abs(offset.z) < 0.16f && Mathf.Abs(offset.x) < 0.7f;
            string lockCue = onLine ? "Step off the line, then dash across" : "Move closer to the red line";
            if (close && !onLine) lockCue = "WASD + C  ·  Dash across the red line";
            Rect cue = DrawPrompt(lockCue, centerX, centerY, Ivory);
            if (close && !onLine) DrawBloodLockMarker(marker, cue.yMax);
            return;
        }

        float timeLeft = boss.BloodLockExposureRemaining;
        if (timeLeft > 0f)
        {
            Color accent = timeLeft > 2f ? CaptionGold : new Color(1f, 0.53f, 0.32f);
            Vector3 towardElias = Vector3.ProjectOnPlane(boss.transform.position - player.transform.position, Vector3.up);
            float meleeRange = player.attackRange + 0.15f;
            string attackCue = boss.IsAttacking ? "Space  ·  Dodge, then counter"
                : towardElias.sqrMagnitude <= meleeRange * meleeRange ? "LMB  ·  Attack Elias" : "Close in, then left-click";
            Rect area = DrawPrompt($"{FinaleText.T(attackCue)}  ·  {Mathf.CeilToInt(timeLeft)}s", centerX, centerY, accent);
            var bar = new Rect(area.x + 24f, area.yMax - 3f, area.width - 48f, 2f);
            Fill(bar, Track);
            bar.width *= boss.BloodLockExposureProgress;
            Fill(bar, accent);
            return;
        }

        string action = boss.IsVulnerable ? "LMB  ·  Attack now" : "Space  ·  Dodge the next attack";
        DrawPrompt(action, centerX, centerY, boss.IsVulnerable ? CaptionGold : Ivory);
    }

    void DrawBloodLockMarker(Vector3 point, float guideBottom)
    {
        Camera camera = Camera.main;
        if (camera == null) return;
        Vector3 screen = camera.WorldToScreenPoint(point + Vector3.up * 0.32f);
        float y = Screen.height - screen.y;
        if (screen.z <= 0f || screen.x < 42f || screen.x > Screen.width - 42f
            || y < guideBottom + captionCue.lineHeight || y > Screen.height * 0.77f) return;
        DrawPrompt("C", screen.x, y, CaptionGold);
    }

    void DrawDuelReticle(float scale)
    {
        Camera main = Camera.main;
        if (main == null) return;
        Vector3 screen = main.WorldToScreenPoint(boss.transform.position + Vector3.up * 1.28f);
        if (screen.z <= 0f) return;
        float x = screen.x / scale;
        float y = (Screen.height - screen.y) / scale;
        Color cue = boss.IsLocked ? new Color(1f, 0.42f, 0.40f, 0.9f) : new Color(1f, 0.89f, 0.70f, 0.85f);
        Fill(new Rect(x - 11f, y - 0.75f, 5f, 1.5f), cue);
        Fill(new Rect(x + 6f, y - 0.75f, 5f, 1.5f), cue);
        Fill(new Rect(x - 1f, y - 1f, 2f, 2f), cue);
    }

    void EnsureDuelHud()
    {
        if (edgeShade != null) return;
        duelTitle = new GUIStyle(GUI.skin.label)
        {
            font = FinaleText.ChineseFont, alignment = TextAnchor.MiddleCenter, fontSize = 31, fontStyle = FontStyle.Bold
        };
        duelSubtitle = new GUIStyle(duelTitle) { fontSize = 15, fontStyle = FontStyle.Normal, wordWrap = true };
        duelVitals = new GUIStyle(duelSubtitle) { alignment = TextAnchor.MiddleLeft };

        const int size = 96;
        edgeShade = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = Mathf.Abs(2f * x / (size - 1) - 1f);
            float v = Mathf.Abs(2f * y / (size - 1) - 1f);
            float distance = Mathf.Sqrt(0.62f * u * u + v * v);
            float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.57f, 1.22f, distance));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * shade));
        }
        edgeShade.SetPixels32(pixels);
        edgeShade.Apply(false, true);
    }

    static void DrawCombatMeter(Rect rect, float value, float max, Color fill, float trail = 0f)
    {
        Fill(rect, Track);
        float length = rect.width * Mathf.Clamp01(value / Mathf.Max(1f, max));
        float trailLength = rect.width * Mathf.Clamp01(trail / Mathf.Max(1f, max));
        if (trailLength > length)
            Fill(new Rect(rect.x, rect.y, trailLength, rect.height), Gold);
        if (length > 0f)
        {
            Fill(new Rect(rect.x, rect.y, length, rect.height), fill);
            Fill(new Rect(rect.x, rect.y, length, 1f), Color.Lerp(fill, Ivory, 0.46f));
        }
        Fill(new Rect(rect.x, rect.yMax, rect.width, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.48f));
    }

    static void ShadowLabel(Rect rect, string text, GUIStyle style, Color color)
    {
        Rect shadow = rect;
        shadow.y += 2f;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.94f);
        GUI.Label(shadow, text, style);
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }

    static void Fill(Rect rect, Color color) => TintTexture(rect, Texture2D.whiteTexture, color);

    static void TintTexture(Rect rect, Texture2D texture, Color tint)
    {
        Color previous = GUI.color;
        GUI.color = tint;
        GUI.DrawTexture(rect, texture);
        GUI.color = previous;
    }

    void OnDestroy()
    {
        if (edgeShade != null) Destroy(edgeShade);
        if (captionShade != null) Destroy(captionShade);
    }
}
}
