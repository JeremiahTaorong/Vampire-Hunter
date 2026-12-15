using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VampireCombatTest;
namespace VampireHunter.Crypt
{
    public sealed partial class CryptSoundscape
    {
        public CryptAudioBank Bank {get;private set;}
        public int FootstepsPlayed {get;private set;}
        public int LandingsPlayed {get;private set;}
        public int SwingsPlayed {get;private set;}
        public int PlayingFireCount=>fires.Count(x=>x && x.isPlaying);
        public bool AudioPaused=>allPaused;
        public int Played(string cue)=>played.TryGetValue(cue,out int count)?count:0;
        public AudioClip LastClip(string cue)=>lastClip.TryGetValue(cue,out var clip)?clip:null;
        readonly List<AudioSource> sources=new List<AudioSource>(),voices=new List<AudioSource>(),fires=new List<AudioSource>();
        readonly Dictionary<string,int> played=new Dictionary<string,int>(),lastVariant=new Dictionary<string,int>();
        readonly Dictionary<string,AudioClip> lastClip=new Dictionary<string,AudioClip>();
        CryptChapter chapter;
        CryptCombatDriver driver;
        CombatFighter fighter;
        CombatArena chapterArena;
        bool allPaused,poseKnown,rollLanded;
        readonly FootContacts contacts=new FootContacts();
        float lastPhase=-1;
        int lastAction=-1,windowMask;
        CombatState previousState;
        bool Blocked=>cinematicPaused || chapter && (chapter.SessionBlocked || chapter.PreparationOpen || chapter.ModalOpen || chapter.InspectingMotion || EvidenceInspection.IsOpen);
        AudioSource Source(GameObject host,bool spatial,int priority)
        {
            var source=host.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=spatial?1:0;
            source.dopplerLevel=0;source.rolloffMode=AudioRolloffMode.Logarithmic;source.minDistance=2;source.maxDistance=18;
            source.priority=priority;source.reverbZoneMix=.35f;sources.Add(source);return source;
        }
        void PrepareImportedAudio()
        {
            chapter=GetComponent<CryptChapter>();driver=GetComponent<CryptCombatDriver>();fighter=driver?driver.Fighter:null;
            sources.AddRange(new[]{ambient,heart,events});
            for(int i=0;i<12;i++)voices.Add(Source(new GameObject("Crypt sound voice "+i),true,90));
            if(driver && Bank)
            {
                chapterArena=driver.Arena;
                chapterArena.FeedbackAudio=Feedback;
            }
            if(Bank && Bank.fire)
            {
                var torchSet=FindObjectOfType<CryptWallTorchSet>();var brazierSet=FindObjectOfType<CryptBrazierLecternSet>();
                var hosts=(torchSet?torchSet.torches:new GameObject[0]).Concat(brazierSet?brazierSet.braziers:new GameObject[0]).Where(x=>x).Distinct();
                foreach(var host in hosts)
                {
                    var sound=new GameObject("Local flame sound");sound.transform.SetParent(host.transform,false);sound.transform.position=host.transform.position+Vector3.up*1.3f;
                    var source=Source(sound,true,190);source.loop=true;source.clip=Bank.fire;source.volume=.065f;source.maxDistance=13;
                    fires.Add(source);
                }
            }
            RefreshPause();
        }
        public void RefreshPause()
        {
            bool pause=Blocked;if(pause==allPaused)return;allPaused=pause;
            foreach(var source in sources){if(!source)continue;if(pause)source.Pause();else source.UnPause();}
            
        }
        AudioClip Pick(string id,AudioClip[] choices)
        {
            if(choices==null || choices.Length==0)return null;
            int previous=lastVariant.TryGetValue(id,out int value)?value:-1;
            int next=choices.Length==1?0:previous<0?Random.Range(0,choices.Length):(previous+1+Random.Range(0,choices.Length-1))%choices.Length;
            lastVariant[id]=next;return choices[next];
        }
        void Recorded(string id,AudioClip clip)
        {
            played[id]=Played(id)+1;lastClip[id]=clip;
        }
        bool ImportedCue(string id)
        {
            var entry=Bank?Bank.Find(id):null;if(entry==null)return false;
            var clip=Pick(id,entry.clips);if(!clip)return false;
            events.PlayOneShot(clip,entry.gain);Recorded(id,clip);return true;
        }
        public void PlayAt(string id,Vector3 position,float scale=1)
        {
            if(Blocked || !Bank)return;
            var entry=Bank.Find(id);if(entry==null)return;
            PlayClipAt(id,Pick(id,entry.clips),position,entry.gain*scale);
        }
        void PlayClipAt(string id,AudioClip clip,Vector3 position,float gain)
        {
            if(!clip || Blocked || voices.Count==0)return;
            var source=voices.FirstOrDefault(x=>!x.isPlaying);if(!source)source=voices.OrderByDescending(x=>x.time).First();
            source.Stop();source.transform.position=position;source.clip=clip;source.volume=Mathf.Clamp01(.4f*gain);
            source.pitch=id=="step"?Random.Range(.96f,1.04f):Random.Range(.98f,1.02f);source.Play();Recorded(id,clip);
        }
        void Feedback(Vector3 position,bool parry)
        {
            PlayAt(parry?"guard":Vector3.Distance(position,transform.position+Vector3.up)<1.1f?"hurt":"impact",position);
        }
        void LateUpdate()
        {
            if(!fighter || !Bank || Blocked || DemoPresentation.Active || !fighter.Alive || !fighter.hasControl)return;
            bool walking=(fighter.State==CombatState.Free || fighter.State==CombatState.Guard) && fighter.body.enabled && fighter.body.isGrounded;
            if(contacts.Tick(transform,fighter,walking))
            {
                PlayClipAt("step",Pick("step",Bank.repositorySteps),transform.position+Vector3.up*.1f,fighter.sprint?.95f:.75f);
                FootstepsPlayed++;
            }
        }

