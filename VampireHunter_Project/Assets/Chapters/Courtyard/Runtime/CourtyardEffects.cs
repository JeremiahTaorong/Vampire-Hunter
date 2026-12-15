using System;
using UnityEngine;

public sealed class CourtyardEffects : MonoBehaviour
{
    AudioSource sound, ambience;
    AudioClip hit, guard, clash, warning, death, holy;
    Material stone, water, spray, veil;
    Mesh cliffMesh;
    DemoMovement movement;
    readonly FootContacts contacts=new FootContacts();
    float enclosure;
    int stride;
    AudioSource earlyReflection;
    bool dodging;
    bool fighting, audioPaused;
    CourtyardChapter chapter;
    ParticleSystem waterfall, impacts;
    readonly AudioSource[] pointSounds = new AudioSource[8];
    int nextSound;
    readonly System.Collections.Generic.List<AudioClip> clips = new System.Collections.Generic.List<AudioClip>();

    public void Initialize(CourtyardChapter owner)
    {
        chapter = owner;
        gameObject.AddComponent<FootfallSampler>().Sample=SampleFootfalls;
        movement = GetComponent<DemoMovement>();
        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        earlyReflection = gameObject.AddComponent<AudioSource>();
        earlyReflection.playOnAwake = false;
        earlyReflection.volume = .047f;
        earlyReflection.pitch = .79f;
        ambience = gameObject.AddComponent<AudioSource>();
        ambience.playOnAwake = false;
        ambience.spatialBlend = sound.spatialBlend = 0;
        ambience.loop = true;
        ambience.volume = .23f;
        ambience.clip = Synthesize("Courtyard wind",4.8f,36,.88f,true);
        hit = Synthesize("Blade impact",.23f,89,.65f,false);
        guard = Synthesize("Dodge rush",.29f,223,.72f,false);
        clash = Synthesize("Guard blade clash",.26f,628,.43f,false);
        warning = Synthesize("Enemy windup",.52f,43,.31f,false);
        death = Synthesize("Enemy collapse",.47f,39,.57f,false);
        holy = Synthesize("Holy water",.69f,330,.23f,false);
        ambience.Play();
        owner.PlayerHealth.Damaged += PlayerHit;
        if (!owner.GetComponent<VampireCombatTest.FormalCombat>())
        {
            Attach(owner.thrall,false);
            Attach(owner.beast,true);
        }
        BuildRavine();
        var lower=GameObject.Find("Lower courtyard ground detail");
        if(lower) {
            foreach(var render in lower.GetComponentsInChildren<Renderer>(true)) {
                if(!render.name.StartsWith("Rounded plinth",StringComparison.Ordinal))continue;
                var shaft=render.transform.parent.GetComponentInChildren<MeshRenderer>();
                foreach(var candidate in render.transform.parent.GetComponentsInChildren<MeshRenderer>())
                    if(candidate.name.StartsWith("Weathered shaft",StringComparison.Ordinal)) { shaft=candidate; break; }
                if(shaft && shaft!=render)render.sharedMaterial=shaft.sharedMaterial;
            }
        }
        WarmPractical("Lower stair torch bounce",new Vector3(5.2f,2.6f,10.3f),2.25f,6.3f);
        WarmPractical("Bridge entrance torch bounce",new Vector3(8,.8f,-9.1f),1.74f,5.6f);
        WarmPractical("Chapel wall bounce",new Vector3(33,2.5f,6.2f),2.8f,8.2f);
        int accents=0;
        foreach(var point in FindObjectsOfType<CourtyardInteraction>()) {
            if(point.kind!=CourtyardInteraction.Kind.Checkpoint && point.kind!=CourtyardInteraction.Kind.LibraryDoor) continue;
            var light=new GameObject("Amber gate bounce").AddComponent<Light>();
            light.transform.SetParent(point.transform,false);
            light.transform.localPosition=Vector3.up*2.2f;
            light.type=LightType.Point;
            light.color=new Color(1,.58f,.28f);
            light.intensity=1.65f;
            light.range=7;
            light.shadows=LightShadows.None;
            if(++accents>=2)break;
        }
    }

