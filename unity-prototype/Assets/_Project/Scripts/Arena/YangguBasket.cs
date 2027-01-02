#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        enum Transfer { None, Lift, Lower }
        Transfer transfer;
        BasketPose support;
        float transferTime, footsteps, swing, lineTime;
        string line;
        Vector3 poleStart,actorStart,brotherStart;
        Quaternion poleAngle,actorAngle,brotherAngle;
        Transform clothes, pastry;
        Transform[] parts;
        Vector3[] bind;
        static readonly Vector3 Shoulder=YokePass.Loaded;
        static readonly Quaternion AlongStreet=Quaternion.Euler(0,90,0);
        static readonly Vector3 Landing=new Vector3(98.38f,1.25f,72);

        UnityEngine.UI.Text trail;
        void LateUpdate()
        {
            bool show=road==Road.Market && !reunion.Playing && !IndoorCutscenePlaying &&
                journey.StreetStep>=Street.Brother && journey.StreetStep<=Street.Door;
            if(show && !trail)
            {
                var panel=CreateOverlay(View.GetComponent<Camera>(),"一担炊饼");
                trail=Title(panel,0,.12f,24,TextAnchor.MiddleCenter);
                trail.color=new Color(1,.944f,.805f);
            }
            if(!trail) return;
            trail.gameObject.SetActive(show);
            if(show) trail.text=StreetPrompt()+(transfer!=Transfer.None ? "\nEnter / Start   跳过" : "");
        }

        void BasketSetup(Street step)
        {
            if(!support)
            {
                support=Hero.gameObject.AddComponent<BasketPose>();
                support.load=Yoke;
                support.BindBaker(Brother);
                support.guard=BracerModel;
                clothes=Brother.Find("布衫");
                if(clothes)
                {
                    parts=clothes.GetComponentsInChildren<Transform>();
                    bind=System.Array.ConvertAll(parts,item=>item.localPosition);
                }
                pastry=Prop("捎来的炊饼",transform,new Vector3(102.99f,.898f,64.34f),
                    new Vector3(.32f,.044f,.32f),PrimitiveType.Cylinder);
                var bread=pastry.GetComponent<Renderer>();
                if(Application.isPlaying)
                {
                    bread.material.color=new Color(.89f,.61f,.29f);
                    Destroy(pastry.GetComponent<Collider>());
                }
                else
                {
                    if(bread.sharedMaterial) bread.sharedMaterial=new Material(bread.sharedMaterial){color=new Color(.89f,.61f,.29f)};
                    DestroyImmediate(pastry.GetComponent<Collider>());
                }
            }
            pastry.gameObject.SetActive(journey.Delivered);
            transfer=Transfer.None;
            support.Release();
            if(carrying) support.grip=1;
            swing=lineTime=footsteps=0;
            MoveBrother(Brother.position,0);
            if(step==Street.Carry)
                Brother.position=new Vector3(101.43f,0,Hero.position.z-.48f);
            if(step==Street.Door)
            {
                Yoke.SetParent(transform,true);
                Yoke.SetPositionAndRotation(Landing,AlongStreet);
            }
            Yoke.gameObject.SetActive(step<=Street.Door);
            if(step>=Street.Door && step<=Street.Dinner)
            {
                Staff.gameObject.SetActive(false);
                blade.gameObject.SetActive(false);
            }
        }

        void BeginTransfer(Transfer kind)
        {
            transfer=kind;
            transferTime=0;
            poleStart=Yoke.position;
            poleAngle=Yoke.rotation;
            actorStart=Hero.position;
            actorAngle=Hero.rotation;
            brotherStart=Brother.position;
            brotherAngle=Brother.rotation;
            Staff.gameObject.SetActive(false);
            blade.gameObject.SetActive(false);
            if(kind==Transfer.Lift)
            {
                support.transfer=new YokePass(this);
                support.grip=1;
                support.transfer.Sample(0);
            }
            else Yoke.SetParent(transform,true);
        }

        void TransferFrame(float dt,bool skip)
        {
            transferTime+=dt;
            if(transfer==Transfer.Lift)
            {
                var pass=support.transfer;
                pass.Sample(skip ? YokePass.Duration : transferTime);
                if(pass.Time<YokePass.Duration) return;
                pass.Release();
                support.transfer=null;
                tracking=false;
                transfer=Transfer.None;
                if(!journey.AdvanceStreet(Street.Brother)) return;
                SetCarry(true);
                Persist();
                return;
            }
            float u=skip ? 1 : Mathf.Clamp01(transferTime/1.9f);
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));
            float lower=Ease(.18f,.88f);
            Hero.position=Vector3.Lerp(actorStart,new Vector3(100,0,72),Ease(0,.85f));
            Hero.rotation=Quaternion.Slerp(actorAngle,Quaternion.identity,Ease(0,.23f))*Quaternion.Euler(0,-52*(Ease(0,.26f)-Ease(.48f,1)),0);
            MoveBrother(Vector3.Lerp(brotherStart,new Vector3(101.55f,0,72),Ease(.32f,1)),dt);
            Brother.rotation=Quaternion.Slerp(brotherAngle,Quaternion.Euler(0,180,0),Ease(.32f,1));
            Yoke.position=Vector3.Lerp(poleStart,Landing,lower)+Vector3.up*(.19f*Mathf.Sin(lower*Mathf.PI));
            Yoke.rotation=Quaternion.Slerp(poleAngle,AlongStreet,lower);
            support.grip=1-Ease(.33f,.86f);
            if(u<1) return;
            transfer=Transfer.None;
            support.Release();
            if(!journey.AdvanceStreet(Street.Carry)) return;
            carrying=false;
            Persist();
        }

        void MoveBrother(Vector3 next,float dt)
        {
            var delta=next-Brother.position;
            Brother.position=next;
            if(!clothes) return;
            footsteps+=delta.magnitude*5.6f;
            float weight=dt>0 ? Mathf.Clamp01(delta.magnitude/dt) : 0;
            float wave=Mathf.Sin(footsteps)*weight;
            clothes.localPosition=Vector3.up*(Mathf.Abs(wave)*.034f);
            for(int i=0;i<parts.Length;i++)
            {
                var piece=parts[i];
                if(!piece) continue;
                float side=Mathf.Sign(bind[i].x);
                if(piece.name=="鞋" || piece.name=="裤")
                    piece.localPosition=bind[i]+Vector3.forward*(side*wave*(piece.name=="鞋" ? .24f : .12f))
                        +Vector3.up*(.07f*weight*Mathf.Max(0,side*Mathf.Cos(footsteps)));
                if(piece.name=="手" || piece.name=="袖")
                    piece.localPosition=bind[i]-Vector3.forward*(side*wave*.12f);
            }
        }

        void SpeakOnRoad(string words,float duration)
        {
            line=words;
            lineTime=duration;
        }

        void CarryFrame(Vector3 move,bool use,float dt)
        {
            Vector3 before=Hero.position;
            Walk(move,57,71,1.68f);
            Hero.forward=Vector3.forward;
            float travel=Vector3.Distance(before,Hero.position);
            pace+=travel;
            swing=Mathf.MoveTowards(swing,travel>.0001f ? 1 : 0,dt*4);
            Yoke.localRotation=AlongStreet*Quaternion.Euler(0,0,Mathf.Sin(pace*4.13f)*2.3f*swing);
            Yoke.localPosition=Shoulder+Vector3.up*(.018f*Mathf.Cos(pace*8.26f)*swing);
            var goal=new Vector3(101.43f,0,Hero.position.z-.48f);
            var next=Vector3.MoveTowards(Brother.position,goal,dt*2.16f);
            MoveBrother(next,dt);
            Brother.rotation=Quaternion.Slerp(Brother.rotation,Quaternion.Euler(0,travel>.001f ? -8:-52,0),1-Mathf.Exp(-dt*5));
            lineTime-=dt;
            var action=BasketRoute.At(journey,Hero.position.z);
            if(action==BasketAction.Unload) BeginTransfer(Transfer.Lower);
            else if(use && action==BasketAction.Offer && journey.Offer())
            {
                SpeakOnRoad("武松：他给过钱了？    武大：他给你纳的鞋底呢？",2.8f);
                Persist();
            }
            else if(use && action==BasketAction.Deliver && journey.Deliver())
            {
                pastry.gameObject.SetActive(true);
                SpeakOnRoad("鞋匠：你哥哥拿根绳子来，比这么长。满街找不出第二双。",3.5f);
                Persist();
            }
        }

        string BasketPrompt()
        {
            if(transfer==Transfer.Lift)
            {
                float t=transferTime;
                if(t>=1 && t<3) return "武大：当心，烫。";
                if(t>=5 && t<7) return "武松：倒比我想的沉。";
                if(t>=8.4f && t<11.6f) return "武松：满街都在叫，偏你这一声轻。";
                if(t>=12.7f && t<15) return "武大：那你还听得见？";
                if(t>=16.5f && t<18) return "武松：听得见。";
                return "";
            }
            if(transfer==Transfer.Lower) return journey.Offered && !journey.Delivered ?
                "武大：成，明早我来。" : "武大：往后认这道门。";
            var z=Hero.position.z;
            switch(BasketRoute.At(journey,z))
            {
                case BasketAction.Offer: return "武大：东头补鞋的，给他捎一个？\nE / A 答应送饼，或径直回家";
                case BasketAction.Deliver: return "补鞋摊    E / A 把饼搁在针线筐边";
            }
            if(lineTime>0) return line;
            if(z>=66 && z<=69) return "王婆：武大，今儿收得早！    武大：我兄弟回来了！";
            if(journey.Offered && !journey.Delivered)
                return z>65 ? "身后右边是补鞋摊。也可径直回家。" : "将饼捎给右边的补鞋匠，或直走回家。";
            return "陪哥哥走到红灯下";
        }
    }
}
#endif
