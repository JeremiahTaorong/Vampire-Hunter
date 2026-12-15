using System;
using System.IO;
using UnityEngine;

[DefaultExecutionOrder(-80)]
public sealed class Room06Story : MonoBehaviour
{
    public const int FallenThreshold = HunterRules.FallenThreshold;
    public const int CorruptionMax = HunterRules.CorruptionMax;
    public const int MistCost = HunterRules.BloodMistCost;
    private const int FontPurification = 18;

    public Room06StoryState State { get; private set; }
    public int PendingC { get; set; }
    public bool TemporaryFallen { get; set; }
    public bool Fallen => TemporaryFallen || State.permanentFallen;
    public int MaxHP => HunterRules.ComputeMaxHP(State.altar, State.permanentFallen);
    public int MaxBP => HunterRules.ComputeMaxBP(State.altar, TemporaryFallen, State.permanentFallen);
    public int BloodMistCost => HunterRules.BloodMistCost;
    public int BloodMistCorruption => HunterRules.BloodMistCorruption;
    public int BloodBurstCost => HunterRules.BloodBurstCost;
    public int BloodBurstCorruption => HunterRules.BloodBurstCorruption;
    public Vector3 CheckpointPosition => State.mistUnlocked ? new Vector3(0, 0, 5) :
        State.checkpointActive ? Room06World.Checkpoint : Room06World.Spawn;
    public string EncounterTitle
    {
        get
        {
            switch (State.activeEncounter)
            {
                case 1: return Room06Localization.Pick("The forsaken forecourt", "荒弃前庭");
                case 2: return Room06Localization.Pick("The sealed archive", "封闭档案室");
                case 3: return Room06Localization.Pick("The abandoned vestry", "废弃圣器室");
                case 4: return Room06Localization.Pick("The north guardian", "北殿守卫");
                default: return Room06Localization.Pick("The ruined chapel", "残破礼拜堂");
            }
        }
    }
    public string Title { get; private set; } = "";
    public string Text { get; private set; } = "";
    public string[] Choices { get; private set; } = Array.Empty<string>();
    public bool IsModal => options.Length > 0;
    // Transient presentation cues: never serialized into chapter progress or inferred from translated text.
    public string PresentationContext { get; private set; } = "";
    public int PresentationPage { get; private set; }
    public int PresentationRevision { get; private set; }
    public event Action<string> Message;
    public event Action<string> TravelRequested;
    public event Action TrialRequested;
    public event Action Restarted;

    private struct Option
    {
        public readonly string label;
        public readonly Action run;
        public Option(string label, Action run = null)
        {
            this.label = label;
            this.run = run;
        }
    }

    private Option[] options = Array.Empty<Option>();
    private Room06StorySave storage;
    private Room06Combat combat;
    private Room06CombatSkills SkillRules => combat ? combat.skills : null;

    public string Objective
    {
        get
        {
            if (State.combatInProgress) return Room06Localization.Pick("Defeat the remaining enemies: ", "击败剩余敌人：") + EncounterTitle;
            if (!IsEncounterCleared(1)) return Room06Localization.Pick("Clear the creatures from the southern forecourt.", "肃清南侧前庭的怪物。");
            if (!State.archiveRead && !State.vestryRead)
                return Room06Localization.Pick("Explore both wings: the western archive and eastern vestry.", "探索两翼：西侧档案室与东侧圣器室。");
            if (!State.archiveRead) return Room06Localization.Pick("Find the missing page in the western archive.", "前往西侧档案室寻找缺失的书页。");
            if (!State.vestryRead) return Room06Localization.Pick("Find Elias's inventory in the eastern vestry.", "前往东侧圣器室寻找Elias Voss的物品清单。");
            if (!State.recordRead) return Room06Localization.Pick("Return to the central lectern and piece together Elias's confession.", "返回中央讲台，拼合Elias Voss的忏悔记录。");
            if (!State.mistUnlocked) return Room06Localization.Pick("Study Blood Mist Dash at the hunter's practice rack.", "在猎人训练架学习血雾冲刺。");
            if (!State.sealBroken && !Fallen && !UnifiedGameState.LoadCurrent().ActiveSlotBIsBlood(false))
                return Room06Localization.Pick("Equip Blood Mist Dash [L] before crossing the seal.", "按 [L] 装配血雾冲刺，再穿过北侧封印。");
            if (!State.sealBroken) return Room06Localization.Pick("Send Blood Mist Dash through the red seal.", "使用血雾冲刺穿越红色封印。");
            if (!IsEncounterCleared(4)) return Room06Localization.Pick("Defeat the guardian beyond the blood seal.", "击败血之封印后的精英守卫。");
            if (!State.chapterComplete) return Room06Localization.Pick("Take the north passage to the Throne Room.", "从北侧通道前往王座厅。");
            return Room06Localization.Pick("Chapel complete. The return routes remain open.", "礼拜堂章节完成，返回路线仍然开放。");
        }
    }

