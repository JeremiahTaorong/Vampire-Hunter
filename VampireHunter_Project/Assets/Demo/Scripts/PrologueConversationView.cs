using UnityEngine;

public partial class PrologueNarrative
{
    StoryModelImage portrait, obtainedImage;
    DemoInteractable nearby;
    DemoInteractable[] cachedClues;
    DemoMovement cachedMovement;
    DemoCamera conversationCamera;

    DemoInteractable[] Clues => cachedClues ?? (cachedClues = FindObjectsOfType<DemoInteractable>(true));
    DemoMovement Movement => cachedMovement ? cachedMovement : (cachedMovement = GetComponent<DemoMovement>());
    VillagerGesture witnessGesture;
    bool conversationOpen;
    AudioSource testimony;
    void VoiceLine(int cue)
    {
        if(!testimony) testimony=VampireHunter.Finale.ThroneRoomVoice.MakeSource(transform,"Witness conversation");
        testimony.Stop();
        testimony.clip=Resources.Load<AudioClip>("Spoken/Case"+cue);
        testimony.volume=.94f;
        if(testimony.clip){ChapterScore.Speaking(testimony);testimony.Play();}
    }

    static readonly string[] TopicLabels =
    {
        "What happened last night?",
        "Where did they take them?",
        "You said another hunter was here."
    };

    void BeginConversation(DemoInteractable witness)
    {
        conversationOpen = true;
        VoiceLine(heard[0] && heard[1] && heard[2]?25:24);
        witnessGesture = witness ? witness.GetComponentInChildren<VillagerGesture>() : FindObjectOfType<VillagerGesture>();
        var movement = GetComponent<DemoMovement>();
        if (witnessGesture && movement.UsesOrbitControls &&
            movement.viewCamera.TryGetComponent(out conversationCamera))
        {
            witnessGesture.BeginConversation(investigation.HasWitness);
            conversationCamera.BeginConversationShot(witnessGesture);
            if (movement.Combat) movement.Combat.Hunter.StandForConversation(witnessGesture.transform.position);
        }
    }

    void EndConversation()
    {
        conversationOpen = false;
        if(testimony)testimony.Stop();
        if (conversationCamera) conversationCamera.EndConversationShot();
        if (witnessGesture) witnessGesture.EndConversation();
        conversationCamera = null;
        witnessGesture = null;
    }

