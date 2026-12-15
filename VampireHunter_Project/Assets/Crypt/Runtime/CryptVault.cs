using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VampireHunter.Crypt
{
    // One render-only shell above the playable floor. No collider or navigation modifier.
    internal sealed class CryptVault : MonoBehaviour
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> uv = new List<Vector3>();
        readonly List<int> indices = new List<int>();
        Mesh mesh;
        Material material;

        public static void Install()
        {
            var shader = Resources.Load<Shader>("CryptVault");
            if (!shader || !shader.isSupported) return;
            new GameObject("Crypt | limestone vaults").AddComponent<CryptVault>().Build(shader);
        }

        void Build(Shader shader)
        {
            // Z boundaries and wall spring lines follow the five masonry runs in Crypt_04_05.
            Bay(-.4f,12,4.2f,3.95f,5.65f,3,8);
            Quad(new Vector3(-4.2f,0,-.36f),new Vector3(4.2f,0,-.36f),
                new Vector3(4.2f,4,-.36f),new Vector3(-4.2f,4,-.36f),0,8.4f,4,.87f);
            Bay(12,27,8.2f,4.45f,7.8f,15,20,25);
            Bay(27,33,3.2f,3.95f,6f,30);
            Bay(33,55,11.2f,5.65f,10.2f,34,39,44,49,54);
            Bay(55,61.4f,3.2f,3.95f,6f,58);
            mesh = new Mesh { name = "Five joined barrel vaults" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            material = new Material(shader);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            vertices.Clear(); uv.Clear(); indices.Clear();
        }

        void Bay(float start, float end, float width, float spring, float crown, params float[] ribs)
        {
            const int count = 24;
            Vector3 Point(int j, float z, float inset = 0)
            {
                float angle = Mathf.PI * j / count;
                return new Vector3((width-inset)*Mathf.Cos(angle),
                    spring+(crown-spring-inset)*Mathf.Sin(angle),z);
            }
            float arc = 0;
            for (int j=0; j<count; j++)
            {
                var a = Point(j,start);
                var b = Point(j+1,start);
                var c = Point(j+1,end);
                var d = Point(j,end);
                float length = Vector3.Distance(a,b);
                Quad(a,b,c,d,arc,length,end-start,.76f);
                foreach (float z in ribs)
                {
                    var l = Point(j,z-.16f,.22f);
                    var r = Point(j+1,z-.16f,.22f);
                    var back = Vector3.forward*.32f;
                    Quad(l,r,r+back,l+back,arc,length,.32f,1.48f);
                    Quad(l,r,Point(j+1,z-.16f),Point(j,z-.16f),arc,length,.22f,.5f);
                    Quad(l+back,r+back,Point(j+1,z+.16f),Point(j,z+.16f),arc,length,.22f,.5f);
                }
                arc += length;
            }
            // Upper masonry over the openings leaves the existing doorway silhouettes intact.
            Cap(start,width,spring,crown);
            Cap(end,width,spring,crown);
        }

        void Cap(float z,float w,float y,float h)
        {
            if (w < 5 && z > 0 && z < 61) return;
            float bottom = z < 0 || z > 61 ? y : Mathf.Max(5.6f,y);
            if (bottom >= h) return;
            Quad(new Vector3(-w,bottom,z),new Vector3(w,bottom,z),
                 new Vector3(w,h,z),new Vector3(-w,h,z),0,2*w,h-bottom,.68f);
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float x,float width,float height,float shade)
        {
            int i=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uv.Add(new Vector3(x,0,shade)); uv.Add(new Vector3(x+width,0,shade));
            uv.Add(new Vector3(x+width,height,shade)); uv.Add(new Vector3(x,height,shade));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
