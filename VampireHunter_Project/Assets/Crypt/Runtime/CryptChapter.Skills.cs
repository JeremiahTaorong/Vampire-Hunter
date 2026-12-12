using UnityEngine;

namespace VampireHunter.Crypt
{
    public enum CryptSkill {BloodBurst,Potion,Regeneration}
    public readonly struct CryptSkillStatus
    {
        public readonly bool Available;
        public readonly string Title,Status,Cost,Reason;
        public readonly float CooldownRemaining,CooldownDuration;
        public CryptSkillStatus(bool available,string title,string status,string cost,string reason,float remaining,float duration)
        {Available=available;Title=title;Status=status;Cost=cost;Reason=reason;CooldownRemaining=remaining;CooldownDuration=duration;}
    }
    public sealed partial class CryptChapter
    {
        GUIStyle skillTitleStyle,skillStateStyle,skillCostStyle;
        public CryptSkillStatus GetSkillStatus(CryptSkill skill)
        {
            bool burst=skill==CryptSkill.BloodBurst,blood=skill==CryptSkill.Regeneration;
            string title=burst?"Q / BLOOD BURST":blood?"2 / REGENERATE":"1 / POTION";
            string cost=burst?HunterRules.BloodBurstCost+" BP / +"+(progress.Fallen?0:HunterRules.BloodBurstCorruption)+" C":blood?HunterRules.RegenCost+" BP / +"+(progress.Fallen?0:HunterRules.RegenCorruption)+" C":progress.potions+"/"+HunterRules.MaxPotions+" · +"+HunterRules.ComputePotionHeal(progress.infected)+" HP";
            float duration=burst?HunterRules.BloodBurstCooldown:blood?HunterRules.RegenCooldown:0,remaining=Mathf.Max(0,(burst?burstReadyAt:blood?regenerationReadyAt:0)-Time.time);
            CryptSkillStatus State(bool ready,string status,string reason)=>new CryptSkillStatus(ready,title,status,cost,reason,remaining,duration);
            if(!health || health.IsDead)return State(false,"DEFEATED","Return to the checkpoint before using a skill.");
            if(SessionBlocked || DemoGameplayGate.InputBlocked || menu || ModalOpen || EvidenceInspection.IsOpen)return State(false,"PAUSED","Resume play before using a skill.");
            if(movement && movement.IsDodging)return State(false,"DODGING","Finish Dodge before starting another action.");
            if(!CombatActionReady)return State(false,"BUSY","Finish or cancel the current sword action first.");
            if(!string.IsNullOrEmpty(Action) && Action!="Basic Attack")
            {
                string own=burst?"Blood Burst":blood?"Regeneration":"Potion";
                return State(false,Action==own?(released?"RECOVERY":burst?"CASTING":"CHANNELING"):"BUSY","Finish the current action before using this skill.");
            }
            if((burst || blood) && !progress.infected)return State(false,"LOCKED","Blood abilities are not available before infection.");
            if(burst && !progress.burstEquipped && !progress.Fallen)return State(false,"NOT EQUIPPED","Equip Blood Burst in the preparation area.");
            if(!burst && !blood && progress.Fallen)return State(false,"UNAVAILABLE","Potions cannot be used in Fallen form.");
            if(!burst && !blood && progress.potions<=0)return State(false,"NO POTIONS","No potions remain.");
            if(!burst && health.Health==health.maxHealth)return State(false,"FULL HP","Health is already full.");
            if(remaining>0)return State(false,"CD "+(Mathf.Ceil(remaining*10)/10).ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+"s","Skill is cooling down.");
            int required=burst?HunterRules.BloodBurstCost:blood?HunterRules.RegenCost:0;
            if(progress.bp<required)return State(false,"NEED "+required+" BP","Not enough BP. Land basic hits to recover blood.");
            return State(true,"READY",null);
        }
        void DrawSkillHUD()
        {
            if(skillTitleStyle==null)
            {
                skillTitleStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=14,fontStyle=FontStyle.Bold};
                skillStateStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=16,fontStyle=FontStyle.Bold};
                skillCostStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=13};
            }
            if(progress.infected)
            {
                GUI.color=new Color(1,1,1,Action=="Infection"?Mathf.InverseLerp(.76f,.94f,ActionProgress):1);
                DrawSkillCard(new Rect(868,800,172,65),GetSkillStatus(CryptSkill.BloodBurst));
                DrawSkillCard(new Rect(1048,800,172,65),GetSkillStatus(CryptSkill.Potion));
                DrawSkillCard(new Rect(1228,800,172,65),GetSkillStatus(CryptSkill.Regeneration));
                GUI.color=Color.white;
            }
            else
            {
                DrawSkillCard(new Rect(1048,800,172,65),GetSkillStatus(CryptSkill.Potion));
            }
        }
        void DrawSkillCard(Rect rect,CryptSkillStatus state)
        {
            Color tint=GUI.color;
            GUI.color=new Color(.065f,.071f,.082f,tint.a);GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=new Color(gold.r,gold.g,gold.b,tint.a*(state.Available?1:.35f));GUI.DrawTexture(new Rect(rect.x,rect.y,2,rect.height),Texture2D.whiteTexture);
            GUI.color=new Color(.82f,.8f,.75f,tint.a);GUI.Label(new Rect(rect.x+9,rect.y+4,rect.width-15,22),CryptText.T(state.Title),skillTitleStyle);
            GUI.color=state.Available?new Color(gold.r,gold.g,gold.b,tint.a):new Color(.62f,.63f,.65f,tint.a);
            GUI.Label(new Rect(rect.x+9,rect.y+21,rect.width-15,25),CryptText.T(state.Status),skillStateStyle);
            GUI.color=new Color(.66f,.66f,.65f,tint.a);GUI.Label(new Rect(rect.x+9,rect.y+41,rect.width-15,23),CryptText.T(state.Cost),skillCostStyle);
            GUI.color=tint;
            if(state.CooldownRemaining>0)Bar(new Rect(rect.x+9,rect.y+60,rect.width-18,3),state.CooldownRemaining/state.CooldownDuration,gold);
        }
    }
}