    void WarmPractical(string name,Vector3 point,float intensity,float range)
    {
        var lamp=new GameObject(name).AddComponent<Light>();
        lamp.transform.position=point;
        lamp.type=LightType.Point;
        lamp.color=new Color(1,.62f,.31f);
        lamp.intensity=intensity;
        lamp.range=range;
        lamp.shadows=LightShadows.None;
    }

    void Attach(DemoEnemy enemy,bool beast)
    {
        if(!enemy) return;
        var visual = enemy.gameObject.AddComponent<CourtyardEnemyMotion>();
        visual.Configure(this,beast);
    }

    void Update()
    {
        if (!chapter || !movement) return;
        bool pause = Time.timeScale == 0;
        if(pause!=audioPaused) {
            audioPaused=pause;
            if(pause) {ambience.Pause();earlyReflection.Stop();}
            else {ambience.UnPause();}
        }
        if(pause)return;
        bool inside = chapter.libraryConnection && chapter.libraryConnection.ContainsHallPosition(transform.position);
        enclosure = Mathf.MoveTowards(enclosure, inside ? 1 : 0, Time.deltaTime * .65f);
        ambience.volume = Mathf.Lerp(.23f,.063f,enclosure);
        ambience.pitch = Mathf.Lerp(1f,.78f,enclosure);
        if (dodging != movement.IsDodging) {
            dodging = movement.IsDodging;
            if(dodging) {
                sound.PlayOneShot(guard,.38f);
                Burst(transform.position + Vector3.up*.1f, new Color(.69f,.72f,.79f), 9,.5f);
            }
        }
        if(chapter.CombatActive && !fighting)
            chapter.GetComponent<CourtyardPresentation>().Notify("Blood Thrall  ·  Click to strike. Dodge incoming blows with Space.",
                "血仆 · 点击攻击，按空格躲避反击。", 5);
        fighting = chapter.CombatActive;

    }

    void SampleFootfalls()
    {
        if(!this || !isActiveAndEnabled)return;
        if(!movement || !chapter || !movement.Combat)return;
        if(!contacts.Tick(transform,movement.Combat.Hunter,!dodging && !CinematicChapterReveal.IsPlaying))return;
        var clip=contacts.Sample(false);
        if(!clip)return;
        sound.PlayOneShot(clip,(++stride & 1)==0 ? .34f : .31f);
        if(enclosure>.5f){ earlyReflection.clip=clip; earlyReflection.PlayDelayed(.052f); }
    }

    AudioClip Synthesize(string name,float seconds,float pitch,float noise,bool loop)
    {
        var clip=DemoAudioSynth.Create(name,seconds,pitch,noise,loop);
        clips.Add(clip);
        return clip;
    }

    public void Attack(Vector3 point)
    {
        PlayAt(warning,point,.4f);
    }

    void PlayerHit()
    {
        sound.PlayOneShot(hit,.5f);
        Burst(transform.position+Vector3.up,new Color(.57f,.025f,.04f),16,.72f);
    }

    public void Deflect(Vector3 point)
    {
        sound.PlayOneShot(clash,.61f);
        Burst(point,new Color(1,.77f,.35f),22,.52f);
        chapter.GetComponent<CourtyardPresentation>().Notify("Guard  ·  Blow turned aside","格挡 · 已架开攻击",1.55f);
    }

    public void EnemyHit(Vector3 point, bool lethal)
    {
        PlayAt(lethal ? death : hit,point,.56f);
        Burst(point+Vector3.up*.8f,new Color(.52f,.024f,.036f),lethal ? 32 : 14,lethal ? 1.1f : .63f);
    }

