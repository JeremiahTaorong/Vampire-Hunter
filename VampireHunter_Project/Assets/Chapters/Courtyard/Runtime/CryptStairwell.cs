using UnityEngine;
using UnityEngine.Rendering;

// The north wall remains solid for pathfinding. Render the stairs in the
// reveal between the two existing leaves, clipped to their actual angle.
public sealed class CryptStairwell : MonoBehaviour
{
    LibraryHallPuzzle puzzle;
    Material interior;
    Mesh quad;
    Light spill;
    AudioSource hinges;
    Quaternion closed;
    public static void Install(LibraryHallPuzzle p)
    {
        if(!p || !p.doorLeft || !p.doorRight || p.GetComponent<CryptStairwell>())return;
        var shader=Resources.Load<Shader>("Passage/Descent");
        if(!shader || !shader.isSupported)return;
        p.gameObject.AddComponent<CryptStairwell>().Build(p,shader);
    }
    public static void Open(LibraryHallPuzzle p)
    {
        if(p && p.TryGetComponent(out CryptStairwell well) && well.hinges.clip) well.hinges.Play();
    }
    void Build(LibraryHallPuzzle p,Shader shader)
    {
        puzzle=p;
        closed=p.doorLeft.localRotation;
        Vector3 across=p.doorRight.position-p.doorLeft.position;
        Vector3 forward=Vector3.Cross(across,Vector3.up).normalized;
        var portal=new GameObject("North gate • stair to the seal").transform;
        portal.SetParent(transform,false);
        portal.SetPositionAndRotation((p.doorLeft.position+p.doorRight.position)*.5f-forward*.18f,Quaternion.LookRotation(forward));
        float w=across.magnitude*.5f;
        float h=5.31f*p.doorLeft.parent.lossyScale.y;
        quad=new Mesh{name="North gate aperture"};
        quad.vertices=new[]{new Vector3(-w,0,0),new Vector3(-w,h,0),new Vector3(w,h,0),new Vector3(w,0,0)};
        quad.triangles=new[]{0,1,2,0,2,3};
        portal.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
        var surface=portal.gameObject.AddComponent<MeshRenderer>();
        surface.shadowCastingMode=ShadowCastingMode.Off;surface.receiveShadows=false;
        interior=new Material(shader);
        interior.SetFloat("_HalfWidth",w);
        surface.sharedMaterial=interior;
        if(Camera.main && Camera.main.TryGetComponent(out DemoCamera orbit))orbit.SetPassagePlane(portal,w);
        var lightObject=new GameObject("Cold air from the crypt").transform;
        lightObject.SetParent(portal,false);lightObject.localPosition=new Vector3(0,1.3f,-.6f);
        spill=lightObject.gameObject.AddComponent<Light>();
        spill.type=LightType.Point;spill.color=new Color(.33f,.5f,1);spill.range=7;spill.intensity=0;
        hinges=lightObject.gameObject.AddComponent<AudioSource>();
        hinges.playOnAwake=false;hinges.spatialBlend=.28f;hinges.volume=.54f;hinges.pitch=.87f;
        hinges.clip=Resources.Load<AudioClip>("Sfx/GateHinge");
        LateUpdate();
    }
    void LateUpdate()
    {
        if(!interior || !puzzle || !puzzle.doorLeft)return;
        float k=Mathf.Clamp01(Quaternion.Angle(closed,puzzle.doorLeft.localRotation)/78);
        interior.SetFloat("_Open",1-Mathf.Cos(k*Mathf.PI*.5f));
        spill.intensity=k*k*(3.4f+Mathf.Sin(Time.time*2.8f)*.26f);
    }
    void OnDestroy(){if(interior)Destroy(interior);if(quad)Destroy(quad);}
}
