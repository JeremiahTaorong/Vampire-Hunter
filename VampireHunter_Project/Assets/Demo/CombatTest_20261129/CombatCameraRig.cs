using UnityEngine;

namespace VampireCombatTest
{
    // Camera orbit and view rotation share one smoothed angle; never follow animated bones.
    public sealed class CombatCameraRig
    {
        public const float FreeYawSpeed=240, LockedYawSpeed=110;
        public bool Initialized { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Reach { get; private set; }
        public Vector3 Focus { get; private set; }
        // Optional chapter policy. Standalone combat scenes retain the original solver.
        public System.Func<Vector3,Quaternion,float,float,Vector3> ResolvePosition;
        public float ViewYaw {get;private set;}
        float yawVelocity,pitchVelocity,reachVelocity,collisionHold;
        Vector3 focusVelocity,lockOffset,lockVelocity;

        public void StopOrbit(){yawVelocity=0;}
        public void Reset(){Initialized=false;focusVelocity=lockVelocity=Vector3.zero;yawVelocity=pitchVelocity=reachVelocity=0;}

        public void Tick(Camera camera,Transform subject,Transform target,float goalYaw,float goalPitch,float distance,float dt)
        {
            if(!camera || !subject || dt<=0)return;
            dt=Mathf.Min(dt,.05f);
            bool locked=target;
            Vector3 anchor=subject.position+Vector3.up*1.25f;
            if(!Initialized)
            {
                Yaw=goalYaw;Pitch=goalPitch;Focus=anchor;Reach=distance;Initialized=true;
            }
            Vector3 offset=Vector3.zero;
            if(locked)
            {
                Vector3 delta=target.position-subject.position;delta.y=0;
                // A close pass must not spin the camera 180 degrees around the player.
                if(delta.sqrMagnitude>.55f*.55f)
                {
                    goalYaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                }
                else goalYaw=Yaw;
                goalPitch=Mathf.Clamp(goalPitch,16,40);
                offset=Vector3.ClampMagnitude(delta*.10f,1);
                Yaw=Mathf.SmoothDampAngle(Yaw,goalYaw,ref yawVelocity,HunterRules.LockTrackSmoothTime,HunterRules.LockTrackMaxYawSpeed,dt);
                Pitch=Mathf.SmoothDampAngle(Pitch,goalPitch,ref pitchVelocity,.06f,240,dt);
            }
            else
            {
                // Direct 1:1 mouse-look when unlocked: zero drag or angular speed cap.
                Yaw=goalYaw;
                Pitch=goalPitch;
                yawVelocity=0;
                pitchVelocity=0;
            }
            lockOffset=Vector3.SmoothDamp(lockOffset,offset,ref lockVelocity,.12f,10,dt);
            Vector3 goalFocus=anchor+lockOffset;
            Focus=goalFocus;
            focusVelocity=Vector3.zero;

            Quaternion rotation=Quaternion.Euler(Pitch,Yaw,0);
            if(ResolvePosition!=null)
            {
                Vector3 position=ResolvePosition(Focus,rotation,distance,dt);
                Reach=Vector3.Distance(Focus,position);
                camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(Focus-position));
                ViewYaw=camera.transform.eulerAngles.y;
                return;
            }
            Vector3 backward=rotation*Vector3.back;
            float safetyLimit=float.PositiveInfinity;
            if(Physics.SphereCast(Focus,.25f,backward,out var hit,Mathf.Max(distance,Reach),1<<8,QueryTriggerInteraction.Ignore))
                safetyLimit=Mathf.Max(.15f,hit.distance-.10f);
            float permitted=Mathf.Min(distance,safetyLimit);
            if(safetyLimit<Reach)
            {
                // Geometry retracts immediately; zoom input itself remains smooth.
                Reach=safetyLimit;reachVelocity=0;collisionHold=.12f;
            }
            else
            {
                collisionHold=Mathf.Max(0,collisionHold-dt);
                if(permitted<Reach || collisionHold<=0)
                    Reach=Mathf.Min(safetyLimit,Mathf.SmoothDamp(Reach,permitted,ref reachVelocity,permitted<Reach ? .16f : .35f,8,dt));
            }
            camera.transform.SetPositionAndRotation(Focus+backward*Reach,rotation);
            ViewYaw=Yaw;
        }
    }
}
