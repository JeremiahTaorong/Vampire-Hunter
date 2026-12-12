using UnityEngine;
// E interactions keep chapter gates separate from generic prologue evidence bookkeeping.
public sealed class CourtyardInteraction : MonoBehaviour
{
    public string stableId;
    public enum Kind { Checkpoint, Evidence, Inscription, LibraryDoor, ReturnDoor, Tally, CureFragment, PurificationRelic }
    public Kind kind;
    public float range = 2.7f;
    public string prompt;
}
