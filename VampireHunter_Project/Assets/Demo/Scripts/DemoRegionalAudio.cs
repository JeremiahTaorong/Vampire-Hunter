using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class DemoRegionalAudio : MonoBehaviour
{
    AudioSource ambience, effects;
    AudioClip damage;
    DemoHealth health;
    DemoMovement movement;
    readonly FootContacts contacts=new FootContacts();

    int stride;
    bool started, prologue, audioPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Attach;
        SceneManager.sceneLoaded += Attach;
        bool enable = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vh-sound") >= 0;
        AudioListener.volume = enable || PlayerPrefs.GetInt("DemoMuted")==0 ? 1 : 0;
        if (enable && !RunStorage.Isolated) { PlayerPrefs.SetInt("DemoMuted",0); PlayerPrefs.Save(); }
    }

    static void Attach(Scene scene,LoadSceneMode mode)
    {
        bool isPrologue=CourtyardRegionLink.IsPrologue(scene.name);
        if(!isPrologue && scene.name!=CourtyardLibraryArrival.SceneName &&
            !CourtyardRegionLink.IsCourtyard(scene.name))return;
        var player=FindObjectOfType<DemoMovement>();
        if(!player)return;
        if(CourtyardRegionLink.IsCourtyard(scene.name)) {
            player.gameObject.AddComponent<DemoAudioControl>();
            return;
        }
        var bed=player.gameObject.AddComponent<DemoRegionalAudio>();
        bed.prologue=isPrologue;
        player.gameObject.AddComponent<DemoAudioControl>();
    }

    bool audioChanged;
    void OnEnable() => AudioSettings.OnAudioConfigurationChanged += ResetOutput;
    void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= ResetOutput;
    void ResetOutput(bool deviceChanged) => audioChanged = true;

    void Start()
    {
        gameObject.AddComponent<FootfallSampler>().Sample=SampleFootfalls;
        ambience=Source("Regional atmosphere",true);
        effects=Source("Footsteps and strikes",false);
        CreateClips();
        ambience.volume=.19f;
        health=GetComponent<DemoHealth>();
        movement=GetComponent<DemoMovement>();
        if(health)health.Damaged+=PlayerHit;
    }

    void CreateClips()
    {
        ambience.clip=DemoAudioSynth.Create(prologue?"Pine wind":"Library draft",6,prologue?40:27,.93f,true);
        damage=DemoAudioSynth.Create("Human impact",.24f,77,.69f,false);
    }

    void ReleaseClips()
    {
        if(ambience && ambience.clip) Destroy(ambience.clip);
        if(damage)Destroy(damage);
    }

    AudioSource Source(string name,bool loop)
    {
        var child=new GameObject(name);
        child.transform.SetParent(transform,false);
        var source=child.AddComponent<AudioSource>();
        source.loop=loop;
        source.playOnAwake=false;
        return source;
    }

    void Update()
    {
        if (audioChanged)
        {
            // Unity discards generated PCM when a device is reconfigured.
            audioChanged = false;
            ambience.Stop();
            ReleaseClips();
            CreateClips();
            started = audioPaused = false;
            Debug.Log("Regional audio rebuilt after configuration change");
        }
        if(!started) {
            if(Time.timeScale==0 || AudioListener.pause)return;
            if(prologue && CinematicChapterReveal.IsPlaying)return;
            started=true;
            ambience.Play();
            
        }
        bool pause=Time.timeScale==0;
        if(pause!=audioPaused) {
            audioPaused=pause;
            if(pause) {ambience.Pause();}
            else {ambience.UnPause();}
        }
    }

    void SampleFootfalls()
    {
        if(!this || !isActiveAndEnabled)return;
        var hunter=movement && movement.Combat ? movement.Combat.Hunter : null;
        if(!contacts.Tick(transform,hunter,started && !CinematicChapterReveal.IsPlaying && !movement.IsDodging))return;
        var clip=contacts.Sample(prologue);
        if(clip)effects.PlayOneShot(clip,(++stride & 1)==0 ? .39f : .35f);
    }

    void PlayerHit() => effects.PlayOneShot(damage,.44f);

    void OnDestroy()
    {
        if(health)health.Damaged-=PlayerHit;
        ReleaseClips();
    }
}

public sealed class DemoAudioControl : MonoBehaviour
{
    float messageUntil;
    void Update()
    {
        if(!Input.GetKeyDown(KeyCode.M) || !DemoPauseMenu.IsOpen)return;
        ToggleMute();
        messageUntil=Time.unscaledTime+2.2f;
    }

    internal static void ToggleMute()
    {
        AudioListener.volume=AudioListener.volume>.5f ? 0 : 1;
        if (!RunStorage.Isolated) PlayerPrefs.SetInt("DemoMuted",AudioListener.volume>0?0:1);
    }

    void OnGUI()
    {
        if(Time.unscaledTime>=messageUntil && AudioListener.volume>0)return;
        if(DemoPauseMenu.IsOpen)return;
        var style=StoryUi.Text(19);
        if(CourtyardText.Chinese)style.font=CourtyardText.ChineseFont;
        bool muted=AudioListener.volume==0;
        GUI.Label(new Rect(Screen.width-210,75,186,32),muted ?
            CourtyardText.Get("M  Sound muted","已静音 · M 开启声音") : CourtyardText.Get("M  Sound on","M  声音开启"),style);
    }
}
