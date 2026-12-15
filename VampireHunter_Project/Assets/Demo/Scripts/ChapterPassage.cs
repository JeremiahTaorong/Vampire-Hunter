using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One curtain spans both scenes. The old scene stays live until a fully opaque
// frame has been presented; arrival waits for the new scene's first camera update.
[DefaultExecutionOrder(9500)]
internal sealed class ChapterPassage : MonoBehaviour
{
    static ChapterPassage active;
    internal static bool Descending => active && active.descent;
    internal static bool FromChapel => active && active.backToRitual;
    internal static bool FromRitual => active && active.towardChapel;
    internal static float MusicGain => active && !active.arriving ? 1f-active.alpha : 1;
    Camera eye;
    Vector3 start, threshold, forward;
    Quaternion rotation;
    float fov, elapsed, alpha, duration;
    bool castle, descent, backToRitual, towardChapel, arriving, moving;
    Image veil;
    AudioSource sound;
    AsyncOperation operation;
    int coveredFrame = -1, arrivedFrame = -1;

    internal static void Cross(AsyncOperation load, int next)
    {
        if (load == null) return;
        // A fast return can start while the previous fade is still disappearing.
        // Never let that outgoing curtain suppress the next doorway or its pose.
        if (active)
        {
            if (!active.arriving && !active.operation.isDone) return;
            active.gameObject.SetActive(false);
            Destroy(active.gameObject);
        }
        var go = new GameObject("Chapter passage", typeof(RectTransform), typeof(Canvas));
        DontDestroyOnLoad(go);
        active = go.AddComponent<ChapterPassage>();
        active.Begin(load,next);
    }

    void Begin(AsyncOperation load,int next)
    {
        operation=load;
        operation.allowSceneActivation=false;
        var canvas=GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=32760;
        veil=new GameObject("Fade",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        var r=veil.rectTransform;
        r.SetParent(transform,false);
        r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
        veil.color=Color.clear;
        veil.raycastTarget=false;
        var scene=SceneManager.GetActiveScene().name;
        descent=next==4 && scene==CourtyardLibraryConnection.FormalScene;
        backToRitual=next==5 && scene==DemoChapterRun.ChapelScene;
        towardChapel=next==6 && scene==DemoChapterRun.CryptScene;
        eye=Camera.main;
        var door=descent ? FindObjectOfType<LibraryHallPuzzle>() : null;
        moving=eye && door && door.doorLeft && door.doorRight && !RunStorage.ReducedMotion;
        if (moving)
        {
            var a=door.doorLeft;var b=door.doorRight;
            threshold=(a.position+b.position)*.5f;
            forward=Vector3.Cross(b.position-a.position,Vector3.up).normalized;
            start=eye.transform.position; rotation=eye.transform.rotation;fov=eye.fieldOfView;
            if(Vector3.Dot(forward,threshold-start)<0 || (start-threshold).sqrMagnitude>170 ||
               Vector3.Dot(eye.transform.forward,forward)<.24f) moving=false;
        }
        castle=next==1 && CourtyardRegionLink.IsPrologue(scene);
        if(castle && eye && !RunStorage.ReducedMotion){
            start=eye.transform.position;rotation=eye.transform.rotation;fov=eye.fieldOfView;
        }
        duration=castle?1.1f:moving ? 2.12f : .76f;
        sound=gameObject.AddComponent<AudioSource>();
        sound.playOnAwake=false;sound.priority=32;sound.spatialBlend=0;
        sound.clip=Resources.Load<AudioClip>((castle||descent)?"Sfx/GateHinge":"Sfx/GateClose");
        sound.pitch=descent?.76f:.88f;
        sound.volume=descent?.48f:.32f;
        if(sound.clip)sound.Play();
        operation.completed+=OnLoaded;
        if(RunStorage.Isolated)Debug.Log($"PASSAGE {scene} -> {next} dolly={moving} gate={threshold}");
    }
    void OnLoaded(AsyncOperation op)
    {
        if(!this)return;
        arriving=true;arrivedFrame=Time.frameCount;elapsed=0;
        if(descent||castle)
        {
            var close=Resources.Load<AudioClip>("Sfx/GateClose");
            if(close)sound.PlayOneShot(close,.72f);
        }
    }
    void LateUpdate()
    {
        elapsed+=Mathf.Min(.09f,Time.unscaledDeltaTime);
        if(!arriving)
        {
            if(Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)) elapsed=duration;
            float t=Mathf.Clamp01(elapsed/duration);
            if(castle && eye && !RunStorage.ReducedMotion)
            {
                float k=Mathf.SmoothStep(0,1,t);
                eye.transform.SetPositionAndRotation(start+rotation*Vector3.forward*(k*.64f),rotation);
                eye.fieldOfView=fov-4*k;
            }
            if(moving && eye)
            {
                float k=Mathf.SmoothStep(0,1,t);
                var pos=threshold-forward*Mathf.Lerp(3.85f,.5f,t)+Vector3.up*Mathf.Lerp(2.25f,1.54f,k);
                var aim=threshold+forward*3f+Vector3.up*Mathf.Lerp(1.19f,.24f,k);
                eye.transform.SetPositionAndRotation(Vector3.Lerp(start,pos,Mathf.SmoothStep(0,1,t*2.1f)),
                    Quaternion.Slerp(rotation,Quaternion.LookRotation(aim-pos),Mathf.SmoothStep(0,1,t*2.6f)));
                eye.fieldOfView=Mathf.Lerp(fov,55,k);
            }
            alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(moving?.55f:0f,1,t));
            if(t>=1)
            {
                if(coveredFrame<0)coveredFrame=Time.frameCount;
                else if(!operation.allowSceneActivation)operation.allowSceneActivation=true;
            }
        }
        else
        {
            if(Time.frameCount<=arrivedFrame+1){elapsed=0;return;}
            alpha=1-Mathf.SmoothStep(0,1,elapsed/.84f);
            sound.volume=Mathf.MoveTowards(sound.volume,0,Time.unscaledDeltaTime*.6f);
            if(alpha<=0){Destroy(gameObject);return;}
        }
        veil.color=new Color(.005f,.006f,.013f,alpha);
    }
    // IMGUI is drawn after the overlay canvas in some standalone configurations.
    void OnGUI()
    {
        if((alpha<=0 && !moving) || Event.current.type!=EventType.Repaint)return;
        int depth=GUI.depth;GUI.depth=-24000;
        if(moving && !arriving)
        {
            float h=Screen.height*.085f*Mathf.SmoothStep(0,1,elapsed/.48f);
            StoryUi.Fill(new Rect(0,0,Screen.width,h),Color.black);
            StoryUi.Fill(new Rect(0,Screen.height-h,Screen.width,h),Color.black);
        }
        StoryUi.Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.005f,.006f,.013f,alpha*alpha));
        if(!arriving && elapsed>duration+.4f)
        {
            float w=Screen.width*.105f;
            StoryUi.GoldLine(new Rect((Screen.width-w)*.5f,Screen.height*.82f,w,5));
        }
        GUI.depth=depth;
    }
    void OnDestroy()
    {
        if(operation!=null)
        {
            operation.completed-=OnLoaded;
            if(!operation.isDone)operation.allowSceneActivation=true;
        }
        if(active==this)active=null;
    }
}