    private void Awake()
    {
        combat = GetComponent<Room06Combat>();
        string saveDirectory = Environment.GetEnvironmentVariable("ROOM06_SAVE_DIRECTORY");
        storage = new Room06StorySave(DemoChapterRun.DirectoryFor("Chapel") ??
            (string.IsNullOrWhiteSpace(saveDirectory) ? RunStorage.Root : saveDirectory));
        State = storage.Load();
        var arrival = DemoChapterRun.Arrival(6);
        if (arrival != null)
        {
            State.hp = arrival.hp;
            State.bp = arrival.bp;
            State.committedC = arrival.committedC;
            State.potions = arrival.potions;
            State.permanentFallen = arrival.permanentFallen;
            State.bloodA = arrival.burstEquipped;
            State.mistUnlocked |= arrival.mistUnlocked;
        }
        if (State.permanentFallen || State.committedC >= FallenThreshold) LockFallen();
        if (State.combatInProgress || State.hp == 0) Respawn();
        if (!State.combatInProgress) State.activeEncounter = 0;
        State.hp = Mathf.Clamp(State.hp, 1, MaxHP);
        State.bp = Mathf.Clamp(State.bp, 0, MaxBP);
        if (SaveProgress() && arrival != null) DemoChapterRun.ClearArrival(6);
    }

    public void Save() => SaveProgress();

    internal bool SaveProgress()
    {
        if (storage == null || State == null) return false;
        try
        {
            storage.Write(State);
            if (CourtyardSave.HasSelectedRun) FieldNotesJournal.Ensure().RecordChapel(State);
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is NotSupportedException)
        {
            Debug.LogError("Chapel save failed. " + error.Message, this);
            Notify("Could not write the chapel save. Check available disk space.");
            return false;
        }
    }

    private void OnApplicationPause(bool paused) { if (paused) Save(); }
    private void OnApplicationQuit() { Save(); }
    public void Notify(string message) { Message?.Invoke(message); }

    private void Show(string title, string body, params Option[] next)
    {
        Title = title;
        Text = body;
        options = next;
        Choices = Array.ConvertAll(next, option => option.label);
        PresentationRevision++;
    }

    private void Present(string context, int page = 0)
    {
        PresentationContext = context;
        PresentationPage = page;
    }

    public void Close()
    {
        Title = "";
        Text = "";
        options = Array.Empty<Option>();
        Choices = Array.Empty<string>();
        Present("");
        PresentationRevision++;
    }

    public void Choose(int zeroBased)
    {
        if (zeroBased < 0 || zeroBased >= options.Length) return;
        var run = options[zeroBased].run;
        Close();
        run?.Invoke();
    }

    public void OpenArrival()
    {
        if (State.arrivalSeen || IsModal) return;
        Present("arrival");
        State.arrivalSeen = true;
        Save();
        Show("Chapter V   /   Ruined Chapel",
            "The stairs climb out of the ritual hall. Above them, winter light spills through a broken rose window. " +
            "Beneath the altar lies a wet coat, cut for a hunter. You know the stitch inside its collar.\n\n" +
            "Elias came here after the infection. Find out why he left.",
            new Option("Enter the chapel"));
    }

    public void Interact(string id)
    {
        if (IsModal) return;
        if (State.combatInProgress)
        {
            Notify(Room06Localization.Pick("Defeat the remaining enemies before examining the chapel.", "击败剩余敌人后才能调查礼拜堂。"));
            return;
        }
        Present(id);
        switch (id)
        {
            case "checkpoint": Checkpoint(); break;
            case "font": Font(); break;
            case "altar": Altar(); break;
            case "record": ReadRecord(0); break;
            case "archive": ReadClue(true); break;
            case "vestry": ReadClue(false); break;
            case "cacheWest": SupplyCache(true); break;
            case "cacheSouth": SupplyCache(false); break;
            case "cureFragment": CollectCureFragment(); break;
            case "purificationRelic": CollectPurificationRelic(); break;
            case "training": Training(); break;
            case "bell": Tower(); break;
            case "throne": Throne(); break;
            case "return": ReturnRoute(); break;
        }
    }

