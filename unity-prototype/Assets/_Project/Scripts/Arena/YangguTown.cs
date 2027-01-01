#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        public bool TownPreview;
        public Transform Brother, Yoke, Silver, DaoModel, BracerModel;
        static readonly Vector3 Yard = new Vector3(100,0,32);
        bool carrying;
        float pace;

        void EnterTown(float z)
        {
            Hero.position = new Vector3(100,0,z);
            Hero.forward = Vector3.forward;
            if (Silver!=null) Silver.gameObject.SetActive(!journey.Officer);
        }

        void Walk(Vector3 move,float min,float max,float speed=4)
        {
            if(speed==4) speed=running ? 5.35f : 2.15f;
            var next=Hero.position+move*(speed*Mathf.Min(Time.deltaTime,.1f));
            float width = Inside ? .45f : carrying ? .52f : next.z>43 ? 1.25f : .95f;
            float mid = Inside ? 130 : 100;
            next.x=Mathf.Clamp(next.x,mid-width,mid+width);
            next.z=Mathf.Clamp(next.z,min,max);
            Hero.position=next;
            if(move.sqrMagnitude>.01f) Hero.forward=move;
        }

        void VisitTown(Vector3 move,bool use)
        {
            if(road==Road.Hunter)
            {
                if(use) { road=Road.Court; EnterTown(0); }
                return;
            }
            if(road==Road.Court)
            {
                Walk(move,0,12);
                if(use && Hero.position.z>=10 && journey.AcceptPost())
                {
                    road=Road.Drop;
                    if(Silver!=null) Silver.gameObject.SetActive(false);
                    RefreshKit();
                    Persist();
                }
                return;
            }
            Walk(move,10,20);
            if(use && Vector3.Distance(Hero.position,bundle.position)<2 && journey.TakeLoot())
            {
                road=Road.Kit;
                RefreshKit();
                Persist();
            }
        }

        void SetCarry(bool on)
        {
            carrying=on;
            if(Yoke!=null && Brother!=null)
            {
                Yoke.SetParent(on ? Hero : Brother,false);
                Yoke.localPosition=on ? new Vector3(0,1.4f,-.15f) : new Vector3(0,1,-.28f);
                Yoke.localRotation=Quaternion.identity;
            }
            Staff.gameObject.SetActive(!on && journey.Staff);
            blade.gameObject.SetActive(!on && journey.Blade);
        }

        public Transform[] Bowls;
        bool holding;
        bool Inside => journey.StreetStep==Street.Kitchen || journey.StreetStep==Street.Dinner;

        void PlaceBowls()
        {
            if(Bowls==null) return;
            for(int i=0;i<Bowls.Length;i++)
            {
                var bowl=Bowls[i];
                if(bowl==null) continue;
                bowl.SetParent(holding ? Hero : transform,false);
                if(holding) bowl.localPosition=new Vector3(.34f,1.16f+i*.07f,.43f);
                else bowl.position=journey.StreetStep>=Street.Dinner
                    ? new Vector3(127.86f+i*.44f,.81f,3.05f)
                    : new Vector3(129.55f+i*.45f,1,6.65f);
            }
        }

        void EnterStreet()
        {
            road=Road.Market;
            dropped.gameObject.SetActive(false);
            var step=journey.StreetStep;
            EnterTown(step==Street.Entry ? 40 : step==Street.Crowd ? 49 :
                step==Street.Warrant ? 12 : step>=Street.Door ? 72 : 57);
            holding=false;
            PlaceBowls();
            SetCarry(step==Street.Carry);
            if(Brother!=null) Brother.position=new Vector3(101.55f,0,step>=Street.Door ? 72 : 58);
            if(Inside)
            {
                Hero.position=new Vector3(130,0,2);
                Staff.gameObject.SetActive(false);
                blade.gameObject.SetActive(false);
            }
            if(step==Street.Morning) Hero.forward=-Vector3.forward;
            if(Brother!=null)
            {
                Brother.gameObject.SetActive(step<Street.Morning);
                Brother.localRotation=Quaternion.Euler(0,carrying ? 0 : 180,0);
            }
        }

        void NextStreet()
        {
            if(!journey.AdvanceStreet(journey.StreetStep)) return;
            Persist();
            EnterStreet();
        }

        void StreetFrame(Vector3 move,bool use)
        {
            Street step=journey.StreetStep;
            if(step==Street.Warrant)
            {
                if(use)
                {
                    road=Road.Kit;
                    EnterTown(20);
                    RefreshKit();
                }
                return;
            }
            if(step==Street.Morning)
            {
                Walk(-move,12,72);
                if(use && Hero.position.z<=13) NextStreet();
                return;
            }
            if(Inside)
            {
                Walk(move,1,5.95f,3);
                var p=Hero.position;
                if(!use) return;
                if(step==Street.Dinner)
                {
                    if(p.z<=2) NextStreet();
                }
                else if(!holding && p.z>=5.3f)
                {
                    holding=true;
                    PlaceBowls();
                }
                else if(holding && p.z>=2 && p.z<=4 && p.x<=130.25f) NextStreet();
                return;
            }
            if(step==Street.Door)
            {
                if(use) NextStreet();
                return;
            }
            float stop=step==Street.Entry ? 49 : step==Street.Carry ? 72 : 58;
            Walk(move,step==Street.Carry ? 57 : 40,stop,carrying ? 2.35f : 4);
            float z=Hero.position.z;
            if(carrying)
            {
                Hero.forward=Vector3.forward;
                pace+=move.magnitude*Time.deltaTime;
                if(Yoke!=null) Yoke.localRotation=Quaternion.Euler(0,0,(float)System.Math.Sin(pace*7)*3);
                if(Brother!=null) Brother.position=new Vector3(101.62f,0,z-.55f);
                if(use && z>=58 && z<=61 && journey.Offer()) Persist();
                if(use && z>=63 && z<=65 && journey.Deliver()) Persist();
            }
            bool next=step==Street.Entry ? z>=48 :
                step==Street.Crowd ? z>=56 :
                step==Street.Brother ? use && z>=56 : z>=71;
            if(!next) return;
            if(step==Street.Crowd)
            {
                BeginReunion();
                return;
            }
            if(step==Street.Entry)
            {
                if(journey.AdvanceStreet(step)) Persist();
                return;
            }
            NextStreet();
        }

        string StreetPrompt()
        {
            float z=Hero.position.z;
            switch(journey.StreetStep)
            {
                case Street.Entry: return "紫石街    沿青石路走向炊饼摊    Shift / 按下左摇杆 奔跑";
                case Street.Crowd: return "街坊：打虎的武二郎来了！    武松抬手作揖。\n穿过人群，往前走。";
                case Street.Brother: return z<56 ? "回到前方饼摊旁" :
                    "E / A 接过炊饼担";
                case Street.Carry:
                    if(z>=58 && z<=61 && !journey.Offered) return "武大：东头补鞋的，给他捎一个？\nE / A 答应送饼，或径直回家";
                    if(z>=63 && z<=65 && journey.Offered)
                        return journey.Delivered ? "鞋匠：你哥哥拿根绳子来，比这么长。满街找不出第二双。" : "补鞋摊    E / A 把饼搁在针线筐边";
                    if(z>=66 && z<=69) return "王婆：武大，今儿收得早！    武大：我兄弟回来了！";
                    if(journey.Offered && !journey.Delivered) return "将饼捎给右边的补鞋匠，或直走回家。";
                    return "陪哥哥走到红灯下";
                case Street.Door: return "武大：上头那钉眼是我踮脚钉歪的。    武松：下头那个呢？\n门内：我钉的。你哥哥挂得着。    E / A 进屋";
                case Street.Kitchen:
                    return holding ? "回到左侧方桌旁，按 E / A 摆好三只碗" : "潘金莲：还擦？饭都凉了。二叔，劳你把碗摆了。\n走向后灶，E / A 取碗";
                case Street.Dinner:
                    return "武松：你怎知我今日回来？    武大：我哪知道。\n潘金莲：这双筷子，他搬了两回家都没舍得使。\n" +
                        (journey.Delivered ? "明儿叫他再给你钉两颗掌钉。" : "武大：这只馅足。") + "    回门口 E / A 带门至次晨";
                case Street.Morning:
                    if(z<=13) return "县衙公案    E / A 领取赴东京差牒";
                    if(z<65 && z>62 && journey.Delivered) return "鞋匠举起两枚掌钉，朝你点了点头。";
                    return z>68 ? "武大：门给你留着。你夜里回来，敲门又怕吵我。\n次晨 · 朝前走回县衙" : "差役：武都头，县里有趟东京的差！    直行回县衙";
                default: return "已领差牒    下一目标 · 动身去东京\nE / A 返回整备";
            }
        }
    }
}
#endif
