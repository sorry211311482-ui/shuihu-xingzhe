#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Xingzhe.Arena;
namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        [MenuItem("Xingzhe/Preview Highway Ambush")]
        public static void PreviewHighway() => OpenHighwayPreview(shiHengDuel: false);

        [MenuItem("Xingzhe/Preview Shi Heng Posture Duel")]
        public static void PreviewShiHengDuel() => OpenHighwayPreview(shiHengDuel: true);

        static void OpenHighwayPreview(bool shiHengDuel)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            PopulateHighwayPreview(shiHengDuel);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void PopulateHighwayPreview(bool shiHengDuel)
        {
            var b=new JingyanggangSceneBuilder();
            b.Assemble();
            var d=b.townDriver;
            d.TownPreview=true;
            d.gameObject.AddComponent<HighwayPreview>().ShiHengDuel=shiHengDuel;
        }
        void BuildHighway(JingyanggangDriver driver)
        {
            var root=new GameObject("官道 · 过路钱").transform;
            root.position=new Vector3(260,0,0);
            var route=root.gameObject.AddComponent<HighwayView>();
            driver.Route=route;
            Transform Spawn(string id,float x,float z,float yaw=0,float y=0)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Guandao/"+id+".fbx");
                var t=((GameObject)PrefabUtility.InstantiatePrefab(asset,root)).transform;
                t.localPosition=new Vector3(x,y,z); t.localRotation=Quaternion.Euler(0,yaw,0);
                return t;
            }
            var land=RoadScenery(root);
            route.Sign=land.Find("Toll");
            route.KnockbackJars=land.Cast<Transform>().Where(piece=>piece.name=="Jar").ToArray();
            // Continue the tree line beyond the last playable post.
            var beyond=Spawn("Forest",0,100);
            var trail=System.Array.Find(beyond.GetComponentsInChildren<Renderer>(),r=>r.name.StartsWith("Trail"));
            if(trail && root.InverseTransformPoint(trail.bounds.center).z<100)beyond.localRotation=Quaternion.Euler(0,180,0);
            route.Rope=Spawn("Toll",3.65f,72,0,1.57f);
            var marker=Spawn("Toll",-2.5f,78,0,1.57f);
            Ink(marker,"東\n京",new Vector3(0,0,-.066f),0,.38f,ink);
            Ink(route.Rope,"放\n行",new Vector3(0,0,-.066f),0,.38f,ink);
            route.Breakables=new[]{Spawn("Crate",3.2f,11,18),Spawn("Jar",3.1f,35),Spawn("Jar",-3.5f,51),Spawn("Crate",3,69)};
            route.Gates=new[]{Spawn("Fence",0,28),Spawn("Fence",0,66)};
            route.Drops=new[]{Spawn("Sabre",0,26,0,.55f),Spawn("Cudgel",0,65,0,.55f)};
            route.Men=new Transform[3];route.Weapons=new Transform[3];
            for(int i=0;i<3;i++){
                var man=RoadFighter(root,(i+2)%3);
                man.gameObject.AddComponent<WuSongStride>();
                route.Men[i]=man;
                route.Weapons[i]=Spawn(i==2?"Cudgel":"Sabre",0,0);
            }
            route.Sabre=Spawn("Sabre",0,0);
            root.gameObject.SetActive(false);
        }
    }
}
#endif