    private void Checkpoint()
    {
        if (State.checkpointActive)
        {
            Show("Vigil lamp", State.mistUnlocked ? Room06Localization.Pick(
                    "Your vigil remains lit. Having mastered Blood Mist Dash, you will now return to the checkpoint just before the north seal.",
                    "守夜灯仍然亮着。掌握血雾冲刺后，你将在北侧封印前的检查点重生。") :
                Room06Localization.Pick("Your mark holds in the wax. This southern vigil is your chapel checkpoint.", "你的标记留在蜡中。南侧守夜点是你目前的检查点。"),
                new Option(Room06Localization.Pick("Review skills", "查看技能"), OpenLoadout), new Option("Leave"));
            return;
        }
        State.checkpointActive = true;
        int before = State.hp;
        State.hp = Mathf.Min(MaxHP, State.hp + 16);
        Save();
        Show("Vigil lamp", "You trim the wick. A thin flame settles beneath the hunter's crest.\n\n" +
            "Checkpoint secured. Health restored: " + (State.hp - before) + ".",
            new Option("Continue"), new Option(Room06Localization.Pick("Review skills", "查看技能"), OpenLoadout));
    }

    private void ReadClue(bool archive)
    {
        string title = archive ? Room06Localization.Pick("A page from the archive", "档案室的残页") :
            Room06Localization.Pick("The vestry inventory", "圣器室的清单");
        if (!IsEncounterCleared(archive ? 2 : 3))
        {
            Show(title, Room06Localization.Pick("The dead still stir in this wing. Clear the room before examining the evidence.",
                "这一侧仍有亡者游荡。肃清房间后再检查线索。"),
                new Option(Room06Localization.Pick("Leave", "离开")));
            return;
        }
        if (archive) State.archiveRead = true;
        else State.vestryRead = true;
        Save();
        string body = archive ? Room06Localization.Pick(
            "A torn order lists villagers by name. They were to be sent to the north sanctuary. A date survives beside Elias's signature.",
            "残页上列着要送往北殿的村民姓名。纸边已经撕破，Elias 的签名旁还留着日期。") :
            Room06Localization.Pick(
            "An inventory in Elias's hand lies beside a bloodstained vestment. One vial of holy water, returned unopened. One silver clasp, left behind.",
            "染血的祭衣旁压着一张清单。是 Elias 的笔迹。圣水一瓶，未开封归还。银扣一枚，留在原处。");
        if (!archive && !UnifiedGameState.LoadCurrent().HasClaimed(UnifiedGameState.ChapelAsh))
            body += Room06Localization.Pick("\n\nA silver box glints between the tombs at the back of the vestry.", "\n\n圣器室深处，两座石棺之间有一只泛着微光的银匣。");
        body += State.recordRead ? Room06Localization.Pick("\n\nThe confession is already in your journal.", "\n\n忏悔录已记入手札。") :
            State.archiveRead && State.vestryRead ? Room06Localization.Pick(
            "\n\nBoth pieces of evidence are secured. Return to the central lectern.", "\n\n两处证据均已取得。返回中央讲台。") :
            archive ? Room06Localization.Pick("\n\nFind the inventory in the eastern vestry.", "\n\n还要去东侧圣器室找那张清单。") :
                Room06Localization.Pick("\n\nFind the torn order in the west archive.", "\n\n还要去西侧档案室找那张残页。");
        Show(title, body, new Option(Room06Localization.Pick("Keep the evidence", "收好证据")));
    }

    private void SupplyCache(bool west)
    {
        string title = west ? Room06Localization.Pick("West-wing supply chest", "西翼补给箱") :
            Room06Localization.Pick("Forecourt supply chest", "前庭补给箱");
        if (west ? State.cacheWestTaken : State.cacheSouthTaken)
        {
            Show(title, Room06Localization.Pick("The chest is empty. Its one tincture has already been taken.", "箱中已空，唯一一瓶药剂已经取走。"),
                new Option(Room06Localization.Pick("Leave", "离开")));
            return;
        }
        Show(title, Room06Localization.Pick("A sealed hunter's tincture survived the damp. This chest supplies one potion, once.",
            "一瓶封好的猎人药剂躲过了潮气侵蚀。此箱仅能领取一瓶药剂，领取后不会补充。"),
            new Option(Room06Localization.Pick("Take one tincture", "取走一瓶药剂"), () => ClaimSupply(west)),
            new Option(Room06Localization.Pick("Leave it for later", "稍后再取")));
    }

