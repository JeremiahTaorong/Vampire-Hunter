using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Unified cross-chapter persistent run state (R76, R83, F34, F37).
/// Stored per run slot with atomic temporary-file replacement and .bak backup.
/// </summary>
[Serializable]
public sealed class UnifiedGameState
{
    public int schemaVersion = 2;
    public int resumeChapter;
    public string lastCheckpointId = "";

    // Core player stats
    public int hp = HunterRules.BaseMaxHP;
    public int bp;
    public int committedC;
    public bool infected;
    public bool permanentFallen;
    public int potions = 2;
    public int purificationRelics;

    // Skill unlocks & dual-school loadout (R28)
    public bool holyWaterUnlocked;
    public bool silverDashUnlocked;
    public bool bloodBurstUnlocked;
    public bool bloodMistUnlocked;
    public bool slotAIsBlood; // false = Holy Water, true = Blood Burst
    public bool slotBIsBlood; // false = Silver Dash, true = Blood Mist Dash

    // Permanent progression & 3 antidote fragments (Courtyard + Crypt 05 + Chapel 06)
    public int chapelAltarVow; // 0 = None, 1 = Holy Vow, 2 = Blood Vow
    public bool fragmentCourtyard;
    public bool fragmentCrypt;
    public bool fragmentChapel;

    // Idempotent world flags (F37, F31)
    public List<string> claimedPickupIds = new List<string>();
    public List<string> pendingPotionIds = new List<string>();
    public List<string> clearedRoomIds = new List<string>();

    // Finale irreversible snapshot (F01, F35)
    public bool finalArenaLocked;
    public bool preBossPermanentFallen;
    public int finalStance; // 0 = Undecided, 1 = Accept, 2 = Reject
    public int endingId;    // 0 = None, 1 = Humanity, 2 = Inheritance, 3 = TooLate

    public int FragmentCount =>
        (fragmentCourtyard ? 1 : 0) + (fragmentCrypt ? 1 : 0) + (fragmentChapel ? 1 : 0);

    public int MaxHP => HunterRules.ComputeMaxHP(chapelAltarVow, permanentFallen);
    public int MaxBP(bool temporaryFallen = false) =>
        HunterRules.ComputeMaxBP(chapelAltarVow, temporaryFallen, permanentFallen);

    public bool CanUseHolyA => holyWaterUnlocked && !permanentFallen;
    public bool CanUseBloodA => infected && bloodBurstUnlocked;
    public bool CanUseHolyB => silverDashUnlocked && !permanentFallen;
    public bool CanUseBloodB => infected && bloodMistUnlocked;

    public bool ActiveSlotAIsBlood(bool temporaryFallen = false)
    {
        if (permanentFallen || temporaryFallen) return true;
        if (!infected || !bloodBurstUnlocked) return false;
        if (!holyWaterUnlocked) return true;
        return slotAIsBlood;
    }

    public bool ActiveSlotBIsBlood(bool temporaryFallen = false)
    {
        if (permanentFallen || temporaryFallen) return true;
        if (!infected || !bloodMistUnlocked) return false;
        if (!silverDashUnlocked) return true;
        return slotBIsBlood;
    }

    public bool HasClaimed(string id) => !string.IsNullOrEmpty(id) && claimedPickupIds.Contains(id);

    public bool MarkClaimed(string id)
    {
        if (string.IsNullOrEmpty(id) || claimedPickupIds.Contains(id)) return false;
        claimedPickupIds.Add(id);
        pendingPotionIds.Remove(id);
        return true;
    }

    public bool HasPendingPotion(string id) => !string.IsNullOrEmpty(id) && pendingPotionIds.Contains(id);

    /// <summary>
    /// F31: Claims a one-time potion supply. If inventory is full (MaxPotions), retains pending eligibility.
    /// Returns true if a potion was added to inventory.
    /// </summary>
    public bool TryClaimPotion(string id, out bool storedAsPending)
    {
        storedAsPending = false;
        if (HasClaimed(id)) return false;
        if (potions >= HunterRules.MaxPotions)
        {
            if (!pendingPotionIds.Contains(id)) pendingPotionIds.Add(id);
            storedAsPending = true;
            return false;
        }
        potions = Mathf.Min(HunterRules.MaxPotions, potions + 1);
        MarkClaimed(id);
        return true;
    }

