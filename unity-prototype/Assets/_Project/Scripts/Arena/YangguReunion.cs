#if UNITY_5_3_OR_NEWER
using UnityEngine;
using UnityEngine.UI;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        readonly Reunion reunion=new Reunion();
        ReunionLook performance;
        Canvas titles;
        Text dialogue;

        // Cache the bind pose before the first locomotion LateUpdate.
        void Awake()
        {
            if(Hero) performance=new ReunionLook(this);
        }

        void BeginReunion()
        {
            if(!reunion.Begin(journey)) return;
            var lens=View.GetComponent<Camera>();
            if(performance==null) performance=new ReunionLook(this);
            performance.Begin(lens);
            titles=CreateOverlay(lens,"两声二郎");
            dialogue=Title(titles,0,.13f,31,TextAnchor.MiddleCenter);
            var skip=Title(titles,.75f,.92f,18,TextAnchor.MiddleRight);
            skip.text="Enter / Start   跳过";
            skip.color=new Color(1,.89f,.66f);
            DrawReunion();
        }

        Canvas CreateOverlay(Camera lens,string label)
        {
            var titles=new GameObject(label,typeof(RectTransform)).AddComponent<Canvas>();
            titles.transform.SetParent(transform,false);
            titles.renderMode=RenderMode.ScreenSpaceCamera;
            titles.worldCamera=lens;
            titles.planeDistance=lens.nearClipPlane+.15f;
            var scale=titles.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720);
            scale.matchWidthOrHeight=.5f;
            return titles;
        }

        Text Title(Canvas titles,float left,float height,int size,TextAnchor align)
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
            performance.End();
            titles.gameObject.SetActive(false);
            Destroy(titles.gameObject);
            tracking=false;
            EnterStreet();
            Persist();
            Follow();
        }

        void DrawReunion()
        {
            performance.Frame(reunion.Time);
            dialogue.text=reunion.Subtitle;
        }
    }
}
#endif
