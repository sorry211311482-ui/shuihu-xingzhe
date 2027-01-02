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

        void Walk(Vector3 move,float min,float max,float speed=4,float? dtOverride=null)
        {
            if(speed==4) speed=running ? 5.35f : 2.15f;
            float dt = dtOverride ?? Time.deltaTime;
            var next=Hero.position+move*(speed*Mathf.Min(dt,.1f));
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
                Yoke.localPosition=on ? Shoulder : YokePass.Offered;
                Yoke.localRotation=AlongStreet;
            }
            Staff.gameObject.SetActive(!on && journey.Staff);
            blade.gameObject.SetActive(!on && journey.Blade);
        }

        public Transform[] Bowls;
        bool holding;
        bool Inside => journey.StreetStep==Street.Kitchen || journey.StreetStep==Street.Dinner;

        void PlaceBowls()
        {
            if (NewChopsticks != null)
                NewChopsticks.gameObject.SetActive(!holding && journey.StreetStep >= Street.Dinner);
            if(Bowls==null) return;
            var table = ResolveTable();
            if (!holding && journey.StreetStep >= Street.Dinner)
            {
                TableShotT1.PlaceDinnerBowls(table, Bowls, transform);
                return;
            }
            for(int i=0;i<Bowls.Length;i++)
            {
                var bowl=Bowls[i];
                if(bowl==null) continue;
                bowl.gameObject.SetActive(true);
                bowl.SetParent(holding ? Hero : transform,false);
                if(holding)
                {
                    bowl.localPosition=new Vector3(.34f,1.16f+i*.07f,.43f);
                    bowl.localRotation=Quaternion.identity;
                }
                else
                {
                    bowl.position=new Vector3(129.55f+i*.45f,1,6.65f);
                    bowl.rotation=Quaternion.identity;
                }
            }
        }

        void EnterStreet()
        {
            road=Road.Market;
            dropped.gameObject.SetActive(false);
            var step=journey.StreetStep;
            EnterTown(step==Street.Entry ? 40 : step==Street.Crowd ? 48 :
                step==Street.Warrant ? 12 : step>=Street.Door ? 72 : step==Street.Carry ? BasketRoute.Resume(journey) : 57);
            holding=false;
            PlaceBowls();
            SetCarry(step==Street.Carry);
            if (cuff != null) cuff.gameObject.SetActive(journey.Braced);
            if(Brother!=null) Brother.position=new Vector3(101.55f,0,step>=Street.Door ? 72 : 58);
            var homeBro = ResolveHomeBrother();
            if (homeBro != null && homeBro != Brother)
            {
                homeBro.gameObject.SetActive(Inside);
                if (step == Street.Dinner)
                {
                    var seats = TableShotT1.ReadSeating(ResolveTable());
                    homeBro.SetPositionAndRotation(seats.WuDaPosition, seats.WuDaRotation);
                }
                else if (step == Street.Kitchen)
                {
                    homeBro.position = new Vector3(128.35f, 0f, 4.65f);
                    homeBro.rotation = Quaternion.Euler(0f, 115f, 0f);
                }
            }
            var sister = ResolveSisterInLaw();
            if (sister != null)
            {
                sister.gameObject.SetActive(Inside);
                if (step == Street.Dinner)
                {
                    var seats = TableShotT1.ReadSeating(ResolveTable());
                    sister.SetPositionAndRotation(seats.PanJinlianPosition, seats.PanJinlianRotation);
                }
                else if (step == Street.Kitchen)
                {
                    sister.position = new Vector3(132.35f, 0f, 6f);
                }
            }
            if(Inside)
            {
                Hero.position=new Vector3(130,0,2);
                Staff.gameObject.SetActive(false);
                blade.gameObject.SetActive(false);
            }
            if(step==Street.Morning) Hero.forward=-Vector3.forward;
            if(Brother!=null)
            {
                Brother.gameObject.SetActive(step<=Street.Door);
                Brother.localRotation=Quaternion.Euler(0,carrying || step==Street.Brother ? 0 : 180,0);
                if(Yoke) BasketSetup(step);
            }
        }

        void NextStreet()
        {
            if(!journey.AdvanceStreet(journey.StreetStep)) return;
            Persist();
            EnterStreet();
        }

        void StreetFrame(Vector3 move,bool use) => StreetFrameWithDelta(move, use, Time.deltaTime);

        void StreetFrameWithDelta(Vector3 move,bool use,float dt)
        {
            Street step=journey.StreetStep;
            if(step==Street.Warrant)
            {
                if(use) { BeginHighway(); return; }
                if(attack)
                {
                    road=Road.Kit;
                    EnterTown(20);
                    RefreshKit();
                }
                return;
            }
            if(step==Street.Morning)
            {
                Walk(-move,12,72,4,dt);
                if(use && Hero.position.z<=13) NextStreet();
                return;
            }
            if(Inside)
            {
                Walk(move,1,5.95f,3,dt);
                var p=Hero.position;
                if(!use) return;
                if(step==Street.Dinner)
                {
                    if(p.z<=2) BeginLeaveDoor();
                }
                else if(!holding && p.z>=5.3f)
                {
                    holding=true;
                    PlaceBowls();
                }
                else if(holding && p.z>=2 && p.z<=4 && p.x<=130.25f) BeginChopsticks();
                return;
            }
            if(step==Street.Door)
            {
                if(use) NextStreet();
                return;
            }
            if(step==Street.Carry)
            {
                CarryFrame(move,use,dt);
                return;
            }
            Walk(move,40,step==Street.Entry ? 49 : 58,4,dt);
            float z=Hero.position.z;
            bool next=step==Street.Entry ? z>=48 :
                step==Street.Crowd ? z>=48 :
                step==Street.Brother && use && z>=56;
            if(!next) return;
            if(step==Street.Crowd)
            {
                BeginReunion();
                return;
            }
            if(step==Street.Entry)
            {
                if(journey.AdvanceStreet(step)) { Persist(); BeginReunion(); }
                return;
            }
            BeginTransfer(Transfer.Lift);
        }

        string StreetPrompt()
        {
            float z=Hero.position.z;
            if(transfer!=Transfer.None) return BasketPrompt();
            switch(journey.StreetStep)
            {
                case Street.Entry: return "紫石街    沿青石路走向炊饼摊    Shift / 按下左摇杆 奔跑";
                case Street.Crowd: return "穿过人群，往前走。";
                case Street.Brother: return z<56 ? "回到前方饼摊旁" :
                    "E / A 接过炊饼担";
                case Street.Carry: return BasketPrompt();
                case Street.Door: return "武大：上头那钉眼是我踮脚钉歪的。    武松：下头那个呢？\n门内：我钉的。你哥哥挂得着。    E / A 进屋";
                case Street.Kitchen:
                    return holding ? "回到左侧方桌旁，按 E / A 摆好三只碗" : "潘金莲：还擦？饭都凉了。二叔，劳你把碗摆了。\n走向后灶，E / A 取碗";
                case Street.Dinner:
                    return "回门口带门    E / A 把门带上";
                case Street.Morning:
                    if(z<=13) return "县衙公案    E / A 领取赴东京差牒";
                    if(z<65 && z>62 && journey.Delivered) return "鞋匠举起两枚掌钉，朝你点了点头。";
                    return "次晨 · 沿紫石街直行回县衙领差";
                default: return "已领差牒    下一目标 · 动身去东京\nE / A 上官道    左键 / X 返回整备";
            }
        }
    }
}
#endif