    public void HolyImpact(Vector3 point)
    {
        PlayAt(holy,point,.60f);
        Burst(point+Vector3.up*.12f,new Color(1,.76f,.31f),48,1.0f);
    }

    // Reuse spatial voices without moving an earlier impact when a second enemy strikes.
    void PlayAt(AudioClip clip, Vector3 point, float volume)
    {
        int index = nextSound++ % pointSounds.Length;
        AudioSource voice = pointSounds[index];
        if (!voice)
        {
            voice = new GameObject("Courtyard impact audio").AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.dopplerLevel = 0f;
            pointSounds[index] = voice;
        }
        voice.Stop();
        voice.transform.position = point;
        voice.clip = clip;
        voice.volume = volume;
        voice.Play();
    }

    void Burst(Vector3 point, Color color, int count, float lifetime)
    {
        if (!impacts)
        {
            if (!spray) spray = ParticleMaterial();
            impacts = new GameObject("Courtyard impacts").AddComponent<ParticleSystem>();
            impacts.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            impacts.transform.rotation = Quaternion.Euler(-90,0,0);
            var setup = impacts.main;
            setup.simulationSpace = ParticleSystemSimulationSpace.World;
            setup.loop = false;
            setup.maxParticles = 384;
            setup.startSize = new ParticleSystem.MinMaxCurve(.034f,.105f);
            setup.startSpeed = new ParticleSystem.MinMaxCurve(1.2f,4.5f);
            setup.gravityModifier = .9f;
            var emission = impacts.emission;
            emission.enabled = false;
            var shape = impacts.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = .16f;
            if (spray) impacts.GetComponent<ParticleSystemRenderer>().sharedMaterial = spray;
        }
        impacts.transform.position = point;
        var main = impacts.main;
        main.startColor = color;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime*.45f,lifetime);
        if (!impacts.isPlaying) impacts.Play();
        impacts.Emit(count);
    }

    Material ParticleMaterial()
    {
        var shader=Resources.Load<Shader>("RavineParticles");
        return shader ? new Material(shader) : CreateMaterial("Particles/Unlit",Color.white);
    }

    Material CreateMaterial(string shader, Color color)
    {
        var source = Shader.Find("Universal Render Pipeline/" + shader);
        if(!source && shader=="Particles/Unlit")source=Shader.Find("Particles/Standard Unlit");
        if(!source)source=Shader.Find("Universal Render Pipeline/Lit");
        if(!source)return null;
        var material=new Material(source);
        material.SetColor("_BaseColor",color);
        return material;
    }

    void BuildRavine()
    {
        stone=CreateMaterial("Lit",new Color(.17f,.19f,.22f));
        var reflective=Resources.Load<Material>("RavineWater");
        water=reflective ? new Material(reflective) : CreateMaterial("Lit",new Color(.30f,.52f,.59f));
        if(water) {
            water.SetFloat("_Smoothness",.86f);
            water.EnableKeyword("_EMISSION");
            water.SetColor("_EmissionColor",new Color(.038f,.076f,.087f));
        }
        cliffMesh=BuildCliffMesh();
        for(int i=0;i<11;i++) {
            var cliff=new GameObject("Fractured ravine buttress");
            cliff.transform.SetPositionAndRotation(new Vector3(-7+i*5.4f,-8.7f,-32-i%3*2.4f),
                Quaternion.Euler(i%3*5,i*19,i%4*4));
            cliff.transform.localScale=new Vector3(4.6f,7+i%4*2,5.3f);
            KeepCliffBelowLibrary(cliff.transform);
            cliff.AddComponent<MeshFilter>().sharedMesh=cliffMesh;
            cliff.AddComponent<MeshRenderer>().sharedMaterial=stone;
        }
        Vector3 top=new Vector3(3.4f,-.92f,-16.15f);
        Vector3 bottom=top+Vector3.down*10.2f;
        var curtainShader=Resources.Load<Shader>("RavineCurtain");
        if(curtainShader) {
            veil=new Material(curtainShader);
            Backdrop("Waterfall main veil",PrimitiveType.Quad,(top+bottom)*.5f,
                new Vector3(5.0f,10.2f,1),veil);
            Backdrop("Waterfall split veil",PrimitiveType.Quad,(top+bottom)*.5f+new Vector3(.8f,.1f,-.4f),
                new Vector3(3.1f,9.8f,1),veil);
            var distant=new Vector3(46,8.2f,38.8f);
            Backdrop("Far canyon fall",PrimitiveType.Quad,distant,new Vector3(3.7f,13.2f,1),veil);
            Backdrop("Far canyon tributary",PrimitiveType.Quad,distant+new Vector3(6,-1.2f,.4f),
                new Vector3(2.5f,10.1f,1),veil);
            for(int i=0;i<6;i++) {
                var face=new GameObject("Far ridge strata");
                face.transform.SetPositionAndRotation(new Vector3(33+i*5,1.0f,42+i%2),Quaternion.Euler(0,23*i,0));
                face.transform.localScale=new Vector3(4.8f,15+i%3,4.9f);
                KeepCliffBelowLibrary(face.transform);
                face.AddComponent<MeshFilter>().sharedMesh=cliffMesh;
                face.AddComponent<MeshRenderer>().sharedMaterial=stone;
            }
        }
        Backdrop("Ravine reflective channel",PrimitiveType.Quad,new Vector3(12,bottom.y-.19f,-23),
            new Vector3(44,16,1),water).rotation=Quaternion.Euler(90,0,0);
        var cascade = new GameObject("Ravine waterfall ribbons");
        cascade.transform.position=top+Vector3.down*.31f;
        cascade.transform.rotation=Quaternion.Euler(90,0,0);
        waterfall=cascade.AddComponent<ParticleSystem>();
        waterfall.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var cascadeMain=waterfall.main;
        cascadeMain.startSpeed=new ParticleSystem.MinMaxCurve(6.3f,7.8f);
        cascadeMain.startLifetime=new ParticleSystem.MinMaxCurve(1.72f,1.94f);
        cascadeMain.startSize=new ParticleSystem.MinMaxCurve(.07f,.15f);
        cascadeMain.startColor=new ParticleSystem.MinMaxGradient(new Color(.57f,.74f,.82f,.42f),new Color(.87f,.94f,1,.68f));
        cascadeMain.maxParticles=580;
        var cascadeShape=waterfall.shape;
        cascadeShape.shapeType=ParticleSystemShapeType.Box;
        cascadeShape.scale=new Vector3(4.2f,.43f,.18f);
        var cascadeEmission=waterfall.emission;
        cascadeEmission.rateOverTime=240;
        if (!spray) spray=ParticleMaterial();
        var ribbons=waterfall.GetComponent<ParticleSystemRenderer>();
        if(spray)ribbons.sharedMaterial=spray;
        ribbons.renderMode=ParticleSystemRenderMode.Stretch;
        ribbons.lengthScale=2.25f;
        ribbons.velocityScale=.15f;
        waterfall.Play();
        var mist = new GameObject("Ravine waterfall mist");
        mist.transform.position=bottom+Vector3.up*.47f;
        mist.transform.rotation=Quaternion.Euler(-65,0,0);
        var vapor=mist.AddComponent<ParticleSystem>();
        vapor.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var vaporMain=vapor.main;
        vaporMain.startSpeed=new ParticleSystem.MinMaxCurve(.38f,1.6f);
        vaporMain.startLifetime=2.7f;
        vaporMain.startSize=new ParticleSystem.MinMaxCurve(.4f,1.5f);
        vaporMain.startColor=new Color(.65f,.72f,.77f,.32f);
        vaporMain.maxParticles=56;
        var vaporRate=vapor.emission;
        vaporRate.rateOverTime=16;
        if(spray)vapor.GetComponent<ParticleSystemRenderer>().sharedMaterial=spray;
        vapor.Play();
        var pool=Backdrop("Waterfall plunge pool",PrimitiveType.Sphere,bottom,new Vector3(8,.13f,4.8f),water);
        var foam = pool.gameObject.AddComponent<ParticleSystem>();
        foam.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=foam.main;
        main.startLifetime=1.5f;
        main.startSpeed=.6f;
        main.startSize=.3f;
        main.startColor=new Color(.60f,.71f,.76f);
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=36;
        var shape=foam.shape;
        shape.shapeType=ParticleSystemShapeType.Sphere;
        shape.radius=.3f;
        var emission=foam.emission;
        emission.rateOverTime=12;
        if (!spray) spray=ParticleMaterial();
        if(spray)foam.GetComponent<ParticleSystemRenderer>().sharedMaterial=spray;
        foam.Play();
    }

    void KeepCliffBelowLibrary(Transform cliff)
    {
        if (!chapter.libraryConnection || !chapter.libraryConnection.IsFormal) return;
        var hall = chapter.libraryConnection.continuousHall;
        var toHall = hall.worldToLocalMatrix * cliff.localToWorldMatrix;
        var vertices = cliffMesh.vertices;
        var bounds = new Bounds(toHall.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        foreach (var vertex in vertices)
            bounds.Encapsulate(toHall.MultiplyPoint3x4(vertex));
        if (bounds.max.x <= 0f || bounds.min.x >= 42f ||
            bounds.max.z <= 0f || bounds.min.z >= 30f || bounds.max.y <= -.08f) return;

        // The distant ravine is visual dressing. Preserve each rock and place
        // its highest point beneath the occupied hall when footprints overlap.
        cliff.position += hall.TransformVector(Vector3.down * (bounds.max.y + .08f));
    }

    Mesh BuildCliffMesh()
    {
        const int sides=9, rings=4;
        var points=new Vector3[sides*rings+1];
        var faces=new System.Collections.Generic.List<int>();
        for(int row=0;row<rings;row++) {
            for(int side=0;side<sides;side++) {
                float angle=side*Mathf.PI*2/sides;
                float radius=(.72f+.14f*Mathf.Sin(side*4.92f+row*2.1f))*(1-row*.10f);
                points[row*sides+side]=new Vector3(Mathf.Cos(angle)*radius+.13f*row,rings>1 ?
                    row/(rings-1f)+.09f*Mathf.Sin(side*3.9f+row) : 0,
                    Mathf.Sin(angle)*radius+.09f*row);
                if(row==0)continue;
                int next=(side+1)%sides;
                faces.AddRange(new[] {(row-1)*sides+side,row*sides+side,row*sides+next,
                    (row-1)*sides+side,row*sides+next,(row-1)*sides+next});
            }
        }
        points[points.Length-1]=new Vector3(.38f,1.01f,.26f);
        for(int side=0;side<sides;side++)
            faces.AddRange(new[] {(rings-1)*sides+side,points.Length-1,(rings-1)*sides+(side+1)%sides});
        var mesh=new Mesh {name="Weathered basalt buttress",vertices=points,triangles=faces.ToArray()};
        mesh.RecalculateNormals();
        return mesh;
    }

    Transform Backdrop(string name, PrimitiveType type,Vector3 position,Vector3 scale,Material material)
    {
        var item=GameObject.CreatePrimitive(type);
        item.name=name;
        item.transform.SetPositionAndRotation(position,Quaternion.identity);
        item.transform.localScale=scale;
        Destroy(item.GetComponent<Collider>());
        if(material)item.GetComponent<Renderer>().sharedMaterial=material;
        return item.transform;
    }

    void OnDestroy()
    {
        if(chapter && chapter.PlayerHealth) chapter.PlayerHealth.Damaged -= PlayerHit;
        if (impacts) Destroy(impacts.gameObject);
        foreach (var voice in pointSounds) if (voice) Destroy(voice.gameObject);
        foreach(var clip in clips) Destroy(clip);
        Destroy(stone); Destroy(water); Destroy(spray); Destroy(veil); Destroy(cliffMesh);
    }
}

