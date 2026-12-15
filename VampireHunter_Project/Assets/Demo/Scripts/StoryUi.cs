using UnityEngine;

public static class StoryUi
{
    public static readonly Color Gold=new Color(.73f,.58f,.32f);
    public static readonly Color Ink=new Color(.008f,.006f,.004f,.90f);
    public static readonly Color Paper=new Color(.90f,.88f,.81f);
    static Font serif;
    static Texture2D panel, selected, row;
    static readonly System.Collections.Generic.Dictionary<(int, bool, bool, Font), GUIStyle> textStyleCache =
        new System.Collections.Generic.Dictionary<(int, bool, bool, Font), GUIStyle>();
    static GUIStyle diamondMarkerStyle, subtitleStyle;

    public static GUIStyle Text(int size, bool center=false, bool gold=false)
    {
        if(!serif)serif=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Baskerville","Times New Roman","Liberation Serif"},30);
        Font activeFont = CourtyardText.Chinese && CourtyardText.ChineseFont ? CourtyardText.ChineseFont : serif;
        return new GUIStyle(GUI.skin.label){font=activeFont,fontSize=size,wordWrap=true,alignment=center?TextAnchor.UpperCenter:TextAnchor.UpperLeft,padding=new RectOffset(0,0,0,0),normal={textColor=gold?Gold:Paper}};
    }

