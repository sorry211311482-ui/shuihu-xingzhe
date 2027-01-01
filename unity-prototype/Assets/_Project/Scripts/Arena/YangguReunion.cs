#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        readonly Reunion reunion=new Reunion();
        Vector3 startAt, initialCamera;
        Quaternion startFacing, initialRotation;
        ReunionLook gaze;
        Camera lens;
        float initialFov;
        Canvas titles;
        Text dialogue;

        void BeginReunion()
        {
            if(!reunion.Begin(journey)) return;
            gaze=Hero.gameObject.AddComponent<ReunionLook>();
            gaze.Bind(Hero);
            startAt=Hero.position;
            startFacing=Hero.rotation;
            initialCamera=View.position;
            initialRotation=View.rotation;
            lens=View.GetComponent<Camera>();
            initialFov=lens.fieldOfView;
            titles=new GameObject("两声二郎",typeof(RectTransform)).AddComponent<Canvas>();
            titles.transform.SetParent(transform,false);
            titles.renderMode=RenderMode.ScreenSpaceCamera;
            titles.worldCamera=lens;
            titles.planeDistance=lens.nearClipPlane+.15f;
            var scale=titles.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.matchWidthOrHeight=.5f;
            dialogue=Title(0,.13f,31,TextAnchor.MiddleCenter);
            var skip=Title(.75f,.92f,18,TextAnchor.MiddleRight);
            skip.text="Enter / Start   跳过";
            skip.color=new Color(1,.89f,.66f);
            DrawReunion();
        }

        Text Title(float left,float height,int size,TextAnchor align)
        {
            var text=new GameObject("字幕",typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(titles.transform,false);
            text.rectTransform.anchorMin=new Vector2(left,height);
            text.rectTransform.anchorMax=new Vector2(left==0 ? 1 : .96f,height);
            text.rectTransform.sizeDelta=new Vector2(0,72);
            text.font=font;
            text.fontSize=size;
            text.alignment=align;
            text.raycastTarget=false;
            var outline=text.gameObject.AddComponent<Outline>();
            outline.effectDistance=new Vector2(1.5f,-1.5f);
            outline.effectColor=new Color(.03f,.02f,.01f,.94f);
            return text;
        }

        void TickReunion(float dt,bool skip)
        {
            attack=dodge=false;
            if(!reunion.Step(journey,dt,skip))
            {
                DrawReunion();
                return;
            }
            gaze.enabled=false;
            Destroy(gaze);
            titles.gameObject.SetActive(false);
            Destroy(titles.gameObject);
            lens.fieldOfView=initialFov;
            tracking=false;
            EnterStreet();
            Persist();
            Follow();
        }

        void DrawReunion()
        {
            float t=reunion.Time;
            gaze.Seconds=t;
            float Blend(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            var end=new Vector3(100,0,57);
            var brother=Brother.position;
            var stop=end-Vector3.forward*.65f;
            Hero.position=Vector3.Lerp(startAt,stop,Blend(0,2.6f))+Vector3.forward*(.65f*Blend(6.4f,7.6f));
            var face=Quaternion.LookRotation(brother-Hero.position);
            Hero.rotation=Quaternion.Slerp(Quaternion.Slerp(startFacing,Quaternion.identity,Blend(0,.8f)),face,Blend(5.45f,6.3f)-Blend(18.4f,20));
            Brother.rotation=Quaternion.Slerp(Quaternion.Euler(0,180,0),Quaternion.LookRotation(Hero.position-brother),Blend(3,6)-Blend(18.4f,20));
            dialogue.text=reunion.Subtitle;
            Vector3 hero=Hero.position;
            Vector3 eyes=hero+Vector3.up*1.62f;
            Vector3 other=brother+Vector3.up*1.19f;
            Vector3 pos, focus;
            float fov;
            if(t<2.6f)
            {
                float k=Blend(0,2.6f);
                View.position=Vector3.Lerp(initialCamera,stop+new Vector3(-.58f,1.64f,-1.85f),k);
                View.rotation=Quaternion.Slerp(initialRotation,Quaternion.LookRotation(new Vector3(.21f,-.06f,1)),k);
                lens.fieldOfView=Mathf.Lerp(initialFov,40,k);
                return;
            }
            if(t<5.6f)
            {
                pos=hero+new Vector3(1.12f,1.61f,1.18f-.29f*Blend(2.6f,5.6f));
                focus=eyes+Vector3.up*.01f;
                fov=29;
            }
            else if(t<8.4f)
            {
                pos=hero+new Vector3(-.21f,1.7f,-1.22f);
                focus=Vector3.Lerp(eyes,other,.64f+.22f*Blend(5.6f,7));
                fov=38;
            }
            else if(t<10.3f || (t>=12.9f && t<15.9f) || (t>=17.8f && t<18.9f))
            {
                pos=hero+new Vector3(1.34f,1.47f,-.18f);
                focus=eyes+Vector3.right*.09f-Vector3.up*.06f;
                fov=34;
            }
            else
            {
                pos=end+new Vector3(.58f,1.45f,-2.76f+.42f*Blend(10.3f,12.9f));
                focus=Vector3.Lerp(eyes,other,.53f)-Vector3.up*.22f;
                fov=35;
            }
            float exit=Blend(18.9f,20);
            View.position=Vector3.Lerp(pos,end+new Vector3(.68f,1.82f,-3.12f),exit);
            View.rotation=Quaternion.Slerp(Quaternion.LookRotation(focus-pos),Quaternion.LookRotation(new Vector3(-.025f,-.117f,1)),exit);
            lens.fieldOfView=Mathf.Lerp(fov,initialFov,exit);
        }
    }
}
#endif