    private void ClaimSupply(bool west)
    {
        if (State.combatInProgress || (west ? State.cacheWestTaken : State.cacheSouthTaken)) return;
        string id = west ? "room06.cacheWest" : "room06.cacheSouth";
        var unified = UnifiedGameState.LoadCurrent();
        unified.potions = State.potions;
        if (unified.TryClaimPotion(id, out bool storedAsPending))
        {
            if (west) State.cacheWestTaken = true;
            else State.cacheSouthTaken = true;
            State.potions = unified.potions;
            UnifiedGameState.SaveCurrent();
            Save();
            Notify(Room06Localization.Pick("One tincture added (" + State.potions + "/" + HunterRules.MaxPotions + "). This supply chest is now empty.",
                "获得一瓶药剂（" + State.potions + "/" + HunterRules.MaxPotions + "）。此补给箱已空。"));
        }
        else if (storedAsPending)
        {
            UnifiedGameState.SaveCurrent();
            Notify(Room06Localization.Pick("Satchel full (" + HunterRules.MaxPotions + "/" + HunterRules.MaxPotions + "). Eligibility saved—return here after drinking a tincture.",
                "药剂已满（" + HunterRules.MaxPotions + "/" + HunterRules.MaxPotions + "），已保留领取资格，消耗药剂后可返回领取一次。"));
        }
    }

    private void CollectCureFragment()
    {
        var unified = UnifiedGameState.LoadCurrent();
        if (!unified.ClaimRelic(UnifiedGameState.ChapelVial)) return;
        UnifiedGameState.SaveCurrent();
        FieldNotesJournal.Ensure().Record("room06.fragment");
        Save();
        Show(Room06Localization.Pick("Cure fragment   ", "解药碎片   ") + unified.CureCount,
            Room06Localization.Pick("The vial in the alcove bears Elias's old seal.\n\n",
                "断阶旁的壁龛里，药瓶上的猎人封印依旧完好。那是 Elias 早年的印记。\n\n") +
                (unified.FragmentCount == 3 ? Room06Localization.Pick("All three vials are together. Keep them safe.",
                    "三份解药碎片都在行囊里了。") : Room06Localization.Pick("Still missing   ", "尚缺   ") + unified.MissingVials()),
            new Option(Room06Localization.Pick("Keep the fragment", "收好碎片")));
    }

    private void CollectPurificationRelic()
    {
        var unified = UnifiedGameState.LoadCurrent();
        if (!unified.ClaimRelic(UnifiedGameState.ChapelAsh)) return;
        UnifiedGameState.SaveCurrent();
        FieldNotesJournal.Ensure().Record("room06.ash");
        Save();
        string effect = State.permanentFallen
            ? Room06Localization.Pick("Ash cannot reverse a permanent fall.", "已永久堕落，圣灰无法逆转。")
            : Room06Localization.Pick("Outside combat, use [3] or [L] to spend one measure. Each removes up to " +
                HunterRules.PurificationRelicReduction + " Corruption. The cure fragments stay in your pack.",
                "脱战后按 [3] 或在 [L] 中使用。每份最多清除 " + HunterRules.PurificationRelicReduction + " 点腐化，不消耗解药碎片。");
        Show(Room06Localization.Pick("Consecrated ash   ×", "洁净圣灰   ×") + unified.purificationRelics,
            Room06Localization.Pick("A measure of consecrated ash lay in the vestry's silver box.\n\n",
                "从圣器室深处的银匣里收起一份洁净圣灰。\n\n") + effect,
            new Option(Room06Localization.Pick("Store in satchel", "收入行囊")));
    }

