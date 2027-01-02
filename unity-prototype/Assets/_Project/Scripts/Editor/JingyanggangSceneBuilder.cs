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

            AssembleJingyanggangUrpRidge(world, driver, sun, view);

            driver.Hero = new GameObject("武松").transform;
            var model=Asset("WuSong",driver.Hero,Vector3.zero);
            model.localRotation=Quaternion.identity;
            Dress(model);
            var gait=driver.Hero.gameObject.AddComponent<WuSongStride>();
            driver.Hand=new GameObject("拳").transform;
            driver.Hand.SetParent(driver.Hero,false);
            driver.Hand.localPosition=new Vector3(.42f,1,.3f);
            driver.Staff = Part(driver.Hero,"哨棒",timber,.42f,1,.3f,.075f,1,.075f,PrimitiveType.Cylinder);
            var staffCol = driver.Staff.GetComponent<Collider>();
            if (staffCol != null) Object.DestroyImmediate(staffCol);
            BuildSculptedTiger(world, driver);
            BuildTown(driver);
            BuildHighway(driver);
            FinalizeUrpSceneMaterials(world, driver);
            gait.strike=driver.Hand;
            gait.weapon=driver.DaoModel;
            gait.guard=driver.BracerModel;
            gait.pole=driver.Staff;
        }
    }
}
#endif
