#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using UnityEngine;

namespace VampireHunter.Crypt
{
    // Explicit isolated review entry; never runs during ordinary gameplay.
    public sealed class CryptCinematicShowcase:MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--crypt-cinematic-showcase")<0)return;
            var chapter=FindObjectOfType<CryptChapter>();if(!chapter)return;
            chapter.autoLoad=false;
            if(string.IsNullOrEmpty(chapter.saveRootOverride))chapter.saveRootOverride=System.IO.Path.Combine(Application.persistentDataPath,"CryptCinematicReview");
            new GameObject("04 and 05 cinematic review").AddComponent<CryptCinematicShowcase>();
        }
        bool complete;
        CryptChapter reviewChapter;
        IEnumerator Start(){yield return null;yield return Show();}
        IEnumerator Show()
        {
            complete=false;var chapter=reviewChapter=FindObjectOfType<CryptChapter>();var sequence=Camera.main.GetComponent<CryptCinematics>();
            chapter.SetPreset(0);sequence.PlayEntrance(true);
            yield return WaitForSequence(sequence);
            chapter.Warp(new Vector3(0,0,18.8f));chapter.Interact("seal");
            yield return WaitForSequence(sequence);
            chapter.SetPreset(1);sequence.PlayGuardian(true);
            yield return WaitForSequence(sequence);
            complete=true;chapter.Interact("preparation");chapter.enabled=false;
        }
        static IEnumerator WaitForSequence(CryptCinematics sequence)
        {
            while(sequence.IsPlayingSequence || CinematicChapterReveal.BlocksInput ||
                CryptEntranceCinematic.BlocksInput || DemoGameplayGate.InputBlocked)yield return null;
        }
        void Replay(){var chapter=reviewChapter;chapter.enabled=true;if(chapter.PreparationOpen)chapter.TogglePreparation();StartCoroutine(Show());}
        void Update(){if(complete && Input.GetKeyDown(KeyCode.R))Replay();}
        void OnGUI()
        {
            if(!complete)return;
            int depth=GUI.depth;GUI.depth=-1000;
            var matrix=GUI.matrix;var color=GUI.color;GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1440f,Screen.height/900f,1));
            GUI.color=new Color(.02f,.025f,.035f,1);GUI.DrawTexture(new Rect(0,0,1440,900),Texture2D.whiteTexture);GUI.color=Color.white;
            var style=new GUIStyle(GUI.skin.label){fontSize=32,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(180,245,1080,70),"CINEMATIC PREVIEW COMPLETE",style);style.fontSize=21;
            GUI.Label(new Rect(180,325,1080,60),"04 / BENEATH THE SEAL     -     INFECTION     -     05 / THE LAST RITUAL",style);
            if(GUI.Button(new Rect(460,440,520,65),"Replay the three scenes / R"))Replay();
            if(GUI.Button(new Rect(460,530,520,65),"Close preview"))Application.Quit();
            GUI.color=color;GUI.matrix=matrix;GUI.depth=depth;
        }
    }
}
#endif
