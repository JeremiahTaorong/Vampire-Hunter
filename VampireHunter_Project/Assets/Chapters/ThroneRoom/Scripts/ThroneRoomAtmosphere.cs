using System.Collections.Generic;
using UnityEngine;

namespace VampireHunter.Finale
{

// The hall changes with the current duel phase. All surfaces are owned by this scene.
public sealed partial class ThroneRoomAtmosphere : MonoBehaviour
{
    static readonly Color Moonlight = new Color(0.37f, 0.53f, 0.85f);
    static readonly Color Bloodlight = new Color(1f, 0.15f, 0.22f);
    readonly List<Mesh> meshes = new List<Mesh>();
    Material fog, beams, motesMaterial;
    ParticleSystem motes;
    Light vaultLight, naveLight;
    AudioSource awakeningAudio;
    static AudioClip awakeningSound;
    float bloodBlend;
    float duelBlend;
    float awakeningAt = -100f;
    Vector3 awakeningCenter;

    public static ThroneRoomAtmosphere Create(Transform parent)
    {
        var shader = Resources.Load<Shader>("Combat/HallAtmosphere");
        if (shader == null) return null;
        var effect = new GameObject("Duel Hall Atmosphere");
        effect.transform.SetParent(parent, false);
        var atmosphere = effect.AddComponent<ThroneRoomAtmosphere>();
        atmosphere.Build(shader);
        return atmosphere;
    }

    void Build(Shader shader)
    {
        fog = MakeMaterial(shader, 0f);
        beams = MakeMaterial(shader, 1f);
        motesMaterial = MakeMaterial(shader, 2f);

        for (int layer = 0; layer < 3; layer++)
        {
            float y = 0.12f + layer * 0.18f;
            Render("Ground Haze", new[]
            {
                new Vector3(-17.6f, y, -17.5f), new Vector3(17.6f, y, -17.5f),
                new Vector3(-17.6f, y, 17.4f), new Vector3(17.6f, y, 17.4f)
            }, fog);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 4; i++)
            {
                float z = -10.5f + i * 5.25f;
                WindowBeam(new Vector3(side * 17.1f, 5.05f, z),
                    new Vector3(side * 2.6f, 0.47f, z + 4.7f), 0.68f, 2.2f);
            }
        }
        WindowBeam(new Vector3(0f, 7.10f, 16.85f), new Vector3(0f, 0.6f, -1f), 0.92f, 3.2f);

        vaultLight = MakeLight("Rose Window Phase Light", new Vector3(0f, 5.75f, 13.7f), 24f);
        naveLight = MakeLight("Nave Phase Light", new Vector3(-2f, 4.4f, 1.6f), 27f);
        BuildMotes();
        BuildAwakeningEnergy();
        Present(0f);
    }

    Material MakeMaterial(Shader shader, float shape)
    {
        var material = new Material(shader);
        material.SetFloat("_Shape", shape);
        return material;
    }

    void WindowBeam(Vector3 origin, Vector3 end, float nearWidth, float farWidth)
    {
        Vector3 axis = (end - origin).normalized;
        Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
        for (int i = 0; i < 3; i++)
        {
            Vector3 width = Quaternion.AngleAxis(i * 60f, axis) * side;
            Render("Window Light Shaft", new[]
            {
                origin - width * nearWidth, origin + width * nearWidth,
                end - width * farWidth, end + width * farWidth
            }, beams);
        }
    }

    void Render(string name, Vector3[] vertices, Material material)
    {
        var shape = new GameObject(name);
        shape.transform.SetParent(transform, false);
        var mesh = new Mesh
        {
            name = name,
            vertices = vertices,
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 }
        };
        meshes.Add(mesh);
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = shape.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    Light MakeLight(string name, Vector3 position, float range)
    {
        var lamp = new GameObject(name).AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.position = position;
        lamp.type = LightType.Point;
        lamp.range = range;
        lamp.shadows = LightShadows.None;
        lamp.enabled = false;
        return lamp;
    }

