#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        private readonly Dictionary<Color, Material> paints = new Dictionary<Color, Material>();
        private readonly Color timber = new Color(.31f,.19f,.12f);
        private readonly Color pine = new Color(.13f,.29f,.24f);
        private readonly Color stone = new Color(.36f,.46f,.49f);
        private readonly Color gold = new Color(.95f,.56f,.15f);
        private readonly Color ink = new Color(.12f,.14f,.17f);

        [MenuItem("Xingzhe/Build Jingyanggang Greybox Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new JingyanggangSceneBuilder().Assemble();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private Transform Part(Transform parent, string label, Color tint,
            float x, float y, float z, float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube)
        {
            var block = GameObject.CreatePrimitive(shape);
            block.name = label;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = new Vector3(x,y,z);
            block.transform.localScale = new Vector3(w,h,d);
            var renderer = block.GetComponent<Renderer>();
            if (!paints.TryGetValue(tint, out Material paint))
            {
                paint = new Material(renderer.sharedMaterial) { color = tint, name = label };
                paints.Add(tint, paint);
            }
            renderer.sharedMaterial = paint;
            return block.transform;
        }

        private void Assemble()
        {
            var world = new GameObject("景阳冈 · 三碗不过冈").transform;
            var driver = world.gameObject.AddComponent<JingyanggangDriver>();
            var sun = new GameObject("斜阳").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1,.86f,.69f);
            sun.intensity = 1.14f;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.87f;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowDistance=65;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.66f,.72f,.82f);
            RenderSettings.ambientEquatorColor=new Color(.54f,.49f,.46f);
            RenderSettings.ambientGroundColor=new Color(.38f,.32f,.29f);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.026f;
            RenderSettings.fogColor=new Color(.86f,.79f,.67f);
            sun.transform.rotation = Quaternion.Euler(36,-142,0);
            var view = new GameObject("Main Camera").AddComponent<Camera>();
            view.gameObject.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = RenderSettings.fogColor;
            view.fieldOfView=51;
            view.transform.SetPositionAndRotation(new Vector3(.6f,2.6f,-4), Quaternion.Euler(13,0,0));
            driver.View = view.transform;

            Part(world,"山林",new Color(.32f,.37f,.25f),0,-.12f,25,50,.2f,80);
            Part(world,"古道",new Color(.59f,.46f,.32f),0,-.05f,19,5,.1f,44);
            Part(world,"溪流",stone,-6,0,10,1,.04f,18);
            for (int i=0; i<19; i++)
            {
                foreach (int side in new[]{-1,1})
                {
                    if (side < 0 && i >= 6 && i <= 8) continue;
                    float x = side * ((i >= 13 ? 11 : 7) + i%3);
                    Part(world,"松干",timber,x,2,i*3,.55f,4,.55f);
                    Part(world,"松冠",pine,x,4,i*3,4,4+i%4,4,PrimitiveType.Sphere);
                }
            }
            Part(world,"分道山岩",stone,0,.4f,10,4,2,6,PrimitiveType.Sphere);
            Part(world,"破包袱",gold,-4,.28f,12,.7f,.56f,.6f,PrimitiveType.Sphere);
            Part(world,"酒肆",timber,-6,1.5f,21,5,3,5);
            Part(world,"飞檐",ink,-6,3.1f,21,6,.36f,6);
            Part(world,"酒旗杆",timber,-3,2.6f,19,.12f,5.2f,.12f);
            Part(world,"酒旗",new Color(.9f,.18f,.08f),-2.45f,4,19,1,2,.07f);
            Part(world,"酒案",timber,-3,.5f,21,1,1,3);
            for (int i=0; i<3; i++)
                Part(world,"酒碗",gold,-2.8f,1.07f,20.5f+i*.5f,.35f,.09f,.35f,PrimitiveType.Cylinder);
            Part(world,"县榜",gold,3,1.4f,31,1.5f,2.8f,.2f);
            Part(world,"官印",new Color(.7f,.1f,.05f),3,1,30.88f,.4f,.4f,.04f);
            Part(world,"青石",stone,-2,.35f,39,2,1.2f,2,PrimitiveType.Sphere);
            Part(world,"虎场",stone,0,-.08f,48,16,.1f,16,PrimitiveType.Cylinder);

            driver.Hero = new GameObject("武松").transform;
            var model=Asset("WuSong",driver.Hero,Vector3.zero);
            model.localRotation=Quaternion.identity;
            Dress(model);
            var gait=driver.Hero.gameObject.AddComponent<WuSongStride>();
            driver.Hand=new GameObject("拳").transform;
            driver.Hand.SetParent(driver.Hero,false);
            driver.Hand.localPosition=new Vector3(.42f,1,.3f);
            driver.Staff = Part(driver.Hero,"哨棒",timber,.42f,1,.3f,.075f,1,.075f,PrimitiveType.Cylinder);
            driver.Tiger = new GameObject("大虫").transform;
            driver.Tiger.position = new Vector3(0,0,51);
            Part(driver.Tiger,"虎身",gold,0,.78f,0,.85f,.85f,1.9f,PrimitiveType.Sphere);
            driver.Head = Part(driver.Tiger,"伏肩",gold,0,1,1,.72f,.72f,.72f);
            driver.Tail = Part(driver.Tiger,"尾",ink,0,.82f,-1.44f,.1f,.1f,1.3f);
            foreach (int side in new[]{-1,1})
            {
                Part(driver.Tiger,"耳",ink,side*.27f,1.38f,1,.18f,.2f,.16f);
                foreach (int end in new[]{-1,1})
                    Part(driver.Tiger,"足",gold,side*.29f,.36f,end*.55f,.23f,.72f,.23f);
            }
            driver.Tiger.gameObject.SetActive(false);
            BuildTown(driver);
            BuildHighway(driver);
            driver.CaseStreetModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/Street.fbx");
            driver.CaseBowlModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/Bowl0.fbx");
            gait.strike=driver.Hand;
            gait.weapon=driver.DaoModel;
            gait.guard=driver.BracerModel;
            gait.pole=driver.Staff;
        }
    }
}
#endif