    private void Font()
    {
        if (State.fontUsed || State.permanentFallen)
        {
            string body = State.fontUsed ? "Your fingers meet cold stone. The last measure of consecrated water is gone."
                : "The water draws away from your hand. The blood has taken root beyond its reach.";
            Show("The baptismal font", body, new Option("Leave"));
            return;
        }
        if (State.committedC == 0)
        {
            Show("The baptismal font", Room06Localization.Pick("No Corruption to cleanse. The water remains.",
                "腐化已为零。圣水留在洗礼池中，日后仍可使用。"), new Option("Leave"));
            return;
        }
        Show("The baptismal font",
            "One measure of consecrated water remains. The fever in your wrist eases when you reach for it.\n\n" +
            "Purify now to remove up to 18 committed Corruption. The font can be used once.",
            new Option("Use the water", () =>
            {
                if (State.fontUsed || State.permanentFallen || State.combatInProgress) return;
                State.fontUsed = true;
                int before = State.committedC;
                AddCorruption(-FontPurification);
                Notify("Font spent. Corruption reduced by " + (before - State.committedC) + ".");
            }), new Option("Leave it for later"));
    }

    private void Altar()
    {
        if (State.altar != 0)
        {
            Show("Altar of the two vows", State.altar == 1
                ? "The silver clasp is fastened around your wrist. The chalice has turned to dust."
                : "A dark ring stains the empty chalice. Your pulse answers it once.",
                new Option("Leave"));
            return;
        }
        string blood = "The chalice grants +20 maximum Blood and +25% damage. It adds 12 Corruption.";
        if (State.permanentFallen)
        {
            Show("Altar of the two vows",
                "The silver clasp has gone cold. The chalice still answers you.\n\n" +
                "Blood vow: +20 maximum Blood and +25% damage. Your Corruption remains at its limit.",
                new Option("Take the blood vow", () => TakeVow(2)), new Option("Leave undecided"));
            return;
        }
        Show("Altar of the two vows",
            "Hunters fastened a silver clasp before the vigil. Elias left a second offering beside it.\n\n" +
            "The clasp grants +12 maximum health, +10% damage and removes up to 8 Corruption.\n" +
            blood + "\n\nYou may take only one vow.",
            new Option("Wear the silver clasp", () => TakeVow(1)),
            new Option("Drink from the chalice", () => TakeVow(2)), new Option("Leave undecided"));
    }

    private void TakeVow(int vow)
    {
        if (State.altar != 0 || State.combatInProgress || (vow == 1 && State.permanentFallen)) return;
        State.altar = vow;
        var unified = UnifiedGameState.LoadCurrent();
        unified.chapelAltarVow = vow;
        AddCorruption(vow == 1 ? -8 : 12);
        unified.committedC = State.committedC;
        unified.permanentFallen = State.permanentFallen;
        UnifiedGameState.SaveCurrent();
        Notify(vow == 1 ? "Vigil vow recorded. Your silver clasp holds." : "Blood vow recorded. The chalice is spent.");
    }

    private static readonly string[] Pages =
    {
        "A first entry, in the small, even hand you remember.\n\n" +
        "\"The font eased the shaking again. There is time to finish the cure. Tomorrow I shall return the key to the village elder.\"",
        "The same date has been scratched out twice.\n\n" +
        "\"The fever took three more this winter. If one life buys the strength to spare a hundred, how can I refuse it?\"\n\n" +
        "Below the entry is an order for the north gate to be opened after dark.",
        "The last sheet lists a time beside each name. The order in the west archive was signed two nights before this entry.\n\n" +
        "\"They would refuse if I asked. I shall bear the decision for them.\"\n\n" +
        "He came back to this font. He knew where the cure lay. Then he signed the order. You fold the list and put it inside your coat."
    };

    private void ReadRecord(int page)
    {
        Present("record", page);
        if (!State.archiveRead || !State.vestryRead)
        {
            string missing = State.archiveRead
                ? Room06Localization.Pick("The order bears a date. Find the inventory in the eastern vestry to compare the two.", "残页上的日期还在。去东侧圣器室找到清单，再回来对照。")
                : State.vestryRead
                    ? Room06Localization.Pick("The inventory mentions no names. Look for the missing page in the west archive.", "清单里没有人名。去西侧档案室找回被撕走的那一页。")
                    : Room06Localization.Pick("Pages have been torn from Elias's register. A note points to the west archive and the inventory in the eastern vestry.",
                        "Elias 的记录中有几页被撕去了。一张便条指向西侧档案室，以及东侧圣器室里的物品清单。");
            Show(Room06Localization.Pick("The incomplete confession", "残缺的忏悔录"),missing,
                new Option(Room06Localization.Pick("Keep searching", "继续调查")));
            return;
        }
        if (page < Pages.Length - 1)
        {
            Show("Last vigil of Elias Voss   /   " + (page + 1) + " of 3", Pages[page],
                new Option("Turn the page", () => ReadRecord(page + 1)), new Option("Close the book"));
            return;
        }
        if (!State.recordRead)
        {
            State.recordRead = true;
            Save();
        }
        Show("Last vigil of Elias Voss   /   3 of 3", Pages[page],
            new Option("Close the book"));
    }

