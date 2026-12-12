using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Vampire Hunter/Chapel skills")]
public sealed class Room06CombatSkills : ScriptableObject
{
    [Serializable]
    public class Cast
    {
        public string title;
        public int damage, bp, corruption;
        public float cooldown, windup, reach;
        public Cast(string title, int damage, int bp, int corruption, float cooldown, float windup, float reach)
        {
            this.title = title;
            this.damage = damage;
            this.bp = bp;
            this.corruption = corruption;
            this.cooldown = cooldown;
            this.windup = windup;
            this.reach = reach;
        }
    }
    public Cast holyWater = new Cast("Holy Water", (int)HunterRules.HolyWaterDamage, 0, 0, HunterRules.HolyWaterCooldown, HunterRules.HolyWaterWindup, HunterRules.HolyWaterRadius);
    public Cast bloodBurst = new Cast("Blood Burst", (int)HunterRules.BloodBurstDamage, HunterRules.BloodBurstCost, HunterRules.BloodBurstCorruption, HunterRules.BloodBurstCooldown, HunterRules.BloodBurstWindup, HunterRules.BloodBurstRadius);
    public Cast silverDash = new Cast("Silver Dash", (int)HunterRules.SilverDashDamage, 0, 0, HunterRules.SilverDashCooldown, .14f, HunterRules.SilverDashDistance);
    public Cast bloodMist = new Cast("Blood Mist Dash", (int)HunterRules.BloodMistDamage, HunterRules.BloodMistCost, HunterRules.BloodMistCorruption, HunterRules.BloodMistCooldown, 0, HunterRules.BloodMistDistance);
}
