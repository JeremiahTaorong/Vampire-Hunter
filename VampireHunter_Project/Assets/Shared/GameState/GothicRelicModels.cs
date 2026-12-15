using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// High-detail procedural Gothic 3D models for the 3 Antidote Cure Fragments
/// and 2 Carryable Purification Relics, shared across all chapters (01, 05, 06, 08).
/// </summary>
public static class GothicRelicModels
{
    public static GameObject CreateCureFragment(Transform parent, Vector3 localPos, bool includePedestal = true, float scale = 1f)
    {
        var root = new GameObject("Gothic Cure Fragment Model");
        if (parent) root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.transform.localScale = Vector3.one * scale;

        var tracker = root.AddComponent<GothicRelicVisual>();
        var stoneMat = tracker.Mat("CureStone", new Color(0.24f, 0.23f, 0.25f), 0.05f, 0.22f);
        var ironMat = tracker.Mat("CureIron", new Color(0.14f, 0.14f, 0.16f), 0.72f, 0.42f);
        var silverMat = tracker.Mat("CureSilver", new Color(0.80f, 0.84f, 0.89f), 0.88f, 0.72f);
        var goldMat = tracker.Mat("CureGold", new Color(0.84f, 0.68f, 0.34f), 0.85f, 0.68f);
        var waxMat = tracker.Mat("CureWax", new Color(0.42f, 0.08f, 0.10f), 0.08f, 0.38f);
        var crystalMat = tracker.Mat("CureCrystal", new Color(0.16f, 0.51f, 0.59f), 0.21f, 0.89f, new Color(0.04f, 0.38f, 0.48f) * 0.65f);
        var serumMat = tracker.Mat("CureSerum", new Color(0.32f, 0.96f, 0.92f), 0.05f, 0.96f, new Color(0.10f, 0.69f, 0.78f) * 1.12f);

        float vialBaseY = 0f;
        if (includePedestal)
        {
            // 3-tier chamfered octagonal Gothic plinth
            var pedProfile = new[]
            {
                new Vector2(0.30f, 0.00f), new Vector2(0.30f, 0.07f), new Vector2(0.25f, 0.12f),
                new Vector2(0.19f, 0.14f), new Vector2(0.17f, 0.46f), new Vector2(0.21f, 0.50f),
                new Vector2(0.26f, 0.56f), new Vector2(0.26f, 0.61f), new Vector2(0.22f, 0.63f),
                new Vector2(0.00f, 0.63f)
            };
            AddPart(root.transform, "Gothic Pedestal", BuildLathe(pedProfile, 8, true), stoneMat, Vector3.zero, Quaternion.identity, tracker);
            AddPart(root.transform, "Pedestal Iron Trim", BuildTorus(0.235f, 0.014f, 8, 8), ironMat, new Vector3(0f, 0.615f, 0f), Quaternion.identity, tracker);
            AddPart(root.transform, "Pedestal Silver Rim", BuildTorus(0.185f, 0.010f, 16, 8), silverMat, new Vector3(0f, 0.635f, 0f), Quaternion.identity, tracker);
            vialBaseY = 0.74f;
        }

        // Floating, gently rotating ornate crystal ampoule assembly
        var vialRoot = new GameObject("Floating Crystal Vial").transform;
        vialRoot.SetParent(root.transform, false);
        vialRoot.localPosition = new Vector3(0f, vialBaseY, 0f);

        // Silver chalice foot & lower finial
        var cupProfile = new[]
        {
            new Vector2(0.00f, -0.05f), new Vector2(0.025f, -0.02f), new Vector2(0.075f, 0.01f),
            new Vector2(0.095f, 0.055f), new Vector2(0.085f, 0.075f), new Vector2(0.00f, 0.06f)
        };
        AddPart(vialRoot, "Silver Cradle", BuildLathe(cupProfile, 16, false), silverMat, Vector3.zero, Quaternion.identity, tracker);

        // Faceted 12-sided crystal apothecary ampoule
        var flaskProfile = new[]
        {
            new Vector2(0.00f, 0.045f), new Vector2(0.072f, 0.065f), new Vector2(0.108f, 0.145f),
            new Vector2(0.112f, 0.245f), new Vector2(0.088f, 0.325f), new Vector2(0.044f, 0.375f),
            new Vector2(0.040f, 0.430f), new Vector2(0.056f, 0.452f), new Vector2(0.036f, 0.458f),
            new Vector2(0.00f, 0.455f)
        };
        AddPart(vialRoot, "Crystal Flask", BuildLathe(flaskProfile, 12, true), crystalMat, Vector3.zero, Quaternion.identity, tracker);

        // Luminous inner cure serum core
        var coreProfile = new[]
        {
            new Vector2(0.00f, 0.085f), new Vector2(0.068f, 0.115f), new Vector2(0.084f, 0.195f),
            new Vector2(0.078f, 0.275f), new Vector2(0.042f, 0.335f), new Vector2(0.00f, 0.355f)
        };
        var coreObj = AddPart(vialRoot, "Luminous Serum Core", BuildLathe(coreProfile, 12, false), serumMat, Vector3.zero, Quaternion.identity, tracker);

        // Neck collar, crimson wax seal & miniature silver hunter cross finial
        AddPart(vialRoot, "Neck Collar", BuildTorus(0.048f, 0.011f, 16, 8), goldMat, new Vector3(0f, 0.388f, 0f), Quaternion.identity, tracker);
        var stopperProfile = new[]
        {
            new Vector2(0.00f, 0.445f), new Vector2(0.034f, 0.452f), new Vector2(0.038f, 0.492f),
            new Vector2(0.022f, 0.515f), new Vector2(0.00f, 0.520f)
        };
        AddPart(vialRoot, "Wax Stopper", BuildLathe(stopperProfile, 12, false), waxMat, Vector3.zero, Quaternion.identity, tracker);

        // Miniature silver cross finial atop stopper
        AddPart(vialRoot, "Cross Vertical", BuildBox(new Vector3(0.014f, 0.095f, 0.012f)), silverMat, new Vector3(0f, 0.562f, 0f), Quaternion.identity, tracker);
        AddPart(vialRoot, "Cross Horizontal", BuildBox(new Vector3(0.062f, 0.014f, 0.012f)), silverMat, new Vector3(0f, 0.576f, 0f), Quaternion.identity, tracker);

        // 4 curved Gothic silver ribs clasping the crystal flask
        var ribMesh = BuildCurvedRib(0.118f, 0.052f, 0.06f, 0.39f, 0.009f, 12);
        tracker.Track(ribMesh);
        for (int i = 0; i < 4; i++)
        {
            var rib = new GameObject("Gothic Rib " + i);
            rib.transform.SetParent(vialRoot, false);
            rib.transform.localRotation = Quaternion.Euler(0f, i * 90f + 45f, 0f);
            rib.AddComponent<MeshFilter>().sharedMesh = ribMesh;
            rib.AddComponent<MeshRenderer>().sharedMaterial = silverMat;
        }

        // Soft glowing point light & rising crystalline motes
        var lightObj = new GameObject("Cure Fragment Light");
        lightObj.transform.SetParent(vialRoot, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.24f, 0f);
        var light = lightObj.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.32f, 0.88f, 0.96f);
        // The final close-up uses three miniature relics just above the palm.
        // Scale their flux with area and keep full-size bottles below bloom clipping.
        light.intensity = (includePedestal ? 0.32f : scale > 0.7f ? 0.29f : 1.15f) * Mathf.Clamp01(scale * scale);
        light.range = includePedestal ? 2.2f : 2.8f;
        light.shadows = LightShadows.None;

