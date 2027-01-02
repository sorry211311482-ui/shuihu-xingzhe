#if UNITY_5_3_OR_NEWER
using System;
using System.IO;
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        enum Road { Off, Hunter, Court, Drop, Kit, Duel, Fallen, Home, Market, Highway, ChapterLink }
        Road road;
        YangguJourney journey;
        public Transform SparringPartner;
        public GameObject CaseStreetModel, CaseBowlModel;
        Transform bundle, blade, cuff, robber, club, dropped;
        bool firstTiger, firstRoad, unsaved;
        string loadIssue, caseNotice;
        YangguMainlineSlot mainline;

        bool LoadJourney()
        {
            try
            {
                mainline ??= YangguMainlineSlot.ForApplication();
                journey = mainline.Open();
                return true;
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException ||
                                          error is ArgumentException || error is PlayerPrefsException)
            {
                mainline?.Dispose();
                loadIssue = "主线存档无法打开 · " + error.Message;
                Debug.LogWarning(loadIssue);
                return false;
            }
        }

        bool Persist(CaseHandoff? handoff = null)
        {
            if (TownPreview || rehearsal) return false;
            try
            {
                mainline.Write(journey, handoff ?? mainline.Handoff);
                unsaved = false;
                return true;
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("主线存档写入失败 · " + error.Message);
                unsaved = true;
                return false;
            }
        }

        void ContinueMainline()
        {
            if (TownPreview || rehearsal || !journey.Finished) return;
            if (mainline.Handoff == CaseHandoff.None && !Persist(CaseHandoff.Pending))
            {
                if (Route) Route.SaveWarning = true;
                return;
            }
            if (road == Road.Highway) Route.Leave();
            road = Road.ChapterLink;
            if (YangguChapterLink.TryEnter(gameObject.scene, mainline, journey, CaseStreetModel, CaseBowlModel, out caseNotice))
                return;

            tracking = false;
            EnterTown(20);
            RefreshKit();
        }

        Transform Prop(string label,Transform parent,Vector3 position,Vector3 size,PrimitiveType shape)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = label;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            return obj.transform;
        }

        void OpenRoad()
        {
            Hero.position = Yard - Vector3.forward*4;
            Hero.forward = Vector3.forward;
            Staff.gameObject.SetActive(false);
            Tiger.gameObject.SetActive(false);
            Hand.localPosition = new Vector3(.42f,1,.3f);
            bundle = Prop("武库箱",transform,new Vector3(101.35f,.24f,19),new Vector3(.9f,.48f,.6f),PrimitiveType.Cube);
            blade = DaoModel ?? Prop("猎刀",Hero,new Vector3(.42f,1,.84f),new Vector3(.08f,.12f,1),PrimitiveType.Cube);
            cuff = BracerModel ?? Prop("皮护腕",Hero,new Vector3(.42f,1,.12f),new Vector3(.3f,.3f,.2f),PrimitiveType.Cube);
            robber = SparringPartner ?? Prop("差役",transform,Yard + new Vector3(0,1,2),new Vector3(.9f,1,.9f),PrimitiveType.Capsule);
            club = Prop("棍",robber,new Vector3(.5f,.25f,-.4f),new Vector3(.1f,.9f,.1f),PrimitiveType.Cylinder);
            dropped = Prop("白蜡杆哨棒",transform,Vector3.zero,new Vector3(.075f,.93f,.075f),PrimitiveType.Cylinder);
            dropped.localRotation = Quaternion.Euler(0,0,90);
            dropped.gameObject.SetActive(false);
            robber.gameObject.SetActive(false);
            road = !journey.Officer ? Road.Hunter : journey.Looted ? Road.Kit : Road.Drop;
            if (road==Road.Hunter) Hero.position=new Vector3(0,0,44);
            else EnterTown(road==Road.Drop ? 12 : 20);
            RefreshKit();
            if(journey.RoadClear && journey.StreetStep!=Street.Entry && journey.StreetStep!=Street.Warrant) EnterStreet();
            if(journey.Departed && (mainline == null || mainline.Handoff == CaseHandoff.None)) BeginHighway();
            attack = dodge = false;
        }

        void RefreshKit()
        {
            bundle.gameObject.SetActive(road == Road.Drop);
            Staff.gameObject.SetActive(journey.Staff);
            blade.gameObject.SetActive(journey.Blade);
            cuff.gameObject.SetActive(journey.Braced);
        }

        void UpdateRoad(Vector3 move,bool use,bool more,bool retry)
        {
            if (road == Road.ChapterLink)
            {
                if (use) ContinueMainline();
                else if (more) BeginHighway();
                return;
            }
            if(road==Road.Highway)
            {
                HighwayFrame(move,use,more,retry);
                return;
            }
            if (road==Road.Market)
            {
                if(transfer!=Transfer.None) TransferFrame(Time.deltaTime,retry);
                else StreetFrame(move,use);
                return;
            }
            if (road==Road.Hunter || road==Road.Court || road==Road.Drop)
            {
                VisitTown(move,use);
                return;
            }
            if (road == Road.Home || road == Road.Fallen)
            {
                if (road==Road.Home && more && journey.ClaimStaff())
                {
                    dropped.gameObject.SetActive(false);
                    Persist();
                }
                if (road==Road.Home && use) { EnterStreet(); return; }
                if (use || retry)
                {
                    dropped.gameObject.SetActive(false);
                    EnterTown(20);
                    road = Road.Kit;
                    RefreshKit();
                }
                return;
            }
            if (road == Road.Kit)
            {
                Walk(move,18,26);
                if (journey.RoadClear && attack) {
                    if(journey.StreetStep==Street.Warrant) BeginHighway();
                    else EnterStreet();
                    return;
                }
                if ((retry && (journey.HasStaff ? journey.EquipStaff() : journey.ClaimStaff())) || (more && journey.EquipBlade()) || (dodge && journey.WearBracers()))
                {
                    RefreshKit();
                    Persist();
                }
                if (use && Hero.position.z>=24 && journey.StartDuel())
                {
                    firstRoad = !journey.RoadClear;
                    Staff.localRotation = Quaternion.identity;
                    Hero.position = Yard - Vector3.forward*4;
                    Hero.forward = Vector3.forward;
                    robber.position = Yard + new Vector3(0,1,2);
                    robber.gameObject.SetActive(true);
                    road = Road.Duel;
                    elapsed = 0;
                }
                return;
            }

            elapsed += Mathf.Min(.1f,Time.deltaTime);
            while (elapsed>=1f/60 && journey.Fighting)
            {
                elapsed -= 1f/60;
                RoadFrame(move);
                attack = dodge = false;
            }
            if (!journey.Fighting)
            {
                road = journey.Hp>0 ? Road.Home : Road.Fallen;
                robber.gameObject.SetActive(false);
                Hand.localPosition = new Vector3(.42f,1,.3f);
                blade.localRotation = Quaternion.identity;
                if (road == Road.Home)
                {
                    dropped.position = Hero.position + Hero.forward*1.4f + Vector3.up*.09f;
                    dropped.gameObject.SetActive(!journey.HasStaff);
                    Persist();
                }
            }
        }

        void RoadFrame(Vector3 move)
        {
            var center = Yard;
            var foe = robber.position - Vector3.up;
            var f = (foe-Hero.position).normalized;
            var offset = Hero.position-center + (f*move.z+new Vector3(f.z,0,-f.x)*move.x)*(journey.Dodging ? .15f : .065f);
            if (offset.magnitude>7) offset = offset.normalized*7;
            if (Vector3.Distance(center+offset,foe)>1.15f) Hero.position = center+offset;
            Hero.forward = (foe-Hero.position).normalized;
            robber.forward = -Hero.forward;
            if (journey.Windup>10)
                robber.position += robber.forward*Mathf.Min(.105f,Mathf.Max(0,Vector3.Distance(foe,Hero.position)-1.35f));
            club.localRotation = Quaternion.Euler(journey.Windup<=0 ? 90 : -journey.Windup,0,0);
            journey.Step(Vector3.Distance(robber.position-Vector3.up,Hero.position),attack,dodge);
            Staff.gameObject.SetActive(journey.Staff && journey.Durability>0);
            Staff.localRotation = Quaternion.Euler(3*journey.Recovery,0,0);
            float swing = Mathf.Max(0,journey.Recovery-(journey.Blade ? 20 : 11));
            Hand.localPosition = new Vector3(.42f,1,.3f+.06f*swing);
            blade.localRotation = Quaternion.Euler(0,8*swing,0);
        }

        string RoadPrompt()
        {
            string stats = $"武松  Lv.{journey.Level}    阅历 {journey.Xp}    气血上限 {journey.MaxHp}    攻击 {journey.Damage}    {(journey.Staff ? "哨棒" : journey.Blade ? "猎刀" : "拳脚")}";
            if (unsaved) stats += "    存档失败";
            switch (road)
            {
                case Road.Hunter:
                    var gourd = journey.Chapters.Gourd;
                    return "店家……你那房钱，倒该给的。\n" +
                        (journey.KnowsHunter ? "猎户：溪边那包袱是我弟的。" : "猎户：搭把手。扶你。你站得起来么？") +
                        $"    E / A 随猎户下冈\n{(firstTiger ? "首通 +100 阅历" : "已通关")}    铁肘反击已解锁    葫芦 {gourd.Capacity} 口 · 每口恢复 {gourd.HealPerSip}";
                case Road.Highway: return "";
                case Road.ChapterLink:
                    return "官道已通 · 赴东京交差\n" + caseNotice +
                        "\nE / A 重试进入疑案    C / Y 回驿院";
                case Road.Market: return trail && trail.gameObject.activeSelf ? "" : StreetPrompt();
                case Road.Court:
                    if(Hero.position.z<10) return "阳谷县 · 入城    穿过朱门，走到左手公案旁。    WASD / 左摇杆";
                    return "阳谷县衙    知县：这千贯赏钱，武二郎，领了去罢。\n武松：一个押，怎分得匀？\nE / A 把赏银分给猎户，接过都头腰牌";
                case Road.Drop:
                    return stats + "\n阳谷县都头    差役：前任留下的。你试试松紧。\n沿路向前，靠近右侧兵架木箱按 E / A 领取猎刀与旧护腕";
                case Road.Kit:
                    string staff = !journey.RoadClear ? "" : "    Enter / Start " +
                        (!journey.HasStaff ? "兵架领棒" : journey.Staff ? "卸棒" : "装备哨棒");
                    return stats + "\nC / Y  " + (journey.Blade ? "卸猎刀" : "装备猎刀") +
                        "    空格 / B  " + (journey.Braced ? "卸护腕" : "戴护腕 +12 气血") + staff +
                        "\n" + (Hero.position.z<24 ? "往前走到黄土校场" : "E / A 点卯切磋") +
                        (journey.Finished ? "    左键 / X 回驿院出口" : journey.StreetStep==Street.Warrant ?
                            "    左键 / X 上官道" : journey.RoadClear ? "    左键 / X 查看归家进度" : "");
                case Road.Duel:
                    return $"校场    气血 {journey.Hp}/{journey.MaxHp}    差役 {journey.EnemyHp}    " +
                        (journey.Staff ? (journey.Durability>0 ? $"棒耐久 {journey.Durability}  " : "棒折 · 出拳  ") : "") +
                        (journey.Windup<=0 ? "反击" : journey.Windup<=12 ? "闪！" : "举棍") +
                        "\n左键 / X 攻击    空格 / B 闪避";
                case Road.Fallen: return "切磋落败    E / A 返回整备，保留装备与等级";
                default: return "差役：都头好眼力。这根本就是给你领的。\n" +
                    (firstRoad ? "点卯  阅历 +100    " : "") + stats +
                    "\n" + (journey.HasStaff ? "白蜡杆哨棒已收起" : "C / Y 拾取掉落的白蜡杆哨棒") + "    E / A 去南街    Enter / Start 整备";
            }
        }
    }
}
#endif
