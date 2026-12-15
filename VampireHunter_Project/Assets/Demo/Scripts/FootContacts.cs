using UnityEngine;
using VampireCombatTest;

// Sample the rendered skeleton. A foot must lift, then descend back to the
// support plane before another contact is possible, even when running in place.
[DefaultExecutionOrder(350)]
public sealed class FootfallSampler : MonoBehaviour
{
    public System.Action Sample;
    void LateUpdate() => Sample?.Invoke();
}

public sealed class FootContacts
{
    Transform left,right;
    Animator bound;
    Vector3 previous;
    bool initialized;
    float floor, lastHit=-10;
    int lastSide;
    struct Foot
    {
        float peak;
        bool raised;
        public bool Land(float y,float ground)
        {
            if(y-ground>.043f)raised=true;
            if(raised)peak=Mathf.Max(peak,y);
            bool contact=raised && peak-y>.024f && y-ground<.023f;
            if(contact){raised=false;peak=y;}
            return contact;
        }
    }
    Foot l,r;
    float previousPhase;
    string previousMotion;
    // Phase is measured on the imported Hunter Walk/Run clips. Crossing the
    // mark works at variable playback rates and across the 1 -> 0 wrap.
    static bool Crossed(float from,float to,float mark)
    {
        float span=Mathf.Repeat(to-from,1);
        float offset=Mathf.Repeat(mark-from,1);
        return span<.5f && offset>0 && offset<=span;
    }
    public bool Tick(Transform root,CombatFighter actor,bool allowed)
    {
        var motion=actor ? actor.motion : null;
        return Tick(root,motion ? motion.actor : null,allowed && actor && actor.Alive,
            motion ? motion.Phase : 0,motion ? motion.Key : null);
    }
    public bool Tick(Transform root,Animator rig,bool allowed,float phase=0,string motion=null)
    {
        if(!rig || !rig.isHuman || !rig.isInitialized){initialized=false;return false;}
        if(bound!=rig || !left || !right)
        {
            bound=rig;
            left=rig.GetBoneTransform(HumanBodyBones.LeftFoot);
            right=rig.GetBoneTransform(HumanBodyBones.RightFoot);
            initialized=false;
            if(!left || !right)return false;
        }
        Vector3 delta=root.position-previous;previous=root.position;delta.y=0;
        float dt=Time.deltaTime;
        float a=left.position.y-root.position.y,b=right.position.y-root.position.y;
        if(!initialized || !allowed || dt<=0 || AudioListener.pause || delta.sqrMagnitude>.8f || delta.magnitude<dt*.1f)
        {
            previousPhase=phase;previousMotion=motion;
            initialized=true;floor=Mathf.Min(a,b);l=r=default;lastSide=0;
            return false;
        }
        floor=Mathf.Min(floor+.025f*dt,Mathf.Min(a,b));
        bool hitL,hitR;
        if(motion=="Walk" || motion=="Run")
        {
            // The early ankle dip at 0.13 is still mid-swing. Leave a short
            // lead for the mixer before ground contact at 0.32 / 0.82.
            bool run=motion=="Run";
            hitL=motion==previousMotion && Crossed(previousPhase,phase,run?.31f:.28f);
            hitR=motion==previousMotion && Crossed(previousPhase,phase,run?.83f:.78f);
            l=r=default;
        }
        else
        {
            hitL=l.Land(a,floor);
            hitR=r.Land(b,floor);
        }
        previousPhase=phase;
        previousMotion=motion;
        int side=hitL?-1:hitR?1:0;
        float elapsed=Time.time-lastHit;
        if(side==0 || elapsed<.13f || (lastSide==side && elapsed<.48f))return false;
        lastHit=Time.time;lastSide=side;
        if(RunStorage.Isolated)Debug.Log($"CONTACT t={Time.time:F3} foot={side} phase={phase:F3} lift={(side<0?a:b)-floor:F3} speed={delta.magnitude/dt:F2}");
        return true;
    }
    AudioClip[] variants;
    int next;
    public AudioClip Sample(bool earth)
    {
        if(variants==null)
        {
            variants=new AudioClip[4];
            for(int i=0;i<4;i++)variants[i]=Resources.Load<AudioClip>("Steps/"+(earth?"Earth":"Stone")+i);
        }
        return variants[next++%4];
    }
}
