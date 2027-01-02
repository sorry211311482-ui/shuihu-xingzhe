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

        [MenuItem("Xingzhe/Preview Zishi Street")]
        public static void PreviewStreet() => PreviewTownScene(true);

        [MenuItem("Xingzhe/Preview Yanggu Town")]
        public static void PreviewTown() => PreviewTownScene(false);

        static void PreviewTownScene(bool street)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var builder=new JingyanggangSceneBuilder();
            builder.Assemble();
            builder.townDriver.TownPreview=true;
            builder.townDriver.StreetPreview=street;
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

        static void Dress(Transform root)
        {
            var cache=new System.Collections.Generic.Dictionary<Material,Material>();
            foreach(var r in root.GetComponentsInChildren<Renderer>())
            {
                var slots=r.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    var src=slots[i];
                    if(!src) continue;
                    if(!cache.TryGetValue(src,out var m))
                    {
                        m=new Material(src);
                        string key=src.name.Replace("wu_","");
                        string path="Assets/_Project/Models/Yanggu/Cloth/";
                        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path+src.name+"_BaseColor.jpg")
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>(path+key+"_BaseColor.jpg");
                        if(tex) m.mainTexture=tex;
                        if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.13f);
                        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.13f);
                        cache.Add(src,m);
                    }
                    slots[i]=m;
                }
                r.sharedMaterials=slots;
            }
        }

        void Person(string name,float x,float z,Color coat,float height=1.7f)
        {
            var body=new GameObject(name).transform;
            body.SetParent(town,false);
            body.localPosition=new Vector3(x,0,z);
            body.localRotation=Quaternion.Euler(0,x>0?-108:115,0);
            Citizen(body,coat,height);
        }

        void Citizen(Transform body,Color coat,float height)
        {
            var skin=new Color(.65f,.4f,.25f);
            var root=new GameObject("布衫").transform;
            root.SetParent(body,false);
            root.localScale=new Vector3(.98f,height/1.8f,.98f);
            Part(root,"袍",coat,0,.69f,0,.26f,.33f,.2f,PrimitiveType.Cylinder);
            Part(root,"襟",coat,0,1.16f,0,.52f,.67f,.37f,PrimitiveType.Sphere);
            Part(root,"束带",timber,0,.99f,0,.27f,.055f,.21f,PrimitiveType.Cylinder);
            Part(root,"面",skin,0,1.55f,.03f,.29f,.37f,.29f,PrimitiveType.Sphere);
            Part(root,"发",ink,0,1.61f,-.034f,.32f,.34f,.29f,PrimitiveType.Sphere);
            Part(root,"髻",ink,0,1.78f,-.04f,.16f,.15f,.14f,PrimitiveType.Sphere);
            Part(root,"巾",timber,0,1.66f,0,.17f,.04f,.17f,PrimitiveType.Cylinder);
            if(body.name=="街坊" && body.localPosition.z<54 && body.localPosition.z>45)
            {
                Part(root,"斗笠",gold,0,1.74f,0,.76f,.079f,.76f,PrimitiveType.Sphere);
                Part(root,"笠顶",timber,0,1.77f,0,.43f,.21f,.43f,PrimitiveType.Sphere);
            }
            Part(root,"嘴",timber,0,1.48f,.165f,.076f,.014f,.013f);
            Part(root,"鼻",skin,0,1.54f,.17f,.05f,.085f,.05f,PrimitiveType.Sphere);
            foreach(int side in new[]{-1,1})
            {
                Part(root,"眼",ink,side*.054f,1.56f,.164f,.031f,.02f,.021f,PrimitiveType.Sphere);
                Part(root,"眉",ink,side*.059f,1.59f,.16f,.066f,.015f,.017f);
                Part(root,"领",lime,side*.08f,1.31f,.14f,.04f,.31f,.045f).localRotation=Quaternion.Euler(0,0,-side*34);
                Part(root,"袖",coat,side*.235f,1.15f,.083f,.21f,.53f,.25f,PrimitiveType.Sphere).localRotation=Quaternion.Euler(-22,0,side*10);
                Part(root,"手",skin,side*.25f,.92f,.16f,.12f,.17f,.13f,PrimitiveType.Sphere);
                Part(root,"裤",ink,side*.101f,.26f,0,.085f,.2f,.09f,PrimitiveType.Cylinder);
                Part(root,"鞋",ink,side*.101f,.07f,.05f,.17f,.14f,.32f,PrimitiveType.Sphere);
            }
        }

        Transform Asset(string id,Transform parent,Vector3 local)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Yanggu/"+id+".fbx");
            if(source==null) return null;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(source,parent);
            instance.transform.localPosition=local;
            return instance.transform;
        }

        void Inscription(string text,float x,float y,float z,float size)
        {
            var label=new GameObject(text).AddComponent<TextMesh>();
            label.transform.SetParent(town,false);
            label.transform.localPosition=new Vector3(x,y,z);
            label.anchor=TextAnchor.MiddleCenter;
            label.alignment=TextAlignment.Center;
            label.font=Font.CreateDynamicFontFromOSFont(new[]{"Songti SC","PingFang SC","Microsoft YaHei","Noto Serif CJK SC"},72);
            label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
            label.fontSize=72;
            label.characterSize=size/7.2f;
            label.text=text;
            label.color=new Color(1,.86f,.55f);
        }

        void BuildTown(JingyanggangDriver driver)
        {
            townDriver=driver;
            town=new GameObject("阳谷县 · 南街至武家").transform;
            town.position=new Vector3(100,0,0);
            var street=Asset("Street",town,new Vector3(0,-.01f,32));
            street.name="紫石街";
            street.localRotation=Quaternion.identity;
            street.localScale=new Vector3(-1,1,1);
            Dress(street);
            PaveStreet(street);
            ShadeFeet(driver.Hero.GetComponent<Xingzhe.Arena.WuSongStride>());
            Inscription("陽 谷 縣",0,3.76f,2.89f,.54f);
            Inscription("獅 子 樓",0,2.67f,81.57f,.52f);
            for(int j=0;j<4;j++)
            {
                float x=2.74f+.48f*(j%2);
                float z=42+(6.8f+7.2f*j)*1.55f-.12f;
                Inscription(new[]{"米","鞋","飯","宿"}[j],x,3.48f,z,.57f);
                if(j!=2) Inscription(new[]{"餅","茶","武","酒"}[j],-x,3.48f,z,.57f);
            }
            for(int i=-1;i<=1;i+=2)
            {
                House(i*7,11,9,lime);
                House(i*7,19,6,brick);
                for(int n=0;n<4;n++) Person("街坊",i*2.26f,n==2 ? (i>0 ? 62 : 54) : 46+n*6+i,n%2==0 ? pine : ink);
            }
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
            driver.SparringPartner=new GameObject("校场差役").transform;
            driver.SparringPartner.SetParent(town,false);
            var uniform=new GameObject("差服").transform;
            uniform.SetParent(driver.SparringPartner,false);
            uniform.localPosition=Vector3.down;
            Citizen(uniform,ink,1.81f);
            driver.SparringPartner.gameObject.SetActive(false);
            driver.Brother=new GameObject("武大").transform;
            driver.Brother.SetParent(town,false);
            driver.Brother.localPosition=new Vector3(1.55f,0,58);
            BuildBaker(driver.Brother);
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
            BuildHouse(driver);
            EnhanceYangguUrpEnvironment(driver);
        }

        void BuildHouse(JingyanggangDriver driver)
        {
            Block("堂屋地面",timber,30,0,4,7,.08f,9);
            Block("灶墙",lime,30,1.8f,8,7,3.6f,.2f);
            foreach(int side in new[]{-1,1})
                Block("堂屋侧墙",brick,30+side*3.5f,1.8f,4,.2f,3.6f,8);
            Block("堂屋门槛",timber,30,.06f,.6f,2.4f,.12f,.12f);
            driver.WindowPaper=Part(town,"窗纸",new Color(.93f,.91f,.84f),26.63f,1.62f,3,.03f,.88f,1.16f);
            for(int i=-2;i<=2;i++)
                Block("堂屋窗棂",timber,26.65f,1.62f,3+i*.26f,.04f,.9f,.04f);
            Block("后灶",ink,30,.5f,7,4,1,1.2f);
            driver.Table=new GameObject("方桌").transform;
            driver.Table.SetParent(town,false);
            driver.Table.localPosition=new Vector3(28.3f,0,3);
            Part(driver.Table,"桌身",timber,0,.4f,0,1.6f,.8f,1.6f);
            Part(driver.Table,"菜盘",lime,0,.815f,.06f,.3f,.015f,.3f,PrimitiveType.Cylinder);
            TableShotT1.EnsureAnchor(driver.Table);
            Part(driver.Table,"矮凳",brick,-1.02f,.23f,-.04f,.48f,.46f,.56f);
            Part(driver.Table,"矮凳",brick,.02f,.23f,1.04f,.56f,.46f,.48f);
            Part(driver.Table,"矮凳",brick,1.02f,.23f,-.04f,.48f,.46f,.56f);
            for(int j=0;j<2;j++)
            {
                Part(driver.Table,"筷",ink,-.46f,.82f,-.24f+j*.05f,.29f,.025f,.022f);
                Part(driver.Table,"筷",ink,-.18f+j*.05f,.82f,.44f,.022f,.025f,.29f);
            }
            driver.NewChopsticks=new GameObject("新削筷子").transform;
            driver.NewChopsticks.SetParent(driver.Table,false);
            for(int j=0;j<2;j++)
                Part(driver.NewChopsticks,"筷",gold,.46f,.82f,.18f+j*.05f,.29f,.025f,.022f);
            driver.NewChopsticks.gameObject.SetActive(false);
            Person("潘金莲",32.35f,6,lime);
            driver.SisterInLaw=town.Find("潘金莲");
            var homeBaker=new GameObject("武大郎").transform;
            homeBaker.SetParent(town,false);
            homeBaker.localPosition=new Vector3(28.35f,0,4.65f);
            homeBaker.localRotation=Quaternion.Euler(0,115,0);
            BuildBaker(homeBaker);
            driver.HomeBrother=homeBaker;
            driver.Bowls=new Transform[3];
            for(int i=0;i<3;i++)
                driver.Bowls[i]=Asset("Bowl"+i,town,new Vector3(29.55f+i*.45f,1,6.65f))
                    ?? Part(town,"碗",lime,29.55f+i*.45f,1,6.65f,.28f,.08f,.28f,PrimitiveType.Cylinder);
        }
    }
}
#endif
