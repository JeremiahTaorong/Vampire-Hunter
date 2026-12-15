using UnityEngine;

namespace VampireHunter.Crypt
{
    public sealed partial class CryptChapter
    {
        readonly RaycastHit[] interactionHits=new RaycastHit[64];
        GUIStyle interactionHintStyle;
        bool PickInteraction(Vector2 pointer,out DemoInteractable target,out string action)
        {
            target=null;action=null;
            if(!movement || !movement.viewCamera || IsHudPoint(pointer))return false;
            int count=Physics.RaycastNonAlloc(movement.viewCamera.ScreenPointToRay(pointer),interactionHits,200,~0,QueryTriggerInteraction.Collide);
            int first=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var collider=interactionHits[i].collider;
                if(!collider || collider.transform.IsChildOf(transform))continue;
                if(interactionHits[i].distance<distance){distance=interactionHits[i].distance;first=i;}
            }
            if(first<0)return false;
            // Only inspect the nearest actual surface. Walls and rubble still block selection.
            var hit=interactionHits[first].collider;
            var proxy=hit.GetComponentInParent<CryptClickTarget>();
            target=proxy?proxy.target:hit.GetComponentInParent<DemoInteractable>();
            var interaction=target?target.GetComponent<CryptInteractable>():null;
            if(!interaction){target=null;return false;}
            action=interaction.action;
            if(action=="echo" && !progress.infected){target=null;action=null;return false;}
            return true;
        }
        bool TryCryptInteractionClick(Vector2 pointer,bool overUI)
        {
            if(overUI || !CanRequestAction || !PickInteraction(pointer,out var target,out var action))return false;
            if(Action=="Basic Attack" && !TryCancelBasicAttack())return false;
            if(action=="seal" && progress.infected || action=="echo" && progress.echoAttuned){movement.SelectEnemy(null);movement.TakeManualControl();Interact(action);return true;}
            if(!target.isActiveAndEnabled)return false;
            movement.BeginInteraction(target);return true;
        }
        public string InteractionHintAt(Vector2 pointer)
        {
            if(!PickInteraction(pointer,out var target,out var action))return null;
            if(action=="seal")return progress.infected?"BLOOD SEAL / Already investigated":"ANCIENT BLOOD SEAL / Left click to investigate";
            if(action=="echo")
            {
                if (setPieces && setPieces.PassageOpening) return "OLD HUNTER SEAL / Gate opening";
                return progress.echoAttuned?"OLD HUNTER SEAL / Attuned - passage open":"OLD HUNTER SEAL / Left click to attune";
            }
            return "Left click / "+target.evidenceText;
        }
        void DrawInteractionHint()
        {
            if(GetComponent<CryptCombatDriver>())return; // New controller draws its E interaction prompt.
            if(!CanRequestAction || menu || ModalOpen || DemoGameplayGate.InputBlocked || EvidenceInspection.IsOpen || inputFrame.PointerOverUI)return;
            string hint=InteractionHintAt(Input.mousePosition);if(string.IsNullOrEmpty(hint))return;
            if(interactionHintStyle==null)interactionHintStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=17,alignment=TextAnchor.MiddleCenter,wordWrap=true};
            float x=Mathf.Clamp(Input.mousePosition.x/Screen.width*1440+18,20,1010);
            float y=Mathf.Clamp((Screen.height-Input.mousePosition.y)/Screen.height*900-57,110,720);
            var rect=new Rect(x,y,410,48);Panel(rect);GUI.color=gold;GUI.Label(new Rect(x+8,y+3,394,42),CryptText.T(hint),interactionHintStyle);GUI.color=Color.white;
        }
        string ProgressNotice()
        {
            if(!progress.infected)return CourtyardText.Get("Descend into the crypt. Investigate the ancient seal.","深入地下墓穴，调查古代血印。");
            if(!progress.echoAttuned)return CourtyardText.Get("Already infected. Follow the pulsing veins back to the old hunter seal.","已被血源感染，沿搏动的血脉返回调查旧猎人封印。");
            if(!progress.cleared && CurrentRoom==4 && !(setPieces && setPieces.PassageOpening))
                return CourtyardText.Get("The northern passage is open. Head north to the ritual hall.","北侧通道已开启，穿过北门，前往血祭大厅。");
            return CryptText.T(ObjectiveText).Replace('\n', ' ');
        }

        public string ObjectiveText
        {
            get
            {
                if (!progress.infected) return "Follow the disturbed tombs. Investigate the ancient blood seal.";
                if (!progress.echoAttuned) return "Follow the pulsing veins back to the old hunter seal.";
                if (setPieces && setPieces.PassageOpening) return "Follow the lit torches toward the opening north gate.";
                if (CurrentRoom == 4) return "Cross the north gate.\nEnter the ritual hall.";
                if (progress.InCombat)
                {
                    if (elite && !elite.Shielded) return "Shield down: attack now.\nMove out of orange warnings.";
                    return "Q: break the blood shield.\nBasic hits restore BP.\nMove out of orange warnings.";
                }
                if (!progress.cleared)
                {
                    if (!InBattlePreparationArea) return "Go to the preparation area at the hall entrance.";
                    if (!progress.burstEquipped && !progress.Fallen) return "Open Preparation [P].\nEquip Blood Burst.";
                    return "Use the Rune Stone or Preparation [P] to begin the ritual fight.";
                }
                if (!progress.fragment) return "Recover the antidote fragment from the altar.";
                if (!progress.survivorHeard) return "Speak to the survivor on the right.";
                return "Follow the north passage to the ruined chapel.";
            }
        }

        public string RitualHint
        {
            get
            {
                if (!progress.InCombat || !ritual || !ritual.Warning || InterruptNotice != null) return null;
                if (elite && elite.Shielded) return "Q the red conduit to interrupt. Catch the shield in the same blast.";
                return "Q the red conduit to interrupt the pulse.";
            }
        }
    }
}
