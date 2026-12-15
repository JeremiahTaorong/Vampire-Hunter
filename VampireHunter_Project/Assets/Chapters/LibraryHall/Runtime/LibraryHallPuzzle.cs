using System.Collections;
using UnityEngine;

// The matrix is evaluated at the archive drive. After it latches, the saved
// solution must leave a path between the foyer checkpoint and the north gate.
public class LibraryHallPuzzle : MonoBehaviour
{
    public static LibraryHallPuzzle Instance;

    public LibraryShelfPivot r1;
    public LibraryShelfPivot r2;
    public LibraryShelfPivot r3;
    public Transform doorLeft;
    public Transform doorRight;
    public Light dialGlow;
    public bool solved;
    public bool requireArchiveDrive;
    public bool ShelvesInPosition => r1 && r2 && r3 && r1.isOpen && !r2.isOpen && !r3.isOpen &&
        !r1.IsAnimating && !r2.IsAnimating && !r3.IsAnimating;

    void Awake() { Instance = this; }

    public void Evaluate()
    {
        if (requireArchiveDrive || !ShelvesInPosition) return;
        Unlock();
    }

    public void Unlock()
    {
        if (solved) return;
        solved = true;
        if (requireArchiveDrive)
        {
            // The drive locks further rotations. Clear the two return aisles
            // both on first activation and when restoring an unlocked game.
            foreach (var pivot in new[] { r1, r2, r3 })
                if (pivot && !pivot.isOpen && !pivot.IsAnimating) pivot.Toggle();
        }
        StartCoroutine(OpenDoor());
    }

    IEnumerator OpenDoor()
    {
        if (dialGlow) dialGlow.intensity = 6f;
        float t = 0f;
        const float duration = 1.6f;
        Quaternion leftStart = doorLeft ? doorLeft.localRotation : Quaternion.identity;
        Quaternion rightStart = doorRight ? doorRight.localRotation : Quaternion.identity;
        Quaternion leftEnd = Quaternion.Euler(0f, -78f, 0f);
        Quaternion rightEnd = Quaternion.Euler(0f, 78f, 0f);
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            if (doorLeft) doorLeft.localRotation = Quaternion.Slerp(leftStart, leftEnd, k);
            if (doorRight) doorRight.localRotation = Quaternion.Slerp(rightStart, rightEnd, k);
            yield return null;
        }
    }
}
