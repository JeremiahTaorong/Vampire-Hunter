using UnityEngine;
using UnityEngine.AI;

namespace VampireHunter.Crypt
{
    [RequireComponent(typeof(DemoEnemy),typeof(NavMeshAgent))]
    public sealed class CryptElite : MonoBehaviour, IDemoEnemyHooks
    {
        public CryptChapter chapter;
        public GameObject shield;
        public Animator animator;
        public Vector3 home = new Vector3(0,0,45);
        public bool Shielded => Time.time >= brokenUntil;
        public float HealthFraction => body ? body.Health/(float)body.maxHealth : 1;
        public string AttackState { get; private set; }
        public const float HeavyRange=2.4f, HeavyHalfAngle=60;
        public const int EncounterHealth=150;
        public const float ShieldedMoveSpeed=1.4f, BrokenMoveSpeed=1.8f, HeavyRecovery=1.25f;
        public bool PreparingHeavyStrike => attacking;
        public Vector3 HeavyDirection { get; private set; }=Vector3.forward;
        public Vector3 HeavyOrigin { get; private set; }
        public float HeavyWindupProgress => attacking?Mathf.Clamp01(1-(attackAt-Time.time)/.9f):0;
        DemoEnemy body;
        NavMeshAgent agent;
        DemoHealth player;
        float brokenUntil,attackAt,readyAt,idlePoseAt;
        GameObject heavyWarning;
        bool attacking;
        void Awake() { Cache(); }
        void Cache(){body=GetComponent<DemoEnemy>();agent=GetComponent<NavMeshAgent>(); if(chapter)player=chapter.GetComponent<DemoHealth>();}
        public void ResetEncounter()
        {
            Cache();ClearHeavyWarning();attacking=false; brokenUntil=0; readyAt=Time.time+1;idlePoseAt=0;AttackState="Idle";HeavyOrigin=home;HeavyDirection=transform.forward;
            body.maxHealth=EncounterHealth;
            var proxy=GetComponent<VampireCombatTest.CombatFighter>();if(proxy)proxy.maxHealth=EncounterHealth;
            if(agent.enabled && agent.isOnNavMesh){agent.isStopped=false;body.ResetForRetry(home);}
            if(shield)shield.SetActive(true);
            if(animator){animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.speed=1;animator.Play("Idle");}
        }
        void Update()
        {
            if(!chapter || !player) { Cache(); return; }
            if(chapter.InspectingMotion || chapter.SessionBlocked || DemoGameplayGate.WorldBlocked || !chapter.progress.InCombat || player.IsDead || EvidenceInspection.IsOpen || chapter.ModalOpen || chapter.PreparationOpen)
            { if(agent.isOnNavMesh)agent.isStopped=true; return; }
            if(!body.IsAlive || !agent.isOnNavMesh)return;
            if(shield)shield.SetActive(Shielded);
            Vector3 delta=player.transform.position-transform.position;delta.y=0;
            if(attacking)
            {
                PoseHeavyWindup();
                if(Time.time>=attackAt)
                {
                    chapter.GetComponent<CryptSoundscape>()?.PlayAt("heavySwing",transform.position+Vector3.up);
                    if(ContainsHeavyStrike(player.transform.position))
                    {
                        bool blocked=Physics.Linecast(HeavyOrigin+Vector3.up,player.transform.position+Vector3.up,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                        if(!blocked || hit.collider.GetComponent<DemoHealth>())player.TakeDamage(18);
                        if(AttackState=="Parried")return;
                    }
                    attacking=false;ClearHeavyWarning();readyAt=Time.time+HeavyRecovery;idlePoseAt=Time.time+.65f;AttackState="Recovery";
                    SetAttackPose(.3f);
                }
                return;
            }
            if(Time.time<readyAt)
            {
                agent.isStopped=true;
                if(AttackState=="Recovery" && idlePoseAt>Time.time)SetAttackPose(Mathf.Lerp(.3f,.42f,Mathf.SmoothStep(0,1,1-(idlePoseAt-Time.time)/.65f)));
                if(idlePoseAt>0 && Time.time>=idlePoseAt){idlePoseAt=0;if(animator){animator.speed=1;animator.CrossFadeInFixedTime("Idle",.1f);}}
                return;
            }
            if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),180*Time.deltaTime);
            if(delta.magnitude<=2.1f)
            {
                agent.isStopped=true; attacking=true;attackAt=Time.time+.9f;AttackState="Heavy strike";
                CombatPresence.Threat(transform,true);
                chapter.GetComponent<CryptSoundscape>()?.PlayAt("heavyWindup",transform.position+Vector3.up);
                HeavyOrigin=transform.position;HeavyDirection=delta.sqrMagnitude>.001f?delta.normalized:transform.forward;
                transform.rotation=Quaternion.LookRotation(HeavyDirection);
                PoseHeavyWindup();
                ClearHeavyWarning();heavyWarning=CryptEffects.FanTelegraph(HeavyOrigin,HeavyDirection,HeavyRange,HeavyHalfAngle,.9f);
            }
            else
            {
                agent.isStopped=false;agent.speed=Shielded?ShieldedMoveSpeed:BrokenMoveSpeed;agent.SetDestination(player.transform.position);
                AttackState="Approach";
                if(animator)animator.speed=1;
                if(animator && !animator.GetCurrentAnimatorStateInfo(0).IsName("Run"))animator.CrossFadeInFixedTime("Run",.1f);
            }
        }
        void PoseHeavyWindup()
        {
            if(!animator)return;
            float t=HeavyWindupProgress;
            float pose=t<.65f?Mathf.Lerp(.03f,.2f,Mathf.SmoothStep(0,1,t/.65f)):Mathf.Lerp(.2f,.3f,Mathf.SmoothStep(0,1,(t-.65f)/.35f));
            SetAttackPose(pose);
        }
        void SetAttackPose(float normalized){if(!animator)return;animator.speed=0;animator.Play("Attack",0,normalized);animator.Update(0);}
        void ClearHeavyWarning(){if(heavyWarning)Destroy(heavyWarning);heavyWarning=null;}
        void OnDisable(){ClearHeavyWarning();if(animator)animator.speed=1;}
        public bool ContainsHeavyStrike(Vector3 point)
        {
            Vector3 delta=point-HeavyOrigin;delta.y=0;
            return delta.sqrMagnitude<=HeavyRange*HeavyRange+.0001f && (delta.sqrMagnitude<.001f || Vector3.Dot(delta.normalized,HeavyDirection)>=Mathf.Cos(HeavyHalfAngle*Mathf.Deg2Rad)-.0001f);
        }
        public void ReceiveBasicHit(int amount)
        {
            if(!chapter.progress.InCombat || !body.IsAlive)return;
            chapter.progress.GainBP(4);
            if(!Shielded)Damage(amount);
            else {CryptEffects.Spark(transform.position+Vector3.up);chapter.GetComponent<CryptSoundscape>()?.PlayAt("shieldHit",transform.position+Vector3.up);}
        }
        public void Parried()
        {
            attacking=false;ClearHeavyWarning();readyAt=Time.time+1.1f;idlePoseAt=Time.time+.5f;AttackState="Parried";
            if(agent && agent.isOnNavMesh)agent.isStopped=true;
            if(animator){animator.speed=1;animator.CrossFadeInFixedTime("Hit",.06f);}
        }
        public bool ReceiveBurst(int amount)
        {
            if(!chapter.progress.InCombat || !body.IsAlive)return false;
            bool wasShielded=Shielded;brokenUntil=Time.time+7; if(shield)shield.SetActive(false);
            if(wasShielded){CryptEffects.Shatter(transform.position+Vector3.up);chapter.GetComponent<CryptSoundscape>()?.Cue("crack");if(Camera.main)Camera.main.GetComponent<CryptCameraFeedback>()?.Kick(.1f,.22f);}
            attacking=false;ClearHeavyWarning();readyAt=Time.time+1.2f;idlePoseAt=Time.time+.5f;AttackState=wasShielded?"Shield broken":"Stagger";
            if(agent && agent.isOnNavMesh)agent.isStopped=true;
            if(animator){animator.speed=1;animator.CrossFadeInFixedTime("Hit",.06f);}
            Damage(amount);
            return wasShielded;
        }
        void Damage(int amount)
        {
            int before=body.Health;body.ApplyChapterDamage(amount);
            if(body.Health<before)
            {
                CombatPresence.Hit(transform,player?player.transform:null,before-body.Health,amount>=20,!body.IsAlive,false);
                chapter.GetComponent<CryptSoundscape>()?.PlayAt(body.IsAlive?"guardianHurt":"guardianDeath",transform.position+Vector3.up);
            }
            if(!body.IsAlive)chapter.Cleared();
        }
    }
}
