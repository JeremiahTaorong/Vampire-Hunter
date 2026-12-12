using System;
using UnityEngine;
using VampireCombatTest;

namespace VampireHunter.Finale
{

public partial class ThroneRoomPresentation
{
    const string JumpChop = "Melee_1H_Attack_Jump_Chop";
    const string AerialSlash = "Mentor Aerial Slash and Recovery";
    const float AerialContactTime = 7f / 30f;
    CombatMotion mentorMotion;
    AnimationClip mentorAerialSlash;
    Transform mentorLeftToe, mentorRightToe;
    RuntimeAnimatorController mentorController;
    AttackDefinition downstroke, backhand;
    float mentorSampledStrike = float.NegativeInfinity;
    float mentorJumpStrike = float.NegativeInfinity;

    internal bool UsesMentorMotion => mentorMotion != null && mentorMotion.Ready;
    public bool InDashApproach => Time.time - dashPoseStarted < dashPoseDuration;

    internal bool TickMentorMotion(float speed)
    {
        if (!mentor || !UsesDuelFootwork || director.IsAwakeningCinematic || !duelOpponent.CombatActive)
        {
            ReleaseMentorMotion();
            return false;
        }
        if (!UsesMentorMotion && !BindMentorMotion()) return false;
        if (animator.speed <= 0f) return true;

        float? source = null;
        if (IsReacting)
            PlayMentorClip("Hit", 0.08f);
        else if (InLeap)
        {
            if (mentorAerialSlash != null && leapPhase != LeapPhase.Push)
            {
                PlayMentorClip(AerialSlash, 0.09f);
                source = MentorAerialTime();
            }
            else
            {
                PlayMentorClip(JumpChop, 0.09f);
                source = MentorJumpChopTime;
            }
            if (swordSwingStarted >= windupStart) mentorJumpStrike = swordSwingStarted;
        }
        else if (IsGuarding)
        {
            PlayMentorClip("Sword Block", 0.07f);
            source = Mathf.Lerp(0f, CombatFighter.GuardReadySource, (Time.time - guardStarted) / 0.18f);
        }
        else if (InDashApproach)
            PlayMentorClip("Run", 0.10f);
        else if (!rangedSwing && swordSwingStarted != mentorJumpStrike && Time.time - swordSwingStarted < MeleeDuration)
        {
            AttackDefinition attack = swingSide == 0 ? backhand : downstroke;
            if (mentorSampledStrike != swordSwingStarted || mentorMotion.Key != attack.motion)
            {
                mentorMotion.Play(attack.motion, 0.08f, attack.from, attack.to, attack.speed, false);
                mentorSampledStrike = swordSwingStarted;
            }
            // Keep the clip's contact within the boss's existing warning and parry window.
            float age = Time.time - swordSwingStarted - (MeleeContact - MentorContact);
            float contact = (attack.windows[0].from + attack.windows[0].to) * 0.5f;
            if (attack.to < attack.from) contact = 1f - contact;
            source = age < MentorContact
                ? Mathf.Lerp(attack.from, contact, age / MentorContact)
                : Mathf.Lerp(contact, attack.to, (age - MentorContact) / (MeleeDuration - MeleeContact));
        }
        else if (speed > 2.7f)
            PlayMentorClip("Run", 0.16f);
        else if (speed > 0.15f)
            PlayMentorClip("Walk", 0.16f);
        else
            PlayMentorClip("Sword Stance", 0.16f);

        mentorMotion.Tick(Time.deltaTime, source);
        return true;
    }

    bool BindMentorMotion()
    {
        if (mentorMotion == null)
        {
            var hunter = Resources.Load<CombatFighter>("FormalCombat/Hunter");
            if (hunter == null || hunter.motion == null || animator == null || animator.avatar == null ||
                !animator.avatar.isHuman || !animator.avatar.isValid || animator.runtimeAnimatorController == null) return false;

            downstroke = Array.Find(hunter.attacks, attack => attack.id == "light0");
            backhand = Array.Find(hunter.attacks, attack => attack.id == "light1");
            var jump = Array.Find(animator.runtimeAnimatorController.animationClips, clip => clip.name == JumpChop);
            if (downstroke?.windows?.Length != 1 || backhand?.windows?.Length != 1 || jump == null) return false;

            mentorAerialSlash = Resources.Load<AnimationClip>("Combat/" + AerialSlash);
            mentorLeftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            mentorRightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
            mentorMotion = gameObject.AddComponent<CombatMotion>();
            mentorMotion.actor = animator;
            mentorMotion.library = new MotionEntry[hunter.motion.library.Length + (mentorAerialSlash != null ? 2 : 1)];
            hunter.motion.library.CopyTo(mentorMotion.library, 0);
            mentorMotion.library[hunter.motion.library.Length] = new MotionEntry
            {
                key = JumpChop, clip = jump, useAuthoredFeet = mentorAerialSlash != null
            };
            if (mentorAerialSlash != null)
                mentorMotion.library[hunter.motion.library.Length + 1] = new MotionEntry
                {
                    key = AerialSlash, clip = mentorAerialSlash, useAuthoredFeet = true
                };
        }

        mentorController = animator.runtimeAnimatorController;
        mentorMotion.Play("Sword Stance", 0f);
        return true;
    }

    void PlayMentorClip(string key, float blend)
    {
        if (mentorMotion.Key != key) mentorMotion.Play(key, blend);
    }

    float MentorAerialTime()
    {
        // Contact is on frame seven of the source slash. Continue through its recovery after touchdown.
        const float timeFromContactToLanding = 0.035f;
        float flightContact = Mathf.Max(0.01f, AirTime - timeFromContactToLanding);
        float atLanding = AerialContactTime + timeFromContactToLanding;
        float time = Airborne
            ? leapClock < flightContact ? AerialContactTime * leapClock / flightContact
                : AerialContactTime + leapClock - flightContact
            : Mathf.Lerp(atLanding, mentorAerialSlash.length, leapClock / LandingDuration);
        return time / mentorAerialSlash.length;
    }

    void SettleMentorAerialLanding()
    {
        if (leapPhase != LeapPhase.Land || mentorMotion.Key != AerialSlash ||
            hips == null || leftFoot == null || rightFoot == null) return;
        float left = mentorLeftToe != null ? mentorLeftToe.position.y : leftFoot.position.y - 0.065f;
        float right = mentorRightToe != null ? mentorRightToe.position.y : rightFoot.position.y - 0.065f;
        float bootHeight = Mathf.Min(left, right) - transform.position.y;
        float weight = Mathf.SmoothStep(0f, 1f, leapClock / 0.08f)
            * Mathf.SmoothStep(0f, 1f, (LandingDuration - leapClock) / 0.10f);
        hips.position -= Vector3.up * (Mathf.Clamp(bootHeight - 0.045f, -0.035f, 0.12f) * weight);
    }

    void ReleaseMentorMotion()
    {
        if (!UsesMentorMotion) return;
        mentorMotion.Release();
        if (animator != null) animator.runtimeAnimatorController = mentorController;
        mentorSampledStrike = mentorJumpStrike = float.NegativeInfinity;
    }
}
}
