using UnityEngine;
using UnityEngine.Rendering;

namespace VampireHunter.Finale
{
    [DefaultExecutionOrder(410)]
    public sealed class ThroneEmbers : MonoBehaviour
    {
        static readonly Color Blood=new Color(1,.034f,.092f);
        static readonly Color Gold=new Color(1,.53f,.16f);
        static readonly Color Silver=new Color(.44f,.81f,1f);
        static readonly int Age=Shader.PropertyToID("_Age"), Strength=Shader.PropertyToID("_Strength");
        ThroneRoomBoss boss;
        Transform rose;
        Material tracery;
        Mesh quad;
        float age, phaseClock, nextSpeck, cutUntil, nextTrail;
        bool bloodCut;
        ThroneRoomPresentation presentation;
        static Vector3 Radial(float t)=>new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));
        public static void Bloom(ThroneRoomBoss actor)
        {
            if(!actor)return;
            if(!actor.TryGetComponent(out ThroneEmbers fx))fx=actor.gameObject.AddComponent<ThroneEmbers>();
            fx.boss=actor;
            fx.age=fx.phaseClock=fx.nextSpeck=0;
            if(!fx.rose)fx.CreateRose();
            Vector3 center=actor.transform.position+Vector3.up*1.26f;
            CombatPresence.Flare(center,new Color(1,.072f,.035f,.72f),3.7f,.38f);
            int n=RunStorage.ReducedMotion?52:232;
            for(int i=0;i<n;i++)
            {
                Vector3 d=Radial(i*2.399963f);
                float f=(i%19)/18f;
                Vector3 v=d*(1.9f+f*6)+Vector3.up*((i%17)*.45f-1.9f);
                CombatPresence.Ember(center+d*.18f,v,i%5==0?Gold:Blood,.034f+.038f*f,.48f+.84f*f,true);
                if((i&1)==0)
                    CombatPresence.Ember(center+d*.22f,v*.69f,Color.Lerp(Blood,Gold,f*.58f),.09f,.69f+f*.64f);
            }
            if(RunStorage.Isolated)Debug.Log("AWAKENING burst "+n+" rose="+(fx.rose!=null));
        }
        void CreateRose()
        {
            var shader=Resources.Load<Shader>("Combat/BrokenRose");
            if(!shader || !shader.isSupported)return;
            tracery=new Material(shader);
            rose=new GameObject("Elias • fractured rose").transform;
            rose.SetParent(transform,false);
            quad=new Mesh{name="Rose light plane"};
            quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
            quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
            quad.triangles=new[]{0,1,2,0,2,3};
            rose.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
            var r=rose.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.sharedMaterial=tracery;
        }
        public static void Cut(ThroneRoomBoss b,bool blood)
        {
            if(!b.TryGetComponent(out ThroneEmbers fx))fx=b.gameObject.AddComponent<ThroneEmbers>();
            fx.boss=b;fx.bloodCut=blood;fx.presentation=b.GetComponent<ThroneRoomPresentation>();
            fx.cutUntil=Time.time+.34f;fx.nextTrail=Time.time+.05f;
        }
        public static void Rain(Vector3 point)
        {
            int count=RunStorage.ReducedMotion?22:112;
            for(int i=0;i<count;i++)
            {
                var d=Radial(i*2.39996f);
                float f=(i%13)/12f;
                CombatPresence.Ember(point+d*1.64f*f+Vector3.up*.075f,d*(.75f+f)+Vector3.up*(1.76f+(i%11)*.34f),
                    i%7==0?Gold:Blood,.036f+.027f*f,.32f+.43f*f,true);
            }
            CombatPresence.Flare(point+Vector3.up*.13f,new Color(1,.04f,.09f,.61f),2.8f,.32f);
        }
        public static void Fracture(Vector3 point)
        {
            CombatPresence.Flare(point+Vector3.up*.56f,Silver,2.3f,.28f);
            for(int i=0;i<(RunStorage.ReducedMotion?28:146);i++)
            {
                float f=(i%17)/16f;
                Vector3 p=Vector3.Lerp(point,new Vector3(i%2==0?-5.45f:5.45f,.1f,0),f);
                Vector3 v=Radial(i*2.39996f)*2.3f+Vector3.up*(2.1f+i%9*.55f);
                CombatPresence.Ember(p,v,i%3==0?Blood:Silver,.049f,.55f+f*.48f,true);
            }
        }
        void LateUpdate()
        {
            if(!boss || !boss.CombatActive || boss.CurrentPhase!=ThroneRoomBoss.Phase.BloodAwakening)
            {
                if(rose)rose.gameObject.SetActive(false);
                if(!boss || !boss.CombatActive)return;
            }
            if(Time.deltaTime<=0 || DemoPauseMenu.IsOpen)return;
            if(presentation && Time.time<cutUntil && Time.time>=nextTrail && !RunStorage.ReducedMotion && boss.IsAttacking)
            {
                nextTrail=Time.time+.016f;
                Vector3 edge=presentation.WeaponContactPoint;
                for(int i=0;i<4;i++)
                    CombatPresence.Ember(edge+presentation.BladeDirection*(.13f*i),Radial(i*1.57f+Time.time)*.7f+Vector3.up*.7f,
                        bloodCut?Blood:Silver,.053f,.17f+i*.025f);
            }
            if(!rose || boss.CurrentPhase!=ThroneRoomBoss.Phase.BloodAwakening || !boss.director || !boss.director.BloodScoreActive)return;
            age+=Time.deltaTime;phaseClock+=Time.deltaTime;
            bool lockHeld=boss.IsLocked;
            bool reveal=age<2.24f;
            if(rose.gameObject.activeSelf!=lockHeld)rose.gameObject.SetActive(lockHeld);
            float growth=Mathf.SmoothStep(0,1,Mathf.Min(1,age/.47f));
            float falloff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.23f,2.21f,age));
            if(lockHeld)
            {
                var camera=Camera.main;
                var facing=camera?Vector3.ProjectOnPlane(camera.transform.position-transform.position,Vector3.up):transform.forward;
                facing=facing.sqrMagnitude>.01f?facing.normalized:transform.forward;
                rose.SetPositionAndRotation(transform.position+Vector3.up*(1.62f+.19f*growth)-facing*.63f,Quaternion.LookRotation(-facing));
                float radius=Mathf.Lerp(.22f,2.35f,growth)*(1-.53f*falloff);
                rose.localScale=Vector3.one*radius;
                tracery.SetFloat(Age,RunStorage.ReducedMotion?0:age);
                tracery.SetFloat(Strength,growth*Mathf.Lerp(.98f,.28f,falloff));
            }
            if(phaseClock<nextSpeck)return;
            nextSpeck=phaseClock+(RunStorage.ReducedMotion?.15f:.039f);
            for(int i=0;i<(reveal?10:4);i++)
            {
                float t=age*3.2f+i*2.39996f;
                var d=Radial(t);
                float a=.5f+.5f*Mathf.Sin(t*8.3f);
                var p=transform.position+d*(reveal?1.78f:.61f+a*.3f)+Vector3.up*(.09f+a*1.2f);
                var v=Vector3.Cross(d,Vector3.up)*.44f+Vector3.up*(.72f+a*1.91f)-d*.33f;
                CombatPresence.Ember(p,v,lockHeld?(i==0?Gold:Blood):Silver, .038f+.049f*a,.62f+.48f*a);
            }
        }
        void OnDestroy(){if(quad)Destroy(quad);if(tracery)Destroy(tracery);}
    }
}
