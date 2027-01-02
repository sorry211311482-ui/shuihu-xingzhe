#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
namespace Xingzhe.Editor
{
    public sealed partial class JingyanggangSceneBuilder
    {
        void BuildBaker(Transform parent)
        {
            var model=Asset("WuDa",parent,new Vector3(0,.019f,.105f));
            if(!model){ Citizen(parent,pine,1.42f);return; }
            model.localRotation=Quaternion.identity;
            model.localScale=new Vector3(.88f,.79f,.88f);
            Dress(model);
            var cloth=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Models/Yanggu/Cloth/wu_Linen_BaseColor.jpg");
            foreach(var r in model.GetComponentsInChildren<Renderer>())
                foreach(var m in r.sharedMaterials){
                    string key=m.name;
                    if(key.Contains("Linen"))m.color=new Color(.24f,.48f,.48f);
                    if(key.Contains("Sash"))m.color=new Color(.44f,.34f,.21f);
                    if(key.Contains("Edge"))m.color=new Color(.7f,.68f,.54f);
                    if(key.Contains("Hemp")||key.Contains("Patch")||key.Contains("Indigo"))m.mainTexture=cloth;
                }
            var body=new GameObject("布衫").transform;body.SetParent(parent,false);
            var mouth=new GameObject("嘴").transform;mouth.SetParent(body,false);
            mouth.localPosition=Vector3.up*1.55f;mouth.localScale=new Vector3(.076f,.012f,.015f);
            var baker=parent.gameObject.AddComponent<Xingzhe.Arena.BakerPose>();
            baker.actor=model;baker.cue=mouth;
        }
    }
}
#endif
