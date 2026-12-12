using UnityEngine;

// Low branches and ferns can intersect the orbit camera without obstructing the trail.
[DefaultExecutionOrder(80)]
public sealed class OrbitUnderstoryVisibility : MonoBehaviour
{
    public Transform hunter;
    public Transform[] plants;
    [SerializeField, Min(.01f)] float updateInterval = .1f;
    float nextUpdate;

    Bounds[] bounds;
    Renderer[][] renderers;
    bool[] hidden;

    void Awake()
    {
        bounds = new Bounds[plants.Length];
        renderers = new Renderer[plants.Length][];
        hidden = new bool[plants.Length];
        for (int i = 0; i < plants.Length; i++)
        {
            var pieces = plants[i].GetComponentsInChildren<Renderer>();
            renderers[i] = pieces;
            var groupBounds = pieces[0].bounds;
            foreach (var piece in pieces) groupBounds.Encapsulate(piece.bounds);
            groupBounds.Expand(.12f);
            bounds[i] = groupBounds;
        }
    }

    void LateUpdate()
    {
        if (Time.time < nextUpdate) return;
        nextUpdate = Time.time + updateInterval;
        Refresh();
    }

    public void Refresh()
    {
        if (!hunter || renderers == null) return;
        Vector3 eye = transform.position;
        Vector3 toHunter = hunter.position + Vector3.up * 1.18f - eye;
        float length = toHunter.magnitude;
        var ray = new Ray(eye, toHunter);
        for (int i = 0; i < bounds.Length; i++)
        {
            var group = bounds[i];
            bool blocked = group.Contains(eye) ||
                (group.IntersectRay(ray, out float distance) && distance < length - .50f);
            SetHidden(i, blocked);
        }
    }

    void OnDisable()
    {
        if (hidden == null) return;
        for (int i = 0; i < hidden.Length; i++) SetHidden(i, false);
    }

    void SetHidden(int index, bool value)
    {
        if (value == hidden[index]) return;
        hidden[index] = value;
        foreach (var renderer in renderers[index])
            if (renderer) renderer.forceRenderingOff = value;
    }
}
