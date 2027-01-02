using Xingzhe.Player;
namespace Xingzhe.Arena {
 // Fixed distance sparring only. The mission supplies its own hit resolution.
 public sealed class RoadDrill {
    static readonly PlayerAttackCatalog table=new PlayerAttackCatalog();
    public RoadMove Move {get;private set;}
    public int Frame {get;private set;}
    public int Hits {get;private set;}
    public int Damage {get;private set;}
    public int Freeze {get;private set;}
    public int Enemy {get;private set;}=-1;
    public int Stun {get;private set;}=-1;
    int queued;
    void Start(RoadMove m){Move=m;Frame=0;queued=0;}
    void Hit(int amount,int pause){
        Hits++;Damage+=amount;Freeze=pause;Stun=0;Enemy=-1;
    }
    public void Tick(bool punch,bool evade,bool guard,bool cue){
        if(punch)queued=12;
        if(Freeze>0){Freeze--;return;}
        Frame++;
        if(Stun>=0 && ++Stun>=22)Stun=-1;
        if(Enemy>=0 && ++Enemy>=46)Enemy=-1;
        if(cue && Enemy<0 && Stun<0)Enemy=0;
        int m=(int)Move;
        if(m>=1 && m<=3){
            var a=table[(PlayerMove)m];
            if(Frame==a.StartupFrames)Hit((int)a.Damage,a.HitstopFrames);
            if(Frame>=a.CancelWindowFrame && evade)Start(RoadMove.Dodge);
            else if(Frame>=a.CancelWindowFrame && queued>0 && m<3)Start((RoadMove)(m+1));
            else if(Frame>=a.TotalFrames)Start(RoadMove.Ready);
        }else if(Move==RoadMove.Counter && Frame==7)Hit(35,8);
        else if((Move==RoadMove.Block && Frame>=12)||(Move==RoadMove.Hurt && Frame>=24)
             ||(Move==RoadMove.Counter && Frame>=26)||(Move==RoadMove.Dodge && Frame>=26)
             ||(Move==RoadMove.Guard && !guard))Start(RoadMove.Ready);
        if(Move==RoadMove.Ready||Move==RoadMove.Guard){
            if(evade)Start(RoadMove.Dodge);
            else if(queued>0)Start(RoadMove.Jab);
            else if(guard && Move!=RoadMove.Guard)Start(RoadMove.Guard);
        }
        if(Enemy==24 && !(Move==RoadMove.Dodge && Frame>=3 && Frame<=16)){
            if(Move==RoadMove.Guard)Start(Frame<=7?RoadMove.Counter:RoadMove.Block);
            else Start(RoadMove.Hurt);
            Freeze=3;
        }
        if(queued>0)queued--;
    }
 }
}