    private void Training()
    {
        if (!State.recordRead)
        {
            Show("Hunter's practice rack",
                "Three notches on the frame match the mark on Elias's coat. His open register rests on the lectern across the nave.",
                new Option("Leave"));
            return;
        }
        if (!State.mistUnlocked)
        {
            Show("Hunter's practice rack",
                "A strip of vellum diagrams a hunter stepping through a blood seal. You recognise the footwork, then see where Elias changed it.\n\n" +
                "Learn Blood Mist Dash. It costs " + BloodMistCost + " Blood and adds " +
                BloodMistCorruption + " Corruption on release.",
                new Option("Trace the blood mark", LearnMist), new Option("Leave"));
            return;
        }
        PrimeTraining();
        string instructions = State.sealBroken ? Room06Localization.Pick("The blood seal is open. ", "血之封印已经打开。") :
            Room06Localization.Pick("Blood Mist Dash is bound to C after learning it. Stand close to the red seal, hold WASD toward the far side, then press C. The rack supplies one cast if your Blood runs low until the seal opens. ",
                "学会后，血雾冲刺固定绑定在 C。靠近红色封印，按住 WASD 朝向封印另一侧，再按 C。封印开启前，若血能不足，训练架会补充一次穿越所需的血能。");
        instructions += IsEncounterCleared(4) ? Room06Localization.Pick("The northern guardian has fallen. The throne passage is safe.", "北殿守卫已经倒下，王座通道已畅通。") :
            Room06Localization.Pick("A guardian waits beyond the seal. The vigil before it is now your retry checkpoint.\n\nDeflect the Bell Warden's sweeps with RMB. Avoid the ground wave with X leap, Space roll or C Blood Mist. Use LMB during recovery to build posture damage. Sidestep its charge.",
                "守卫正在封印后等待。封印前的守夜点现在是你的重试检查点。\n\n用右键弹反执钟者的横扫。用 X 跃击、空格翻滚或 C 血雾躲过地波，趁收招按左键反击、累积破势。遇到冲撞时向两侧闪避。");
        Show(Room06Localization.Pick("Hunter's practice rack", "猎人训练架"), instructions,
            new Option(Room06Localization.Pick("Review skills", "查看技能"), OpenLoadout),
            new Option(Room06Localization.Pick("Leave", "离开")));
    }

    private void LearnMist()
    {
        if (State.mistUnlocked || !State.recordRead || State.combatInProgress) return;
        Present("training", 1);
        State.mistUnlocked = true;
        State.bloodB = true;
        var unified = UnifiedGameState.LoadCurrent();
        unified.bloodMistUnlocked = true;
        unified.slotBIsBlood = true;
        UnifiedGameState.SaveCurrent();
        PrimeTraining();
        Save();
        Show("Blood Mist Dash",
            Room06Localization.Pick("Blood Mist Dash is now available on C. Stand close to the red seal, hold WASD toward the far side, then press C.\n\n" +
                "Mist moves you through enemies (dealing " + HunterRules.BloodMistDamage + " blood damage) and marked blood barriers. The first instant protects you. Your ordinary Space dodge offers longer protection. " +
                "You can also practice X leap attacks here to clear the Bell Warden's ground waves.",
                "现在可按 C 使用血雾冲刺。靠近红色封印，按住 WASD 朝向封印另一侧，再按 C。\n\n" +
                "血雾可穿过敌人（造成 " + HunterRules.BloodMistDamage + " 点沿途血伤）与标记的血之屏障，起步瞬间具有短无敌帧（短于空格翻滚）。" +
                "你也可以在此熟悉 X 跃击，用来越过执钟者的地面冲击波。") +
            Room06Localization.Pick("\n\nThe vigil before the seal is now your checkpoint. Defeat the guardian beyond it to reach the north exit.",
                "\n\n封印前的守夜点已成为检查点。击败封印后的守卫，才能前往北侧出口。"),
            new Option("Try the seal"));
    }