        void TickImportedAudio()
        {
            if(!Bank || !fighter)return;
            // Only nearby fires consume voices; each loop begins at a different point.
            var nearest=fires.Where(x=>x && x.gameObject.activeInHierarchy && Vector3.Distance(x.transform.position,transform.position)<12)
                .OrderBy(x=>(x.transform.position-transform.position).sqrMagnitude).Take(3).ToArray();
            foreach(var source in fires)
            {
                if(!source)continue;
                if(nearest.Contains(source)){if(!source.isPlaying){source.time=Random.Range(0,source.clip.length*.9f);source.Play();}}
                else if(source.isPlaying)source.Stop();
            }
            if(DemoPresentation.Active || !fighter.Alive || !fighter.hasControl){poseKnown=false;return;}
            if(!poseKnown){previousState=fighter.State;lastAction=fighter.ActionsStarted;lastPhase=-1;poseKnown=true;}
            bool changed=fighter.ActionsStarted!=lastAction || fighter.State!=previousState;
            if(changed){lastPhase=-1;windowMask=0;if(fighter.State==CombatState.Roll){rollLanded=false;PlayAt("roll",transform.position);}}
            if(fighter.State==CombatState.Attack && fighter.Attack!=null)
            {
                for(int i=0;i<fighter.Attack.windows.Length;i++)
                    if((windowMask&(1<<i))==0 && fighter.motion.Phase>=fighter.Attack.windows[i].from)
                    {windowMask|=1<<i;PlayAt("swing",transform.position+Vector3.up);SwingsPlayed++;}
            }
            if(fighter.State==CombatState.Roll && !rollLanded && fighter.motion.Phase>=.76f)
            {rollLanded=true;PlayClipAt("landing",Bank.repositoryLanding,transform.position,.8f);LandingsPlayed++;}
            if((fighter.State==CombatState.Draw || fighter.State==CombatState.Sheathe) && lastPhase<.4f && fighter.motion.Phase>=.4f)PlayAt("equip",transform.position+Vector3.up);
            lastPhase=fighter.motion.Phase;lastAction=fighter.ActionsStarted;previousState=fighter.State;
        }
        void DisposeImportedAudio()
        {
            if(chapterArena)chapterArena.FeedbackAudio=null;
            foreach(var voice in voices)if(voice)Destroy(voice.gameObject);
            foreach(var fire in fires)if(fire)Destroy(fire.gameObject);
        }
    }
}
