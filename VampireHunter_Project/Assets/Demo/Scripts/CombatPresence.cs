using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VampireCombatTest;
using VampireHunter.Finale;

// A small voice and particle budget shared by all impacts in the live chapter.
// No combat timings, hit tests, global random stream or time scale are modified.
[DefaultExecutionOrder(8000)]
public sealed class CombatPresence : MonoBehaviour
{
    static CombatPresence live;
    readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
    readonly AudioSource[] channels=new AudioSource[12];
    readonly System.Random random=new System.Random(253);
    ParticleSystem sparks, spray, glints, mist, cuts;
    Material fire, drops, haze, contact;
    int cut, cry, snarl, pain, hits;
    float nextRoar, nextPain, nextCut, shake, power;
    Vector3 offset;
    Camera shifted;
    public static int Contacts => live ? live.hits : 0;
    public static int Glowing => live && live.sparks ? live.sparks.particleCount+live.glints.particleCount : 0;
    public static float Peak {get;private set;}
    internal static float CutPeak {get;private set;}
    internal static float VoicePeak {get;private set;}
    float Range(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

    void Awake()
    {
        live=this;Peak=CutPeak=VoicePeak=0;
        foreach(var clip in Resources.LoadAll<AudioClip>("CombatVoices"))clips[clip.name]=clip;
        for(int i=0;i<channels.Length;i++)
        {
            var host=new GameObject("Contact "+i);
            host.transform.SetParent(transform,false);
            var a=host.AddComponent<AudioSource>();
            a.playOnAwake=false;a.dopplerLevel=0;a.spatialBlend=.32f;
            a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=3;a.maxDistance=24;
            a.priority=i<6 ? 34:50;
            channels[i]=a;
        }
        var shader=Resources.Load<Shader>("CombatVoices/Ember");
        if(shader && shader.isSupported)
        {
            fire=new Material(shader);drops=new Material(shader);haze=new Material(shader);
            drops.SetFloat("_Shape",1);haze.SetFloat("_Shape",2);
            contact=new Material(shader);contact.SetFloat("_Shape",3);
            cuts=Pool("Impact crescent",contact,false,0,48);
            sparks=Pool("Silver sparks",fire,true,.36f,640);
            spray=Pool("Crimson flecks",drops,true,.93f,270);
            glints=Pool("Airborne embers",fire,false,0,1050);
            mist=Pool("Scattered light",haze,false,0,120);
        }
        if(RunStorage.Isolated) Debug.Log($"PRESENCE clips={clips.Count} particles={sparks!=null}");
    }
    ParticleSystem Pool(string label, Material m,bool stretch,float gravity,int max)
    {
        var host=new GameObject(label);
        host.transform.SetParent(transform,false);
        var ps=host.AddComponent<ParticleSystem>();
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.playOnAwake=false;main.loop=true;main.maxParticles=max;
        main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=gravity;
        main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var emission=ps.emission;emission.enabled=false;
        var shape=ps.shape;shape.enabled=false;
        var size=ps.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.08f));
        var color=ps.colorOverLifetime;color.enabled=true;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.27f),new GradientAlphaKey(0,1)});
        color.color=gradient;
        var r=host.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=m;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        if(stretch){r.renderMode=ParticleSystemRenderMode.Stretch;r.velocityScale=.044f;r.lengthScale=1.3f;}
        ps.Play();
        return ps;
    }
    void OnEnable()
    {
        live=this;
        RenderPipelineManager.beginCameraRendering+=Kick;
        RenderPipelineManager.endCameraRendering+=Restore;
    }
    void OnDisable()
    {
        if(shifted)shifted.transform.position-=offset;
        shifted=null;
        RenderPipelineManager.beginCameraRendering-=Kick;
        RenderPipelineManager.endCameraRendering-=Restore;
        if(live==this)live=null;
    }
    void OnDestroy(){Destroy(fire);Destroy(drops);Destroy(haze);Destroy(contact);}
    void Kick(ScriptableRenderContext ctx,Camera view)
    {
        if(shifted || Time.time>=shake || Time.timeScale<=0 || RunStorage.ReducedMotion ||
           DemoGameplayGate.WorldBlocked || view!=Camera.main || view.GetComponent<ThroneRoomCamera>())return;
        float u=(shake-Time.time)/.17f;
        offset=(view.transform.up*Mathf.Sin(14*u)+view.transform.right*Mathf.Sin(21*u))*u*u*.056f*power;
        view.transform.position+=offset;
        shifted=view;
    }
    void Restore(ScriptableRenderContext ctx,Camera view)
    {
        if(shifted!=view)return;
        view.transform.position-=offset;shifted=null;
    }
    AudioSource Play(string id,Vector3 p,float level,float pitch,bool contact)
    {
        if(!clips.TryGetValue(id,out var clip))return null;
        int first=contact?0:6;
        var a=channels[first];
        for(int i=first;i<first+6;i++)
        {
            var test=channels[i];
            if(!test.isPlaying){a=test;break;}
            if(test.time>a.time)a=test;
        }
        a.Stop();a.transform.position=p;a.clip=clip;a.volume=level;a.pitch=pitch;a.Play();
        if(RunStorage.Isolated)Debug.Log($"FOLEY {id} gain={level:F2} playing={a.isPlaying} t={Time.time:F2}");
        return a;
    }
    readonly float[] samples=new float[1024];
    void Update()
    {
        if(!RunStorage.Isolated)return;
        for(int ch=0;ch<channels.Length;ch++)
        {
            var a=channels[ch];
            if(!a.isPlaying)continue;
            a.GetOutputData(samples,0);
            float peak=0;
            for(int i=0;i<samples.Length;i++)peak=Mathf.Max(peak,Mathf.Abs(samples[i]));
            if(ch<6)CutPeak=Mathf.Max(CutPeak,peak);else VoicePeak=Mathf.Max(VoicePeak,peak);
            Peak=Mathf.Max(Peak,peak);
        }
    }
    void Emit(ParticleSystem pool, Vector3 point,Vector3 velocity,Color color,float size,float life)
    {
        var args=new ParticleSystem.EmitParams{position=point,velocity=velocity,startColor=color,startSize=size,startLifetime=life};
        pool.Emit(args,1);
    }
    public static void Threat(Transform from,bool beast,bool warden=false)
    {
        var s=live;if(!s || !from || Time.time<s.nextRoar)return;
        var camera=Camera.main;
        if(camera && (camera.transform.position-from.position).sqrMagnitude>25*25)return;
        s.nextRoar=Time.time+(warden?3.7f:beast?2.85f:1.95f);
        var cue=warden?"BellWarden":beast?"Roar"+(s.cry++%3):"Snarl"+(s.snarl++%3);
        s.Play(cue,from.position+Vector3.up*1.42f,warden?.72f:beast?.57f:.53f,s.Range(.91f,1.06f),false);
    }
    public static void Guard(Vector3 p)
    {
        var s=live;if(!s)return;
        s.Play("Clang",p,.68f,s.Range(.91f,1.07f),true);
        s.Flash(p,new Color(.46f,.79f,1),.82f,true);
    }
    public static void Hit(Transform target,Transform attacker,float amount,bool heavy,bool dead,bool monster)
    {
        var s=live;
        if(!s || !target || amount<=0)return;
        Vector3 away=attacker?target.position-attacker.position:-target.forward;
        away.y=0;
        if(away.sqrMagnitude<.001f)away=-target.forward;
        away.Normalize();
        Vector3 p=target.position+Vector3.up*1.08f-away*.26f;
        float strength=dead?1.23f:heavy?1.03f:.76f;
        s.hits++;
        // A single sweeping attack may connect with a group on the same frame.
        if(Time.time>=s.nextCut)
        {
            s.nextCut=Time.time+.052f;
            // Stagger is also enabled on several regular combo animations.
            // Keep the transient varied on every contact, including those swings.
            s.Play("Cut"+(s.cut++%4),p,dead || heavy ? .60f : .89f,s.Range(.9f,1.04f),true);
            if(dead || heavy)s.Play("Break",p,dead ? .74f : .55f,s.Range(.85f,.99f),true);
        }
        if(monster && (dead || Time.time>=s.nextPain))
        {
            s.nextPain=Time.time+.94f;
            s.Play(dead?"LastBreath":"Pain"+(s.pain++%3),p,dead?.53f:.38f,s.Range(.81f,1.01f),false);
        }
        s.Flash(p,new Color(1,.28f,.069f),strength,false);
        if(!s.spray)return;
        Vector3 lateral=Vector3.Cross(Vector3.up,away)*((s.hits&1)==0?1:-1);
        int count=RunStorage.ReducedMotion?6:Mathf.RoundToInt(31*strength);
        for(int i=0;i<count;i++)
        {
            var v=away*s.Range(.15f,2.5f)+lateral*s.Range(-1.5f,3.7f)+Vector3.up*s.Range(-.55f,2.45f);
            var color=Color.Lerp(new Color(.16f,.002f,.012f),new Color(.75f,.014f,.049f),s.Range(0,1));
            s.Emit(s.spray,p+v*.026f,v*strength,color,s.Range(.035f,.092f),s.Range(.18f,.51f));
        }
    }
    void Flash(Vector3 p,Color c,float strength,bool parry)
    {
        if(!sparks)return;
        shake=Time.time+.17f;power=strength;
        bool reduce=RunStorage.ReducedMotion;
        int count=reduce?5:Mathf.RoundToInt((parry?37:26)*strength);
        var eye=Camera.main;
        Vector3 face=eye?(eye.transform.position-p).normalized:Vector3.zero;
        Vector3 center=p+face*.19f;
        Emit(mist,center,Vector3.zero,c*(reduce?.48f:.85f),1.32f*strength,.14f);
        if(!reduce)
        {
            var args=new ParticleSystem.EmitParams {position=center,velocity=face*.48f,
                startColor=Color.Lerp(c,Color.white,.24f),startSize=2.05f*strength,
                startLifetime=parry?.19f:.16f,rotation=(hits%2==0?32f:-32f)+Range(-13,13)};
            cuts.Emit(args,1);
        }
        for(int i=0;i<count;i++)
        {
            Vector3 v=new Vector3(Range(-1,1),Range(-.42f,1),Range(-1,1)).normalized;
            Emit(sparks,center+v*.085f,v*Range(3.1f,9)*strength,Color.Lerp(c,Color.white,Range(0,.53f)),Range(.027f,.063f),Range(.14f,.43f));
        }
    }

    // Trace the actual contact window. The trail carries no contact cue on a miss.
    public static void Edge(Vector3 hilt,Vector3 tip,bool blood,bool heavy)
    {
        var s=live;
        if(!s || !s.glints || RunStorage.ReducedMotion || Time.deltaTime<=0)return;
        var glow=blood?new Color(.97f,.035f,.063f,.71f):new Color(.53f,.76f,1,.66f);
        for(int i=0;i<(heavy?4:2);i++)
        {
            var point=Vector3.Lerp(hilt,tip,s.Range(.55f,1));
            var v=new Vector3(s.Range(-.18f,.18f),s.Range(.17f,.82f),s.Range(-.18f,.18f));
            s.Emit(s.glints,point,v,glow,s.Range(.034f,heavy?.092f:.066f),s.Range(.08f,.2f));
        }
    }
    public static void Ember(Vector3 p,Vector3 v,Color color,float size,float life,bool streak=false)
    {
        var s=live;if(!s || !s.glints)return;
        s.Emit(streak?s.sparks:s.glints,p,v,color,size,life);
    }
    public static void Flare(Vector3 center,Color color,float size,float life)
    {
        var s=live;if(s && s.mist)s.Emit(s.mist,center,Vector3.zero,color,size,life);
    }
}