    static GUIStyle TextCached(int size, bool center = false, bool gold = false, Font customFont = null)
    {
        if (!serif) serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Baskerville", "Times New Roman", "Liberation Serif" }, 30);
        Font activeFont = customFont ? customFont : (CourtyardText.Chinese && CourtyardText.ChineseFont ? CourtyardText.ChineseFont : serif);
        var key = (size, center, gold, activeFont);
        if (!textStyleCache.TryGetValue(key, out var style))
        {
            style = new GUIStyle(GUI.skin.label)
            {
                font = activeFont,
                fontSize = size,
                wordWrap = true,
                alignment = center ? TextAnchor.UpperCenter : TextAnchor.UpperLeft,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = gold ? Gold : Paper }
            };
            textStyleCache[key] = style;
        }
        return style;
    }
    public static void Fill(Rect rect,Color color){var old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old;}
    // Start with a clean style: skin labels may carry a background or a grey text tint.
    // Narration and gameplay subtitles share the same type, colour and fine shadow.
    public static void Subtitle(Rect rect, string copy, float alpha = 1f, Font font = null)
    {
        if (string.IsNullOrWhiteSpace(copy) || alpha <= 0f) return;
        var tint = GUI.color;
        var contentTint = GUI.contentColor;
        bool enabled = GUI.enabled;
        GUI.enabled = true;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        GUI.contentColor = Color.white;
        if (subtitleStyle == null) subtitleStyle = new GUIStyle
        {
            fontSize = 26,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            richText = false
        };
        var style = subtitleStyle;
        style.font = font ? font : (CourtyardText.Chinese ? CourtyardText.ChineseFont : TextCached(26).font);
        style.fontSize = RunStorage.LargeText ? 32 : 26;
        if (style.fontSize > 26)
        {
            var content = new GUIContent(copy);
            while (style.fontSize > 26 && style.CalcHeight(content, rect.width) > rect.height) style.fontSize--;
        }
        style.normal.textColor = new Color(0f, 0f, 0f, .85f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), copy, style);
        style.normal.textColor = Paper;
        GUI.Label(rect, copy, style);
        GUI.enabled = enabled;
        GUI.color = tint;
        GUI.contentColor = contentTint;
    }
    static readonly System.Collections.Generic.Dictionary<string,Texture2D> skins=new System.Collections.Generic.Dictionary<string,Texture2D>();
    static float RoundedDistance(float x,float y,float w,float h,float radius)
    {
        Vector2 q=new Vector2(Mathf.Abs(x-w*.5f)-(w*.5f-radius),Mathf.Abs(y-h*.5f)-(h*.5f-radius));
        return new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-radius;
    }
    // Rasterize at layout resolution, including outside shadow padding. Borders never rely on stretched corner UVs.
    static Texture2D Skin(int w,int h,int kind)
    {
        string key=w+":"+h+":"+kind;Texture2D texture;if(skins.TryGetValue(key,out texture))return texture;
        const int pad=22;texture=new Texture2D(w+pad*2,h+pad*2,TextureFormat.RGBAHalf,false,true);texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
        for(int py=0;py<texture.height;py++)for(int px=0;px<texture.width;px++)
        {
            float x=px-pad+.5f,y=py-pad+.5f,d=RoundedDistance(x,y,w,h,kind==0?9:4);
            float coverage=Mathf.Clamp01(.5f-d);float nx=x/w,ny=y/h;
            float shadow=Mathf.Exp(-Mathf.Max(0,d)*Mathf.Max(0,d)/110f)*.48f;
            Color c=new Color(0,0,0,shadow);
            if(coverage>0)
            {
                float warmth=Mathf.Exp(-Mathf.Pow((nx-.27f)*2.5f,2)-Mathf.Pow((ny-.45f)*1.4f,2));
                bool selected=kind==1;float edge=Mathf.Clamp01(1.6f+d);
                Color fill=selected?new Color(.018f+warmth*.017f,.013f+warmth*.012f,.006f+warmth*.005f,.94f):new Color(.005f+warmth*.008f,.0045f+warmth*.006f,.004f+warmth*.004f,kind==0?.985f:.86f);
                float shine=.55f+.45f*Mathf.Exp(-Mathf.Pow((nx-.22f)*5,2));
                Color border=selected?new Color(.58f*shine,.37f*shine,.12f*shine,.98f):new Color(.065f,.057f,.043f,.78f);
                if(kind==3){fill=new Color(.018f,.017f,.016f,.88f);border=new Color(.10f,.095f,.085f,.65f);}
                c=Color.Lerp(fill,border,kind==2?0:edge);c.a*=coverage;
                if(selected){float light=Mathf.Exp(-Mathf.Pow((y-2)/2.5f,2))*.13f; c.r+=light;c.g+=light*.6f;}
            }
            Color corrected=Color.Lerp(c.linear,c,.15f);corrected.a=c.a;texture.SetPixel(px,texture.height-1-py,corrected);
        }
        texture.Apply();skins.Add(key,texture);return texture;
    }
    static void Frame(Rect rect,int kind){GUI.DrawTexture(new Rect(rect.x-22,rect.y-22,rect.width+44,rect.height+44),Skin(Mathf.RoundToInt(rect.width),Mathf.RoundToInt(rect.height),kind));}
    public static void Panel(Rect rect){Frame(rect,0);}
    public static Rect ConversationPanel()
    {
        float height = Screen.height * 2048f / Screen.width;
        var box = new Rect(170, height - 266, 1708, 204);
        Panel(box);
        GoldLine(new Rect(box.x + 34, box.y, box.width - 68, 3));
        return box;
    }

    public static void InteractionPrompt(Camera camera, Vector3 position, string label, float width = 155f,
        Font font = null)
    {
        if (!camera) return;
        Vector3 screen = camera.WorldToScreenPoint(position);
        if (screen.z < 0f) return;
        float scale = 2048f / Screen.width;
        float x = screen.x * scale, y = (Screen.height - screen.y) * scale;
        var text = TextCached(RunStorage.LargeText ? 24 : 21, false, false, font);
        width = Mathf.Max(width, text.CalcSize(new GUIContent(label)).x + 28);
        var box = new Rect(Mathf.Clamp(x + 35, 24, 2024 - width),
            Mathf.Clamp(y - 85, 24, Screen.height * scale - 72), width, 44);
        Panel(box);
        GUI.Label(new Rect(box.x + 12, box.y + 8, width - 15, 30), label, text);
        Rule(new Rect(x + 12, y - 45, 1, 45));
        Rule(new Rect(x + 12, y - 45, 24, 1));
    }
    public static bool Choice(Rect rect,string label,bool active=false,int icon=-1,Font font=null)
    {
        bool hover=rect.Contains(Event.current.mousePosition);Frame(rect,active||hover?1:2);
        GUIStyle style=Text(rect.width<400?16:24);style.wordWrap=false;
        if (font) style.font = font;
        if(icon>=0)TopicIcon(new Rect(rect.x+30,rect.y+13,28,23),icon);
        float left=icon>=0?85:25;GUI.Label(new Rect(rect.x+left,rect.y+9,rect.width-left-25,rect.height-12),label,style);
        return GUI.Button(rect,GUIContent.none,GUIStyle.none);
    }
    public static bool NoteChoice(Rect rect,string label)
    {
        bool hover=rect.Contains(Event.current.mousePosition);Frame(rect,hover?1:3);
        var symbol=Text(32,true);GUI.Label(new Rect(rect.x+20,rect.y+4,32,40),"◇",symbol);
        var style=new GUIStyle(GUI.skin.label){fontSize=23,wordWrap=false,padding=new RectOffset(0,0,0,0),normal={textColor=Paper}};
        GUI.Label(new Rect(rect.x+74,rect.y+13,rect.width-94,rect.height-13),label,style);return GUI.Button(rect,GUIContent.none,GUIStyle.none);
    }
    static Texture2D ribbon,line;
    public static void GoldLine(Rect rect)
    {
        if(!line){line=new Texture2D(512,24,TextureFormat.RGBA32,false);line.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<24;y++)for(int x=0;x<512;x++){float u=x/511f;float fade=Mathf.Pow(Mathf.Sin(u*Mathf.PI),1.4f);float dy=Mathf.Abs(y-11.5f);float core=Mathf.Exp(-dy*dy/1.2f),halo=Mathf.Exp(-dy*dy/17f)*.32f;float hot=.45f+.55f*Mathf.Exp(-Mathf.Pow((u-.25f)*9,2));line.SetPixel(x,y,new Color(.76f,.57f,.28f,fade*(core+halo)*hot));}line.Apply();}
        GUI.DrawTexture(rect,line);
    }
    static Texture2D sidebarHighlight;
    public static void SidebarHighlight(Rect rect)
    {
        if(!sidebarHighlight){sidebarHighlight=new Texture2D(256,1,TextureFormat.RGBA32,false);sidebarHighlight.wrapMode=TextureWrapMode.Clamp;for(int x=0;x<256;x++)sidebarHighlight.SetPixel(x,0,new Color(.055f,.035f,.016f,.7f*(1-x/255f)));sidebarHighlight.Apply();}
        GUI.DrawTexture(rect,sidebarHighlight);
    }
    public static void ObtainedRibbon(Rect rect)
    {
        if(!ribbon){ribbon=new Texture2D(512,64,TextureFormat.RGBA32,false);ribbon.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<64;y++)for(int x=0;x<512;x++){float u=x/511f;float fade=Mathf.Pow(Mathf.Sin(u*Mathf.PI),.7f);ribbon.SetPixel(x,y,new Color(.012f,.008f,.004f,fade*.83f));}ribbon.Apply();}
        GUI.DrawTexture(rect,ribbon);GoldLine(new Rect(rect.x-30,rect.y-7,rect.width+60,14));GoldLine(new Rect(rect.x-30,rect.y+rect.height-7,rect.width+60,14));
    }
    public static void Stroke(Vector2 a,Vector2 b,Color c,float width=1)
    {
        var saved=GUI.matrix;var delta=b-a;GUI.matrix=saved*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg),Vector3.one);Fill(new Rect(0,0,delta.magnitude,width),c);GUI.matrix=saved;
    }
    public static void TopicIcon(Rect r,int kind)
    {
        if(kind==0){Vector2[] p={new Vector2(0,0),new Vector2(1,0),new Vector2(1,.7f),new Vector2(.4f,.7f),new Vector2(.15f,1),new Vector2(.15f,.7f),new Vector2(0,.7f),Vector2.zero};for(int i=1;i<p.Length;i++)Stroke(r.position+Vector2.Scale(p[i-1],r.size),r.position+Vector2.Scale(p[i],r.size),Paper,1.3f);for(int i=0;i<3;i++)Fill(new Rect(r.x+7+i*6,r.y+7,2,2),Paper);}
        else if(kind==1){Stroke(new Vector2(r.center.x,r.y),new Vector2(r.center.x,r.yMax),Paper,1.5f);Stroke(new Vector2(r.x,r.center.y),new Vector2(r.xMax,r.center.y),Paper,1.5f);Stroke(new Vector2(r.center.x,r.y),new Vector2(r.xMax,r.center.y),Paper,1.5f);}
        else{for(int i=0;i<32;i++){float a=i*Mathf.PI*2/32,b=(i+1)*Mathf.PI*2/32;Stroke(r.center+new Vector2(Mathf.Cos(a)*r.width*.5f,Mathf.Sin(a)*r.height*.35f),r.center+new Vector2(Mathf.Cos(b)*r.width*.5f,Mathf.Sin(b)*r.height*.35f),Paper,1.2f);}for(int i=0;i<16;i++){float a=i*Mathf.PI*2/16,b=(i+1)*Mathf.PI*2/16;Stroke(r.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*5,r.center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*5,Paper,1.2f);}}
    }
    public static void Book(Rect r)
    {
        Vector2[] points={new Vector2(0,.1f),new Vector2(.4f,0),new Vector2(.5f,.12f),new Vector2(.9f,0),new Vector2(1,.1f),new Vector2(1,.85f),new Vector2(.6f,.85f),new Vector2(.5f,1),new Vector2(.4f,.85f),new Vector2(0,.85f),new Vector2(0,.1f)};
        for(int i=1;i<points.Length;i++)Stroke(r.position+Vector2.Scale(points[i-1],r.size),r.position+Vector2.Scale(points[i],r.size),Paper,1.4f);
        Stroke(r.position+new Vector2(r.width*.5f,r.height*.12f),r.position+new Vector2(r.width*.5f,r.height),Paper,1.2f);
    }
    public static void Rule(Rect rect){Fill(rect,new Color(.40f,.36f,.27f,.55f));}

    public readonly struct InspectionModalResult
    {
        public readonly bool PrimaryClicked;
        public readonly bool SecondaryClicked;
        public readonly bool Choice1Clicked;
        public readonly bool Choice2Clicked;
        public readonly bool ClosedClicked;
        public InspectionModalResult(bool primary, bool secondary, bool choice1, bool choice2, bool closed)
        {
            PrimaryClicked = primary;
            SecondaryClicked = secondary;
            Choice1Clicked = choice1;
            Choice2Clicked = choice2;
            ClosedClicked = closed;
        }
    }

    public static Rect InspectionModalRect(float virtualHeight)
    {
        const float w = 1390f;
        float h = Mathf.Min(740f, virtualHeight - 120f);
        return new Rect((2048f - w) * 0.5f, (virtualHeight - h) * 0.5f, w, h);
    }

    public static Rect InspectionViewportRect(float virtualHeight)
    {
        Rect modal = InspectionModalRect(virtualHeight);
        float leftW = Mathf.Round(modal.width * 0.42f);
        return new Rect(modal.x + 26f, modal.y + 26f, leftW - 38f, modal.height - 52f);
    }

    public static bool IsMouseInInspectionViewport()
    {
        float scale = Screen.width / 2048f;
        float vh = Screen.height / scale;
        Rect vp = InspectionViewportRect(vh);
        Vector2 guiMouse = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
        return vp.Contains(guiMouse);
    }

    static void DrawCornerTicks(Rect r, Color c, float len = 14f, float thick = 2f)
    {
        Fill(new Rect(r.x, r.y, len, thick), c);
        Fill(new Rect(r.x, r.y, thick, len), c);
        Fill(new Rect(r.xMax - len, r.y, len, thick), c);
        Fill(new Rect(r.xMax - thick, r.y, thick, len), c);
        Fill(new Rect(r.x, r.yMax - thick, len, thick), c);
        Fill(new Rect(r.x, r.yMax - len, thick, len), c);
        Fill(new Rect(r.xMax - len, r.yMax - thick, len, thick), c);
        Fill(new Rect(r.xMax - thick, r.yMax - len, thick, len), c);
    }

    static bool KeycapButton(Rect rect, string label, bool primary)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        Color bg = primary
            ? (hover ? new Color(0.14f, 0.10f, 0.04f, 0.96f) : new Color(0.08f, 0.06f, 0.03f, 0.92f))
            : (hover ? new Color(0.09f, 0.08f, 0.07f, 0.94f) : new Color(0.045f, 0.040f, 0.036f, 0.88f));
        Color border = primary
            ? new Color(0.73f, 0.58f, 0.32f, hover ? 0.98f : 0.78f)
            : new Color(0.45f, 0.40f, 0.32f, hover ? 0.85f : 0.45f);
        Fill(rect, bg);
        Fill(new Rect(rect.x, rect.y, rect.width, 1f), border);
        Fill(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
        Fill(new Rect(rect.x, rect.y, 1f, rect.height), border);
        Fill(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);

        GUIStyle style = Text(19, false, primary);
        style.wordWrap = false;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = primary ? new Color(0.95f, 0.88f, 0.72f) : Paper;
        GUI.Label(rect, label, style);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    public static InspectionModalResult DrawInspectionModal(
        Texture backdrop,
        Texture preview,
        string eyebrow,
        string badge,
        string title,
        string body,
        string noteLabel,
        string noteText,
        string primaryLabel,
        string secondaryLabel,
        string choice1Label = null,
        string choice2Label = null,
        bool canRotate = true)
    {
        float vh = Screen.height * 2048f / Screen.width;
        if (backdrop)
            GUI.DrawTexture(new Rect(0, 0, 2048f, vh), backdrop, ScaleMode.ScaleAndCrop, false);
        Fill(new Rect(0, 0, 2048f, vh), new Color(0.01f, 0.01f, 0.01f, 0.62f));

        Rect modal = InspectionModalRect(vh);
        Fill(modal, new Color(0.035f, 0.030f, 0.026f, 0.94f));
        Color border = new Color(0.73f, 0.58f, 0.32f, 0.68f);
        Fill(new Rect(modal.x, modal.y, modal.width, 1f), border);
        Fill(new Rect(modal.x, modal.yMax - 1f, modal.width, 1f), border);
        Fill(new Rect(modal.x, modal.y, 1f, modal.height), border);
        Fill(new Rect(modal.xMax - 1f, modal.y, 1f, modal.height), border);
        DrawCornerTicks(modal, Gold);

        // Left 3D specimen viewport
        Rect viewport = InspectionViewportRect(vh);
        Fill(viewport, new Color(0.016f, 0.014f, 0.012f, 0.98f));
        Color vpBorder = new Color(0.73f, 0.58f, 0.32f, 0.22f);
        Fill(new Rect(viewport.x, viewport.y, viewport.width, 1f), vpBorder);
        Fill(new Rect(viewport.x, viewport.yMax - 1f, viewport.width, 1f), vpBorder);
        Fill(new Rect(viewport.x, viewport.y, 1f, viewport.height), vpBorder);
        Fill(new Rect(viewport.xMax - 1f, viewport.y, 1f, viewport.height), vpBorder);

        if (preview)
        {
            Rect texRect = new Rect(viewport.x + 18f, viewport.y + 18f, viewport.width - 36f, viewport.height - 64f);
            GUI.DrawTexture(texRect, preview, ScaleMode.ScaleToFit, true);
        }
        else
        {
            GUIStyle fallback = Text(54, true, true);
            fallback.alignment = TextAnchor.MiddleCenter;
            fallback.normal.textColor = new Color(0.73f, 0.58f, 0.32f, 0.45f);
            GUI.Label(viewport, "◇", fallback);
        }

        if (canRotate && preview)
        {
            GUIStyle hint = Text(16, true, false);
            hint.normal.textColor = new Color(0.70f, 0.67f, 0.59f, 0.72f);
            GUI.Label(new Rect(viewport.x, viewport.yMax - 38f, viewport.width, 26f),
                CourtyardText.Get("Drag to rotate", "拖动旋转检视"), hint);
        }

        // Vertical divider
        float rightX = viewport.xMax + 34f;
        Fill(new Rect(viewport.xMax + 14f, modal.y + 26f, 1f, modal.height - 52f), new Color(0.73f, 0.58f, 0.32f, 0.24f));
        float rightW = modal.xMax - rightX - 36f;

        // Top eyebrow + badge
        GUIStyle eyebrowStyle = Text(17, false, true);
        eyebrowStyle.normal.textColor = new Color(0.78f, 0.64f, 0.38f, 0.95f);
        GUI.Label(new Rect(rightX, modal.y + 34f, rightW - 210f, 26f), "◇  " + eyebrow, eyebrowStyle);

        if (!string.IsNullOrEmpty(badge))
        {
            float badgeW = 205f;
            Rect badgeRect = new Rect(modal.xMax - 36f - badgeW, modal.y + 30f, badgeW, 30f);
            Fill(badgeRect, new Color(0.07f, 0.055f, 0.03f, 0.85f));
            Color bBorder = new Color(0.73f, 0.58f, 0.32f, 0.45f);
            Fill(new Rect(badgeRect.x, badgeRect.y, badgeRect.width, 1f), bBorder);
            Fill(new Rect(badgeRect.x, badgeRect.yMax - 1f, badgeRect.width, 1f), bBorder);
            Fill(new Rect(badgeRect.x, badgeRect.y, 1f, badgeRect.height), bBorder);
            Fill(new Rect(badgeRect.xMax - 1f, badgeRect.y, 1f, badgeRect.height), bBorder);
            GUIStyle badgeStyle = Text(15, true, true);
            badgeStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(badgeRect, badge, badgeStyle);
        }

        // Title
        GUIStyle titleStyle = Text(38, false, false);
        while (titleStyle.fontSize > 24 && titleStyle.CalcHeight(new GUIContent(title), rightW) > 56f)
            titleStyle.fontSize--;
        GUI.Label(new Rect(rightX, modal.y + 78f, rightW, 56f), title, titleStyle);
        float lineY = modal.y + 140f;
        GoldLine(new Rect(rightX, lineY, rightW, 10f));

        // Body text
        bool hasChoices = !string.IsNullOrEmpty(choice1Label) && !string.IsNullOrEmpty(choice2Label);
        float bottomReserve = hasChoices ? 132f : 86f;
        bool hasNote = !string.IsNullOrEmpty(noteText);
        float noteReserve = hasNote ? 156f : 0f;
        float bodyY = lineY + 24f;
        float bodyMaxH = modal.yMax - bottomReserve - noteReserve - bodyY - 14f;
        GUIStyle bodyStyle = Text(RunStorage.LargeText ? 29 : 23, false, false);
        while (bodyStyle.fontSize > 17 && bodyStyle.CalcHeight(new GUIContent(body), rightW) > bodyMaxH)
            bodyStyle.fontSize--;
        GUI.Label(new Rect(rightX, bodyY, rightW, bodyMaxH), body, bodyStyle);

        // Integrated note block with 2px gold vertical bar
        if (hasNote)
        {
            float noteY = modal.yMax - bottomReserve - 142f;
            Rect noteBox = new Rect(rightX, noteY, rightW, 126f);
            Fill(noteBox, new Color(0.06f, 0.05f, 0.038f, 0.65f));
            Fill(new Rect(noteBox.x, noteBox.y, 3f, noteBox.height), Gold);
            GUIStyle nLabel = Text(16, false, true);
            GUI.Label(new Rect(noteBox.x + 18f, noteBox.y + 12f, noteBox.width - 30f, 24f), noteLabel, nLabel);
            GUIStyle nBody = Text(RunStorage.LargeText ? 24 : 19, false, false);
            nBody.normal.textColor = new Color(0.84f, 0.81f, 0.74f, 0.92f);
            float nAvail = noteBox.height - 46f;
            while (nBody.fontSize > 15 && nBody.CalcHeight(new GUIContent(noteText), noteBox.width - 32f) > nAvail)
                nBody.fontSize--;
            GUI.Label(new Rect(noteBox.x + 18f, noteBox.y + 40f, noteBox.width - 32f, nAvail), noteText, nBody);
        }

        // Bottom action bar
        bool primaryClicked = false, secondaryClicked = false, choice1Clicked = false, choice2Clicked = false;
        float btnY = modal.yMax - 72f;
        if (hasChoices)
        {
            float cW = (rightW - 16f) * 0.5f;
            choice1Clicked = KeycapButton(new Rect(rightX, btnY - 54f, cW, 44f), choice1Label, true);
            choice2Clicked = KeycapButton(new Rect(rightX + cW + 16f, btnY - 54f, cW, 44f), choice2Label, false);
        }
        float secW = 176f;
        float priW = string.IsNullOrEmpty(primaryLabel) ? 0f : Mathf.Max(190f, primaryLabel.Length * 16f + 44f);
        Rect secRect = new Rect(modal.xMax - 36f - secW, btnY, secW, 44f);
        secondaryClicked = KeycapButton(secRect, secondaryLabel, false);
        if (!string.IsNullOrEmpty(primaryLabel))
        {
            Rect priRect = new Rect(secRect.x - 16f - priW, btnY, priW, 44f);
            primaryClicked = KeycapButton(priRect, primaryLabel, true);
        }

        bool closed = GUI.Button(new Rect(modal.xMax - 34f, modal.y + 8f, 26f, 26f), "×", Text(22, true));
        return new InspectionModalResult(primaryClicked, secondaryClicked, choice1Clicked, choice2Clicked, closed);
    }

    public static void DrawWorldDiamondMarker(Camera cam, Vector3 worldPos, Font font = null)
    {
        if (!cam) return;
        Vector3 sp = cam.WorldToScreenPoint(worldPos + Vector3.up * 1.45f);
        if (sp.z <= 0f) return;

        float scale = Screen.width / 2048f;
        float vx = sp.x / scale;
        float vy = (Screen.height - sp.y) / scale;
        Font activeFont = font ? font : (CourtyardText.Chinese && CourtyardText.ChineseFont ? CourtyardText.ChineseFont : serif);
        if (diamondMarkerStyle == null)
            diamondMarkerStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        if (diamondMarkerStyle.font != activeFont) diamondMarkerStyle.font = activeFont;
        Color old = GUI.color;
        GUI.color = new Color(.85f, .82f, .72f, .70f);
        GUI.Label(new Rect(vx - 30f, vy - 20f, 60f, 40f), "◇", diamondMarkerStyle);
        GUI.color = old;
    }
}

