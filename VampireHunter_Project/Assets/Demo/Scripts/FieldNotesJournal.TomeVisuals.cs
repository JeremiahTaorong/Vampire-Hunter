using UnityEngine;

public sealed partial class FieldNotesJournal
{
    Texture2D leatherCoverTex, parchmentLeftTex, parchmentRightTex, pageCurlShadowTex, waxSealTex, candleGlowTex;
    AudioSource tomeAudio;
    AudioClip paperFlipClip;

    float openAnimStart = -10f;
    float closeAnimStart = -10f;
    float flipAnimStart = -10f;
    int flipDirection = 1;
    string lastRenderedSelected = "mission";

    const float HeadLowerDuration = .54f;
    const float OpenAnimDuration = .44f;
    const float CloseTomeDuration = .28f;
    const float CloseTotalDuration = .62f;
    const float FlipAnimDuration = .30f;

    // Book spread geometry on 1600x985 virtual canvas
    static readonly Rect BookOuter = new Rect(112, 86, 1376, 842);
    static readonly Rect LeftPageRect = new Rect(148, 114, 636, 782);
    static readonly Rect RightPageRect = new Rect(816, 114, 636, 782);
    static readonly Rect SpineRect = new Rect(782, 108, 36, 794);

    // Ink & Vellum palette
    static readonly Color InkDark = new Color(.14f, .09f, .06f, .96f);
    static readonly Color InkSepia = new Color(.32f, .22f, .14f, .90f);
    static readonly Color InkFaded = new Color(.44f, .34f, .24f, .82f);
    static readonly Color InkCrimson = new Color(.52f, .10f, .09f, .94f);
    static readonly Color InkGold = new Color(.58f, .40f, .13f, .95f);
    static readonly Color WaxCrimson = new Color(.56f, .09f, .09f, .96f);
    static readonly Color BrassTone = new Color(.64f, .49f, .22f, .95f);

    void TriggerOpenAnimation()
    {
        openAnimStart = Time.realtimeSinceStartup;
        lastRenderedSelected = selected;
        if (tomeDelay <= .01f)
        {
            openRustlePlayed = true;
            PlayPageRustle(.32f);
        }
    }

    void TriggerPageFlip(int dir)
    {
        flipDirection = dir >= 0 ? 1 : -1;
        flipAnimStart = Time.realtimeSinceStartup;
        lastRenderedSelected = selected;
        PlayPageRustle(.24f);
    }

    void PlayPageRustle(float volume)
    {
        if (!tomeAudio)
        {
            tomeAudio = gameObject.AddComponent<AudioSource>();
            tomeAudio.playOnAwake = false;
            tomeAudio.spatialBlend = 0f;
        }
        if (!paperFlipClip)
            paperFlipClip = DemoAudioSynth.Create("Tome Page Rustle", .16f, 210f, .92f, false);
        if (paperFlipClip) tomeAudio.PlayOneShot(paperFlipClip, volume);
    }

    void EnsureBookTextures()
    {
        if (leatherCoverTex) return;
        leatherCoverTex = BuildLeatherTexture(256, 256);
        parchmentLeftTex = BuildParchmentTexture(384, 512, true);
        parchmentRightTex = BuildParchmentTexture(384, 512, false);
        pageCurlShadowTex = BuildCurlShadowTexture(128, 8);
        waxSealTex = BuildWaxSealTexture(96, 96);
        candleGlowTex = BuildCandleGlowTexture(256, 256);
    }

    void ReleaseBookTextures()
    {
        if (leatherCoverTex) { Destroy(leatherCoverTex); leatherCoverTex = null; }
        if (parchmentLeftTex) { Destroy(parchmentLeftTex); parchmentLeftTex = null; }
        if (parchmentRightTex) { Destroy(parchmentRightTex); parchmentRightTex = null; }
        if (pageCurlShadowTex) { Destroy(pageCurlShadowTex); pageCurlShadowTex = null; }
        if (waxSealTex) { Destroy(waxSealTex); waxSealTex = null; }
        if (candleGlowTex) { Destroy(candleGlowTex); candleGlowTex = null; }
        if (paperFlipClip) { Destroy(paperFlipClip); paperFlipClip = null; }
    }

