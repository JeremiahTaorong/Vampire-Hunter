using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace VampireHunter.Crypt
{
    public enum CryptSequence { None, Entrance, Infection, Guardian }

    // Chapter-owned content. The existing presentation component owns input and the game clock.
    [DefaultExecutionOrder(325)]
    public sealed class CryptCinematics : MonoBehaviour
    {
        public const float EntranceSeconds=9, InfectionSeconds=13, GuardianSeconds=10;
        public const string EntranceId="crypt.04.entrance.v1", GuardianId="crypt.05.guardian.v1";
        public CryptChapter chapter;
        public CryptSequence Current { get; private set; }
        public bool IsPlayingSequence => Current != CryptSequence.None || (Presenter && Presenter.IsPlaying);
        public bool GuardianSeen {get{EnsureWatchedState();return guardianSeen;}}
        public float Seconds => Presenter ? Presenter.Progress*Duration : 0;
        public float Duration => Current==CryptSequence.Entrance?EntranceSeconds:Current==CryptSequence.Infection?InfectionSeconds:GuardianSeconds;
        DemoPresentation Presenter => GetComponent<DemoPresentation>();
        Camera view;
        CryptCameraCutaway cutaway;
        Transform oldCutawayTarget,focus;
        Vector3 actorPosition;
        Vector3 guardianPosition;
        Quaternion actorRotation;
        Quaternion guardianRotation;
        float originalFov,lastSeconds;
        Animator actorAnimator,guardianAnimator;
        AnimatorUpdateMode actorMode,guardianMode;
        float actorSpeed,guardianSpeed;
        Renderer entryBlock;
        bool entryBlockHidden;
        Light fill;
        Renderer shieldRenderer;
        MaterialPropertyBlock oldShieldBlock;
        readonly List<ParticleSystem> torchParticles=new List<ParticleSystem>();
        readonly List<bool> particleClocks=new List<bool>();
        readonly List<float> particleSpeeds=new List<float>();
        float pausedActorSpeed,pausedGuardianSpeed;
        AudioSource drone,events;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly List<AudioClip> ownedAudio=new List<AudioClip>();
        readonly List<Renderer> veins=new List<Renderer>();
        readonly List<MaterialPropertyBlock> oldVeinBlocks=new List<MaterialPropertyBlock>();
        bool audioPaused;
        CryptSoundscape soundscape;
        CryptInfectionPerformance performance;
        bool watchedLoaded,entranceSeen,guardianSeen;
        Vector3 gameplayEye;
        Quaternion gameplayRotation;
        string watchedDirectory;
        GUIStyle titleStyle,smallStyle;

        public void RefreshWatchedState(){watchedLoaded=false;EnsureWatchedState();}
        void EnsureWatchedState()
        {
            var presenter=Presenter;
            if(!presenter)return;
            if(watchedLoaded && string.Equals(watchedDirectory,presenter.SaveDirectoryOverride,StringComparison.Ordinal))return;
            watchedDirectory=presenter.SaveDirectoryOverride;
            entranceSeen=presenter.HasSeen(EntranceId);guardianSeen=presenter.HasSeen(GuardianId);watchedLoaded=true;
        }
        bool HasSeen(CryptSequence kind)
        {
            EnsureWatchedState();
            return kind==CryptSequence.Entrance?entranceSeen:kind==CryptSequence.Guardian && guardianSeen;
        }

        IEnumerator Start(){yield return null;TryAutomatic();}
        void Update()
        {
            if(Current==CryptSequence.None){TryAutomatic();return;}
            if(!Presenter || !Presenter.IsPlaying){Restore();return;}
            if(Presenter.Paused!=audioPaused)
            {
                audioPaused=Presenter.Paused;
                if(audioPaused){drone.Pause();events.Pause();}else{drone.UnPause();events.UnPause();}
                if(soundscape)soundscape.SetCinematicPaused(audioPaused);
                if(actorAnimator){if(audioPaused){pausedActorSpeed=actorAnimator.speed;actorAnimator.speed=0;}else actorAnimator.speed=pausedActorSpeed;}
                if(guardianAnimator){if(audioPaused){pausedGuardianSpeed=guardianAnimator.speed;guardianAnimator.speed=0;}else guardianAnimator.speed=pausedGuardianSpeed;}
                for(int i=0;i<torchParticles.Count;i++)if(torchParticles[i]){var main=torchParticles[i].main;main.simulationSpeed=audioPaused?0:particleSpeeds[i];}
            }
        }
        void TryAutomatic()
        {
            if(!chapter || !chapter.autoLoad || chapter.BlocksActions || DemoGameplayGate.InputBlocked
                || CinematicChapterReveal.IsPlaying || CryptEntranceCinematic.IsPlaying
                || chapter.GetComponent<DemoHealth>().IsDead || chapter.progress.InCombat || Time.timeScale<=0)return;
            if(!chapter.progress.infected && Vector3.Distance(chapter.transform.position,chapter.preInfectionSpawn.position)<2)
                PlayEntrance();
            else if(chapter.progress.echoAttuned && !chapter.progress.cleared && chapter.transform.position.z>=34 && chapter.transform.position.z<39)
                PlayGuardian();
        }
        public bool PlayEntrance(bool replay=false)
        {
            if(!chapter || chapter.progress.infected || chapter.progress.InCombat)return false;
            return Begin(CryptSequence.Entrance,EntranceId,EntranceSeconds,null,null,null,replay);
        }
        public bool PlayGuardian(bool replay=false)
        {
            if(!chapter || !chapter.progress.echoAttuned || chapter.progress.InCombat || chapter.progress.cleared
                || CinematicChapterReveal.IsPlaying || DemoPresentation.Active
                || !Presenter || Time.timeScale<=0 || (!replay && HasSeen(CryptSequence.Guardian)))return false;
            return Begin(CryptSequence.Guardian,GuardianId,GuardianSeconds,null,null,null,replay);
        }
        public bool PlayInfection(Action<float> state,Action completed,Action canceled)
        {
            return Begin(CryptSequence.Infection,"crypt.infection.v2",InfectionSeconds,state,completed,canceled,true);
        }
        bool Begin(CryptSequence kind,string id,float duration,Action<float> state,Action completed,Action canceled,bool replay)
        {
            if(!Presenter || DemoPresentation.Active || Time.timeScale<=0 || (!replay && HasSeen(kind)))return false;
            view=GetComponent<Camera>();cutaway=GetComponent<CryptCameraCutaway>();
            actorPosition=chapter.transform.position;actorRotation=chapter.transform.rotation;originalFov=view.fieldOfView;
            actorAnimator=chapter.GetComponentInChildren<Animator>();guardianAnimator=chapter.elite?chapter.elite.animator:null;
            if(chapter.elite){guardianPosition=chapter.elite.transform.position;guardianRotation=chapter.elite.transform.rotation;}
            if(actorAnimator){actorMode=actorAnimator.updateMode;actorSpeed=actorAnimator.speed;}
            if(guardianAnimator){guardianMode=guardianAnimator.updateMode;guardianSpeed=guardianAnimator.speed;}
            if(!focus)focus=new GameObject("Crypt cinematic focus").transform;
            oldCutawayTarget=cutaway?cutaway.target:null;
            if(cutaway)cutaway.target=focus;
            var boundary=GameObject.Find("Return to library");entryBlock=boundary?boundary.GetComponent<Renderer>():null;
            if(entryBlock){entryBlockHidden=entryBlock.forceRenderingOff;entryBlock.forceRenderingOff=true;}
            veins.Clear();oldVeinBlocks.Clear();
            if(kind==CryptSequence.Infection && chapter.perception && chapter.perception.bloodSight)
                foreach(var renderer in chapter.perception.bloodSight.GetComponentsInChildren<Renderer>(true))
                {var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);veins.Add(renderer);oldVeinBlocks.Add(block);}
            PrepareAudio();soundscape=chapter.GetComponent<CryptSoundscape>();Current=kind;lastSeconds=-.01f;audioPaused=false;
            performance=chapter.GetComponent<CryptInfectionPerformance>();
            if(kind==CryptSequence.Infection && performance)performance.Begin(actorAnimator,chapter.pulseMaterial);
            if(!fill){fill=new GameObject("Cinematic soft bounce").AddComponent<Light>();fill.transform.SetParent(transform);fill.type=LightType.Point;fill.shadows=LightShadows.None;fill.range=8;fill.intensity=6.5f;fill.color=new Color(.55f,.62f,.78f);}
            fill.enabled=true;
            shieldRenderer=kind==CryptSequence.Guardian && chapter.elite.shield?chapter.elite.shield.GetComponent<Renderer>():null;
            if(shieldRenderer){oldShieldBlock=new MaterialPropertyBlock();shieldRenderer.GetPropertyBlock(oldShieldBlock);var block=new MaterialPropertyBlock();shieldRenderer.GetPropertyBlock(block);block.SetColor("_BaseColor",new Color(.34f,.025f,.045f,.32f));shieldRenderer.SetPropertyBlock(block);}
            gameplayEye=view.transform.position;
            gameplayRotation=view.transform.rotation;
            bool accepted;
            try
            {
                accepted=Presenter.Play(id,duration,t=>{state?.Invoke(t);Sample(t*duration);},
                    ()=>{try{completed?.Invoke();if(kind==CryptSequence.Entrance)entranceSeen=true;else if(kind==CryptSequence.Guardian)guardianSeen=true;}finally{Restore(kind==CryptSequence.Guardian);}},
                    ()=>{try{canceled?.Invoke();}finally{Restore();}},replay);
            }
            catch{Restore();throw;}
            if(!accepted){Restore();return false;}
            if(kind==CryptSequence.Entrance || kind==CryptSequence.Guardian)
            {
                bool entry=kind==CryptSequence.Entrance;
                CinematicChapterReveal.BeginOverScene(chapter.gameObject,
                    entry?CourtyardText.Get("THE CRYPT","地下墓穴"):CourtyardText.Get("RITUAL HALL","血祭大厅"),
                    entry?CourtyardText.Get("CHAPTER III","第三章"):CourtyardText.Get("CHAPTER IV","第四章"),Presenter);
            }
            if(actorAnimator)actorAnimator.updateMode=AnimatorUpdateMode.UnscaledTime;
            if(guardianAnimator)guardianAnimator.updateMode=AnimatorUpdateMode.UnscaledTime;
            torchParticles.Clear();particleClocks.Clear();particleSpeeds.Clear();
            foreach(var particle in chapter.GetComponentsInChildren<ParticleSystem>(true))
            {torchParticles.Add(particle);var main=particle.main;particleClocks.Add(main.useUnscaledTime);particleSpeeds.Add(main.simulationSpeed);main.useUnscaledTime=true;particle.Clear(true);}
            drone.clip=clips["drone"];drone.volume=kind==CryptSequence.Infection?.07f:.11f;drone.Play();
            return true;
        }
        static float Smooth(float value)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(value));
        void Frame(Vector3 target,Vector3 offset,float fov)
        {
            view.transform.position=target+offset;view.transform.LookAt(target);view.fieldOfView=fov;
            if(fill){fill.transform.position=target+new Vector3(.3f,2,-.5f);fill.color=new Color(.55f,.62f,.78f);}
            focus.position=target-Vector3.up;
        }
        // Return to the exact live orbit without pulling the player through geometry.
        void HandBack(Vector3 eye,Vector3 aim,float fov,float t)
        {
            if(RunStorage.ReducedMotion)t=t<.5f?0:1;
            view.transform.SetPositionAndRotation(Vector3.Lerp(eye,gameplayEye,t),
                Quaternion.Slerp(Quaternion.LookRotation(aim-eye),gameplayRotation,t));
            view.fieldOfView=Mathf.Lerp(fov,originalFov,t);
            focus.position=Vector3.Lerp(aim-Vector3.up,actorPosition,t);
            if(fill)fill.transform.position=actorPosition+Vector3.up*2;
        }
        void Sample(float seconds)
        {
            if(performance && Current==CryptSequence.Infection)performance.Sample(seconds);
            if(cutaway)cutaway.showSurvivorDetails=Current==CryptSequence.Guardian && seconds>=4 && seconds<7;
            if(Current==CryptSequence.Entrance)
            {
                // The playable vault drops to 5.65 m over the aisle. These camera
                // rails are inside the shell, including the approach to the seal.
                if(seconds<3.5f)
                {
                    float t=RunStorage.ReducedMotion?.45f:Smooth(seconds/3.5f);
                    var eye=Vector3.Lerp(new Vector3(-1.05f,2.15f,3.85f),new Vector3(.3f,2.9f,10.7f),t);
                    var center=new Vector3(0,1,21);
                    Frame(center,eye-center,Mathf.Lerp(56,46,t));
                    Presenter.Subtitle=CryptText.T("The old seals were disturbed from within.");
                }
                else if(seconds<6.4f)
                {
                    float t=RunStorage.ReducedMotion?.5f:Smooth((seconds-3.5f)/2.9f);
                    Frame(new Vector3(0,.48f,21),Vector3.Lerp(new Vector3(-2.4f,3.75f,-5.4f),new Vector3(1.15f,2.65f,-4.45f),t),47);
                    Presenter.Subtitle=CryptText.T("Something is sealed beneath these stones.");
                }
                else
                {
                    float t=Smooth((seconds-6.4f)/2.6f);
                    HandBack(actorPosition+new Vector3(1.45f,1.45f,-1.75f),
                        actorPosition+new Vector3(0,1.25f,1.1f),51,t);
                    Presenter.Subtitle="";
                }
                SoundAt(.8f,"drip",seconds);SoundAt(2.4f,"drip",seconds);SoundAt(3.5f,"seal",seconds);
                SoundAt(6.6f,"chain",seconds);
            }
            else if(Current==CryptSequence.Guardian)
            {
                Vector3 facing=actorPosition-guardianPosition;facing.y=0;
                if(facing.sqrMagnitude>.01f)chapter.elite.transform.rotation=Quaternion.Slerp(guardianRotation,Quaternion.LookRotation(facing),Smooth(seconds/3));
                if(seconds<4)
                {
                    float t=Smooth(seconds/4);Frame(new Vector3(0,.9f,45),Vector3.Lerp(new Vector3(-1.1f,4.5f,-9.9f),new Vector3(.6f,3.1f,-6.85f),t),45);
                    Presenter.Subtitle=CryptText.T("The altar feeds the guardian's blood shield.");
                }
                else if(seconds<7)
                {
                    Frame(Vector3.Lerp(new Vector3(8.1f,.65f,49.2f),new Vector3(8.8f,.8f,49.1f),Smooth((seconds-4)/3)),new Vector3(-2.3f,2.15f,-5.13f),45);
                    fill.transform.position=new Vector3(8.5f,2.7f,47.5f);fill.color=new Color(.9f,.65f,.41f);
                    Presenter.Subtitle=CryptText.T("A few were kept alive.");
                }
                else
                {
                    float t=Smooth((seconds-7)/3);HandBack(actorPosition+new Vector3(-1.2f,2.9f,-1.7f),guardianPosition+Vector3.up,46,t);
                    Presenter.Subtitle=CryptText.T("Prepare before you approach the ritual.");
                }
                SoundAt(.6f,"chain",seconds);SoundAt(3.1f,"seal",seconds);SoundAt(4.5f,"breath",seconds);
                if (chapter.setPieces && chapter.ritual)
                    chapter.setPieces.ShowGuardianCharge(guardianPosition + Vector3.up,
                        chapter.ritual.transform.position + Vector3.up * .72f, seconds);
            }
            else if(Current==CryptSequence.Infection)
            {
                if(seconds<3)
                {
                    Frame(Vector3.Lerp(actorPosition+Vector3.up*.6f,new Vector3(0,.4f,21),Smooth(seconds/3)),new Vector3(-1.8f,3.95f,-5.45f),45);
                    Presenter.Subtitle=CryptText.T("The seal answers living blood.");
                }
                else if(seconds<7)
                {
                    float pulse=Mathf.Sin((seconds-3)*8)*.025f;
                    Frame(actorPosition+Vector3.up*.85f+Vector3.right*pulse,new Vector3(1.65f,1.55f,-3.4f),43);
                    Presenter.Subtitle="";
                }
                else if(seconds<10)
                {
                    Vector3 target=seconds<8.6f?Vector3.Lerp(new Vector3(0,.3f,21),new Vector3(-2,.1f,17),Smooth((seconds-7)/1.6f)):new Vector3(-2.4f,.3f,10);
                    Frame(target,new Vector3(1.6f,3.3f,-3.8f),46);
                    Presenter.Subtitle=CryptText.T("Follow the pulse back to the old hunter seal.");
                }
                else
                {
                    float t=Smooth((seconds-10)/3);HandBack(actorPosition+new Vector3(1.1f,2.4f,-3.35f),actorPosition+Vector3.up,46,t);
                    Presenter.Subtitle="";
                }
                float reveal=Mathf.InverseLerp(7,10,seconds);
                foreach(var renderer in veins)
                {
                    if(!renderer || !renderer.sharedMaterial || !renderer.sharedMaterial.HasProperty("_BaseColor"))continue;
                    var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                    Color color=renderer.sharedMaterial.GetColor("_BaseColor");color.a*=reveal;block.SetColor("_BaseColor",color);renderer.SetPropertyBlock(block);
                }
                SoundAt(2.8f,"seal",seconds);SoundAt(3.8f,"breath",seconds);SoundAt(5.8f,"breath",seconds);SoundAt(7,"breath",seconds);
            }
            lastSeconds=seconds;
        }
        void SoundAt(float at,string cue,float seconds)
        {
            if(lastSeconds<at && seconds>=at && seconds-lastSeconds<1 && !audioPaused)events.PlayOneShot(clips[cue]);
        }
        void Restore(bool facePlayer=false)
        {
            if(Current==CryptSequence.None)return;
            Current=CryptSequence.None;
            if (chapter && chapter.setPieces) chapter.setPieces.EndGuardianCharge();
            if(performance)performance.End();
            if(chapter)
            {
                chapter.Warp(actorPosition);
                chapter.transform.rotation=actorRotation;
                chapter.GetComponent<HunterGameplayAnimator>()?.SetState("Idle");
                if(chapter.elite){var agent=chapter.elite.GetComponent<NavMeshAgent>();if(agent.enabled && agent.isOnNavMesh)agent.Warp(guardianPosition);Vector3 facing=actorPosition-guardianPosition;facing.y=0;chapter.elite.transform.rotation=facePlayer && facing.sqrMagnitude>.01f?Quaternion.LookRotation(facing):guardianRotation;}
            }
            if(actorAnimator){actorAnimator.updateMode=actorMode;actorAnimator.speed=actorSpeed;}
            if(guardianAnimator){guardianAnimator.updateMode=guardianMode;guardianAnimator.speed=guardianSpeed;}
            for(int i=0;i<torchParticles.Count;i++)if(torchParticles[i]){var main=torchParticles[i].main;main.useUnscaledTime=particleClocks[i];main.simulationSpeed=particleSpeeds[i];}
            torchParticles.Clear();particleClocks.Clear();particleSpeeds.Clear();
            if(fill)fill.enabled=false;
            if(shieldRenderer)shieldRenderer.SetPropertyBlock(oldShieldBlock);
            for(int i=0;i<veins.Count;i++)if(veins[i])veins[i].SetPropertyBlock(oldVeinBlocks[i]);
            veins.Clear();oldVeinBlocks.Clear();
            if(entryBlock)entryBlock.forceRenderingOff=entryBlockHidden;
            if(cutaway){cutaway.showSurvivorDetails=false;cutaway.target=oldCutawayTarget;cutaway.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);}
            if(drone)drone.Stop();if(events)events.Stop();
            if(soundscape)soundscape.SetCinematicPaused(false);
        }
        void PrepareAudio()
        {
            if(drone)return;
            drone=gameObject.AddComponent<AudioSource>();drone.playOnAwake=false;drone.loop=true;
            events=gameObject.AddComponent<AudioSource>();events.playOnAwake=false;events.volume=.18f;
            foreach(var name in new[]{"drone","drip","step","seal","chain","breath"}){var clip=MakeAudio(name);clips[name]=clip;ownedAudio.Add(clip);}
            var bank=Resources.Load<CryptAudioBank>("CryptAudioBank");
            if(bank){if(bank.ambience)clips["drone"]=bank.ambience;if(bank.repositorySteps.Length>0)clips["step"]=bank.repositorySteps[0];var chain=bank.Find("memory");if(chain!=null && chain.clips.Length>0)clips["chain"]=chain.clips[0];}
        }
        static AudioClip MakeAudio(string cue)
        {
            const int rate=22050;float duration=cue=="drone"?2:cue=="seal"?1.6f:.65f;
            var data=new float[(int)(rate*duration)];var rng=new System.Random(cue.Length*113);float noise=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;noise=Mathf.Lerp(noise,(float)rng.NextDouble()*2-1,.12f);
                float envelope=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/duration))*Mathf.Exp(-t*3);
                float value=cue=="drone"?(Mathf.Sin(t*2*Mathf.PI*44)+.35f*Mathf.Sin(t*2*Mathf.PI*66))*.12f:
                    cue=="drip"?Mathf.Sin(t*2*Mathf.PI*(1300-600*t))*Mathf.Exp(-t*24)*.35f:
                    cue=="seal"?(Mathf.Sin(t*2*Mathf.PI*73)+.3f*Mathf.Sin(t*2*Mathf.PI*146))*envelope*.35f:
                    noise*envelope*(cue=="chain"?.8f:cue=="step"?.5f:.28f);
                data[i]=Mathf.Clamp(value,-.6f,.6f);
            }
            var clip=AudioClip.Create("Original crypt cinematic "+cue,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        void OnGUI()
        {
            if(Current==CryptSequence.None || !Presenter || !Presenter.IsPlaying)return;
            var matrix=GUI.matrix;var color=GUI.color;GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1440f,Screen.height/900f,1));
            if(titleStyle==null){titleStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=30,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};smallStyle=new GUIStyle(GUI.skin.label){font=CryptText.ChineseFont,fontSize=18,alignment=TextAnchor.MiddleCenter};}
            float seconds=Seconds;
            if(Current==CryptSequence.Infection)
            {
                float red=seconds<3?0:seconds<7?Mathf.Sin((seconds-3)/4*Mathf.PI)*.14f:0;
                GUI.color=new Color(.2f,.005f,.015f,red);GUI.DrawTexture(new Rect(0,65,1440,705),Texture2D.whiteTexture);
                if(seconds>=10 && chapter.progress.infected)
                {
                    float alpha=Mathf.InverseLerp(10,12,seconds);GUI.color=new Color(.75f,.65f,.55f,alpha);
                    GUI.Label(new Rect(260,786,920,30),CryptText.T("INFECTED"),smallStyle);
                    GUI.color=new Color(.83f,.32f,.32f,alpha);GUI.Label(new Rect(260,817,920,27),CryptText.T("BLOOD  "+chapter.progress.bp+"     /     CORRUPTION  "+chapter.progress.EffectiveC),smallStyle);
                }
            }
            GUI.color=color;GUI.matrix=matrix;
        }
        void OnDisable(){if(Current!=CryptSequence.None && Presenter && Presenter.IsPlaying)Presenter.Cancel();Restore();}
        void OnDestroy(){if(focus)Destroy(focus.gameObject);foreach(var clip in ownedAudio)if(clip)Destroy(clip);}
    }
}
