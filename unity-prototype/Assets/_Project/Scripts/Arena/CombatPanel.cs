#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;
namespace Xingzhe.Arena
{
    public sealed partial class HighwayView
    {
        RectTransform bag;
        Text heading,info;
        Text[] rows=new Text[4];
        int selection;
        public bool BagOpen=>bag && bag.gameObject.activeSelf;
        void BuildBag(){
            bag=Box("行囊",new Vector2(.5f,.51f),new Vector2(650,350));
            bag.gameObject.AddComponent<Image>().color=new Color(.078f,.058f,.048f,.97f);
            Text Line(float y,int size){
                var t=Label(.5f,y,size,640);
                t.transform.SetParent(bag,false);
                return t;
            }
            heading=Line(.88f,24);
            for(int i=0;i<4;i++)rows[i]=Line(.71f-.115f*i,19);
            info=Line(.207f,16);
            Line(.085f,16).text="1–4 选择       E 穿戴       R 强化       B 关闭";
            bag.gameObject.SetActive(false);
        }
        public bool Inventory(bool toggle,int pick,bool equip,bool upgrade){
            if(h.Active||h.Hp<=0||h.Journey.Finished||h.Swing>0||h.Evade>0){
                if(toggle)Say("脱战并收招后可打开行囊");
                return false;
            }
            var j=h.Journey;
            if(toggle){bag.gameObject.SetActive(!BagOpen);selection=j.Slot;}
            if(!BagOpen)return false;
            if(pick>=0&&pick<4)selection=pick;
            if(equip){
                if(selection==3){
                    if(j.WearBracers())h.Hp=Mathf.Clamp(h.Hp,1,j.MaxHp);
                }else j.Wear(selection);
            }
            if(upgrade && selection<3)j.Improve(selection);
            heading.text=$"行 囊     /     武松      ·      可用强化点  {j.Points}";
            for(int i=0;i<4;i++){
                rows[i].color=i==selection?new Color(1,.72f,.28f):new Color(.86f,.83f,.73f);
                string tag=i==selection?"▶  ":"    ";
                rows[i].text=tag+(i+1)+"    "+(i==3?"护腕      气血上限 +12      "+(j.Braced?"已穿戴":"未穿戴"):
                    j.Weapon(i)+(!j.Own(i)?"      尚未获得":$"  +{j.Rank(i)}      攻击 {j.Power(i)}     距离 {j.Range(i):0.0} 米     {(i==j.Slot?"已装备":"")}"));
            }
            info.text=selection==3?"卸下护腕会降低气血上限":!j.Own(selection)?"在校场或驿院获得":
                $"相对当前攻击 {j.Power(selection)-j.Damage:+0;-0;0}     ·     "+(j.Rank(selection)==2?"强化已满":"每点强化增加 4 攻击，每处清场获得 1 点");
            return equip||upgrade;
        }
        void Track(Transform hero,float blend){
            Vector3 focus=hero.position;
            float spread=0;
            if(h.Active){
                foreach(var enemy in h.Foes)if(enemy.Hp>0)spread=Mathf.Max(spread,h.Distance(enemy));
                if(h.Locked!=null)focus=Vector3.Lerp(focus,World(h.Locked.X,h.Locked.Z),.32f);
            }
            float zoom=Mathf.Clamp01((spread-2)/4);
            var offset=h.Active?new Vector3(.25f,4.2f+zoom*1.9f,-5.55f-zoom*1.65f):new Vector3(.65f,2.55f,-4.25f);
            cameraAt=Vector3.Lerp(cameraAt,focus+offset,blend);
            cameraRot=Quaternion.Slerp(cameraRot,Quaternion.Euler(h.Active?31+zoom*4:16,0,0),blend);
            d.View.SetPositionAndRotation(cameraAt,cameraRot);
        }
    }
}
#endif
