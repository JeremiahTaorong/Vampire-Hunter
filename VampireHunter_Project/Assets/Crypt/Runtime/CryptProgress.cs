using System;

namespace VampireHunter.Crypt
{
    // Prototype configuration v1; threshold is deliberately separate from Cmax (F29).
    [Serializable]
    public sealed class CryptProgress
    {
        public const int BurstCost = HunterRules.BloodBurstCost, BurstCorruption = HunterRules.BloodBurstCorruption, FallenThreshold = HunterRules.FallenThreshold;
        public int schemaVersion = 3;
        public bool hasEssencePosition;
        public float essenceX,essenceY,essenceZ;
        public bool echoAttuned, foundCloth, foundChains;
        public bool infected, permanentFallen, burstEquipped, cleared, fragment, survivorHeard;
        public bool essenceConsumed, essenceExpired, killRewardClaimed;
        public bool beforeCheckpointUsed, afterCheckpointUsed;
        public int committedC = 10, pendingC, bp, potions = 2;
        public int checkpoint; // 0: before infection, 1: after infection
        public int resumeRoom=4; // Safe entry to the current room on a non-combat reload.
        public int savedHP = 100;
        public string phase = "Explore";
        public bool InCombat => phase == "Combat";
        public int EffectiveC => Math.Min(100, committedC + pendingC);
        public bool TemporaryFallen => infected && !permanentFallen && InCombat && EffectiveC >= FallenThreshold;
        public bool Fallen => permanentFallen || TemporaryFallen;
        public int MaxBP => HunterRules.ComputeMaxBP(UnifiedGameState.LoadCurrent().chapelAltarVow, TemporaryFallen, permanentFallen);

        public bool Infect()
        {
            if (infected) return false;
            infected = true; committedC += 15; bp = BurstCost; checkpoint = 1;
            return true;
        }
        public void GainBP(int amount) { if (infected) bp = Math.Min(MaxBP, bp + Math.Max(0, amount)); }
        public bool BeginCombat()
        {
            if (!infected || cleared || InCombat || (!burstEquipped && !Fallen)) return false;
            bp = Math.Max(bp, BurstCost); phase = "Combat"; pendingC = 0;
            return true;
        }
        public bool PayBlood(int cost, int pollution)
        {
            if (!infected || bp < cost) return false;
            bp -= cost;
            if (!Fallen)
            {
                if (InCombat) pendingC = Math.Min(100 - committedC, pendingC + pollution);
                else { committedC = Math.Min(100, committedC + pollution); if (committedC >= FallenThreshold) { permanentFallen = true; committedC = 100; } }
            }
            return true;
        }
        public void Win()
        {
            if (!InCombat) return;
            committedC = EffectiveC; pendingC = 0;
            if (committedC >= FallenThreshold) { permanentFallen = true; committedC = 100; }
            cleared = true; phase = "Cleared";
            if (!killRewardClaimed) { GainBP(10); killRewardClaimed = true; }
            bp = Math.Min(bp, MaxBP);
        }
        public void Fail()
        {
            pendingC = 0; phase = cleared ? "Cleared" : "Explore";
            bp = infected ? (int)(MaxBP * .2f) : 0;
            savedHP = 100;
        }
        public bool TakeFragment()
        {
            if (!cleared || fragment) return false;
            fragment = true;
            var unified = UnifiedGameState.LoadCurrent();
            unified.fragmentCrypt = true;
            unified.MarkClaimed("room05.cure_fragment");
            UnifiedGameState.SaveCurrent();
            return true;
        }
        public static CryptProgress Preset(int index)
        {
            var p = new CryptProgress();
            if (index > 0) { p.Infect(); p.echoAttuned=true; p.burstEquipped = index != 3; }
            if (index == 2) p.bp = 0;
            if (index == 4) p.committedC = 75;
            return p;
        }
    }
}