    /// <summary>
    /// R13/R18: Uses one carryable purification relic outside combat to reduce CommittedC.
    /// </summary>
    public bool TryUsePurificationRelic(bool inCombat, out int reduced, out string reasonEn, out string reasonZh)
    {
        reduced = 0;
        reasonEn = null;
        reasonZh = null;
        if (inCombat)
        {
            reasonEn = "Purification relics can only be used outside combat.";
            reasonZh = "便携净化圣物只能在非战斗状态下使用。";
            return false;
        }
        if (!infected)
        {
            reasonEn = "You are not infected yet.";
            reasonZh = "尚未受到血咒感染，无需使用净化圣物。";
            return false;
        }
        if (permanentFallen)
        {
            reasonEn = "Permanent Fallen cannot be purified by relics.";
            reasonZh = "永久堕落状态无法通过净化圣物逆转。";
            return false;
        }
        if (purificationRelics <= 0)
        {
            reasonEn = "No purification relics remain.";
            reasonZh = "背包中没有便携净化圣物。";
            return false;
        }
        if (committedC <= 0)
        {
            reasonEn = "Your Corruption is already at 0.";
            reasonZh = "当前腐化值已为 0，无需净化。";
            return false;
        }
        purificationRelics--;
        int before = committedC;
        committedC = Mathf.Max(0, committedC - HunterRules.PurificationRelicReduction);
        reduced = before - committedC;
        return true;
    }

    // ---- Persistence (F34: atomic temp write + backup) ----

    static UnifiedGameState cached;
    static string cachedSlot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        cached = null;
        cachedSlot = null;
    }

    public static string CurrentSlot => string.IsNullOrEmpty(CourtyardSave.Slot) ? "default" : CourtyardSave.Slot;

    static string FilePathFor(string slot)
    {
        string dir = Path.Combine(Application.persistentDataPath, "UnifiedRuns");
        return Path.Combine(dir, slot + ".json");
    }

    public static UnifiedGameState LoadCurrent()
    {
        string slot = CurrentSlot;
        if (cached != null && cachedSlot == slot) return cached;
        cachedSlot = slot;
        cached = ReadFromDisk(slot) ?? new UnifiedGameState();
        EnsureLists(cached);
        return cached;
    }

    public static void ResetForNewRun(int startChapter)
    {
        string slot = CurrentSlot;
        cachedSlot = slot;
        cached = new UnifiedGameState
        {
            resumeChapter = startChapter,
            holyWaterUnlocked = startChapter >= 2,
            silverDashUnlocked = startChapter >= 2,
            infected = startChapter > 4,
            bloodBurstUnlocked = startChapter > 4,
            slotAIsBlood = startChapter > 4,
            bloodMistUnlocked = startChapter >= 8,
            slotBIsBlood = startChapter >= 8,
            committedC = startChapter == 4 ? 10 : startChapter == 5 ? 25 : startChapter == 6 ? 30 : startChapter == 8 ? 22 : startChapter >= 2 ? 10 : 5,
            bp = startChapter <= 4 ? 0 : startChapter == 8 ? 40 : 25,
            potions = 2,
            fragmentCrypt = startChapter >= 6
        };
        SaveCurrent();
    }

    public static void SaveCurrent()
    {
        if (cached == null) cached = new UnifiedGameState();
        EnsureLists(cached);
        string slot = CurrentSlot;
        cachedSlot = slot;
        string path = FilePathFor(slot);
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(JsonUtility.ToJson(cached, true));
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("UnifiedGameState write failed: " + ex.Message);
        }
    }

    static UnifiedGameState ReadFromDisk(string slot)
    {
        string path = FilePathFor(slot);
        foreach (string candidate in new[] { path, path + ".bak" })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                var data = JsonUtility.FromJson<UnifiedGameState>(File.ReadAllText(candidate));
                if (data != null && data.schemaVersion >= 1) return data;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("UnifiedGameState fallback read: " + ex.Message);
            }
        }
        return null;
    }

    static void EnsureLists(UnifiedGameState state)
    {
        if (state.claimedPickupIds == null) state.claimedPickupIds = new List<string>();
        if (state.pendingPotionIds == null) state.pendingPotionIds = new List<string>();
        if (state.clearedRoomIds == null) state.clearedRoomIds = new List<string>();
    }
}
