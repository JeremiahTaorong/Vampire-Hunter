using System.Collections;
using UnityEngine;

namespace VampireHunter.Finale
{

public sealed class ThroneRoomEntryGate : MonoBehaviour
{
    [SerializeField] Transform leftLeaf, rightLeaf;
    [SerializeField] Transform terrace;
    internal Transform Terrace => terrace;
    [SerializeField] Quaternion closedRotation;
    [SerializeField] BoxCollider barrier;

    const float OpenAngle = 90f;
    const float ArrivalCloseSeconds = 2.65f;
    const float RightLeafDelay = 0.14f;
    static AudioClip closingSound, hingeSound;
    bool closed, closingForArrival;
    float leftOpen, rightOpen, arrivalStartTime, leftStart, rightStart;
    AudioSource audioSource;

    public float Closure => 1f - (leftOpen + rightOpen) * 0.5f;

    public void Configure(Transform left, Transform right, Quaternion rest, BoxCollider blocker)
    {
        leftLeaf = left;
        rightLeaf = right;
        closedRotation = rest;
        barrier = blocker;
    }

    public void SetClosed(bool value, bool immediate = false)
    {
        closingForArrival = false;
        closed = value;
        float target = closed ? 0f : 1f;
        if (immediate) SetPose(target, target);
        UpdateBarrier();
        enabled = leftOpen != target || rightOpen != target;
    }

    public IEnumerator CloseForArrival()
    {
        SetClosed(true);
        if (!enabled) yield break;

        closingForArrival = true;
        leftStart = leftOpen;
        rightStart = rightOpen;
        arrivalStartTime = Time.unscaledTime;
        PlayHingeSound();
        while (enabled) yield return null;
    }

    public bool InReturnRange(Vector3 position)
    {
        var local = transform.InverseTransformPoint(position);
        return Mathf.Abs(local.z) < 2.9f && Mathf.Abs(local.x) < barrier.size.x * .5f;
    }

    public void OpenOnApproach(Vector3 playerPosition)
    {
        Vector3 relative = transform.InverseTransformPoint(playerPosition);
        float distance = closed ? 3.1f : 4.05f;
        bool nearby = Mathf.Abs(relative.z) < distance && Mathf.Abs(relative.x) < barrier.size.x * 0.5f + 0.55f;
        if (nearby == closed) SetClosed(!nearby);
    }

    void Update()
    {
        float target = closed ? 0f : 1f;
        if (closingForArrival)
        {
            float elapsed = Time.unscaledTime - arrivalStartTime;
            SetPose(Mathf.SmoothStep(leftStart, 0f, elapsed / ArrivalCloseSeconds),
                Mathf.SmoothStep(rightStart, 0f, (elapsed - RightLeafDelay) / ArrivalCloseSeconds));
        }
        else
        {
            float step = Time.deltaTime * 1.2f;
            SetPose(Mathf.MoveTowards(leftOpen, target, step), Mathf.MoveTowards(rightOpen, target, step));
        }
        UpdateBarrier();
        if (leftOpen != target || rightOpen != target) return;
        if (closed) PlayClosingSound();
        enabled = false;
    }

    void SetPose(float left, float right)
    {
        leftOpen = left;
        rightOpen = right;
        OrientLeaves(left, right);
    }

    // The final shot looks through the same doors that seal the arena. Only pose
    // the leaves. Do not change the barrier, the lock state or the saved checkpoint.
    internal void ShowDawnExit(bool open)
    {
        OrientLeaves(open ? 1f : leftOpen, open ? 1f : rightOpen);
    }

    void OrientLeaves(float left, float right)
    {
        leftLeaf.localRotation = Quaternion.AngleAxis(OpenAngle * left, Vector3.up) * closedRotation;
        rightLeaf.localRotation = Quaternion.AngleAxis(-OpenAngle * right, Vector3.up) * closedRotation;
    }

    void UpdateBarrier() => barrier.enabled = closed || Mathf.Min(leftOpen, rightOpen) < 0.79f;

    void PlayGateSound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.68f;
            audioSource.dopplerLevel = 0f;
            audioSource.minDistance = 7f;
            audioSource.maxDistance = 22f;
        }
        audioSource.PlayOneShot(clip, volume);
    }

    void PlayHingeSound()
    {
        if (hingeSound == null) hingeSound = ThroneRoomSound.Load("GateHinge");
        PlayGateSound(hingeSound, 0.52f);
    }

    void PlayClosingSound()
    {
        if (closingSound == null) closingSound = ThroneRoomSound.Load("GateClose");
        PlayGateSound(closingSound, 0.63f);
    }
}
}