public sealed class CourtyardEnemyMotion : MonoBehaviour
{
    CourtyardEffects effects;
    DemoEnemy enemy;
    CourtyardEnemyAttack attack;
    Transform visual;
    Vector3 position, scale;
    Quaternion rotation;
    float windupStart = -10, hitAt = -10;
    bool beast;
    CourtyardBeastRig rig;
    UnityEngine.AI.NavMeshAgent agent;
    float gait;

    public void Configure(CourtyardEffects owner,bool isBeast)
    {
        effects=owner;
        beast=isBeast;
        enemy=GetComponent<DemoEnemy>();
        attack=GetComponent<CourtyardEnemyAttack>();
        agent=GetComponent<UnityEngine.AI.NavMeshAgent>();
        foreach(Transform child in transform)
            if(child.name.IndexOf("visual",StringComparison.OrdinalIgnoreCase)>=0) { visual=child; break; }
        if(visual) {
            position=visual.localPosition;
            rotation=visual.localRotation;
            scale=visual.localScale;
            if(beast) { rig=gameObject.AddComponent<CourtyardBeastRig>(); rig.Bind(visual); }
        }
        enemy.AttackStarted+=Windup;
        attack.AttackStarted+=Windup;
        enemy.Damaged+=Impact;
        enemy.Retried+=ResetPose;
    }