    static Texture2D BuildLeatherTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float nx = x / (float)(w - 1), ny = y / (float)(h - 1);
            float grain = Mathf.PerlinNoise(nx * 24f + 3.1f, ny * 24f + 7.4f) * .06f
                        + Mathf.PerlinNoise(nx * 58f, ny * 58f) * .03f;
            float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
            float vignette = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .14f, edgeDist));
            float bevel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .025f, edgeDist));
            Color c = new Color(
                (.11f + grain * .65f) * (.55f + .45f * vignette),
                (.07f + grain * .45f) * (.55f + .45f * vignette),
                (.055f + grain * .35f) * (.55f + .45f * vignette),
                bevel);
            // Dark blind-tooled perimeter crease (no yellow outer ring)
            float borderDist = Mathf.Abs(edgeDist - .042f);
            if (borderDist < .004f)
            {
                float creaseMask = 1f - borderDist / .004f;
                c = Color.Lerp(c, new Color(.04f, .025f, .02f, 1f), creaseMask * .72f);
            }
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    static Texture2D BuildParchmentTexture(int w, int h, bool leftSide)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float seed = leftSide ? 11.3f : 43.7f;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float nx = x / (float)(w - 1), ny = y / (float)(h - 1);
            float n1 = Mathf.PerlinNoise(nx * 6f + seed, ny * 8f + seed);
            float n2 = Mathf.PerlinNoise(nx * 22f + seed, ny * 26f + seed);
            float fiber = (n1 - .5f) * .08f + (n2 - .5f) * .045f;

            // Foxing spots
            float spot = Mathf.Pow(Mathf.Max(0f, Mathf.PerlinNoise(nx * 9f + seed * 2f, ny * 9f) - .68f) / .32f, 2f);

            // Spine gutter curve: right edge on left page, left edge on right page
            float spineU = leftSide ? (1f - nx) : nx;
            float spineShadow = Mathf.Lerp(.48f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .16f, spineU)));
            // Outer convex page arch highlight
            float arch = 1f + Mathf.Sin(Mathf.Clamp01(spineU) * Mathf.PI) * .06f;

            // Deckled edge wear
            float outerU = leftSide ? nx : (1f - nx);
            float vDist = Mathf.Min(ny, 1f - ny);
            float edgeWear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .05f, Mathf.Min(outerU, vDist)));
            float deckle = Mathf.PerlinNoise(ny * 40f + seed, nx * 40f) * .012f;
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .016f, Mathf.Min(outerU + deckle, vDist + deckle)));

            Color baseVellum = new Color(.87f, .80f, .65f);
            Color stainVellum = new Color(.70f, .59f, .41f);
            Color c = Color.Lerp(baseVellum, stainVellum, spot * .55f + (1f - edgeWear) * .45f);
            c.r = Mathf.Clamp01((c.r + fiber) * spineShadow * arch);
            c.g = Mathf.Clamp01((c.g + fiber * .9f) * spineShadow * arch);
            c.b = Mathf.Clamp01((c.b + fiber * .75f) * spineShadow * arch);
            c.a = alpha;

            // Faint ruled ink line & margin line
            if (spineU > .08f && outerU > .06f)
            {
                float marginDist = Mathf.Abs(ny - .88f);
                if (marginDist < .002f) c = Color.Lerp(c, new Color(.48f, .33f, .20f, alpha), .25f);
            }
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    static Texture2D BuildCurlShadowTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1);
            // Dark shadow band leading into bright curled highlight edge
            float shadow = Mathf.Exp(-Mathf.Pow((u - .42f) / .24f, 2f)) * .52f;
            float highlight = Mathf.Exp(-Mathf.Pow((u - .78f) / .10f, 2f)) * .38f;
            Color c = highlight > shadow
                ? new Color(.96f, .90f, .76f, highlight)
                : new Color(.05f, .03f, .02f, shadow);
            for (int y = 0; y < h; y++) tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    static Texture2D BuildWaxSealTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = (x / (float)(w - 1) - .5f) * 2f;
            float dy = (y / (float)(h - 1) - .5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            float wobble = Mathf.Sin(ang * 5f) * .045f + Mathf.Cos(ang * 8f) * .03f;
            float edge = .86f + wobble;
            float alpha = Mathf.Clamp01((edge - r) * 14f);
            float rim = Mathf.Exp(-Mathf.Pow((r - .58f) / .08f, 2f)) * .22f;
            float sheen = Mathf.Clamp01((-.4f * dx + .5f * dy) * .45f);
            Color c = new Color(.48f + rim + sheen * .18f, .07f + rim * .35f + sheen * .04f, .07f + rim * .25f, alpha);
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    static Texture2D BuildCandleGlowTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = (x / (float)(w - 1) - .5f) * 2f;
            float dy = (y / (float)(h - 1) - .5f) * 2f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float glow = Mathf.Exp(-d * d * 2.2f) * .16f;
            tex.SetPixel(x, y, new Color(.58f, .42f, .24f, glow));
        }
        tex.Apply();
        return tex;
    }

    float OpenProgress() => Mathf.Clamp01((Time.realtimeSinceStartup - openAnimStart - tomeDelay) / OpenAnimDuration);

    float FlipProgress() => Mathf.Clamp01((Time.realtimeSinceStartup - flipAnimStart) / FlipAnimDuration);

    void DrawTomeSpreadAndEffects(out float contentAlpha)
    {
        EnsureBookTextures();

        // Gentle candlelit radial glow behind the tome
        float flicker = .94f + .06f * Mathf.Sin(Time.realtimeSinceStartup * 5.2f) * Mathf.Cos(Time.realtimeSinceStartup * 3.1f);
        GUI.color = new Color(1f, 1f, 1f, flicker);
        GUI.DrawTexture(new Rect(BookOuter.x - 120, BookOuter.y - 90, BookOuter.width + 240, BookOuter.height + 180), candleGlowTex);
        GUI.color = Color.white;

        float openT = OpenProgress();
        float easeOpen = 1f - Mathf.Pow(1f - openT, 3f);

        if (openT < .999f)
        {
            // Opening sequence: cover swings open from right to left across the central spine
            float coverScale = Mathf.Lerp(.52f, 1f, easeOpen);
            float currentW = BookOuter.width * coverScale;
            float currentX = BookOuter.center.x - currentW * .5f;
            float liftY = Mathf.Lerp(28f, 0f, easeOpen);

            // Drop shadow
            StoryUi.Fill(new Rect(currentX + 14, BookOuter.y + 18 + liftY, currentW, BookOuter.height), new Color(0, 0, 0, .55f));

            // Leather cover
            GUI.DrawTexture(new Rect(currentX, BookOuter.y + liftY, currentW, BookOuter.height), leatherCoverTex);

            if (easeOpen < .42f)
            {
                // Closed leather cover face with brass clasp & wax seal swinging away
                float sealAlpha = 1f - Mathf.Clamp01(easeOpen / .38f);
                GUI.color = new Color(1f, 1f, 1f, sealAlpha);
                GUI.DrawTexture(new Rect(currentX + currentW * .5f - 54f, BookOuter.center.y - 54f + liftY, 108f, 108f), waxSealTex);
                StoryUi.Fill(new Rect(currentX + currentW - 32f, BookOuter.center.y - 26f + liftY, 34f, 52f), BrassTone);
                GUI.color = Color.white;
            }
            else
            {
                float pageUnfurl = Mathf.SmoothStep(0f, 1f, (easeOpen - .30f) / .70f);
                float leftW = LeftPageRect.width * Mathf.Lerp(.15f, 1f, pageUnfurl);
                float rightW = RightPageRect.width * Mathf.Lerp(.05f, 1f, pageUnfurl);
                float midX = currentX + currentW * .5f;

                GUI.DrawTexture(new Rect(midX - 18f - leftW, LeftPageRect.y + liftY, leftW, LeftPageRect.height), parchmentLeftTex);
                GUI.DrawTexture(new Rect(midX + 18f, RightPageRect.y + liftY, rightW, RightPageRect.height), parchmentRightTex);
                DrawSpineAndStitches(midX - 18f, SpineRect.y + liftY, SpineRect.height);

                // Moving highlight along unfolding right edge
                GUI.DrawTexture(new Rect(midX + 18f + rightW - 60f, RightPageRect.y + liftY, 72f, RightPageRect.height), pageCurlShadowTex);
            }

            contentAlpha = Mathf.SmoothStep(0f, 1f, (openT - .45f) / .55f);
            return;
        }

        contentAlpha = 1f;

        // Ambient table drop shadow under open leather cover
        StoryUi.Fill(new Rect(BookOuter.x + 12, BookOuter.y + 16, BookOuter.width, BookOuter.height), new Color(0, 0, 0, .62f));

        // Weathered dark leather cover (clean edge without bright outer brackets)
        GUI.DrawTexture(BookOuter, leatherCoverTex);

        // Stacked page thickness edges (left & right)
        for (int i = 3; i >= 1; i--)
        {
            Color edgeCol = new Color(.70f - i * .06f, .62f - i * .06f, .49f - i * .05f, .95f);
            StoryUi.Fill(new Rect(LeftPageRect.x - i * 4f, LeftPageRect.y + i * 2f, 4f, LeftPageRect.height - i * 2f), edgeCol);
            StoryUi.Fill(new Rect(RightPageRect.xMax + (i - 1) * 4f, RightPageRect.y + i * 2f, 4f, RightPageRect.height - i * 2f), edgeCol);
        }

        // Protruding Chapter Bookmark Tabs on the right outer edge
        DrawBookmarkTabs();

        // Left & Right parchment leaves
        GUI.DrawTexture(LeftPageRect, parchmentLeftTex);
        GUI.DrawTexture(RightPageRect, parchmentRightTex);

        // Central stitched spine & hanging crimson silk ribbon
        DrawSpineAndStitches(SpineRect.x, SpineRect.y, SpineRect.height);
        DrawSilkRibbon();
    }

    void DrawPageFlipOverlay()
    {
        float flipT = FlipProgress();
        if (flipT >= .999f) return;

        float ease = Mathf.SmoothStep(0f, 1f, flipT);
        float spineX = SpineRect.center.x;
        float pageW = RightPageRect.width;

        // Sweep edge from right page to left page (forward) or left to right (backward)
        float sweep = flipDirection > 0 ? Mathf.Lerp(1f, -1f, ease) : Mathf.Lerp(-1f, 1f, ease);
        float leafWidth = Mathf.Abs(sweep) * pageW;
        float leafX = sweep >= 0f ? spineX : spineX - leafWidth;

        // Cast shadow under the turning leaf
        float shadowW = Mathf.Max(36f, leafWidth * .38f);
        float shadowX = sweep >= 0f ? leafX - shadowW * .25f : leafX + leafWidth - shadowW * .75f;
        GUI.color = new Color(1f, 1f, 1f, (1f - Mathf.Abs(sweep)) * .85f + .15f);
        GUI.DrawTexture(new Rect(shadowX, RightPageRect.y, shadowW, RightPageRect.height), pageCurlShadowTex);

        // Turning parchment sheet
        if (leafWidth > 4f)
        {
            Texture2D leafTex = sweep >= 0f ? parchmentRightTex : parchmentLeftTex;
            GUI.color = new Color(.98f, .94f, .86f, .94f);
            GUI.DrawTexture(new Rect(leafX, RightPageRect.y - (1f - Mathf.Abs(sweep)) * 6f, leafWidth, RightPageRect.height), leafTex);
            // Crisp curled outer paper highlight
            float edgeX = sweep >= 0f ? leafX + leafWidth - 4f : leafX;
            StoryUi.Fill(new Rect(edgeX, RightPageRect.y - (1f - Mathf.Abs(sweep)) * 6f, 4f, RightPageRect.height),
                new Color(.96f, .91f, .79f, .85f));
        }
        GUI.color = Color.white;
    }

    void DrawSpineAndStitches(float x, float y, float h)
    {
        // Deep leather spine crease
        StoryUi.Fill(new Rect(x, y, 36f, h), new Color(.08f, .05f, .035f, .85f));
        StoryUi.Fill(new Rect(x + 15f, y, 6f, h), new Color(.02f, .01f, .01f, .92f));
        // 4 linen binding stitches
        float[] ratios = { .18f, .38f, .62f, .82f };
        foreach (float r in ratios)
        {
            float sy = y + h * r;
            StoryUi.Fill(new Rect(x + 6f, sy - 2f, 24f, 4f), new Color(.72f, .64f, .48f, .88f));
            StoryUi.Fill(new Rect(x + 5f, sy - 3f, 3f, 6f), new Color(.12f, .08f, .05f, .9f));
            StoryUi.Fill(new Rect(x + 28f, sy - 3f, 3f, 6f), new Color(.12f, .08f, .05f, .9f));
        }
    }

    void DrawSilkRibbon()
    {
        float rx = SpineRect.center.x - 9f;
        float ry = SpineRect.yMax - 6f;
        float sway = Mathf.Sin(Time.realtimeSinceStartup * 1.6f) * 2.5f;
        StoryUi.Fill(new Rect(rx + sway * .3f, ry, 18f, 48f), new Color(.44f, .07f, .08f, .96f));
        StoryUi.Fill(new Rect(rx + 2f + sway * .3f, ry, 2f, 46f), new Color(.65f, .16f, .16f, .55f));
        // Swallowtail notch
        StoryUi.Fill(new Rect(rx + sway * .3f, ry + 48f, 7f, 12f), new Color(.44f, .07f, .08f, .96f));
        StoryUi.Fill(new Rect(rx + 11f + sway * .3f, ry + 48f, 7f, 12f), new Color(.44f, .07f, .08f, .96f));
    }

    void DrawTomeClosingSpread(float closeT)
    {
        EnsureBookTextures();
        float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(closeT), 2.4f);
        float coverScale = Mathf.Lerp(1f, .52f, ease);
        float currentW = BookOuter.width * coverScale;
        float currentX = BookOuter.center.x - currentW * .5f;
        float dropY = Mathf.Lerp(0f, 24f, ease);

        StoryUi.Fill(new Rect(currentX + 12, BookOuter.y + 16 + dropY, currentW, BookOuter.height), new Color(0, 0, 0, .55f * (1f - ease * .3f)));
        GUI.DrawTexture(new Rect(currentX, BookOuter.y + dropY, currentW, BookOuter.height), leatherCoverTex);

        if (ease < .68f)
        {
            float fold = 1f - Mathf.Clamp01(ease / .68f);
            float leftW = LeftPageRect.width * Mathf.Lerp(.12f, 1f, fold);
            float rightW = RightPageRect.width * Mathf.Lerp(.05f, 1f, fold);
            float midX = currentX + currentW * .5f;

            GUI.DrawTexture(new Rect(midX - 18f - leftW, LeftPageRect.y + dropY, leftW, LeftPageRect.height), parchmentLeftTex);
            GUI.DrawTexture(new Rect(midX + 18f, RightPageRect.y + dropY, rightW, RightPageRect.height), parchmentRightTex);
            DrawSpineAndStitches(midX - 18f, SpineRect.y + dropY, SpineRect.height);
            GUI.DrawTexture(new Rect(midX + 18f + rightW - 56f, RightPageRect.y + dropY, 64f, RightPageRect.height), pageCurlShadowTex);
        }
        else
        {
            float sealAlpha = Smooth01(.62f, .96f, ease);
            GUI.color = new Color(1f, 1f, 1f, sealAlpha);
            GUI.DrawTexture(new Rect(currentX + currentW * .5f - 54f, BookOuter.center.y - 54f + dropY, 108f, 108f), waxSealTex);
            GUI.color = Color.white;
        }
    }

    void DrawBookmarkTabs()
    {
        float tabX = RightPageRect.xMax + 10f;
        float tabY = RightPageRect.y + 42f;
        void Tab(string id, string en, string zh, bool active, bool ready = false, bool extraUnread = false)
        {
            DrawSingleTab(tabX, tabY, id, CourtyardText.Get(en, zh), active, HasUnreadIn(id) || extraUnread, ready);
            tabY += 68f;
        }
        Tab("mission", "PROLOGUE", "序章", IsPrologueActiveSection(), PrologueChoicesReady,
            HasUnreadIn("trail") || HasUnreadIn("emblem") || HasUnreadIn("witness"));
        if (ShowCourtyardEntry) Tab("courtyard", "I · COURT", "一 · 庭院", selected == "courtyard", CourtyardChoicesReady);
        if (ShowLibraryEntry) Tab("library", "II · LIBRARY", "二 · 藏书厅", selected == "library", LibraryChoicesReady);
        if (ShowCryptEntry) Tab("crypt", "III · CRYPT", "三 · 墓穴", selected == "crypt");
        if (ShowRitualEntry) Tab("ritual", "IV · RITUAL", "四 · 血祭厅", selected == "ritual");
        if (ShowChapelEntry) Tab("chapel", "V · CHAPEL", "五 · 礼拜堂", selected == "chapel");
        if (ShowThroneEntry) Tab("throne", "FINALE", "终章", selected == "throne");
        if(!chapel)Tab("chart","MAP [M]","地图 [M]",selected=="chart");
        Tab("story", "THE CASE", "剧情解析", selected == "story");
        if (ShowArsenalEntry) Tab("arsenal", "CRAFT", "技艺", selected == "arsenal");
        Tab("elias", "DOSSIER", "档案", IsDossierActiveSection());
    }

    bool IsPrologueActiveSection() =>
        selected == "mission" || selected == "trail" || selected == "emblem" || selected == "witness";

    bool IsDossierActiveSection() =>
        selected == "elias" || selected == "villager" || selected == "village" || selected == "forest" || selected == "castle";

    void DrawSingleTab(float x, float y, string targetId, string label, bool active, bool hasUnread, bool deduceReady)
    {
        float w = active ? 112f : 98f;
        Rect r = new Rect(x - 6f, y, w, 50f);
        bool hover = r.Contains(Event.current.mousePosition);
        Color bg = active ? new Color(.84f, .76f, .59f, .98f)
            : deduceReady ? new Color(.56f, .14f, .12f, .95f)
            : hover ? new Color(.64f, .54f, .38f, .95f)
            : new Color(.44f, .36f, .25f, .92f);

        StoryUi.Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, .45f));
        StoryUi.Fill(r, bg);
        Color tabEdge = new Color(.22f, .15f, .09f, .78f);
        StoryUi.Fill(new Rect(r.x, r.y, r.width, 1.5f), tabEdge);
        StoryUi.Fill(new Rect(r.x, r.yMax - 1.5f, r.width, 1.5f), tabEdge);
        StoryUi.Fill(new Rect(r.xMax - 1.5f, r.y, 1.5f, r.height), tabEdge);

        Color textCol = active ? InkDark : new Color(.94f, .89f, .78f);
        GUI.Label(new Rect(r.x + 10f, r.y + 8f, r.width - 16f, 34f), label,
            StampInk(12, textCol, TextAnchor.MiddleCenter));

        if (deduceReady || hasUnread)
            StoryUi.Fill(new Rect(r.xMax - 12f, r.y + 6f, 7f, 7f), deduceReady ? new Color(.96f, .82f, .42f) : WaxCrimson);

        if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            SelectArticle(targetId);
    }
}