        if (includePedestal)
            AddMotes(vialRoot, new Color(0.45f, 0.95f, 1f, 0.72f), 0.16f, tracker);

        tracker.Configure(vialRoot, light, coreObj.GetComponent<MeshRenderer>(), includePedestal ? 0.032f : 0.014f, 30f);
        return root;
    }

    public static GameObject CreatePurificationRelic(Transform parent, Vector3 localPos, bool includePedestal = true, float scale = 1f)
    {
        var root = new GameObject("Gothic Purification Relic Model");
        if (parent) root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.transform.localScale = Vector3.one * scale;

        var tracker = root.AddComponent<GothicRelicVisual>();
        var stoneMat = tracker.Mat("RelicStone", new Color(0.20f, 0.19f, 0.21f), 0.08f, 0.24f);
        var bronzeMat = tracker.Mat("RelicBronze", new Color(0.32f, 0.24f, 0.16f), 0.80f, 0.48f);
        var silverMat = tracker.Mat("RelicSilver", new Color(0.56f, 0.59f, 0.64f), 0.86f, 0.64f);
        var goldMat = tracker.Mat("RelicGold", new Color(0.76f, 0.60f, 0.28f), 0.86f, 0.66f);
        var darkMetal = tracker.Mat("RelicDarkMetal", new Color(0.11f, 0.11f, 0.13f), 0.72f, 0.38f);
        // Subtle warm consecrated amber-ivory glow (controlled emission so URP Bloom never blows out)
        var ashGlowMat = tracker.Mat("RelicAshGlow", new Color(0.86f, 0.78f, 0.62f), 0.05f, 0.68f, new Color(0.78f, 0.64f, 0.38f) * 0.62f);

        float urnBaseY = 0f;
        if (includePedestal)
        {
            // Octagonal stepped Gothic sanctuary plinth
            var pedProfile = new[]
            {
                new Vector2(0.28f, 0.00f), new Vector2(0.28f, 0.06f), new Vector2(0.23f, 0.11f),
                new Vector2(0.18f, 0.13f), new Vector2(0.165f, 0.42f), new Vector2(0.20f, 0.46f),
                new Vector2(0.24f, 0.51f), new Vector2(0.24f, 0.55f), new Vector2(0.20f, 0.57f),
                new Vector2(0.00f, 0.57f)
            };
            AddPart(root.transform, "Relic Plinth", BuildLathe(pedProfile, 8, true), stoneMat, Vector3.zero, Quaternion.identity, tracker);
            AddPart(root.transform, "Plinth Bronze Trim", BuildTorus(0.225f, 0.013f, 8, 8), bronzeMat, new Vector3(0f, 0.552f, 0f), Quaternion.identity, tracker);
            AddPart(root.transform, "Plinth Gold Rim", BuildTorus(0.175f, 0.009f, 16, 8), goldMat, new Vector3(0f, 0.574f, 0f), Quaternion.identity, tracker);
            urnBaseY = 0.585f;
        }

        // Ornate Gothic Silver-and-Gold Consecrated Ash Censer / Reliquary Urn
        var casket = new GameObject("Consecrated Ash Reliquary").transform;
        casket.SetParent(root.transform, false);
        casket.localPosition = new Vector3(0f, urnBaseY, 0f);

        // Sculpted chalice foot & stem
        var footProfile = new[]
        {
            new Vector2(0.00f, 0.00f), new Vector2(0.125f, 0.00f), new Vector2(0.120f, 0.022f),
            new Vector2(0.085f, 0.045f), new Vector2(0.044f, 0.072f), new Vector2(0.056f, 0.095f),
            new Vector2(0.040f, 0.118f), new Vector2(0.095f, 0.150f), new Vector2(0.00f, 0.150f)
        };
        AddPart(casket, "Reliquary Foot", BuildLathe(footProfile, 12, true), bronzeMat, Vector3.zero, Quaternion.identity, tracker);
        AddPart(casket, "Stem Ring", BuildTorus(0.058f, 0.011f, 16, 8), goldMat, new Vector3(0f, 0.095f, 0f), Quaternion.identity, tracker);

        // Dark recessed chamber + subtle glowing consecrated ash core inside
        var chamberProfile = new[]
        {
            new Vector2(0.00f, 0.145f), new Vector2(0.105f, 0.165f), new Vector2(0.128f, 0.235f),
            new Vector2(0.122f, 0.305f), new Vector2(0.088f, 0.345f), new Vector2(0.00f, 0.350f)
        };
        AddPart(casket, "Reliquary Chamber", BuildLathe(chamberProfile, 12, true), darkMetal, Vector3.zero, Quaternion.identity, tracker);

        var glowProfile = new[]
        {
            new Vector2(0.00f, 0.180f), new Vector2(0.098f, 0.200f), new Vector2(0.132f, 0.245f),
            new Vector2(0.126f, 0.290f), new Vector2(0.085f, 0.322f), new Vector2(0.00f, 0.328f)
        };
        var glowCore = AddPart(casket, "Consecrated Ash Glow", BuildLathe(glowProfile, 12, false), ashGlowMat, Vector3.zero, Quaternion.identity, tracker);

        // 6 curved Gothic silver & gold ribs clasping the urn (creates cathedral window slits)
        var ribMesh = BuildCurvedRib(0.142f, 0.072f, 0.145f, 0.365f, 0.011f, 12);
        tracker.Track(ribMesh);
        for (int i = 0; i < 6; i++)
        {
            var rib = new GameObject("Reliquary Rib " + i);
            rib.transform.SetParent(casket, false);
            rib.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
            rib.AddComponent<MeshFilter>().sharedMesh = ribMesh;
            rib.AddComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? silverMat : goldMat;
        }

        // Collar & domed Gothic spire lid
        AddPart(casket, "Upper Collar", BuildTorus(0.105f, 0.014f, 16, 8), goldMat, new Vector3(0f, 0.348f, 0f), Quaternion.identity, tracker);
        var lidProfile = new[]
        {
            new Vector2(0.118f, 0.352f), new Vector2(0.108f, 0.376f), new Vector2(0.082f, 0.420f),
            new Vector2(0.044f, 0.468f), new Vector2(0.024f, 0.495f), new Vector2(0.00f, 0.505f)
        };
        AddPart(casket, "Spire Lid", BuildLathe(lidProfile, 8, true), silverMat, Vector3.zero, Quaternion.identity, tracker);
        AddPart(casket, "Lid Crown", BuildTorus(0.048f, 0.008f, 12, 8), goldMat, new Vector3(0f, 0.465f, 0f), Quaternion.identity, tracker);

        // Refined gilded hunter cross finial atop the spire
        AddPart(casket, "Finial Stem", BuildBox(new Vector3(0.016f, 0.110f, 0.014f)), goldMat, new Vector3(0f, 0.552f, 0f), Quaternion.identity, tracker);
        AddPart(casket, "Finial Arm", BuildBox(new Vector3(0.074f, 0.016f, 0.014f)), goldMat, new Vector3(0f, 0.570f, 0f), Quaternion.identity, tracker);

        // Side sanctuary ring handles
        AddPart(casket, "Left Handle", BuildTorus(0.032f, 0.007f, 14, 8), goldMat, new Vector3(-0.144f, 0.255f, 0f), Quaternion.Euler(0f, 90f, 16f), tracker);
        AddPart(casket, "Right Handle", BuildTorus(0.032f, 0.007f, 14, 8), goldMat, new Vector3(0.144f, 0.255f, 0f), Quaternion.Euler(0f, 90f, -16f), tracker);

        // Warm sanctuary amber-ivory point light & subtle pale-gold consecrated ash motes
        var lightObj = new GameObject("Purification Relic Light");
        lightObj.transform.SetParent(casket, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
        var light = lightObj.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1.0f, 0.88f, 0.68f);
        light.intensity = .38f;
        light.range = 2.2f;
        light.shadows = LightShadows.None;

        AddMotes(casket, new Color(0.98f, 0.88f, 0.68f, 0.58f), 0.16f, tracker);

        tracker.Configure(null, light, glowCore.GetComponent<MeshRenderer>(), 0f, 0f);
        tracker.SetPayload(casket);
        return root;
    }

    static GameObject AddPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, GothicRelicVisual tracker)
    {
        tracker.Track(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static void AddMotes(Transform parent, Color color, float radius, GothicRelicVisual tracker)
    {
        var fx = new GameObject("Relic Motes");
        fx.transform.SetParent(parent, false);
        fx.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        var ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.052f);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 24;
        var emission = ps.emission;
        emission.rateOverTime = 8f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        // Unity requires all velocity axes to use the same curve mode.
        vel.x = vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.30f);
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        var shader = Resources.Load<Shader>("CombatVoices/Ember");
        if (!shader) { renderer.enabled = false; return; }
        var mat = new Material(shader);
        mat.SetFloat("_Shape", 0f);
        tracker.Track(mat);
        renderer.sharedMaterial = mat;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.84f, .18f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        ps.Play();
    }

    // ---- Procedural Mesh Generators ----

    static Mesh BuildLathe(Vector2[] profile, int segments, bool flatShaded)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        if (!flatShaded)
        {
            int ringStride = segments + 1;
            for (int r = 0; r < profile.Length; r++)
            {
                float rad = profile[r].x;
                float y = profile[r].y;
                for (int s = 0; s <= segments; s++)
                {
                    float a = (s % segments) * Mathf.PI * 2f / segments;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                }
            }
            for (int r = 0; r < profile.Length - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i0 = r * ringStride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * ringStride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }
        }
        else
        {
            for (int r = 0; r < profile.Length - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / segments;
                    float a1 = (s + 1) * Mathf.PI * 2f / segments;
                    Vector3 v0 = new Vector3(Mathf.Cos(a0) * profile[r].x, profile[r].y, Mathf.Sin(a0) * profile[r].x);
                    Vector3 v1 = new Vector3(Mathf.Cos(a1) * profile[r].x, profile[r].y, Mathf.Sin(a1) * profile[r].x);
                    Vector3 v2 = new Vector3(Mathf.Cos(a0) * profile[r + 1].x, profile[r + 1].y, Mathf.Sin(a0) * profile[r + 1].x);
                    Vector3 v3 = new Vector3(Mathf.Cos(a1) * profile[r + 1].x, profile[r + 1].y, Mathf.Sin(a1) * profile[r + 1].x);
                    int b = verts.Count;
                    verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
        }
        var m = new Mesh { name = "GothicLathe" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh BuildTorus(float majorR, float minorR, int majorSeg, int minorSeg)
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
                float cv = Mathf.Cos(v), sv = Mathf.Sin(v);
                float r = majorR + minorR * cv;
                verts.Add(new Vector3(r * cu, minorR * sv, r * su));
            }
        }
        for (int i = 0; i < majorSeg; i++)
        for (int j = 0; j < minorSeg; j++)
        {
            int a = i * stride + j;
            int b = (i + 1) * stride + j;
            tris.Add(a); tris.Add(b); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
        }
        var m = new Mesh { name = "GothicTorus" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh BuildCurvedRib(float bulgeR, float endR, float yMin, float yMax, float tubeR, int steps)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int sides = 6;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float y = Mathf.Lerp(yMin, yMax, t);
            float r = Mathf.Lerp(endR, bulgeR, Mathf.Sin(t * Mathf.PI));
            Vector3 center = new Vector3(r, y, 0f);
            float dy = yMax - yMin;
            float dr = (bulgeR - endR) * Mathf.PI * Mathf.Cos(t * Mathf.PI);
            Vector3 tangent = new Vector3(dr, dy, 0f).normalized;
            Vector3 normal = Vector3.Cross(tangent, Vector3.forward).normalized;
            for (int s = 0; s <= sides; s++)
            {
                float a = (s % sides) * Mathf.PI * 2f / sides;
                Vector3 offset = (normal * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * tubeR;
                verts.Add(center + offset);
            }
        }
        int stride = sides + 1;
        for (int i = 0; i < steps; i++)
        for (int s = 0; s < sides; s++)
        {
            int a = i * stride + s;
            int b = (i + 1) * stride + s;
            tris.Add(a); tris.Add(a + 1); tris.Add(b);
            tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
        }
        var m = new Mesh { name = "GothicRib" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh BuildBox(Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c =
        {
            new Vector3(-h.x,-h.y,-h.z), new Vector3( h.x,-h.y,-h.z), new Vector3( h.x, h.y,-h.z), new Vector3(-h.x, h.y,-h.z),
            new Vector3(-h.x,-h.y, h.z), new Vector3( h.x,-h.y, h.z), new Vector3( h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z)
        };
        int[,] faces =
        {
            {0,3,2,1}, {5,6,7,4}, {4,7,3,0}, {1,2,6,5}, {3,7,6,2}, {4,0,1,5}
        };
        var verts = new List<Vector3>(24);
        var tris = new List<int>(36);
        for (int f = 0; f < 6; f++)
        {
            int b = verts.Count;
            verts.Add(c[faces[f, 0]]); verts.Add(c[faces[f, 1]]); verts.Add(c[faces[f, 2]]); verts.Add(c[faces[f, 3]]);
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }
        var m = new Mesh { name = "GothicBox" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh BuildGableRoof(float width, float height, float depth)
    {
        float hx = width * 0.5f, hz = depth * 0.5f;
        Vector3 fl = new Vector3(-hx, 0f, -hz), fr = new Vector3(hx, 0f, -hz);
        Vector3 bl = new Vector3(-hx, 0f,  hz), br = new Vector3(hx, 0f,  hz);
        Vector3 tl = new Vector3(-hx, height, 0f), tr = new Vector3(hx, height, 0f);
        var verts = new List<Vector3>();
        var tris = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }
        Quad(fl, tl, tr, fr); // front slope
        Quad(br, tr, tl, bl); // back slope
        Quad(bl, fl, fr, br); // bottom
        Tri(bl, tl, fl);      // left gable
        Tri(fr, tr, br);      // right gable
        var m = new Mesh { name = "GothicGableRoof" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}

public sealed class GothicRelicVisual : MonoBehaviour
{
    readonly List<Object> owned = new List<Object>();
    Transform spinTarget, payload;
    Light glowLight;
    MeshRenderer emissiveRenderer;
    Vector3 basePos;
    float bobAmp, spinSpeed, baseIntensity;
    Color baseEmission;

    public void Track(Object asset) { if (asset) owned.Add(asset); }

    public Material Mat(string name, Color color, float metallic, float smoothness, Color? emission = null)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = name, color = color };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        owned.Add(m);
        return m;
    }

    public void SetPayload(Transform target) => payload = target;

    public void SetTaken(bool taken)
    {
        var item = payload ? payload : spinTarget;
        if (item) item.gameObject.SetActive(!taken);
        if (glowLight) glowLight.enabled = !taken;
    }

    public void Configure(Transform target, Light light, MeshRenderer core, float amp, float speed)
    {
        spinTarget = target;
        glowLight = light;
        emissiveRenderer = core;
        bobAmp = amp;
        spinSpeed = speed;
        if (spinTarget) basePos = spinTarget.localPosition;
        if (glowLight) baseIntensity = glowLight.intensity;
        if (emissiveRenderer && emissiveRenderer.sharedMaterial && emissiveRenderer.sharedMaterial.HasProperty("_EmissionColor"))
            baseEmission = emissiveRenderer.sharedMaterial.GetColor("_EmissionColor");
    }

    void Update()
    {
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.4f);
        if (spinTarget)
        {
            spinTarget.localPosition = basePos + Vector3.up * (Mathf.Sin(Time.time * 1.9f) * bobAmp);
            if (spinSpeed > 0f) spinTarget.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
        }
        if (glowLight) glowLight.intensity = baseIntensity * pulse;
        if (emissiveRenderer && emissiveRenderer.sharedMaterial && emissiveRenderer.sharedMaterial.HasProperty("_EmissionColor"))
            emissiveRenderer.sharedMaterial.SetColor("_EmissionColor", baseEmission * pulse);
    }

    void OnDestroy()
    {
        foreach (var asset in owned)
            if (asset) Destroy(asset);
        owned.Clear();
    }
}
