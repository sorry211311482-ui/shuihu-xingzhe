namespace Xingzhe.Progression
{
    public sealed partial class YangguJourney
    {
        public bool Departed { get; private set; }
        public int Posts { get; private set; }
        public bool Finished { get; private set; }
        int taken;
        bool practice;
        internal bool HighwayPractice => practice;
        int RewardedPosts => practice ? Highway.Count : Posts;
        public bool Saber => (taken&1)!=0;
        public bool Available(int index)=>!practice && index>=0 && index<Posts && (taken&(1<<index))==0;

        internal YangguJourney CreateHighwayPractice()
        {
            var run = Load(Save(), PlayerSaveData.FromJson(Chapters.ToJson()));
            run.practice = true;
            run.Posts = 0;
            run.Finished = false;
            return run;
        }

        public bool Depart()
        {
            if(StreetStep!=Street.Warrant || Fighting || Finished) return false;
            Departed=true;
            return true;
        }
        public bool Secure(int index)
        {
            if(!Departed || index!=Posts || Posts>=Highway.Count) return false;
            Posts++;
            return true;
        }
        public bool Collect(int index)
        {
            if(!Available(index)) return false;
            taken|=1<<index;
            if(index==1) state|=State.Staff;
            return true;
        }
        public bool Finish()
        {
            if(Posts!=Highway.Count || Finished) return false;
            Finished=true;
            return true;
        }
        public string Save()=>!Departed ? Legacy() :
            $"2|{Legacy().Substring(2)}|{Posts}|{taken}|{(Finished?1:0)}"+(ranks==0?"":"|"+ranks);

        static YangguJourney LoadHighway(string value, PlayerSaveData previous)
        {
            var fields=value.Split('|');
            if((fields.Length!=5 && fields.Length!=6) || !int.TryParse(fields[2],out int posts) || posts<0 || posts>Highway.Count ||
               !int.TryParse(fields[3],out int items) || items<0 || items>=(1<<posts) ||
               (fields[4]!="0" && (fields[4]!="1" || posts!=Highway.Count))) return Load("",previous);
            var j=Load("1|"+fields[1],previous);
            if(!j.Depart() || ((items&2)!=0 && !j.HasStaff)) return Load("",previous);
            j.Posts=posts;
            if(fields.Length==6 && (!int.TryParse(fields[5],out j.ranks) || j.ranks<0 || j.ranks>=27 ||
               j.Points<0 || (j.Rank(2)>0 && !j.HasStaff))) return Load("",previous);
            j.taken=items;
            j.Finished=fields[4]=="1";
            return j;
        }
    }
}