    void ReadConversationInput()
    {
        if (topic >= 0)
        {
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return))
            {
                AdvanceConversation();
                blockFrame = Time.frameCount + 1;
            }
            return;
        }

        for (int i = 0; i < TopicLabels.Length; i++)
        {
            if (!Input.GetKeyDown(KeyCode.Alpha1 + i) && !Input.GetKeyDown(KeyCode.Keypad1 + i)) continue;
            SelectTopic(i);
            break;
        }
    }

    void FrameSpeaker()
    {
        if (topic < 0) return;
        int cue=topic*6+line;
        if(topic==2 && line>=4)cue=line<7?16+(line-4)*2+(emblemAtConversation?0:1):22+line-7;
        VoiceLine(cue);
        if (conversationCamera)
            conversationCamera.ShowConversationSpeaker(words[topic][line].StartsWith("You|", System.StringComparison.Ordinal));
        if (topic == 1 && line == 1 && witnessGesture) witnessGesture.PointToCastle(false);
    }

    void ReturnToTopics()
    {
        topic = -1;
        if(testimony)testimony.Stop();
        if(heard[0] && heard[1] && heard[2])VoiceLine(25);
        if (conversationCamera) conversationCamera.ShowConversationSpeaker(false);
    }
    float obtainedAt=-100;
    string obtainedTitle="";
    public bool IsConversation => panel==1;
    void AdvanceConversation()
    {
        if (topic < 0) return;
        nextLine[topic] = ++line;
        if (line < words[topic].Length)
        {
            FrameSpeaker();
            return;
        }

        heard[topic] = true;
        nextLine[topic] = 0;
        ReturnToTopics();
        if (!investigation.HasWitness && heard[0] && heard[1] && heard[2])
        {
            investigation.Record("witness");
            if (witnessGesture) witnessGesture.PointToCastle(true);
        }
    }

    void SelectTopic(int index)
    {
        topic = index;
        line = heard[index] ? 0 : nextLine[index];
        FrameSpeaker();
    }

    void PreparePortrait()
    {
        if (portrait == null && witnessGesture && witnessGesture.animator)
            portrait = new StoryModelImage(witnessGesture.animator.transform, true);
    }
    public void Obtained(DemoInteractable item)
    {
        if(item.clueId!="emblem")return;
        obtainedAt=Time.unscaledTime;obtainedTitle=CourtyardText.Get("Collected: Silver Hunter's Cross","已收录证物：银质猎人十字章");
        obtainedImage?.Dispose();var inspection=item.GetComponent<EvidenceInspection>();
        if(inspection&&inspection.displayModel)obtainedImage=new StoryModelImage(inspection.displayModel,false);
    }
    bool IsInteractionCompleted(DemoInteractable clue)
    {
        if (!clue) return true;
        return clue.clueId switch
        {
            "emblem" => clue.examined || (investigation && investigation.HasEvidence),
            "trail" => clue.examined || (investigation && investigation.HasTrail),
            "witness" => investigation && investigation.HasWitness,
            "mentor" => flow && flow.Current == DemoPrologueFlow.Stage.Complete,
            _ => clue.examined
        };
    }

    void UpdateWorldPrompt()
    {
        if(panel!=0||EvidenceInspection.IsOpen||FieldNotesJournal.IsOpen)return;
        nearby=null;float best=float.MaxValue;
        foreach(var clue in Clues)
        {
            if (!clue || !clue.isActiveAndEnabled || IsInteractionCompleted(clue)) continue;
            if (clue.clueId == "mentor")
            {
                if (!Movement.UsesOrbitControls || flow.Current != DemoPrologueFlow.Stage.MentorClue) continue;
            }
            else if(clue.clueId!="emblem"&&clue.clueId!="trail"&&clue.clueId!="witness")continue;
            float distance=Vector3.Distance(transform.position,clue.transform.position);
            if(distance<=clue.range&&distance<best){best=distance;nearby=clue;}
        }
        if(nearby&&Input.GetKeyDown(KeyCode.E)){Movement.TakeManualControl();nearby.Activate();blockFrame=Time.frameCount+1;}
    }
    void DrawPickup()
    {
        if (DemoPauseMenu.IsOpen || FieldNotesJournal.IsOpen) return;
        if(Time.unscaledTime-obtainedAt<5 && !EvidenceInspection.IsOpen)
        {
            float y=Screen.height*2048f/Screen.width*.76f;
            StoryUi.ObtainedRibbon(new Rect(450,y,525,70));
            if(obtainedImage!=null)GUI.DrawTexture(new Rect(478,y-8,78,87),obtainedImage.Image,ScaleMode.ScaleToFit,true);
            GUI.Label(new Rect(585,y+25,375,40),obtainedTitle,StoryUi.Text(20));
        }
        if(panel==0&&!EvidenceInspection.IsOpen)
        {
            var cam = Movement.viewCamera;
            foreach (var clue in Clues)
            {
                if (!clue || !clue.isActiveAndEnabled || IsInteractionCompleted(clue)) continue;
                if (clue.clueId == "mentor")
                {
                    if (!Movement.UsesOrbitControls || flow.Current != DemoPrologueFlow.Stage.MentorClue) continue;
                }
                else if (clue.clueId != "emblem" && clue.clueId != "trail" && clue.clueId != "witness") continue;

                float dist = Vector3.Distance(transform.position, clue.transform.position);
                if (dist > 22f) continue;
                StoryUi.DrawWorldDiamondMarker(cam, clue.transform.position);
            }
            if(nearby&&!IsInteractionCompleted(nearby))
            {
                StoryUi.InteractionPrompt(cam,
                    nearby.transform.position + Vector3.up * .6f, nearby.clueId switch
                    {
                        "witness" => CourtyardText.Get("[ E ]  Speak", "[ E ]  交谈"),
                        "trail" => CourtyardText.Get("[ E ]  Examine", "[ E ]  调查"),
                        "mentor" => CourtyardText.Get("[ E ]  Read mark", "[ E ]  查看刻记"),
                        _ => nearby.examined ? CourtyardText.Get("[ E ]  Inspect", "[ E ]  查看") : CourtyardText.Get("[ E ]  Pick up", "[ E ]  拾取")
                    });
            }
        }
    }
    void DrawConversation()
    {
        Rect box = StoryUi.ConversationPanel();

        float textX = box.x + 36;
        if (!conversationCamera)
        {
            PreparePortrait();
            if (portrait != null)
            {
                GUI.DrawTexture(new Rect(textX, box.y + 9, 160, 178), portrait.Image, ScaleMode.ScaleToFit, true);
                textX += 174;
            }
        }

        string speaker = CourtyardText.Get("WITNESS", "幸存者");
        string speech = heard[0] && heard[1] && heard[2]
            ? CourtyardText.Get("That's all I saw from the ditch. God help whoever they took.", "我在沟里看到的就这些了。愿上天保佑被抓走的人。")
            : CourtyardText.Get("You from the Order? Keep your voice down. They still come down from the ridge after dark.", "你是教团的人？小声点。天黑后它们还会从山脊下来。");
        if (topic >= 0)
        {
            string[] entry = words[topic][line].Split('|');
            speaker = entry[0] == "You" ? CourtyardText.Get("HUNTER", "猎人") : CourtyardText.Get("WITNESS", "幸存者");
            speech = entry[1];
        }

        float optionsX = box.xMax - 610;
        float textWidth = optionsX - textX - 55;
        GUI.Label(new Rect(textX, box.y + 23, textWidth, 26), speaker, StoryUi.Text(20, false, true));
        StoryUi.Rule(new Rect(textX, box.y + 54, 125, 1));
        var subtitle = StoryUi.Text(31);
        while (subtitle.fontSize > 22 && subtitle.CalcHeight(new GUIContent(speech), textWidth) > 116)
            subtitle.fontSize--;
        GUI.Label(new Rect(textX, box.y + 66, textWidth, 116), speech, subtitle);
        StoryUi.Rule(new Rect(optionsX - 25, box.y + 23, 1, 158));

        Rect choice = new Rect(optionsX, box.y + 19, 550, 46);
        string[] topicsZh = { "昨晚发生了什么？", "它们把人带去哪了？", "你说还有另一位猎人在场。" };
        if (topic < 0)
        {
            for (int i = 0; i < TopicLabels.Length; i++)
            {
                string label = $"{i + 1}   {(CourtyardText.Chinese ? topicsZh[i] : TopicLabels[i])}" + (heard[i] ? "  ✓" : "");
                if (StoryUi.Choice(choice, label)) SelectTopic(i);
                choice.y += 53;
            }
        }
        else
        {
            if (StoryUi.Choice(choice, CourtyardText.Get("Continue    [ E ]", "继续    [ E ]"), true)) AdvanceConversation();
            choice.y += 53;
            if (StoryUi.Choice(choice, CourtyardText.Get("Ask something else", "询问其他问题"))) ReturnToTopics();
            choice.y += 53;
            if (StoryUi.Choice(choice, CourtyardText.Get("Step back    [ Esc ]", "离开    [ Esc ]"))) Close();
        }

        if (GUI.Button(new Rect(box.xMax - 48, box.y + 10, 35, 28), "×", StoryUi.Text(27, true))) Close();
    }
}
