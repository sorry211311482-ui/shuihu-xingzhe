#if UNITY_5_3_OR_NEWER
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Xingzhe.Arena {
 public sealed class RoadPractice:MonoBehaviour {
    public Transform hero,rival;
    public Camera lens;
    public RoadDrill drill=new RoadDrill();
    RoadPose player,enemy;
    float time,acc;
    int beat;
    bool jab,dodge,cue,auto;
    Vector3 center;
    Font font;
    public void Init(){
        center=new Vector3(100,0,48);
        player=new RoadPose(hero);enemy=new RoadPose(rival);
        Draw();
    }
    void Start(){
        font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Microsoft YaHei","Arial"},20);
        Init();
    }
    public void Step(bool punch,bool slip,bool guard,bool attack){
        if(drill.Freeze==0)time+=1f/60;
        drill.Tick(punch,slip,guard,attack);
        Draw();
    }
    void Draw(){
        int a=drill.Enemy,s=drill.Stun;
        float j=s<0?0:Mathf.Sin(Mathf.PI*s/22);
        float ds=drill.Move==RoadMove.Dodge?Mathf.Sin(Mathf.PI*drill.Frame/26):0;
        hero.SetPositionAndRotation(center+new Vector3(-.455f-.12f*ds,0,-.29f*ds),Quaternion.Euler(0,90,0));
        rival.SetPositionAndRotation(center+new Vector3(.455f+.15f*j,0,0),Quaternion.Euler(0,-90,0));
        player.Sample(drill.Move,drill.Frame,time);
        enemy.Sample(s>=0?RoadMove.Hurt:a>=0?RoadMove.Windup:RoadMove.Ready,s>=0?s:a,time+.6f);
        lens.transform.position=center+new Vector3(-.52f,1.31f,-4.5f);
        lens.transform.LookAt(center+Vector3.up*.96f);
        lens.fieldOfView=29;
    }
    void Update(){
        bool guard=false;
#if ENABLE_INPUT_SYSTEM
        var k=Keyboard.current;if(k==null)return;
        jab|=k.jKey.wasPressedThisFrame;dodge|=k.spaceKey.wasPressedThisFrame;
        cue|=k.tKey.wasPressedThisFrame;guard=k.kKey.isPressed;
        if(k.rKey.wasPressedThisFrame)auto=!auto;
#elif ENABLE_LEGACY_INPUT_MANAGER
        jab|=Input.GetKeyDown(KeyCode.J);dodge|=Input.GetKeyDown(KeyCode.Space);
        cue|=Input.GetKeyDown(KeyCode.T);guard=Input.GetKey(KeyCode.K);
        if(Input.GetKeyDown(KeyCode.R))auto=!auto;
#endif
        acc+=Time.deltaTime;
        while(acc>=1f/60){
            Step(jab,dodge,guard,cue||(auto&&beat++%108==0));
            jab=dodge=cue=false;acc-=1f/60;
        }
    }
    void OnGUI(){
        var style=new GUIStyle(GUI.skin.box){font=font,fontSize=Mathf.Clamp(Screen.width/65,12,24),alignment=TextAnchor.MiddleCenter};
        GUI.Box(new Rect(0,0,Screen.width,40),"校场  ·  命中 "+drill.Hits+"   伤害 "+drill.Damage+"     "+(drill.Enemy>=0&&drill.Enemy<24?"对手起手":auto?"自动对练":"手动对练"),style);
        GUI.Box(new Rect(0,Screen.height-42,Screen.width,42),"J 连击    空格 侧闪    K 格挡 / 迎击    T 对手出拳    R 自动对练",style);
    }
 }
}
#endif
