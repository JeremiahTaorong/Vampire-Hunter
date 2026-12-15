using UnityEngine;
using UnityEngine.SceneManagement;
using VampireHunter.Finale;
using VampireHunter.Crypt;

// One score per loaded gameplay scene. The launcher and the ending own their own audio.
public sealed class ChapterScore : MonoBehaviour
{
    AudioSource current, outgoing;
    CourtyardChapter courtyard;
    CryptChapter crypt;
    ThroneRoomDirector finale;
    string home;
    AudioClip awakening;
    bool InSecondPhase => finale && finale.BloodScoreActive;
    bool restore;
    float nextCheck;
    static AudioSource speech;
    public static void Speaking(AudioSource source) => speech = source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        speech=null;
        SceneManager.sceneLoaded-=Install;
        SceneManager.sceneLoaded+=Install;
    }
    static void Install(Scene scene,LoadSceneMode mode)
    {
        string n=scene.name;
        string cue=CourtyardRegionLink.IsPrologue(n) ? "Lanterns" :
            n==CourtyardLibraryArrival.SceneName ? "Vellum" :
            CourtyardRegionLink.IsCourtyard(n) ? "Asphodel" :
            n==DemoChapterRun.CryptScene ? "Ossuary" :
            n==DemoChapterRun.ChapelScene ? "Vesper" :
            n==DemoChapterRun.FinaleScene ? "Oath" : null;
        if(cue==null)return;
        var go=new GameObject("Chapter music");
        SceneManager.MoveGameObjectToScene(go,scene);
        go.AddComponent<CombatPresence>();
        go.AddComponent<ChapterScore>().home=cue;
    }
    AudioSource Channel()
    {
        var a=gameObject.AddComponent<AudioSource>();
        a.playOnAwake=false;
        a.spatialBlend=0;
        a.loop=true;
        a.priority=40;
        a.volume=0;
        return a;
    }
    void OnEnable()=>AudioSettings.OnAudioConfigurationChanged+=Changed;
    void OnDisable()=>AudioSettings.OnAudioConfigurationChanged-=Changed;
    void Changed(bool deviceChanged)=>restore=true;
    void Start()
    {
        current=Channel();
        outgoing=Channel();
        courtyard=FindObjectOfType<CourtyardChapter>();
        crypt=FindObjectOfType<CryptChapter>();
        finale=FindObjectOfType<ThroneRoomDirector>();
        if(finale)awakening=Resources.Load<AudioClip>("Score/Awakening");
        Select(home);
    }
    void Select(string cue)
    {
        if(current.clip && current.clip.name==cue)return;
        var clip=cue=="Awakening" && awakening?awakening:Resources.Load<AudioClip>("Score/"+cue);
        if(!clip){Debug.LogError("Missing music: "+cue);return;}
        var old=current;current=outgoing;outgoing=old;
        current.Stop();current.clip=clip;current.volume=0;current.Play();
        Debug.Log("BGM "+cue+" duration="+clip.length);
    }
    void Update()
    {
        if(AudioListener.pause)return;
        if(Time.unscaledTime>=nextCheck || (finale && current.clip && (current.clip==awakening)!=InSecondPhase))
        {
            nextCheck=Time.unscaledTime+.35f;
            bool library=courtyard && courtyard.libraryConnection &&
                courtyard.libraryConnection.ContainsHallPosition(courtyard.transform.position);
            bool ritual=crypt && crypt.progress!=null && (crypt.progress.resumeRoom==5 || crypt.progress.InCombat);
            Select(InSecondPhase?"Awakening":library?"Vellum":ritual?"Pact":home);
        }
        if(restore || (current.clip && !current.isPlaying && current.clip.loadState==AudioDataLoadState.Loaded))
        {
            restore=false;
            if(current.clip && !current.isPlaying)current.Play();
        }
        bool battle=(courtyard && courtyard.CombatActive)||(crypt && crypt.progress!=null && crypt.progress.InCombat)||
            (finale && finale.stage==ThroneRoomDirector.ChapterStage.BossFight);
        bool quiet=(speech && speech.isPlaying) || (finale && finale.IsAwakeningCinematic);
        float level=finale && finale.IsEnding ? 0 : quiet ? .19f : InSecondPhase ? .54f : battle ? .47f : .56f;
        level*=ChapterPassage.MusicGain;
        float dt=Time.unscaledDeltaTime;
        current.volume=Mathf.MoveTowards(current.volume,level,dt*(quiet||level==0||DemoGameplayGate.Traveling?1.7f:InSecondPhase?.68f:.33f));
        outgoing.volume=Mathf.MoveTowards(outgoing.volume,0,dt*.36f);
        if(outgoing.volume<=0 && outgoing.isPlaying)outgoing.Stop();
    }
}
