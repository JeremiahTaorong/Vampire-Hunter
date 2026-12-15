using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared dark-gothic Blood Essence 3D model, live absorption energy streams,
/// and completion burst VFX for Chapter 4 (Guardian Essence) and Chapter 5 (Chapel Blood Essence).
/// </summary>
public sealed class GothicBloodEssence : MonoBehaviour
{
    Transform coreRoot;
    Transform innerHeart;
    Transform ringA, ringB, ringC;
    readonly List<Transform> shards = new List<Transform>();
    readonly List<LineRenderer> streams = new List<LineRenderer>();
    readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    Light essenceLight;
    ParticleSystem ambientMotes;
    Material coreMat, heartMat, ringMat, goldRingMat, streamMat;
    bool isGuardian;
    float baseScale = 1f;
    float phase;
    float absorbProgress;
    Transform absorbTarget;

    static Texture2D softGlowTex;

    public static GothicBloodEssence Create(Transform parent, Vector3 localPos, bool guardian = false, float scale = 1f)
    {
        var go = new GameObject(guardian ? "Gothic Guardian Essence" : "Gothic Blood Essence");
        if (parent) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var fx = go.AddComponent<GothicBloodEssence>();
        fx.Build(guardian, scale);
        return fx;
    }

    public void SetAbsorbing(Transform target, float progress)
    {
        absorbTarget = target;
        absorbProgress = Mathf.Clamp01(progress);
    }

    public static void PlayBurst(Vector3 essenceWorldPos, Transform hunter, bool guardian = false)
    {
        var go = new GameObject("Blood Essence Absorb Burst");
        go.transform.position = hunter ? hunter.position + Vector3.up * 1.15f : essenceWorldPos;
        var burst = go.AddComponent<GothicEssenceBurstVfx>();
        burst.Init(essenceWorldPos, hunter, guardian);
    }