// Captures the actual scene model, with no imported portrait artwork.
public sealed class StoryModelImage : System.IDisposable
{
    public RenderTexture Image {get;private set;}
    GameObject root;
    public StoryModelImage(Transform source,bool portrait)
    {
        root=new GameObject("Story model portrait staging");root.SetActive(false);root.transform.position=new Vector3(1500,1500,1500);
        var clone=Object.Instantiate(source.gameObject,root.transform);clone.transform.localPosition=Vector3.zero;clone.transform.localRotation=Quaternion.identity;
        foreach(var m in clone.GetComponentsInChildren<MonoBehaviour>(true))m.enabled=false;
        foreach(var c in clone.GetComponentsInChildren<Collider>(true))c.enabled=false;
        foreach(var a in clone.GetComponentsInChildren<Animator>(true))a.enabled=false;
        foreach(var l in clone.GetComponentsInChildren<Light>(true))l.enabled=false;
        foreach(var tr in clone.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=30;
        var renderers=clone.GetComponentsInChildren<Renderer>();Bounds b=new Bounds(root.transform.position,Vector3.one);
        if(renderers.Length>0){b=renderers[0].bounds;foreach(var renderer in renderers)b.Encapsulate(renderer.bounds);}
        var cameraGo=new GameObject("Model image camera",typeof(Camera));cameraGo.transform.SetParent(root.transform,false);var camera=cameraGo.GetComponent<Camera>();
        Vector3 focus=b.center;
        if(portrait)focus=b.center+Vector3.up*b.size.y*.36f;
        camera.transform.position=focus+new Vector3(portrait?.30f:0,portrait?.04f:0,portrait?1.8f:-3f);camera.transform.LookAt(focus);
        camera.orthographic=true;camera.orthographicSize=portrait?Mathf.Max(.28f,b.size.y*.14f):Mathf.Max(b.size.y*.65f,b.size.x*.65f);
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.cullingMask=1<<30;camera.nearClipPlane=.01f;camera.farClipPlane=10;
        var lightGo=new GameObject("Portrait warm key",typeof(Light));lightGo.transform.SetParent(root.transform,false);lightGo.transform.rotation=Quaternion.Euler(30,140,0);var light=lightGo.GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.4f;light.color=new Color(1,.86f,.69f);light.cullingMask=1<<30;
        Image=new RenderTexture(portrait?512:256,portrait?640:256,24,RenderTextureFormat.ARGB32);camera.targetTexture=Image;
        root.SetActive(true);camera.Render();root.SetActive(false);
    }
    public void Dispose(){if(root)Object.Destroy(root);if(Image){Image.Release();Object.Destroy(Image);}Image=null;}
}
