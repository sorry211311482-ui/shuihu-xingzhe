#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Xingzhe.Arena;

namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        readonly Color brick = new Color(.52f,.47f,.4f);
        readonly Color vermilion = new Color(.66f,.14f,.07f);
        readonly Color lime = new Color(.85f,.75f,.56f);
        Transform town;

        [MenuItem("Xingzhe/Inspect Yanggu FBX Layout")]
        public static void InspectTown()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/Yanggu.fbx");
            if(model==null || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(model);
            var sun=new GameObject("午后").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.Euler(52,35,0);
            var camera=new GameObject("全景").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,62,-38);
            camera.transform.LookAt(new Vector3(0,0,-8));
            EditorSceneManager.MarkSceneDirty(scene);
        }

        [MenuItem("Xingzhe/Preview Yanggu Town")]
        public static void PreviewTown()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var builder=new JingyanggangSceneBuilder();
            builder.Assemble();
            builder.townDriver.TownPreview=true;
            builder.townDriver.Hero.position=new Vector3(100,0,0);
            builder.townDriver.View.position=new Vector3(100.6f,2.6f,-4);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        JingyanggangDriver townDriver;
        Transform Block(string label,Color color,float x,float y,float z,float w,float h,float depth)
            => Part(town,label,color,x,y,z,w,h,depth);

        void House(float x,float z,float depth,Color wall)
        {
            float side=x>0 ? 1 : -1;
            Block("夯土墙",wall,x,1.55f,z,4,3.1f,depth);
            Block("石脚",stone,x,.24f,z,4.2f,.48f,depth);
            for(int i=0;i<2;i++)
            {
                float sign=i==0 ? -1 : 1;
                Block("瓦坡",ink,x+sign*1.25f,3.58f,z,2.85f,.25f,depth+.7f)
                    .localRotation=Quaternion.Euler(0,0,-sign*21);
                Block("门柱",timber,x-side*2.14f,1.5f,z+sign*1.28f,.28f,3,.28f);
            }
            Block("脊瓦",stone,x,4.12f,z,.3f,.26f,depth+.92f);
            Block("木门",timber,x-side*2.04f,1.25f,z,.14f,2.5f,2.4f);
            for(int i=-3;i<=3;i++)
                Block("窗棂",gold,x-side*2.14f,1.85f,z+i*.28f,.08f,.84f,.06f);
        }

        void Person(string name,float x,float z,Color coat,float height=1.7f)
        {
            Part(town,name,coat,x,height*.4f,z,.61f,height*.4f,.52f,PrimitiveType.Capsule);
            Part(town,"头",lime,x,height*.89f,z,.4f,.42f,.4f,PrimitiveType.Sphere);
            Block("巾",ink,x,height,z,.42f,.13f,.45f);
        }

        Transform Asset(string id,Transform parent,Vector3 local)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/"+id+".fbx");
            if(source==null) return null;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(source,parent);
            instance.transform.localPosition=local;
            return instance.transform;
        }

        void BuildTown(JingyanggangDriver driver)
        {
            townDriver=driver;
            town=new GameObject("阳谷县 · 南街至武家").transform;
            town.position=new Vector3(100,0,0);
            Block("县城",brick,0,-.14f,38,48,.24f,104);
            Block("青石路",stone,0,-.06f,38,5,.12f,92);
            Block("校场黄土",new Color(.64f,.46f,.29f),0,0,32,18,.035f,18);
            for(int i=0;i<2;i++)
            {
                int s=i==0?-1:1;
                Block("衙柱",vermilion,s*3,2,4,.48f,4,.48f);
                Block("县墙",lime,s*8,1.5f,4,9.6f,3,.5f);
                Block("檐瓦",ink,s*8,3,4,10,.3f,1);
                Block("布告",gold,s*4.8f,1.8f,3.65f,1.4f,1.8f,.1f);
                House(s*7,11,9,lime);
                House(s*7,19,6,brick);
                for(int n=0;n<6;n++)
                {
                    Block("校场桩",timber,s*9,1,22+n*4,.32f,2,.32f);
                    Block("旗",n%2==0?vermilion:gold,s*9,2.55f,22+n*4,.14f,1.5f,.94f);
                    float z=46+n*6;
                    House(s*6,z,5.8f,n%2==0 ? lime : brick);
                    if(n==5) continue;
                    Block("布棚",n%2==0?vermilion:pine,s*3.4f,2.45f,z,2,.12f,3.5f)
                        .localRotation=Quaternion.Euler(0,0,s*12);
                    Block("摊",timber,s*3.3f,.4f,z,1.25f,.8f,3);
                    for(int k=-2;k<=2;k++)
                        Part(town,"炊饼",gold,s*3.1f,.91f,z+k*.5f,.36f,.08f,.36f,PrimitiveType.Cylinder);
                    Person("街坊",s*2.94f,z+2,n%2==0 ? pine : ink);
                }
            }
            Block("衙门横梁",vermilion,0,4,4,7.8f,.56f,1);
            Block("衙门瓦顶",ink,0,4.54f,4,9,.56f,3);
            Block("匾",gold,0,4,3.45f,2.8f,.75f,.16f);
            Block("公案",timber,-2.35f,.54f,12,2.4f,1.08f,1.2f);
            Person("知县",-2.4f,13.1f,vermilion);
            Person("猎户",2.5f,10,pine);
            driver.Silver=Asset("Silver",town,new Vector3(-1.65f,1.09f,11.8f))
                ?? Block("赏银",stone,-1.65f,1.2f,11.8f,.5f,.22f,.4f);
            driver.DaoModel=Asset("ShortDao",driver.Hero,new Vector3(.42f,1,.34f));
            driver.BracerModel=Asset("Bracer",driver.Hero,new Vector3(.42f,1,.12f));
            if(driver.DaoModel!=null) driver.DaoModel.gameObject.SetActive(false);
            if(driver.BracerModel!=null) driver.BracerModel.gameObject.SetActive(false);
            for(int i=0;i<5;i++)
                Block("兵架",timber,2.5f+i*.32f,1.15f,20,.1f,2.3f,.1f);
            Block("架横",ink,3.15f,1.4f,20,2,.16f,.24f);
            Person("差役",2.8f,18,ink);
            driver.Brother=new GameObject("武大").transform;
            driver.Brother.SetParent(town,false);
            driver.Brother.localPosition=new Vector3(1.55f,0,58);
            Part(driver.Brother,"布衣",pine,0,.54f,0,.62f,.54f,.5f,PrimitiveType.Capsule);
            Part(driver.Brother,"头巾",timber,0,1.23f,0,.42f,.44f,.4f,PrimitiveType.Sphere);
            driver.Yoke=new GameObject("炊饼担").transform;
            driver.Yoke.SetParent(driver.Brother,false);
            driver.Yoke.localPosition=new Vector3(0,1,-.28f);
            if (Asset("Carry",driver.Yoke,new Vector3(0,-1.235f,0))==null)
            {
            Part(driver.Yoke,"扁担",timber,0,0,0,2.15f,.08f,.1f);
            foreach(int side in new[]{-1,1})
            {
                Part(driver.Yoke,"绳",ink,side*.94f,-.26f,0,.045f,.55f,.045f);
                Part(driver.Yoke,"筐",gold,side*.94f,-.64f,0,.56f,.17f,.56f,PrimitiveType.Cylinder);
            }
            }
            Block("茶桌",timber,-2.8f,.47f,68,1.4f,.94f,1);
            Part(town,"茶盏",lime,-2.45f,1,68,.24f,.08f,.24f,PrimitiveType.Cylinder);
            Block("鞋匠针线筐",pine,2.55f,.96f,64,.55f,.36f,.6f);
            Block("狮子楼上层",vermilion,-6,5,46,4,2.4f,6);
            Block("挑檐",ink,-6,6.32f,46,5.8f,.34f,7);
            Block("武家",lime,0,2,76,9,4,4);
            Block("木扉",timber,0,1.36f,73.95f,2,2.72f,.25f);
            Block("檐",ink,0,4.05f,76,10,.44f,5.5f);
            Block("竹帘",gold,1.8f,3.3f,73.85f,1.8f,1.25f,.1f);
            Block("旧钉",ink,-1.08f,1.68f,73.8f,.11f,.11f,.15f);
            Block("新钉",ink,-1.08f,1.29f,73.8f,.11f,.11f,.15f);
            BuildHouse(driver);
            Part(town,"门灯",vermilion,-1.5f,2.45f,73.5f,.55f,.76f,.55f,PrimitiveType.Sphere);
        }

        void BuildHouse(JingyanggangDriver driver)
        {
            Block("堂屋地面",timber,30,0,4,7,.08f,9);
            Block("灶墙",lime,30,1.8f,8,7,3.6f,.2f);
            foreach(int side in new[]{-1,1})
                Block("堂屋侧墙",brick,30+side*3.5f,1.8f,4,.2f,3.6f,8);
            Block("后灶",ink,30,.5f,7,4,1,1.2f);
            Block("方桌",timber,28.3f,.4f,3,1.6f,.8f,1.6f);
            for(int i=0;i<3;i++)
            {
                Block("矮凳",brick,27.55f+i*.75f,.23f,1.76f,.56f,.46f,.48f);
                for(int j=0;j<2;j++)
                    Block("筷",i==2?gold:ink,27.87f+i*.44f+j*.05f,.82f,2.5f,.022f,.025f,.29f);
            }
            Person("潘金莲",32.35f,6,lime);
            Person("武大郎",28.35f,4.65f,pine,1.38f);
            driver.Bowls=new Transform[3];
            for(int i=0;i<3;i++)
                driver.Bowls[i]=Asset("Bowl"+i,town,new Vector3(29.55f+i*.45f,1,6.65f))
                    ?? Part(town,"碗",lime,29.55f+i*.45f,1,6.65f,.28f,.08f,.28f,PrimitiveType.Cylinder);
        }
    }
}
#endif