    void Build(bool guardian, float scale)
    {
        isGuardian = guardian;
        baseScale = scale * (guardian ? 1.24f : 1.0f);
        phase = Random.Range(0f, Mathf.PI * 2f);

        coreRoot = new GameObject("Crystal Core Root").transform;
        coreRoot.SetParent(transform, false);
        coreRoot.localScale = Vector3.one * baseScale;

        coreMat = MakeLitMat("EssenceCoreMat",
            guardian ? new Color(0.46f, 0.03f, 0.06f) : new Color(0.42f, 0.025f, 0.05f),
            0.22f, 0.88f,
            guardian ? new Color(0.95f, 0.14f, 0.12f) * 1.25f : new Color(0.88f, 0.09f, 0.12f) * 1.10f);

        heartMat = MakeLitMat("EssenceHeartMat",
            new Color(0.96f, 0.45f, 0.22f),
            0.10f, 0.92f,
            guardian ? new Color(1.0f, 0.56f, 0.18f) * 1.65f : new Color(1.0f, 0.26f, 0.14f) * 1.45f);

        ringMat = MakeLitMat("EssenceRingMat",
            new Color(0.30f, 0.05f, 0.07f),
            0.78f, 0.72f,
            new Color(0.75f, 0.10f, 0.12f) * 0.72f);

        goldRingMat = MakeLitMat("EssenceGoldRingMat",
            new Color(0.76f, 0.56f, 0.24f),
            0.88f, 0.74f,
            new Color(0.72f, 0.48f, 0.16f) * 0.55f);

        // 1. Sculpted 8-faceted gothic blood-crystal spindle
        var crystalProfile = new[]
        {
            new Vector2(0.00f, -0.32f),
            new Vector2(0.055f, -0.20f),
            new Vector2(0.135f, -0.05f),
            new Vector2(0.155f, 0.04f),
            new Vector2(0.115f, 0.17f),
            new Vector2(0.045f, 0.27f),
            new Vector2(0.00f, 0.36f)
        };
        AddMeshPart(coreRoot, "Blood Crystal", BuildLathe(crystalProfile, 8, true), coreMat, Vector3.zero, Quaternion.identity);

        // 2. Glowing inner arterial heart
        var heartProfile = new[]
        {
            new Vector2(0.00f, -0.14f),
            new Vector2(0.072f, -0.02f),
            new Vector2(0.068f, 0.06f),
            new Vector2(0.00f, 0.16f)
        };
        innerHeart = AddMeshPart(coreRoot, "Arterial Heart", BuildLathe(heartProfile, 6, true), heartMat, Vector3.zero, Quaternion.identity).transform;

        // 3. Counter-rotating gothic filigree rings
        ringA = AddMeshPart(coreRoot, "Crimson Ring A", BuildTorus(0.24f, 0.011f, 24, 8), ringMat, Vector3.zero, Quaternion.Euler(28f, 0f, 18f)).transform;
        ringB = AddMeshPart(coreRoot, "Gilded Ring B", BuildTorus(0.31f, 0.0085f, 28, 8), goldRingMat, Vector3.zero, Quaternion.Euler(-42f, 35f, -24f)).transform;
        if (guardian)
            ringC = AddMeshPart(coreRoot, "Guardian Halo C", BuildTorus(0.40f, 0.010f, 32, 8), goldRingMat, Vector3.zero, Quaternion.Euler(72f, 15f, 0f)).transform;

        // 4. Orbiting blood-shard satellites
        var shardProfile = new[]
        {
            new Vector2(0.00f, -0.075f),
            new Vector2(0.028f, 0.00f),
            new Vector2(0.00f, 0.085f)
        };
        Mesh shardMesh = BuildLathe(shardProfile, 5, true);
        owned.Add(shardMesh);
        int shardCount = guardian ? 4 : 3;
        for (int i = 0; i < shardCount; i++)
        {
            var shard = new GameObject("Blood Shard " + i);
            shard.transform.SetParent(coreRoot, false);
            shard.AddComponent<MeshFilter>().sharedMesh = shardMesh;
            shard.AddComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? coreMat : goldRingMat;
            shards.Add(shard.transform);
        }

        // 5. Soft crimson-amber point light
        var lightObj = new GameObject("Essence Light");
        lightObj.transform.SetParent(coreRoot, false);
        essenceLight = lightObj.AddComponent<Light>();
        essenceLight.type = LightType.Point;
        essenceLight.color = guardian ? new Color(0.98f, 0.24f, 0.16f) : new Color(0.92f, 0.14f, 0.16f);
        essenceLight.intensity = guardian ? 2.1f : 1.55f;
        essenceLight.range = guardian ? 4.2f : 3.2f;
        essenceLight.shadows = LightShadows.None;

        // 6. Rising soft crimson & gold ember motes
        ambientMotes = CreateAmbientMotes(coreRoot, guardian);

        // 7. Live absorption energy stream ribbons (hidden until absorbing)
        CreateAbsorbStreams(guardian ? 4 : 3);
    }