    private void PrimeTraining()
    {
        if (State.sealBroken || State.bp >= BloodMistCost || !State.mistUnlocked) return;
        State.bp = Mathf.Min(MaxBP, BloodMistCost);
        Save();
        Notify("Practice rack: Blood restored to " + State.bp + " for one seal crossing.");
    }

    public bool BreakSeal()
    {
        if (!State.mistUnlocked || State.sealBroken) return false;
        State.sealBroken = true;
        Save();
        Notify(Room06Localization.Pick("Blood seal broken. The northern guardian bars the final passage.", "血之封印已破，北殿守卫仍挡在最终通道前。"));
        return true;
    }

    private void Tower()
    {
        if (!State.towerDiscovered)
        {
            State.towerDiscovered = true;
            Save();
        }
        bool taken = UnifiedGameState.LoadCurrent().fragmentChapel;
        Show(Room06Localization.Pick("Collapsed bell stair", "坍塌的钟楼阶梯"),
            taken ? Room06Localization.Pick("The stair is blocked. You already recovered the vial from the alcove to the north.",
                "石阶已经坍塌。北侧壁龛里的解药碎片已经收好了。") :
                Room06Localization.Pick("The stair is blocked. Elias scratched a note into the pillar.\n\n“Look in the alcove just north of this post. I hid a vial there.”",
                "石阶已经坍塌。一旁石柱上留着 Elias 的字迹。\n\n“往北走几步，看看壁龛。我把药瓶藏在了那里。”"),
            new Option(Room06Localization.Pick("Step away", "离开石柱")));
    }

    private void ReturnRoute()
    {
        Show("The crypt stair", Room06Localization.Pick(
            "Descend to the ritual hall. Go south through the crypt to return to the library and courtyard.",
            "沿阶梯返回血祭大厅。穿过墓穴向南走，可经图书馆返回庭院。"),
            new Option("Descend to the crypt", () => Travel("return")), new Option("Stay in the chapel"));
    }

    private void Throne()
    {
        if (!State.sealBroken)
        {
            Notify("The north seal holds. Learn Blood Mist Dash at the practice rack.");
            return;
        }
        if (!IsEncounterCleared(4))
        {
            Notify(Room06Localization.Pick("The northern guardian still holds this passage. Defeat it before entering the Throne Room.",
                "北殿守卫仍占据着通道。击败它后才能进入王座厅。"));
            return;
        }
        var inventory = UnifiedGameState.LoadCurrent();
        Show("The throne passage",
            Room06Localization.Pick("The names are in your pocket. The passage leads to Elias. You can still turn back until you seal the final altar.\n\nCure fragments   ",
                "名单贴在胸口，通道尽头便是 Elias。封闭终局祭坛前仍可原路返回。\n\n解药碎片   ") + inventory.CureCount +
            (inventory.FragmentCount < 3 ? Room06Localization.Pick("   ·   Missing   ", "   ·   尚缺   ") + inventory.MissingVials() : "") +
            Room06Localization.Pick("\nConsecrated ash   ×", "\n洁净圣灰   ×") + inventory.purificationRelics,
            new Option("Continue to the Throne Room", () =>
            {
                if (State.combatInProgress || !IsEncounterCleared(4)) return;
                State.chapterComplete = true;
                Travel("throne");
            }), new Option("Stay in the chapel"));
    }

    private void Travel(string destination)
    {
        Save();
        TravelRequested?.Invoke(destination);
    }

    public void OpenLoadout()
    {
        if (State.combatInProgress) { Notify(Room06Localization.Pick("Cannot swap skills during combat.", "战斗中无法调整技能装配。")); return; }
        var unified = UnifiedGameState.LoadCurrent();
        unified.infected = true;
        unified.holyWaterUnlocked = true;
        unified.silverDashUnlocked = true;
        unified.bloodBurstUnlocked = true;
        unified.bloodMistUnlocked |= State.mistUnlocked;
        unified.committedC = State.committedC;
        unified.permanentFallen = State.permanentFallen;
        unified.potions = State.potions;
        unified.chapelAltarVow = State.altar;
        UnifiedGameState.SaveCurrent();
        SkillLoadoutOverlay.Ensure().Open(false, () =>
        {
            var latest = UnifiedGameState.LoadCurrent();
            State.bloodA = latest.ActiveSlotAIsBlood(TemporaryFallen);
            State.bloodB = latest.ActiveSlotBIsBlood(TemporaryFallen);
            State.committedC = latest.committedC;
            Save();
        });
    }