    void Windup()
    {
        windupStart=Time.time;
        effects.Attack(transform.position+Vector3.up);
    }

    void Impact()
    {
        hitAt=Time.time;
        effects.EnemyHit(transform.position,!enemy.IsAlive);
        if(enemy.IsAlive || !visual) return;
        if(rig)rig.Pose(0,0,.6f,0,1);
        var body=Instantiate(visual.gameObject,visual.position,visual.rotation);
        body.transform.localScale=visual.lossyScale;
        foreach(var behaviour in body.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled=false;
        foreach(var collider in body.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
        foreach(var animator in body.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
        body.AddComponent<CourtyardCollapse>();
        Destroy(body,2.1f);
    }

    void ResetPose()
    {
        windupStart=hitAt=-10;
        if(rig)rig.Pose(0,0,0,0,0);
        if(!visual)return;
        visual.localPosition=position;
        visual.localRotation=rotation;
        visual.localScale=scale;
    }

    void LateUpdate()
    {
        if(!visual || !enemy.IsAlive)return;
        float duration=beast?.9f:enemy.windup;
        float t=Time.time-windupStart;
        float coil=t<duration ? Mathf.Clamp01(t/duration) : 0;
        float strike=t>=duration ? Mathf.Clamp01(1-(t-duration)/.25f) : 0;
        float hit=Mathf.Clamp01(1-(Time.time-hitAt)/.25f);
        if(rig) { float speed=agent.velocity.magnitude; gait+=Time.deltaTime*speed*3.8f; rig.Pose(gait,speed,coil,strike,hit); }
        visual.localRotation=rotation * Quaternion.Euler(coil*-15+strike*24+hit*-10,0,hit*15);
        visual.localPosition=position+Vector3.forward*(strike*.38f-hit*.13f);
        visual.localScale=Vector3.Scale(scale,new Vector3(1+coil*.08f,1-coil*.12f,1+strike*.12f));
    }
}

public sealed class CourtyardCollapse : MonoBehaviour
{
    Quaternion initial;
    float elapsed;
    void Awake() => initial=transform.rotation;
    void Update()
    {
        elapsed+=Time.deltaTime;
        transform.rotation=initial*Quaternion.Euler(0,0,Mathf.SmoothStep(0,85,elapsed/.48f));
    }
}