    ParticleSystem CreateAmbientMotes(Transform parent, bool guardian)
    {
        var fx = new GameObject("Essence Motes");
        fx.transform.SetParent(parent, false);
        var ps = fx.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.95f, 0.14f, 0.16f, 0.85f),
            guardian ? new Color(0.98f, 0.72f, 0.28f, 0.78f) : new Color(0.98f, 0.36f, 0.22f, 0.72f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = guardian ? 42 : 28;

        var em = ps.emission;
        em.rateOverTime = guardian ? 16f : 11f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = guardian ? 0.28f : 0.20f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        // Unity requires all velocity axes to use the same curve mode.
        vel.x = vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f));
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colLife.color = grad;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = MakeParticleMat("EssenceMoteMat", Color.white);
        return ps;
    }

    void CreateAbsorbStreams(int count)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Universal Render Pipeline/Unlit");
        streamMat = new Material(shader) { name = "EssenceStreamMat", color = Color.white };
        if (streamMat.HasProperty("_BaseColor")) streamMat.SetColor("_BaseColor", Color.white);
        if (streamMat.HasProperty("_Surface")) streamMat.SetFloat("_Surface", 1f);
        if (streamMat.HasProperty("_Blend")) streamMat.SetFloat("_Blend", 1f);
        owned.Add(streamMat);

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Absorb Stream " + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 16;
            lr.numCapVertices = 4;
            lr.sharedMaterial = streamMat;
            lr.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.055f),
                new Keyframe(0.45f, 0.032f),
                new Keyframe(1f, 0.010f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.95f, 0.12f, 0.14f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.38f, 0.16f), 0.55f),
                    new GradientColorKey(new Color(1.0f, 0.82f, 0.42f), 1f)
                },
                new[] {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.85f, 0.7f),
                    new GradientAlphaKey(0.15f, 1f)
                });
            lr.colorGradient = grad;
            lr.enabled = false;
            streams.Add(lr);
        }
    }

    void Update()
    {
        if (!coreRoot) return;
        float t = Time.unscaledTime + phase;
        float absorbing = absorbTarget ? absorbProgress : 0f;

        // Levitation + heartbeat pulse + absorption compression
        float bob = Mathf.Sin(t * 2.4f) * 0.075f + absorbing * 0.24f;
        float heartbeat = 1f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (3.2f + absorbing * 6.5f))), 6f) * (0.09f + absorbing * 0.12f);
        float shrink = Mathf.Lerp(1f, 0.62f, absorbing * absorbing);
        coreRoot.localPosition = new Vector3(0f, bob, 0f);
        coreRoot.localScale = Vector3.one * (baseScale * heartbeat * shrink);

        // Rotation accelerates smoothly while absorbing
        float spinMul = 1f + absorbing * 5.5f;
        coreRoot.Rotate(0f, 38f * spinMul * Time.unscaledDeltaTime, 0f, Space.Self);
        if (innerHeart) innerHeart.Rotate(0f, -85f * spinMul * Time.unscaledDeltaTime, 0f, Space.Self);
        if (ringA) ringA.Rotate(24f * spinMul * Time.unscaledDeltaTime, 62f * spinMul * Time.unscaledDeltaTime, 0f, Space.Self);
        if (ringB) ringB.Rotate(-48f * spinMul * Time.unscaledDeltaTime, 30f * spinMul * Time.unscaledDeltaTime, 18f * spinMul * Time.unscaledDeltaTime, Space.Self);
        if (ringC) ringC.Rotate(16f * spinMul * Time.unscaledDeltaTime, -52f * spinMul * Time.unscaledDeltaTime, 32f * spinMul * Time.unscaledDeltaTime, Space.Self);

        // Orbiting blood shards tighten & lift during absorption
        for (int i = 0; i < shards.Count; i++)
        {
            float a = t * (1.85f + absorbing * 4.5f) + i * (Mathf.PI * 2f / shards.Count);
            float rad = Mathf.Lerp(isGuardian ? 0.34f : 0.27f, 0.12f, absorbing);
            float y = Mathf.Sin(a * 1.5f) * 0.11f;
            shards[i].localPosition = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
            shards[i].localRotation = Quaternion.Euler(a * 55f, a * 90f, 22f);
        }

        if (essenceLight)
        {
            float baseInt = isGuardian ? 2.1f : 1.55f;
            essenceLight.intensity = baseInt * (0.88f + 0.25f * heartbeat + absorbing * 0.9f);
        }

        UpdateStreams(t, absorbing);
    }

    void UpdateStreams(float t, float absorbing)
    {
        bool show = absorbTarget && absorbing > 0.01f;
        for (int i = 0; i < streams.Count; i++)
        {
            var lr = streams[i];
            if (!lr) continue;
            lr.enabled = show;
            if (!show) continue;

            Vector3 start = coreRoot.position;
            Vector3 end = absorbTarget.position + Vector3.up * 1.15f;
            Vector3 dir = end - start;
            float dist = Mathf.Max(0.15f, dir.magnitude);
            Vector3 fwd = dir / dist;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(fwd, right).normalized;

            float baseAngle = i * (Mathf.PI * 2f / streams.Count) + t * 5.8f;
            int n = lr.positionCount;
            lr.widthMultiplier = Mathf.Lerp(0.45f, 1.35f, absorbing);
            for (int p = 0; p < n; p++)
            {
                float u = p / (float)(n - 1);
                float envelope = Mathf.Sin(u * Mathf.PI);
                float spiral = baseAngle + u * 5.2f;
                float radius = envelope * (0.24f + 0.14f * (1f - absorbing)) * Mathf.Min(1f, dist * 0.65f);
                Vector3 pos = Vector3.Lerp(start, end, u)
                    + (right * Mathf.Cos(spiral) + up * Mathf.Sin(spiral)) * radius
                    + Vector3.up * (envelope * 0.22f);
                lr.SetPosition(p, pos);
            }
        }
    }

    GameObject AddMeshPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
    {
        owned.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    Material MakeLitMat(string name, Color albedo, float metallic, float smoothness, Color emission)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = name, color = albedo };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", albedo);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        owned.Add(m);
        return m;
    }

    internal static Material MakeParticleMat(string name, Color tint)
    {
        if (!softGlowTex)
        {
            const int S = 64;
            softGlowTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "SoftGlowMote", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                float a = Mathf.Pow(d, 2.2f);
                softGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            softGlowTex.Apply(false, true);
        }
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = name, color = tint, mainTexture = softGlowTex };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", softGlowTex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 1f);
        return mat;
    }

    internal static Mesh BuildLathe(Vector2[] profile, int segments, bool flatShaded)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        if (!flatShaded)
        {
            int stride = segments + 1;
            for (int r = 0; r < profile.Length; r++)
            for (int s = 0; s <= segments; s++)
            {
                float a = (s % segments) * Mathf.PI * 2f / segments;
                verts.Add(new Vector3(Mathf.Cos(a) * profile[r].x, profile[r].y, Mathf.Sin(a) * profile[r].x));
            }
            for (int r = 0; r < profile.Length - 1; r++)
            for (int s = 0; s < segments; s++)
            {
                int i0 = r * stride + s, i1 = i0 + 1, i2 = (r + 1) * stride + s, i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }
        else
        {
            for (int r = 0; r < profile.Length - 1; r++)
            for (int s = 0; s < segments; s++)
            {
                float a0 = s * Mathf.PI * 2f / segments, a1 = (s + 1) * Mathf.PI * 2f / segments;
                Vector3 p00 = new Vector3(Mathf.Cos(a0) * profile[r].x, profile[r].y, Mathf.Sin(a0) * profile[r].x);
                Vector3 p10 = new Vector3(Mathf.Cos(a1) * profile[r].x, profile[r].y, Mathf.Sin(a1) * profile[r].x);
                Vector3 p01 = new Vector3(Mathf.Cos(a0) * profile[r + 1].x, profile[r + 1].y, Mathf.Sin(a0) * profile[r + 1].x);
                Vector3 p11 = new Vector3(Mathf.Cos(a1) * profile[r + 1].x, profile[r + 1].y, Mathf.Sin(a1) * profile[r + 1].x);
                int b = verts.Count;
                verts.Add(p00); verts.Add(p10); verts.Add(p01); verts.Add(p11);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }
        }
        var m = new Mesh { name = "EssenceLathe" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    internal static Mesh BuildTorus(float majorR, float minorR, int majorSeg, int minorSeg)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        int stride = minorSeg + 1;
        for (int i = 0; i <= majorSeg; i++)
        {
            float u = (i % majorSeg) * Mathf.PI * 2f / majorSeg;
            float cu = Mathf.Cos(u), su = Mathf.Sin(u);
            for (int j = 0; j <= minorSeg; j++)
            {
                float v = (j % minorSeg) * Mathf.PI * 2f / minorSeg;
                float r = majorR + minorR * Mathf.Cos(v);
                verts.Add(new Vector3(r * cu, minorR * Mathf.Sin(v), r * su));
            }
        }
        for (int i = 0; i < majorSeg; i++)
        for (int j = 0; j < minorSeg; j++)
        {
            int i0 = i * stride + j, i1 = i0 + 1, i2 = (i + 1) * stride + j, i3 = i2 + 1;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
            tris.Add(i1); tris.Add(i3); tris.Add(i2);
        }
        var m = new Mesh { name = "EssenceTorus" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void OnDestroy()
    {
        for (int i = 0; i < owned.Count; i++)
            if (owned[i]) Destroy(owned[i]);
    }
}

sealed class GothicEssenceBurstVfx : MonoBehaviour
{
    Transform hunter;
    Light flashLight;
    Transform ringTransform;
    Material ringMat, moteMat;
    Mesh ringMesh;
    float elapsed;
    float duration = 1.35f;
    float peakLight = 3.8f;

    public void Init(Vector3 essencePos, Transform targetHunter, bool guardian)
    {
        hunter = targetHunter;
        peakLight = guardian ? 4.8f : 3.6f;

        // 1. Expanding crimson-gold ground shockwave ring around Hunter
        var ringGo = new GameObject("Absorb Shockwave Ring");
        ringGo.transform.SetParent(transform, false);
        ringTransform = ringGo.transform;
        ringMesh = GothicBloodEssence.BuildTorus(0.55f, 0.025f, 32, 8);
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        ringMat = new Material(shader) { color = guardian ? new Color(1f, 0.68f, 0.24f, 0.9f) : new Color(0.98f, 0.22f, 0.18f, 0.9f) };
        if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", ringMat.color);
        if (ringMat.HasProperty("_Surface")) ringMat.SetFloat("_Surface", 1f);
        if (ringMat.HasProperty("_Blend")) ringMat.SetFloat("_Blend", 1f);
        ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
        ringGo.AddComponent<MeshRenderer>().sharedMaterial = ringMat;

        // 2. Flash point light
        flashLight = gameObject.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = guardian ? new Color(1.0f, 0.62f, 0.24f) : new Color(0.98f, 0.28f, 0.20f);
        flashLight.intensity = peakLight;
        flashLight.range = guardian ? 6.5f : 5.0f;
        flashLight.shadows = LightShadows.None;

        // 3. Swirling upward healing & blood motes burst
        var ps = gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.duration = 0.6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.98f, 0.18f, 0.18f, 0.95f),
            new Color(1.0f, 0.80f, 0.36f, 0.95f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, guardian ? (short)44 : (short)32) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        // Unity requires all velocity axes to use the same curve mode.
        vel.x = vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        vel.orbitalX = vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.86f, 0.48f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        moteMat = GothicBloodEssence.MakeParticleMat("AbsorbBurstMoteMat", Color.white);
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = moteMat;
        ps.Play();
    }

    void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float u = Mathf.Clamp01(elapsed / duration);
        if (hunter) transform.position = hunter.position + Vector3.up * 1.15f;

        if (ringTransform)
        {
            ringTransform.localPosition = new Vector3(0f, -0.95f + u * 0.45f, 0f);
            float s = Mathf.Lerp(0.45f, 2.85f, 1f - Mathf.Pow(1f - u, 2.5f));
            ringTransform.localScale = new Vector3(s, 1f, s);
            if (ringMat)
            {
                Color c = ringMat.color;
                c.a = Mathf.Pow(1f - u, 1.8f) * 0.85f;
                ringMat.color = c;
                if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", c);
            }
        }
        if (flashLight)
            flashLight.intensity = peakLight * Mathf.Pow(1f - u, 2.2f);

        if (elapsed >= duration) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (ringMesh) Destroy(ringMesh);
        if (ringMat) Destroy(ringMat);
        if (moteMat) Destroy(moteMat);
    }
}