    public void OpenRestart()
    {
        Present("restart");
        Show("Start a fresh chapter?",
            Room06Localization.Pick("Restart at the forecourt. Fights, clues, supplies, vow and seal will reset. Collected vials and remaining ash stay with you.",
                "从南侧前庭重新开始。四场遭遇、线索、补给、誓约与封印将重置。已收集的解药碎片和剩余圣灰会保留。"),
            new Option("Keep playing"), new Option("Replace save and restart", () =>
            {
                State = new Room06StoryState();
                if (CourtyardSave.HasSelectedRun)
                {
                    FieldNotesJournal.Ensure().ResetChapelNotes();
                    var inventory = UnifiedGameState.LoadCurrent();
                    inventory.bloodMistUnlocked = inventory.slotBIsBlood = false;
                    inventory.chapelAltarVow = 0;
                    inventory.committedC = State.committedC;
                    inventory.permanentFallen = State.permanentFallen;
                    UnifiedGameState.SaveCurrent();
                }
                PendingC = 0;
                TemporaryFallen = false;
                Save();
                Restarted?.Invoke();
            }));
    }

    public void AddCorruption(int amount)
    {
        if (!State.permanentFallen)
        {
            if (State.combatInProgress)
            {
                if (!TemporaryFallen && amount > 0)
                {
                    PendingC = Mathf.Min(CorruptionMax - State.committedC, PendingC + amount);
                    TemporaryFallen = State.committedC + PendingC >= FallenThreshold;
                    if (TemporaryFallen) Notify("Temporary Fallen. Victory will bind this form.");
                }
            }
            else
            {
                State.committedC = Mathf.Clamp(State.committedC + amount, 0, CorruptionMax);
                if (State.committedC >= FallenThreshold) LockFallen();
            }
        }
        Save();
    }

    private void LockFallen()
    {
        bool first = !State.permanentFallen;
        State.permanentFallen = true;
        State.committedC = CorruptionMax;
        State.bloodA = true;
        State.bloodB = true;
        State.hp = Mathf.Min(State.hp, MaxHP);
        if (first) Notify("Permanent Fallen. The chapel's holy rites are closed to you.");
    }

    public bool IsEncounterCleared(int id) => State != null && id >= 1 && id <= 4 &&
        (State.clearedEncounters & (1 << (id - 1))) != 0;

    public bool CanStartEncounter(int id)
    {
        if (State == null || id < 1 || id > 4 || State.combatInProgress || IsModal || IsEncounterCleared(id)) return false;
        if (id > 1 && !IsEncounterCleared(1)) return false;
        return id != 4 || (State.mistUnlocked && State.sealBroken);
    }

    public bool BeginEncounter(int id)
    {
        if (!CanStartEncounter(id)) return false;
        Close();
        State.activeEncounter = id;
        State.combatInProgress = true;
        TemporaryFallen = false;
        PendingC = 0;
        Save();
        return true;
    }

    // Compatibility for integrations that used the former single trial entry.
    // Chapter triggers should always supply their explicit stable encounter ID.
    public bool BeginCombat()
    {
        for (int id = 1; id <= 4; id++)
            if (CanStartEncounter(id)) return BeginEncounter(id);
        return false;
    }

    public void WinCombat()
    {
        if (!State.combatInProgress || State.activeEncounter < 1 || State.activeEncounter > 4) return;
        int id = State.activeEncounter;
        if (IsEncounterCleared(id)) return;
        State.committedC = Mathf.Min(CorruptionMax, State.committedC + PendingC);
        State.clearedEncounters |= 1 << (id - 1);
        State.combatInProgress = false;
        State.activeEncounter = 0;
        State.combatCleared = IsEncounterCleared(4);
        PendingC = 0;
        TemporaryFallen = false;
        if (State.committedC >= FallenThreshold) LockFallen();
        if (id != 4)
        {
            State.hp = Mathf.Min(MaxHP, State.hp + 12);
            State.bp = Mathf.Min(MaxBP, State.bp + 8);
        }
        Save();
    }

    public void Respawn()
    {
        State.combatInProgress = false;
        State.activeEncounter = 0;
        PendingC = 0;
        TemporaryFallen = false;
        State.hp = MaxHP;
        State.bp = Mathf.RoundToInt(MaxBP * .2f);
        // An essence from a previously won encounter remains settled loot.
        // The combat owner expires it only when a new encounter actually starts.
        Close();
        Save();
    }
}

