using UnityEngine;
namespace VampireHunter.Crypt
{
    public sealed partial class CryptChapter
    {
        public const string CompactControls="LMB Strike   Hold RMB Guard   Space Dodge   R Combo   F Sword   T Torch   MMB Lock   E Interact   J Notes   Esc Pause";
        public const string FullControls="WASD Move   /   Shift Run   /   Space Dodge   /   F Equip sword\nLMB Attack   /   R Combo   /   Hold RMB Guard   /   MMB Lock target\nE Interact   /   Hold E Absorb essence   /   Q Blood Burst   /   1 Potion   /   2 Regenerate\nTab Release/capture cursor   /   P Prepare   /   L Loadout   /   3 Ash   /   Esc Pause";
        GUIStyle controlHintStyle,contextHintStyle;
        public string PreparationGuidance => !progress.infected?"The crypt lies beyond the library.\nInvestigate the ancient seal and search for the missing villagers.":
            progress.InCombat?"Battle in progress. Q breaks the blood shield; basic hits restore BP.\nWatch the guardian and move out of orange warnings.":
            progress.cleared || !progress.echoAttuned || CurrentRoom == 4 ? ObjectiveText :
            "Equip Blood Burst, then use the Rune Stone to begin the ritual.\nQ breaks the blood shield; basic hits restore BP.\nMove out of orange warnings.";
        public string ObjectivePhase
        {
            get
            {
                if(health && health.IsDead)return "DEFEATED";
                if(progress.InCombat)return elite && !elite.Shielded?"SHIELD BROKEN":"BLOOD SHIELD";
                if(progress.cleared)return progress.fragment && progress.survivorHeard?"EXIT READY":"CLEARED";
                return progress.infected && CurrentRoom==5?"PREPARATION":"EXPLORATION";
            }
        }
        void DrawUnifiedCombatHUD()
        {
            var combat=GetComponent<CryptCombatDriver>();if(!combat)return;
            if(controlHintStyle==null)
            {
                controlHintStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=12};
                contextHintStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=16,alignment=TextAnchor.MiddleCenter};
            }
            if (combat.Arena && combat.Arena.InCombat)
            {
                GUI.Label(new Rect(43,860,65,19),CryptText.T("STA "+Mathf.CeilToInt(combat.Fighter.stamina)),controlHintStyle);
                Bar(new Rect(108,865,170,4),combat.Fighter.stamina/100f,new Color(.38f,.58f,.43f));
            }
            if(!BlocksActions && !health.IsDead && !combat.Inspecting)GUI.Label(new Rect(310,867,1090,20),CryptText.T(CompactControls),controlHintStyle);
            if(health.IsDead || BlocksActions || combat.Inspecting)return;
            var hint=combat.InteractionHint;if(string.IsNullOrEmpty(hint))return;
            Panel(new Rect(455,704,640,34));GUI.color=gold;
            GUI.Label(new Rect(463,707,624,29),CryptText.T(hint),contextHintStyle);GUI.color=Color.white;
        }
    }
}
