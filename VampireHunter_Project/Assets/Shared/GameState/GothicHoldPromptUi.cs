using UnityEngine;

/// <summary>
/// Shared dark-gothic radial Hold-E prompt & channeling UI for Blood Essence absorption
/// across Chapter 4 (Guardian Essence) and Chapter 5 (Chapel Blood Essence).
/// </summary>
public static class GothicHoldPromptUi
{
    static Texture2D medallionTex, ringGlowTex, arcTex;
    static int cachedArcBucket = -1;
    static GUIStyle keyStyle, labelStyle, subStyle;

    public static void Draw(Camera cam, Vector3 worldPos, string label, float holdProgress, bool channeling, float channelProgress, Font chineseFont)
    {
        EnsureTextures();
        float p = channeling ? Mathf.Clamp01(channelProgress) : Mathf.Clamp01(holdProgress);
        bool active = channeling || holdProgress > 0.005f;

        float scale = Mathf.Clamp(Screen.width / 2048f, 0.55f, 1.35f);
        float vw = Screen.width / scale;
        float vh = Screen.height / scale;

        Vector2 anchor = new Vector2(vw * 0.5f, vh * 0.64f);
        if (cam)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos + Vector3.up * 0.92f);
            if (sp.z > 0.1f)
                anchor = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
        }

        if (keyStyle == null)
        {
            keyStyle = new GUIStyle
            {
                fontSize = 23,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
        }
        if (subStyle == null)
        {
            subStyle = new GUIStyle
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft
            };
        }
        if (chineseFont)
        {
            labelStyle.font = chineseFont;
            subStyle.font = chineseFont;
        }

        float textW = Mathf.Clamp(labelStyle.CalcSize(new GUIContent(label)).x + 28f, 190f, 380f);
        float medallionSize = 68f;
        float panelW = medallionSize + textW + 26f;
        float panelH = 70f;

        float px = Mathf.Clamp(anchor.x - panelW * 0.5f, 24f, vw - panelW - 24f);
        float py = Mathf.Clamp(anchor.y - panelH - 18f, 130f, vh - panelH - 135f);

        var prevMatrix = GUI.matrix;
        var prevColor = GUI.color;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        // 1. Dark beveled gothic pill backdrop
        Rect pill = new Rect(px + 22f, py + 7f, panelW - 22f, panelH - 14f);
        DrawSolid(new Rect(pill.x - 2f, pill.y - 2f, pill.width + 4f, pill.height + 4f),
            active ? new Color(0.55f, 0.10f, 0.10f, 0.42f + p * 0.35f) : new Color(0.06f, 0.04f, 0.04f, 0.55f));
        DrawSolid(pill, new Color(0.055f, 0.038f, 0.040f, 0.90f));
        DrawBorder(pill, active ? Color.Lerp(new Color(0.74f, 0.24f, 0.18f, 0.92f), new Color(0.95f, 0.74f, 0.34f, 0.98f), p)
            : new Color(0.62f, 0.48f, 0.28f, 0.78f), 1.5f);

        // 2. Pulsing outer halo behind the [ E ] medallion
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (active ? 8.5f : 3.2f));
        float glowSize = medallionSize + (active ? 26f + p * 18f : 14f + pulse * 6f);
        Rect glowRect = new Rect(px + medallionSize * 0.5f - glowSize * 0.5f, py + panelH * 0.5f - glowSize * 0.5f, glowSize, glowSize);
        GUI.color = active
            ? Color.Lerp(new Color(0.95f, 0.16f, 0.16f, 0.52f + pulse * 0.22f), new Color(1.0f, 0.76f, 0.32f, 0.80f), p)
            : new Color(0.82f, 0.14f, 0.16f, 0.24f + pulse * 0.14f);
        GUI.DrawTexture(glowRect, ringGlowTex);

        // 3. Medallion disk + radial fill arc
        Rect medRect = new Rect(px, py + (panelH - medallionSize) * 0.5f, medallionSize, medallionSize);
        GUI.color = Color.white;
        GUI.DrawTexture(medRect, medallionTex);

        if (active && p > 0.01f)
        {
            UpdateArcTexture(p);
            GUI.color = Color.Lerp(new Color(0.98f, 0.22f, 0.18f, 0.98f), new Color(1.0f, 0.84f, 0.42f, 1f), p);
            GUI.DrawTexture(medRect, arcTex);
        }

        // 4. [ E ] key letter inside medallion
        GUI.color = Color.white;
        keyStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(medRect.x + 1f, medRect.y + 1.5f, medRect.width, medRect.height), "E", keyStyle);
        keyStyle.normal.textColor = active ? new Color(1.0f, 0.90f, 0.62f) : new Color(0.93f, 0.88f, 0.78f);
        GUI.Label(medRect, "E", keyStyle);

        // 5. Label & status subline
        float tx = px + medallionSize + 14f;
        Rect titleRect = new Rect(tx, py + 11f, textW, 28f);
        labelStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(titleRect.x + 1.2f, titleRect.y + 1.2f, titleRect.width, titleRect.height), label, labelStyle);
        labelStyle.normal.textColor = active ? new Color(1.0f, 0.92f, 0.78f) : new Color(0.92f, 0.89f, 0.82f);
        GUI.Label(titleRect, label, labelStyle);

        string sub = channeling ? "正在汲取血能与生命……"
            : active ? "保持按住 E ……"
            : "长按 E 汲取生命与血能";
        subStyle.normal.textColor = active ? new Color(0.98f, 0.62f, 0.36f, 0.96f) : new Color(0.74f, 0.64f, 0.50f, 0.88f);
        GUI.Label(new Rect(tx, py + 37f, textW, 20f), sub, subStyle);

        // 6. Sleek crimson-gold progress bar along bottom edge of pill
        if (active)
        {
            Rect barBg = new Rect(pill.x + 42f, pill.yMax - 5f, pill.width - 52f, 3.5f);
            DrawSolid(barBg, new Color(0.18f, 0.08f, 0.08f, 0.85f));
            DrawSolid(new Rect(barBg.x, barBg.y, barBg.width * p, barBg.height),
                Color.Lerp(new Color(0.95f, 0.16f, 0.16f, 0.98f), new Color(1.0f, 0.80f, 0.36f, 0.98f), p));
        }

        GUI.color = prevColor;
        GUI.matrix = prevMatrix;
    }

    static void EnsureTextures()
    {
        if (!medallionTex)
        {
            const int S = 96;
            medallionTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r > 1f) { medallionTex.SetPixel(x, y, Color.clear); continue; }
                Color c;
                if (r > 0.86f)
                {
                    float aa = Mathf.Clamp01((1f - r) / 0.04f);
                    c = new Color(0.56f, 0.42f, 0.24f, 0.92f * aa);
                }
                else if (r > 0.78f)
                {
                    c = new Color(0.14f, 0.06f, 0.06f, 0.96f);
                }
                else
                {
                    float grad = Mathf.Lerp(0.12f, 0.05f, r / 0.78f);
                    c = new Color(grad * 1.15f, grad * 0.75f, grad * 0.78f, 0.95f);
                }
                medallionTex.SetPixel(x, y, c);
            }
            medallionTex.Apply(false, true);
        }

        if (!ringGlowTex)
        {
            const int S = 96;
            ringGlowTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Clamp01(1f - r);
                ringGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * 0.85f));
            }
            ringGlowTex.Apply(false, true);
        }

        if (!arcTex)
            arcTex = new Texture2D(96, 96, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
    }

    static void UpdateArcTexture(float progress)
    {
        int bucket = Mathf.Clamp(Mathf.RoundToInt(progress * 60f), 1, 60);
        if (bucket == cachedArcBucket) return;
        cachedArcBucket = bucket;
        float fill = bucket / 60f;
        const int S = 96;
        float maxAngle = fill * Mathf.PI * 2f;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float u = (x + 0.5f) / S * 2f - 1f;
            // Texture y=0 is bottom in Unity; invert for clockwise from 12 o'clock
            float v = (y + 0.5f) / S * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            if (r < 0.76f || r > 0.98f) { arcTex.SetPixel(x, y, Color.clear); continue; }
            float angle = Mathf.Atan2(u, v); // 0 at top (+v), increases clockwise (+u)
            if (angle < 0f) angle += Mathf.PI * 2f;
            if (angle > maxAngle) { arcTex.SetPixel(x, y, Color.clear); continue; }
            float edge = Mathf.Clamp01(Mathf.Min((r - 0.76f) / 0.04f, (0.98f - r) / 0.04f));
            float tipGlow = Mathf.Clamp01(1f - (maxAngle - angle) / 0.35f);
            float lum = Mathf.Lerp(0.88f, 1.25f, tipGlow);
            arcTex.SetPixel(x, y, new Color(lum, lum, lum, edge));
        }
        arcTex.Apply(false, false);
    }

    static void DrawSolid(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void DrawBorder(Rect r, Color c, float t)
    {
        DrawSolid(new Rect(r.x, r.y, r.width, t), c);
        DrawSolid(new Rect(r.x, r.yMax - t, r.width, t), c);
        DrawSolid(new Rect(r.x, r.y, t, r.height), c);
        DrawSolid(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
}