    void BuildMotes()
    {
        var effect = new GameObject("Airborne Dust and Embers");
        effect.transform.SetParent(transform, false);
        effect.transform.localPosition = new Vector3(0f, 3.1f, 1f);
        motes = effect.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = motes.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 320;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.035f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.027f, 0.072f);
        var shape = motes.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(27f, 6f, 28f);
        var fade = motes.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.63f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        effect.GetComponent<ParticleSystemRenderer>().sharedMaterial = motesMaterial;
        var emission = motes.emission;
        emission.rateOverTime = 4f;
        motes.Play();
    }

    public void UpdatePhase(bool inDuel, bool awakened)
    {
        float dt = Time.unscaledDeltaTime;
        duelBlend = Mathf.MoveTowards(duelBlend, inDuel ? 1f : 0f, dt * 2f);
        bloodBlend = Mathf.MoveTowards(bloodBlend, inDuel && awakened ? 1f : 0f, dt * 0.76f);
        float blastAge = Time.unscaledTime - awakeningAt;
        float blast = (1f - Mathf.Exp(-65f * blastAge)) * Mathf.Exp(-4.4f * blastAge);
        float radius = AdvanceAwakeningWave(blastAge);
        Present(blast);
        float spread = Mathf.Clamp01(blastAge / AwakeningWaveDuration);
        var wave = new Vector4(awakeningCenter.x, awakeningCenter.z, radius,
            Mathf.Sin(Mathf.PI * spread) * 0.91f);
        fog.SetVector("_Wave", wave);
        beams.SetVector("_Wave", wave);
    }

    void Present(float blast)
    {
        Color hall = Color.Lerp(Moonlight, Bloodlight, bloodBlend);
        fog.SetColor("_Tint", new Color(hall.r, hall.g * 0.78f, hall.b * 0.83f,
            0.087f + 0.018f * duelBlend + 0.041f * bloodBlend + 0.054f * blast));
        Color shaft = Color.Lerp(new Color(0.57f, 0.71f, 1f), new Color(1f, 0.33f, 0.35f), bloodBlend * 0.84f);
        beams.SetColor("_Tint", new Color(shaft.r, shaft.g, shaft.b, 0.053f + 0.014f * duelBlend + 0.067f * blast));
        motesMaterial.SetColor("_Tint", Color.Lerp(new Color(0.84f, 0.79f, 0.70f, 0.54f),
            new Color(1f, 0.33f, 0.18f, 0.78f), bloodBlend));
        var emission = motes.emission;
        emission.rateOverTime = 4f + 6f * duelBlend + 12f * bloodBlend;
        vaultLight.color = Color.Lerp(new Color(1f, 0.57f, 0.39f), Bloodlight, bloodBlend);
        vaultLight.intensity = Mathf.Lerp(1.15f, 0.74f, bloodBlend) + 3.5f * roseCharge;
        naveLight.color = Color.Lerp(new Color(0.46f, 0.66f, 1f), new Color(1f, 0.09f, 0.12f), bloodBlend);
        naveLight.intensity = 0.31f * bloodBlend + 1.05f * blast;
        vaultLight.enabled = vaultLight.intensity > 0.015f;
        naveLight.enabled = naveLight.intensity > 0.015f;
    }

    public void Awaken(Vector3 center, float floor)
    {
        awakeningAt = Time.unscaledTime;
        awakeningCenter = center;
        Vector3 ground = new Vector3(center.x, floor, center.z);
        ThroneRoomDuelBurst.ContactFlash(center, new Color(1.65f, 0.22f, 0.18f, 1.2f), 1.20f);
        ThroneRoomDuelBurst.GroundWave(ground, new Color(0.98f, 0.055f, 0.15f, 0.91f), 28f, 1.37f);
        ThroneRoomDuelBurst.GroundWave(ground, new Color(1f, 0.46f, 0.27f, 0.92f), 7.2f, 0.68f);
        ThroneRoomDuelBurst.AwakeningPlumes(ground);
        PlayAwakeningSound(center);

        for (int i = 0; i < 134; i++)
        {
            Vector3 radial = Quaternion.AngleAxis(i * 137.5078f, Vector3.up) * Vector3.forward;
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = center + radial * Random.Range(0.04f, 0.39f) + Vector3.up * Random.Range(-0.23f, 0.31f),
                velocity = radial * Random.Range(5.9f, 19.5f) + Vector3.up * Random.Range(-0.25f, 4.8f),
                startColor = Color.Lerp(new Color(1f, 0.13f, 0.10f), new Color(1f, 0.69f, 0.46f), Random.value),
                startLifetime = Random.Range(0.54f, 1.46f),
                startSize = Random.Range(0.036f, 0.12f)
            }, 1);
        }
    }

    void PlayAwakeningSound(Vector3 center)
    {
        if (awakeningAudio == null)
        {
            var sound = new GameObject("Blood Source Awakening Sound");
            sound.transform.SetParent(transform, false);
            awakeningAudio = sound.AddComponent<AudioSource>();
            awakeningAudio.playOnAwake = false;
            awakeningAudio.spatialBlend = 0.62f;
            awakeningAudio.minDistance = 4f;
            awakeningAudio.maxDistance = 22f;
        }
        if (awakeningSound == null) awakeningSound = ThroneRoomSound.Load("AwakeningImpact");
        if (awakeningSound == null) return;
        awakeningAudio.transform.position = center;
        awakeningAudio.PlayOneShot(awakeningSound, 0.7f);
    }

    void OnDestroy()
    {
        foreach (var mesh in meshes) Destroy(mesh);
        Destroy(fog);
        Destroy(beams);
        Destroy(motesMaterial);
        DisposeAwakeningEnergy();
    }
}
}
