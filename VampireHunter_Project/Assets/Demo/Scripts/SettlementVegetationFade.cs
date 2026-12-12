using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class SettlementVegetationFade : MonoBehaviour
{
    public Transform target;
    public Transform[] plants;
    public float occludedVisibility = .18f, fadeSpeed = 3f;
    [SerializeField, Min(.01f)] float updateInterval = .1f;
    float nextUpdate, pendingDelta;

    sealed class Part
    {
        public Renderer renderer;
        public Material[] opaque, transparent;
        public MaterialPropertyBlock originalBlock;
    }

    sealed class Group
    {
        public Part[] parts;
        public float value = 1f;
        public bool blended;
    }

    static readonly int Visibility = Shader.PropertyToID("_Visibility");
    readonly List<Group> groups = new();
    readonly Dictionary<Material, Material> transparentCache = new();
    MaterialPropertyBlock block;

    void OnEnable() => Initialize();

    public void Initialize()
    {
        Restore();
        ReleaseMaterials();
        groups.Clear();
        block = new MaterialPropertyBlock();
        if (plants == null) return;

        foreach (var plant in plants)
        {
            if (!plant) continue;
            var renderers = plant.GetComponentsInChildren<Renderer>(true);
            var parts = new Part[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var original = renderers[i].sharedMaterials;
                var blended = new Material[original.Length];
                for (int j = 0; j < original.Length; j++)
                    blended[j] = Transparent(original[j]);
                parts[i] = new Part { renderer = renderers[i], opaque = original, transparent = blended };
            }
            groups.Add(new Group { parts = parts });
        }
    }

    Material Transparent(Material original)
    {
        if (!original) return null;
        if (transparentCache.TryGetValue(original, out var result)) return result;
        result = new Material(original) {
            name = original.name + " Smooth Occlusion",
            hideFlags = HideFlags.HideAndDontSave
        };
        result.SetFloat("_SettlementSrcBlend", (float)BlendMode.SrcAlpha);
        result.SetFloat("_SettlementDstBlend", (float)BlendMode.OneMinusSrcAlpha);
        result.SetFloat("_SettlementZWrite", 0);
        result.renderQueue = (int)RenderQueue.Transparent;
        result.SetShaderPassEnabled("DepthOnly", false);
        result.SetShaderPassEnabled("DepthNormals", false);
        result.SetShaderPassEnabled("DepthNormalsOnly", false);
        result.SetShaderPassEnabled("ShadowCaster", false);
        transparentCache.Add(original, result);
        return result;
    }

    public void Step(float delta)
    {
        if (block == null) Initialize();
        if (!target) { Restore(); return; }

        Vector3 eye = transform.position;
        Vector3 direction = target.position + Vector3.up * .9f - eye;
        float distance = direction.magnitude;
        if (distance < .01f) { Restore(); return; }
        var ray = new Ray(eye, direction / distance);
        float fadeStep = Mathf.Max(0, delta) * fadeSpeed;

        foreach (var group in groups)
        {
            bool hasBounds = false;
            Bounds bounds = default;
            foreach (var part in group.parts)
            {
                if (!part.renderer) continue;
                if (hasBounds) bounds.Encapsulate(part.renderer.bounds);
                else bounds = part.renderer.bounds;
                hasBounds = true;
            }
            if (!hasBounds) continue;

            bounds.Expand(1.5f);
            bool occluded = bounds.Contains(eye) || (bounds.IntersectRay(ray, out float hit) && hit < distance);
            float value = Mathf.MoveTowards(group.value, occluded ? occludedVisibility : 1f, fadeStep);
            if (value != group.value) Apply(group, value);
        }
    }

    void Apply(Group group, float value)
    {
        bool blended = value < .99999f;
        foreach (var part in group.parts)
        {
            var renderer = part.renderer;
            if (!renderer) continue;
            if (blended != group.blended)
                renderer.sharedMaterials = blended ? part.transparent : part.opaque;

            if (value == 1f)
            {
                // Re-enable SRP batching for opaque vegetation without discarding its existing overrides.
                renderer.SetPropertyBlock(part.originalBlock);
                part.originalBlock = null;
                continue;
            }

            renderer.GetPropertyBlock(block);
            if (group.value == 1f && !block.isEmpty)
            {
                part.originalBlock = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(part.originalBlock);
            }
            block.SetFloat(Visibility, value);
            renderer.SetPropertyBlock(block);
        }
        group.value = value;
        group.blended = blended;
    }

    public void Restore()
    {
        foreach (var group in groups)
            if (group.value != 1f) Apply(group, 1f);
    }

    public float MinimumVisibility
    {
        get
        {
            float value = 1f;
            foreach (var group in groups) value = Mathf.Min(value, group.value);
            return value;
        }
    }

    void LateUpdate()
    {
        pendingDelta += Time.deltaTime;
        if (Time.time < nextUpdate) return;
        nextUpdate = Time.time + updateInterval;
        Step(pendingDelta);
        pendingDelta = 0f;
    }

    void OnDisable()
    {
        Restore();
        ReleaseMaterials();
        groups.Clear();
        block = null;
    }

    void ReleaseMaterials()
    {
        foreach (var material in transparentCache.Values)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
        transparentCache.Clear();
    }
}
