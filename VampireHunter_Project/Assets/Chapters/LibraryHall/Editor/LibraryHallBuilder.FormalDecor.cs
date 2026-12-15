using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class LibraryHallBuilder
{
    const string HunterTorchVisualPath = "Assets/Demo/Characters/Hunter/Torch/Hunter_TorchVisual.prefab";
    const string VikingPropsPath = "Assets/Viking Village/Prefabs/Props/";
    const string ChandelierPath = "Assets/Demo/CathedralTest/Source/chandelier_01.fbx";
    const string IvyPrefabPath = "Assets/Chapters/Courtyard/ThirdParty/Ivy20261111/low-poly-ivy.prefab";

    static void BuildFormalDecor(Transform hall, Transform maze, Transform environment, Transform props)
    {
        var decorRoot = Group("Formal hall decor", maze);

        // 1. Replace stiff white-cone brazier flames at the tomb gate with warm glowing coals.
        var cryptGate = FindDeep(environment, "Door_To_Crypt_I");
        if (cryptGate)
        {
            foreach (Transform item in cryptGate)
                if (item.name.StartsWith("Brazier fire", StringComparison.Ordinal))
                    item.gameObject.SetActive(false);
        }
        SpawnBrazierGlow(decorRoot, new Vector3(18.5f, .76f, 27.0f));
        SpawnBrazierGlow(decorRoot, new Vector3(25.5f, .76f, 27.0f));

        // 2. Hang three gothic iron chandeliers along the central nave.
        var ironMat = MazeMaterial("Hall_Black_Iron");
        foreach (float z in new[] { 5.2f, 15.6f, 24.8f })
        {
            var chandelier = PlaceLocalModel(ChandelierPath, decorRoot, new Vector3(21f, 5.8f, z),
                z > 10 && z < 20 ? 22f : 0f, 1.85f, ironMat, false);
            if (chandelier)
            {
                // The formal nave already has three hanging crowns. Retain only the light.
                foreach (Transform child in chandelier.transform) child.gameObject.SetActive(false);
                var lightObj = Group("Chandelier warm light", chandelier.transform);
                lightObj.localPosition = new Vector3(0f, -.25f, 0f);
                var l = lightObj.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, .64f, .32f);
                l.intensity = 10f;
                l.range = 11f;
            }
        }

        // 3. Re-enable useful existing scene props that sit safely outside the maze corridors.
        foreach (Transform fixture in props)
        {
            if (fixture.name == "Candelabra" || fixture.name == "Wall sconce")
                fixture.gameObject.SetActive(true);
        }

        var deskMat = MazeMaterial("Detail_Writing_Desk");
        var bookMat = MazeMaterial("Detail_Open_Book");
        var brassMat = MazeMaterial("Detail_Astrarium_Brass");
        var stoneMat = MazeMaterial("Hall_Pale_Stone");
        var woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Chapters/Courtyard/Materials/Wood.mat");

        // 4. Populate dead-end reading nooks and perimeter corners with desks, books, and benches.
        // Foyer west & east reading corners
        PlaceStudyDesk(decorRoot, new Vector3(2.2f, 0f, 5.4f), 90f, deskMat, bookMat);
        // Astrarium decorations are omitted: from the courtyard they read as loose
        // instruments floating above the library facade.
        PlaceBench(decorRoot, new Vector3(3.35f, 0f, 5.4f), 90f, woodMat);

        // Lower bank west & east dead-ends
        PlaceStudyDesk(decorRoot, new Vector3(2.2f, 0f, 11.4f), 90f, deskMat, bookMat);
        PlaceBench(decorRoot, new Vector3(3.35f, 0f, 11.4f), 90f, woodMat);
        PlaceStudyDesk(decorRoot, new Vector3(39.3f, 0f, 10.2f), -90f, deskMat, bookMat);

        // Upper bank west & east reading nooks
        PlaceStudyDesk(decorRoot, new Vector3(2.2f, 0f, 19.8f), 90f, deskMat, bookMat);
        PlaceStudyDesk(decorRoot, new Vector3(36.8f, 0f, 17.2f), 0f, deskMat, bookMat);

        // North archive zone (west study corner & north-east storage)
        PlaceStudyDesk(decorRoot, new Vector3(9.2f, 0f, 27.6f), 180f, deskMat, bookMat);

        // 5. The Gothic perimeter columns are omitted: their hall-local positions
        // overlap the courtyard skyline and read as free-standing columns there.

        // 6. Clutter corners with barrels, crates, sacks, skulls, and ivy so the hall feels lived-in.
        PlaceStaticProp(VikingPropsPath + "pf_barrels_01.prefab", decorRoot, new Vector3(16.6f, 0f, 2.55f), 18f, 1.05f, null,
            new Vector3(1.1f, 1.05f, .9f), "Foyer barrels W");
        PlaceStaticProp(VikingPropsPath + "pf_barrels_02.prefab", decorRoot, new Vector3(25.4f, 0f, 2.55f), -22f, 1.05f, null,
            new Vector3(1.1f, 1.05f, .9f), "Foyer barrels E");
        PlaceStaticProp("Assets/Chapters/Courtyard/ThirdParty/Props20261111/FBX/Crate.fbx", decorRoot,
            new Vector3(2.1f, 0f, 14.0f), 12f, .85f, woodMat, new Vector3(.9f, .85f, .9f), "Lower W crate");
        PlaceStaticProp("Assets/Chapters/Courtyard/ThirdParty/Props20261111/FBX/Crate.fbx", decorRoot,
            new Vector3(39.4f, 0f, 8.7f), -16f, .85f, woodMat, new Vector3(.9f, .85f, .9f), "Lower E crate");
        PlaceStaticProp(VikingPropsPath + "pf_barrels_01.prefab", decorRoot, new Vector3(2.2f, 0f, 17.2f), 40f, 1.0f, null,
            new Vector3(1.0f, 1.0f, .9f), "Upper W barrels");
        PlaceStaticProp(VikingPropsPath + "pf_barrels_02.prefab", decorRoot, new Vector3(39.2f, 0f, 27.4f), -35f, 1.05f, null,
            new Vector3(1.1f, 1.05f, .9f), "Archive NE barrels");
        PlaceStaticProp("Assets/Chapters/Courtyard/ThirdParty/Props20261111/FBX/Bag_Open.fbx", decorRoot,
            new Vector3(38.1f, 0f, 27.9f), 25f, .55f, woodMat, new Vector3(.7f, .55f, .7f), "Archive NE sack");

        // Skulls near tomb gate & archive drive
        PlaceLocalModel(VikingPropsPath + "pf_skull_01.prefab", decorRoot, new Vector3(16.9f, 0f, 27.9f), 24f, .24f);
        PlaceLocalModel(VikingPropsPath + "pf_skull_02.prefab", decorRoot, new Vector3(27.1f, 0f, 27.9f), -32f, .24f);

        // Ivy climbing outer wall corners
        foreach (var ivyPos in new[] {
            new Vector3(1.4f, 1.4f, 7.6f), new Vector3(40.6f, 1.6f, 15.6f),
            new Vector3(1.4f, 1.5f, 23.1f), new Vector3(40.6f, 1.4f, 28.0f) })
        {
            PlaceLocalModel(IvyPrefabPath, decorRoot, ivyPos, ivyPos.x < 20 ? 90f : -90f, 2.4f, null, false);
        }
    }

    static void SpawnStandingTorch(Transform parent, Vector3 pos)
    {
        var iron = new MB();
        var wax = new MB();
        var ember = new MB();
        // Gothic wrought-iron standing candelabra with three wax candles
        iron.Cylinder(pos + Vector3.up * .07f, .24f, .19f, .14f, 10, 1f, true, false);
        iron.Cylinder(pos + Vector3.up * .95f, .075f, .055f, 1.72f, 10, 1f, true, false);
        iron.Cylinder(pos + Vector3.up * 1.84f, .18f, .22f, .08f, 10, 1f, true, false);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2f / 3f;
            var offset = new Vector3(Mathf.Cos(a) * .095f, 0f, Mathf.Sin(a) * .095f);
            float h = .24f + (i % 2) * .06f;
            wax.Cylinder(pos + Vector3.up * (1.88f + h * .5f) + offset, .032f, .028f, h, 8, 1f, true, false);
            ember.Box(pos + Vector3.up * (1.88f + h + .025f) + offset, new Vector3(.024f, .04f, .024f),
                Quaternion.identity, 1f);
        }
        MazeMesh("Gothic candelabra stand", parent, iron, MazeMaterial("Hall_Black_Iron"));
        MazeMesh("Gothic candelabra wax", parent, wax, MazeMaterial("Hall_Candle_Wax"));
        MazeMesh("Gothic candelabra wick", parent, ember, MazeMaterial("Hall_Brazier_Coals"));
    }

    static Material EnsureBrazierFlameMaterial()
    {
        const string texPath = MazeMeshFolder + "BrazierFlameTex.png";
        const string matPath = MazeMeshFolder + "BrazierFlameMat.mat";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (!tex)
        {
            const int size = 64;
            var img = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - (size - 1) * .5f) / (size * .5f);
                    float ny = (y - (size - 1) * .38f) / (size * .55f);
                    float d = Mathf.Sqrt(nx * nx * 1.4f + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * a;
                    img.SetPixel(x, y, new Color(1f, .72f, .24f, a));
                }
            }
            img.Apply();
            File.WriteAllBytes(texPath, img.EncodeToPNG());
            Object.DestroyImmediate(img);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        if (tex) mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 2f);   // Additive
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.SetColor("_BaseColor", new Color(2.2f, 1.15f, .35f, 1f));
        mat.renderQueue = 3000;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SpawnBrazierGlow(Transform parent, Vector3 pos)
    {
        var coals = new MB();
        coals.Cylinder(pos + Vector3.up * .02f, .28f, .18f, .10f, 12, 1f, true, false);
        MazeMesh("Brazier glowing coals", parent, coals, MazeMaterial("Hall_Brazier_Coals"));

        var flameObj = Group("Brazier real flame", parent);
        flameObj.localPosition = pos + Vector3.up * .08f;
        var ps = flameObj.gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .75f);
        main.startSize = new ParticleSystem.MinMaxCurve(.24f, .42f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .78f, .28f, .9f), new Color(1f, .38f, .08f, .75f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = ps.emission;
        emission.rateOverTime = 26f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = .18f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, .15f));
        var pr = flameObj.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = EnsureBrazierFlameMaterial();
        pr.renderMode = ParticleSystemRenderMode.Billboard;

        var lightObj = Group("Brazier warm glow", parent);
        lightObj.localPosition = pos + Vector3.up * .45f;
        var l2 = lightObj.gameObject.AddComponent<Light>();
        l2.type = LightType.Point;
        l2.color = new Color(1f, .52f, .18f);
        l2.intensity = 7.5f;
        l2.range = 6.0f;
    }

    static GameObject PlaceLocalModel(string path, Transform parent, Vector3 localPos, float localYaw,
        float targetHeight, Material material = null, bool ground = true)
    {
        // Centre the asset in a neutral frame before attaching it to the rotated hall.
        var go = PlaceModel(path, null, Vector3.zero, 0f, targetHeight, material, ground);
        if (go)
        {
            if (path == IvyPrefabPath)
            {
                // The source is a sample collection of several vines and all LODs.
                var collection = go.transform.GetChild(0);
                collection.localPosition = Vector3.zero;
                collection.localScale = Vector3.one;
                foreach (Transform piece in collection)
                {
                    bool visible = piece.name == "ivy 1 lod 0";
                    piece.gameObject.SetActive(visible);
                    if (!visible) continue;
                    Bounds bounds = piece.GetComponent<MeshFilter>().sharedMesh.bounds;
                    piece.localRotation = Quaternion.identity;
                    piece.localScale = Vector3.one * (targetHeight / bounds.size.y);
                    piece.localPosition = -Vector3.Scale(bounds.center, piece.localScale);
                }
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
        }
        return go;
    }

    static void PlaceStudyDesk(Transform parent, Vector3 pos, float yaw, Material deskMat, Material bookMat)
    {
        PlaceStaticProp(DetailRoot + "desk/MedievalWritingDesk.fbx", parent, pos, yaw, 1.05f, deskMat,
            new Vector3(1.9f, 1.05f, 1.1f), "Study desk");
        PlaceLocalModel(DetailRoot + "book/OpenBook.obj", parent, pos + Vector3.up * 1.05f, yaw + 12f, .38f, bookMat);
    }

    static void PlaceAstrariumWithPlinth(Transform parent, Vector3 pos, float yaw, Material stoneMat, Material brassMat)
    {
        var plinth = new MB();
        plinth.Box(pos + Vector3.up * .48f, new Vector3(1.35f, .96f, 1.35f), Quaternion.identity, 1.4f);
        plinth.Box(pos + Vector3.up * 1.02f, new Vector3(1.52f, .14f, 1.52f), Quaternion.identity, 1.4f);
        MazeMesh("Decor astrarium plinth", parent, plinth, stoneMat);
        Solid(parent, "Decor astrarium body", pos + Vector3.up * .95f, new Vector3(1.55f, 1.9f, 1.55f));
        PlaceLocalModel(DetailRoot + "astrarium/NoctuaAstrarium.fbx", parent, pos + Vector3.up * 1.09f, yaw, 2.2f, brassMat);
    }

    static void PlaceBench(Transform parent, Vector3 pos, float yaw, Material woodMat)
    {
        PlaceStaticProp("Assets/Chapters/Courtyard/ThirdParty/Props20261111/FBX/Bench_1.fbx", parent, pos, yaw,
            .52f, woodMat, new Vector3(1.35f, .55f, .55f), "Study bench");
    }

    static void PlaceStaticProp(string assetPath, Transform parent, Vector3 pos, float yaw, float targetHeight,
        Material matOverride, Vector3 colliderSize, string colliderName)
    {
        var go = PlaceLocalModel(assetPath, parent, pos, yaw, targetHeight, matOverride);
        if (!go) return;
        var solid = Group(colliderName + " collision", parent);
        solid.localPosition = pos + Vector3.up * (colliderSize.y * .5f);
        solid.localRotation = Quaternion.Euler(0, yaw, 0);
        solid.gameObject.AddComponent<BoxCollider>().size = colliderSize;
    }
}
