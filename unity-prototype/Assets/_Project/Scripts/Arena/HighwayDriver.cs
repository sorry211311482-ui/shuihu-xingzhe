#if UNITY_5_3_OR_NEWER
using UnityEngine;
using Xingzhe.Progression;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Xingzhe.Arena
{
    public sealed partial class JingyanggangDriver
    {
        public HighwayView Route;
        Highway highway;
        YangguJourney original;
        bool queuedHit,queuedRoll,rehearsal;
        float accumulator;
        internal bool TemporaryHighway => TownPreview || rehearsal;
        public void PreviewHighway()
        {
            if(!TownPreview)return;
            journey=YangguJourney.Load("1|4155");
            journey.ClaimStaff();
            BeginHighway();
        }
        void BeginHighway(bool practice = false)
        {
            if(!Route)return;
            if(practice)
            {
                original ??= journey;
                journey = original.CreateHighwayPractice();
                rehearsal = true;
            }
            if(!journey.Departed && !journey.Depart())return;
            road=Road.Highway;
            attack=dodge=queuedHit=queuedRoll=false;
            accumulator=0;
            highway=new Highway(journey);
            Route.gameObject.SetActive(true);
            Route.Begin(this,highway,font);
            Hero.position=Route.World(highway.X,journey.Finished ? Highway.Exit : highway.Z);
            Hero.forward=Vector3.forward;
            if (!journey.Finished) SyncHighway();
            else Route.SaveWarning = unsaved;
        }
        void SyncHighway()
        {
            RefreshKit();
            if(!TemporaryHighway)Persist();
            Route.SaveWarning=unsaved && !TemporaryHighway;
        }
        void HighwayFrame(Vector3 move,bool use,bool more,bool retry)
        {
            bool guard=false;
#if ENABLE_INPUT_SYSTEM
            guard=Mouse.current?.rightButton.isPressed==true || Keyboard.current?.fKey.isPressed==true ||
                Gamepad.current?.leftShoulder.isPressed==true;
#elif ENABLE_LEGACY_INPUT_MANAGER
            guard=Input.GetMouseButton(1)||Input.GetKey(KeyCode.F);
#endif
            bool bag=false,upgrade=false,focus=false,cycle=false;
            int pick=-1;
#if ENABLE_INPUT_SYSTEM
            var keyboard=Keyboard.current;
            if(keyboard!=null){
                bag=keyboard.bKey.wasPressedThisFrame;
                upgrade=keyboard.rKey.wasPressedThisFrame;
                focus=keyboard.qKey.wasPressedThisFrame;
                cycle=keyboard.tabKey.wasPressedThisFrame;
                for(int i=0;i<4;i++)if(keyboard[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)pick=i;
            }
            focus|=Mouse.current?.middleButton.wasPressedThisFrame==true;
            focus|=Gamepad.current?.rightStickButton.wasPressedThisFrame==true;
            cycle|=Gamepad.current?.rightShoulder.wasPressedThisFrame==true;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bag=Input.GetKeyDown(KeyCode.B);upgrade=Input.GetKeyDown(KeyCode.R);
            focus=Input.GetKeyDown(KeyCode.Q)||Input.GetMouseButtonDown(2);
            cycle=Input.GetKeyDown(KeyCode.Tab);
            for(int i=0;i<4;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)))pick=i;
#endif
            bool wasOpen=Route.BagOpen;
            if(Route.Inventory(bag,pick,use,upgrade))SyncHighway();
            if(wasOpen||Route.BagOpen){queuedHit=queuedRoll=false;return;}
            if(focus)highway.ToggleLock();
            if(cycle)highway.NextTarget();
            DriveHighway(move,use,more,retry,guard,Time.deltaTime);
        }
        void DriveHighway(Vector3 move,bool use,bool more,bool retry,bool guard,float seconds)
        {
            var h=highway;
            if(h.Hp==0 || journey.Finished){
                if(retry){
                    if(journey.Finished)BeginHighway(practice: true);
                    else {h.Retry();Route.ResetActors(restoreJars:true);queuedHit=queuedRoll=false;}
                }else if(use && rehearsal){
                    Route.Leave();
                    journey=original;
                    original=null;
                    rehearsal=false;
                    BeginHighway();
                }else if(use && journey.Finished && !TownPreview){
                    ContinueMainline();
                }else if((use && (h.Hp==0 || TownPreview)) || (more && journey.Finished && !TemporaryHighway)){
                    Route.Leave();
                    road=Road.Kit;
                    EnterTown(20);
                    RefreshKit();
                    tracking=false;
                }
                return;
            }
            if(use && !h.Active && h.Swing==0 && h.Evade==0){
                if(h.Z>=Highway.Exit-2 && journey.Finish()){SyncHighway();return;}
                if(Route.Interact())SyncHighway();
            }
            if(more && h.Swing==0 && h.Hurt==0 && h.Evade==0){
                if(journey.Staff)journey.EquipStaff();
                else if(journey.Blade){
                    if(journey.HasStaff)journey.EquipStaff();
                    else journey.EquipBlade();
                }else journey.EquipBlade();
                SyncHighway();
            }
            int before=journey.Posts,wave=h.Wave;
            queuedHit|=attack;queuedRoll|=dodge;
            accumulator+=Mathf.Min(seconds,.1f);
            while(accumulator>=1f/60){
                accumulator-=1f/60;
                h.Tick(move.x,move.z,queuedHit,queuedRoll,guard);
                queuedHit=queuedRoll=false;
                if(wave!=h.Wave && before==journey.Posts) Route.SpawnWave();
                wave=h.Wave;
                if(before!=journey.Posts){
                    Route.ResetActors();
                    SyncHighway();
                    break;
                }
            }
            Hero.position=Route.World(h.X,h.Z);
            var direction=new Vector3(h.FaceX,0,h.FaceZ);
            if(direction.sqrMagnitude>.001f)Hero.forward=direction;
            Route.SaveWarning=unsaved;
        }
    }
}
#endif
