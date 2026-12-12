using UnityEngine;

/// <summary>
/// Single source of truth for cross-chapter gameplay constants and stat formulas.
/// Aligns Crypt (04/05), Ruined Chapel (06), Throne Room (08), and Human chapters (00-02).
/// </summary>
public static class HunterRules
{
    public const int BaseMaxHP = 100;
    public const int BaseMaxBP = 100;
    public const int CorruptionMax = 100;
    public const int FallenThreshold = 80;

    // Chapel Altar of Vows permanent upgrades (with F32 conversion on Permanent Fallen)
    public const int HolyAltarMaxHPBonus = 12;
    public const int HolyAltarFallenMaxHPBonus = 8;
    public const float HolyAltarDamageBonus = 0.10f;
    public const float HolyAltarFallenDamageBonus = 0.05f;
    public const int BloodAltarMaxBPBonus = 20;
    public const float BloodAltarDamageBonus = 0.25f;

    // Fallen form bonuses (R31, F33)
    public const int TemporaryFallenMaxBPBonus = 20;
    public const int PermanentFallenMaxBPBonus = 50;
    public const float FallenDamageMultiplier = 1.15f;

    // Skill A: Holy Water (Holy) vs Blood Burst (Blood)
    public const float HolyWaterCooldown = 6.0f;
    public const float HolyWaterWindup = 0.22f;
    public const float HolyWaterDamage = 22f;
    public const float HolyWaterRadius = 2.8f;

    public const int BloodBurstCost = 20;
    public const int BloodBurstCorruption = 8;
    public const int BloodBurstPactCorruption = 10;
    public const float BloodBurstCooldown = 4.5f;
    public const float BloodBurstWindup = 0.22f;
    public const float BloodBurstDamage = 34f;
    public const float BloodBurstPactDamage = 42f;
    public const float BloodBurstRadius = 6.5f;

    // Skill B: Silver Dash (Holy) vs Blood Mist Dash (Blood)
    public const float SilverDashCooldown = 5.0f;
    public const float SilverDashDuration = 0.24f;
    public const float SilverDashDistance = 5.5f;
    public const float SilverDashInvuln = 0.10f;
    public const float SilverDashDamage = 26f;

    public const int BloodMistCost = 20;
    public const int BloodMistCorruption = 6;
    public const float BloodMistCooldown = 3.5f;
    public const float BloodMistDuration = 0.24f;
    public const float BloodMistDistance = 6.5f;
    public const float BloodMistInvuln = 0.12f;
    public const float BloodMistDamage = 24f;
    public const float BloodMistHitRadius = 1.15f;

    // Unified camera & mouse-look feel across all chapters
    public const float MouseYawSensitivity = 2.4f;
    public const float MousePitchSensitivity = 2.0f;
    public const float LockTrackSmoothTime = 0.08f;
    public const float LockTrackMaxYawSpeed = 360f;

    // Ranged Silver Bolt (unified K key)
    public const float SilverBoltCooldown = 1.2f;
    public const float SilverBoltDamage = 12f;

    // Healing & Purification (R35-R44, F31, R13/R18)
    public const int MaxPotions = 3;
    public const float PotionChannelDuration = 1.0f;
    public const int PotionHealHuman = 45;
    public const int PotionHealInfected = 25;

    public const int RegenCost = 15;
    public const int RegenCorruption = 5;
    public const float RegenCooldown = 6.0f;
    public const float RegenChannelDuration = 1.1f;
    public const int RegenHealInfected = 25;
    public const int RegenHealFallen = 32;

    public const int PurificationRelicReduction = 15;
    public const float RespawnBloodFraction = 0.20f;

    public static int ComputeMaxHP(int altarVow, bool permanentFallen)
    {
        if (altarVow == 1)
            return BaseMaxHP + (permanentFallen ? HolyAltarFallenMaxHPBonus : HolyAltarMaxHPBonus);
        return BaseMaxHP;
    }

    public static int ComputeMaxBP(int altarVow, bool temporaryFallen, bool permanentFallen)
    {
        int max = BaseMaxBP;
        if (altarVow == 2) max += BloodAltarMaxBPBonus;
        if (permanentFallen) max += PermanentFallenMaxBPBonus;
        else if (temporaryFallen) max += TemporaryFallenMaxBPBonus;
        return max;
    }

    public static float ComputeDamageMultiplier(int altarVow, bool fallen, bool permanentFallen)
    {
        float mult = 1f;
        if (altarVow == 2) mult += BloodAltarDamageBonus;
        else if (altarVow == 1) mult += permanentFallen ? HolyAltarFallenDamageBonus : HolyAltarDamageBonus;
        if (fallen) mult *= FallenDamageMultiplier;
        return mult;
    }

    public static int ComputePotionHeal(bool infected) => infected ? PotionHealInfected : PotionHealHuman;

    public static int ComputeRegenHeal(bool fallen) => fallen ? RegenHealFallen : RegenHealInfected;

    public static int ClampBPToForm(int currentBP, int altarVow, bool temporaryFallen, bool permanentFallen)
    {
        return Mathf.Clamp(currentBP, 0, ComputeMaxBP(altarVow, temporaryFallen, permanentFallen));
    }
}
