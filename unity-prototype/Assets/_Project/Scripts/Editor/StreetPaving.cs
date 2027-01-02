#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        void ShadeFeet(Xingzhe.Arena.WuSongStride gait)
        {
            var fade=new Texture2D(64,64,TextureFormat.RGBA32,true);
            fade.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<64;y++) for(int x=0;x<64;x++){
                float radius=new Vector2(x-31.5f,y-31.5f).sqrMagnitude/1024;
                fade.SetPixel(x,y,new Color(.065f,.041f,.026f,.68f*Mathf.Pow(Mathf.Clamp01(1-radius),3)));
            }
            fade.Apply();
            var shade=Xingzhe.Arena.YangguUrpMaterialLibrary.CreateFootContactShadowMaterial(fade);
            Transform Shadow(string name){
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.name=name;
                var r=quad.GetComponent<Renderer>();r.sharedMaterial=shade;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
                quad.transform.SetParent(gait.transform,false);
                quad.transform.localRotation=Quaternion.Euler(90,0,0);
                return quad.transform;
            }
            gait.leftContact=Shadow("LeftContact");
            gait.rightContact=Shadow("RightContact");
        }

        // World metres. Single mesh, shared normal map, no extra collision.
        void PaveStreet(Transform street)
        {
            const string path="Assets/_Project/Models/Yanggu/";
            var imp=(TextureImporter)AssetImporter.GetAtPath(path+"GneissNormal.png");
            if(imp.textureType!=TextureImporterType.NormalMap){
                imp.textureType=TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
            var ground=street.Find("Ground");
            var source=ground.GetComponent<MeshRenderer>().sharedMaterial;
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(path+"GneissNormal.png");
            var materials=new List<Material>();
            foreach(var tint in new[]{new Color(.96f,.97f,.99f),new Color(.88f,.91f,.95f),
                new Color(.99f,.96f,.91f),new Color(.83f,.84f,.83f),new Color(.75f,.77f,.77f),Color.white}){
                var mat=new Material(source);
                string texture=materials.Count==5?"Silt":"Gneiss";
                mat.name=texture+materials.Count;
                mat.color=tint;
                mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(path+texture+".png");
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap",normal);
                mat.SetFloat("_BumpScale",.74f);
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.13f);
                if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.13f);
                materials.Add(mat);
            }
            var rng=new System.Random(108);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            var vertices=new List<Vector3>();var uv=new List<Vector2>();
            var faces=new List<int>[6];
            for(int i=0;i<6;i++)faces[i]=new List<int>();
            void Face(int slot,Vector2 shift,params Vector3[] points){
                int k=vertices.Count;
                foreach(var p in points){
                    vertices.Add(p);
                    uv.Add(new Vector2(p.x,p.z)*.56f+shift);
                }
                for(int i=1;i<points.Length-1;i++)faces[slot].AddRange(new[]{k,k+i,k+i+1});
            }
            void Stone(float x,float z,float width,float length,int slot){
                float level=R(-.002f,.003f), cut=R(.012f,.046f), bevel=R(.006f,.011f);
                float a=x+.004f,b=x+width-.004f,c=z+.004f,d=z+length-.004f;
                var offset=new Vector2(R(0,1),R(0,1));
                Vector3 P(float u,float v)=>new Vector3(u+R(-.003f,.003f),level,v+R(-.003f,.003f));
                var edges=new[]{P(a,c+cut),P(a,d-cut),P(a+cut,d),P(b-cut,d),P(b,d-cut),P(b,c+cut),P(b-cut,c),P(a+cut,c)};
                var top=new Vector3[8];
                for(int i=0;i<8;i++)top[i]=edges[i]+new Vector3(i<3||i==7?bevel:-bevel,0,i<1||i>=5?bevel:-bevel);
                Face(slot,offset,top);
                for(int i=0;i<8;i++){
                    int j=(i+1)%8;
                    Face(slot,offset,edges[i]-Vector3.up*.014f,edges[j]-Vector3.up*.014f,top[j],top[i]);
                }
            }
            Face(5,Vector2.zero,new Vector3(-6,-.012f,36),new Vector3(-6,-.012f,84),new Vector3(6,-.012f,84),new Vector3(6,-.012f,36));
            for(float z=38;z<82;){
                float row=R(.31f,.49f);
                for(float x=-2.03f;x<2.02f;){
                    float w=R(.54f,.95f);
                    if(2.03f-x-w<.36f)w=2.03f-x;
                    Stone(x,z,w,row,rng.Next(4)); x+=w;
                }
                z+=row;
            }
            foreach(int side in new[]{-1,1}){
                for(float z=38;z<82;){
                    float length=R(.55f,1.05f);
                    Stone(side==1?2.04f:-2.28f,z,.24f,length,4);z+=length;
                }
                for(int i=0;i<540;i++){
                    float x=side*R(2.31f,3.5f),z=R(38,82),r=R(.009f,.042f);
                    Face(rng.Next(5),Vector2.zero,new Vector3(x-r,-.011f,z),new Vector3(x,.001f,z+r),new Vector3(x+r,-.011f,z));
                }
            }
            var mesh=new Mesh{name="紫石街 · 旧石错缝"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=6;
            for(int i=0;i<6;i++)mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var paving=new GameObject(mesh.name);
            paving.transform.SetParent(town,false);
            paving.AddComponent<MeshFilter>().sharedMesh=mesh;
            paving.AddComponent<MeshRenderer>().sharedMaterials=materials.ToArray();
            ground.localPosition+=Vector3.down*.03f;
            Debug.Log($"PAVING {mesh.vertexCount} verts {mesh.triangles.Length/3} triangles {source.shader.name}");
        }
    }
}
#endif
