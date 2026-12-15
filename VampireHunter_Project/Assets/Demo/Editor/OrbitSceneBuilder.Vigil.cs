using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Authoring only. The scene uses two distant mesh groups, with no runtime scatter,
// additional light sources, navigation obstacles, physics bodies or per-frame scripts.
public static partial class OrbitSceneBuilder
{
    const string WinterForest = "Eastern fir ridges";
    const string LitWindows = "Castle candle windows";

    public static void BakeVigil()
    {
        var root = new GameObject("Temporary vista bake");
        try
        {
            MakeVigil(root.transform);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(root); }
    }

    static void MakeVigil(Transform parent)
    {
        var treeLine = new MeshData();
        var seed = new System.Random(15539);
        var landscape = AssetDatabase.LoadAssetAtPath<Material>(Vista+"Valley surface.mat");
        var surface = AssetDatabase.LoadAssetAtPath<Mesh>(Vista+"Continuous terrain and layered ridges.asset");
        // Sample the actual tessellated surface, including the hand-adjusted ridge dip.
        var sampler = new GameObject("Surface sampler").AddComponent<MeshCollider>();
        try
        {
            sampler.sharedMesh = surface;
            Physics.SyncTransforms();
            for(int i = 0; i < 4300; ++i)
            {
                float x = Range(seed, 137, 413), z = Range(seed, -209, 144);
                // Keep trees away from the playable road, the gate and the tower foundations.
                if(x < 215 && Mathf.Abs(z-Ridge(x).y) < 24) continue;
                if(Mathf.Abs(x-224) < 34 && Mathf.Abs(z+36) < 48) continue;
                float grouping = Mathf.PerlinNoise(.026f*x+.58f,.031f*z+22) + Range(seed,-.15f,.15f);
                if(grouping < .46f) continue;
                if(!sampler.Raycast(new Ray(new Vector3(x,125,z),Vector3.down),out var floor,180)) continue;
                float size = Range(seed,5f,14.2f) * Mathf.Lerp(.72f,1.1f,grouping);
                if (x < 190 && Mathf.Abs(z+36)<50) size *= .68f;
                Fir(treeLine, floor.point - Vector3.up * .47f, size, seed);
            }
        }
        finally { Object.DestroyImmediate(sampler.gameObject); }
        PutMesh(parent,WinterForest,treeLine,landscape);
        var windows = new MeshData();
        var rng = new System.Random(47);
        void Pane(float x,float y,float z,float nx,float nz,float width,float height)
        {
            Vector3 normal = new Vector3(nx,0,nz).normalized;
            Vector3 center = CastleOrigin + CastleRotation * (new Vector3(x,y,z) * CastleScale + normal*.06f);
            Vector3 r = CastleRotation * Vector3.Cross(Vector3.up,normal) * (width*CastleScale*.5f);
            Vector3 v = Vector3.up * (height*CastleScale*.5f);
            Color variation = new Color(Range(rng,.1f,1f),Range(rng,0,1),0);
            int a = windows.Add(center-r-v,variation,Vector2.zero);
            windows.Add(center+r-v,variation,Vector2.right);
            windows.Add(center+r+v,variation,Vector2.one);
            windows.Add(center-r+v,variation,Vector2.up);
            windows.Quad(a,a+1,a+2,a+3);
        }
        // Surveyed recess centers, normals and inset dimensions in the imported castle's local frame.
        // Only selected rooms are occupied. The leaded panes stay inside their existing reveals.
        Pane(-4.298f,33.201f,7.892f,0.290f,-0.957f,1.139f,4.639f);
        Pane(-11.895f,33.201f,11.953f,-0.957f,-0.290f,1.138f,4.639f);
        Pane(0.522f,21.366f,8.574f,0.773f,-0.634f,1.585f,9.824f);
        Pane(-11.954f,21.366f,8.574f,-0.773f,-0.634f,1.585f,9.824f);
        Pane(-9.284f,36.716f,80.113f,-0.471f,-0.882f,1.261f,5.138f);
        Pane(-12.625f,23.607f,80.363f,-0.773f,-0.634f,1.755f,10.881f);
        Pane(33.877f,33.459f,7.869f,-0.431f,-0.902f,1.138f,5.113f);
        Pane(37.373f,33.201f,7.336f,0.143f,-0.990f,1.138f,4.639f);
        Pane(28.771f,21.366f,11.005f,-0.943f,-0.333f,1.585f,9.824f);
        Pane(40.501f,21.366f,6.756f,0.511f,-0.860f,1.585f,9.824f);
        Pane(41.947f,37.001f,82.238f,0.819f,-0.574f,1.261f,5.664f);
        Pane(37.591f,23.607f,77.231f,0.174f,-0.985f,1.755f,10.881f);
        Pane(8.620f,27.395f,10.120f,0.000f,-1.000f,3.395f,4.662f);
        Pane(11.992f,16.630f,11.000f,-0.000f,-1.000f,2.572f,6.587f);
        Pane(22.319f,27.395f,10.120f,0.000f,-1.000f,3.395f,4.662f);
        Pane(24.983f,16.630f,11.000f,-0.000f,-1.000f,2.817f,6.587f);
        Pane(37.667f,74.264f,29.716f,0.807f,-0.587f,0.699f,4.953f);
        Pane(29.239f,74.264f,26.994f,-0.308f,-0.949f,0.699f,4.953f);
        Pane(29.955f,74.264f,26.761f,-0.308f,-0.949f,0.699f,4.953f);
        Pane(33.595f,74.264f,26.761f,0.308f,-0.949f,0.699f,4.953f);
        Pane(34.311f,74.264f,26.994f,0.308f,-0.949f,0.699f,4.953f);
        Pane(37.224f,74.264f,29.106f,0.807f,-0.587f,0.699f,4.953f);
        Pane(26.524f,85.068f,29.286f,-0.809f,-0.588f,0.631f,6.406f);
        Pane(37.026f,85.068f,29.286f,0.809f,-0.588f,0.631f,6.406f);
        Pane(29.223f,122.915f,27.767f,-0.309f,-0.951f,1.146f,5.517f);
        Pane(30.448f,122.915f,27.369f,-0.309f,-0.951f,1.146f,5.517f);
        Pane(25.498f,122.915f,34.181f,-1.000f,0.000f,1.146f,5.517f);
        Pane(25.498f,122.915f,32.894f,-1.000f,0.000f,1.146f,5.517f);
        Pane(5.012f,90.181f,48.127f,-0.026f,-1.000f,2.758f,5.999f);
        Pane(23.596f,90.181f,47.633f,-0.026f,-1.000f,2.758f,5.999f);
        Pane(-4.280f,90.181f,48.374f,-0.026f,-1.000f,2.758f,5.999f);
        Pane(14.304f,90.181f,47.880f,-0.026f,-1.000f,2.758f,5.999f);
        Pane(-15.312f,90.181f,51.861f,-0.965f,0.264f,3.161f,5.999f);
        Pane(16.709f,90.181f,70.740f,0.080f,0.997f,2.347f,5.999f);
        Pane(24.597f,90.181f,70.106f,0.080f,0.997f,2.347f,5.999f);
        Pane(29.697f,90.181f,66.421f,1.000f,-0.000f,2.820f,5.999f);
        Pane(29.697f,90.181f,53.748f,1.000f,-0.000f,2.820f,5.999f);
        var glass = MaterialAt(LitWindows, "Unshriven/Castle candle windows");
        var panes = PutMesh(parent,LitWindows,windows,glass);
        panes.GetComponent<MeshRenderer>().receiveShadows = false;
        Debug.Log($"VISTA BAKE panes={windows.vertices.Count/4}, distant triangles={treeLine.indices.Count/3}");
    }

    static void Fir(MeshData data,Vector3 floor,float height,System.Random rng)
    {
        const int sides=6;
        float heading = Range(rng,0,6.2832f);
        float width = height*Range(rng,.12f,.215f);
        var tint = Color.Lerp(new Color(.006f,.015f,.019f),new Color(.017f,.036f,.035f),Range(rng,0,1));
        for (int j=0;j<4;j++)
        {
            float y = j*.19f;
            float radius = width * (1f - j*.205f);
            int top=data.Add(floor+Vector3.up*height*(y+.43f),tint*1.26f);
            int start=top+1;
            for(int k=0;k<sides;k++)
            {
                float a=heading+k*(2f*Mathf.PI/sides);
                float r=radius*Range(rng,.75f,1.17f);
                data.Add(floor+new Vector3(Mathf.Cos(a)*r,height*(y+Range(rng,-.051f,.03f)),Mathf.Sin(a)*r),
                    tint*Range(rng,.55f,.93f));
            }
            for(int k=0;k<sides;k++) data.Tri(top,start+(k+1)%sides,start+k);
            heading+=.53f;
        }
    }
}
