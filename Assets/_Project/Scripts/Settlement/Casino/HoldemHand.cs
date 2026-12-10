using System;
using System.Collections.Generic;
using System.Linq;

// Four-seat no-limit hold'em. Card IDs are suit * 13 + rank (deuce = 0).
internal sealed class HoldemHand
{
    internal static readonly string[] Names = { "나", "청설모", "비버", "햄스터" };
    internal readonly int[][] Hole = new int[4][];
    internal readonly List<int> Board = new();
    internal readonly int[] Stack, Paid = new int[4], StreetBet = new int[4];
    internal readonly bool[] Folded = new bool[4];
    internal readonly string[] Last = new string[4];
    internal readonly int Dealer;
    internal int Actor { get; private set; }
    internal bool Done { get; private set; }
    internal bool Showdown { get; private set; }
    internal string Result { get; private set; }
    internal string ResultDetail { get; private set; }
    internal int[] WinningFive {get;private set;}
    internal int WinningRank {get;private set;}
    internal static readonly string[] Ranks={"하이 카드","원 페어","투 페어","트리플","스트레이트","플러시","풀 하우스","포 카드","스트레이트 플러시"};
    internal const int CategoryDivisor=759375;
    internal readonly int[] Awards=new int[4];
    internal int HouseFee { get; private set; }
    internal int Pot => Paid.Sum();
    internal int ToCall => Math.Min(Stack[Actor], high - StreetBet[Actor]);
    internal int MaxRaise => Stack[Actor]-ToCall;
    internal int Unit => Math.Min(lastFullRaise,MaxRaise);
    internal bool CanRaise => MaxRaise>0 && (actedAt[Actor]<0 || high-actedAt[Actor]>=lastFullRaise) &&
        Enumerable.Range(0,4).Any(i => i != Actor && !Folded[i] && Stack[i] > 0);

    private readonly Random random;
    private readonly int[] offTable=new int[4];
    private readonly int[] deck = Enumerable.Range(0,52).ToArray();
    private readonly bool[] pending = new bool[4];
    // A short all-in alone cannot reopen raising for someone who already acted.
    private readonly int[] actedAt = {-1,-1,-1,-1};
    private int drawn, high, lastFullRaise=2;

    internal HoldemHand(int buyIn, int dealer, Random rng, int[] lastStacks=null)
    {
        random = rng;
        Dealer = dealer;
        Stack = new[] { Math.Min(buyIn,CasinoPlayDay.MaxBet), 120, 120, 120 };
        if(lastStacks!=null)
        {
            for(int seat=1;seat<4;seat++)
            {
                int funds=lastStacks[seat]>0?lastStacks[seat]:120;
                Stack[seat]=Math.Min(funds,CasinoPlayDay.MaxBet);
                offTable[seat]=funds-Stack[seat];
            }
        }
        Shuffle(deck, rng);
        for (int i=0;i<4;i++) Hole[i] = new[] { deck[i], deck[4+i] };
        drawn = 8;
        int small = (dealer+1)%4, big = (dealer+2)%4;
        Pay(small,1); Pay(big,2);
        Last[small]="스몰 블라인드"; Last[big]="빅 블라인드";
        high=2;
        ResetPending();
        Next(big);
    }

    private static void Shuffle(int[] cards, Random rng)
    {
        for (int i=cards.Length-1;i>0;i--)
        {
            int j = rng.Next(i+1);
            (cards[i],cards[j])=(cards[j],cards[i]);
        }
    }

    private void Pay(int seat,int amount)
    {
        amount=Math.Min(Stack[seat],amount);
        Stack[seat]-=amount; Paid[seat]+=amount; StreetBet[seat]+=amount;
    }

    private void ResetPending()
    {
        for(int i=0;i<4;i++) pending[i]=!Folded[i] && Stack[i]>0;
    }

    internal void Act(bool fold=false,bool raise=false,int raiseBy=0)
    {
        if(Done) return;
        int i=Actor;
        if(fold) { Folded[i]=true; Last[i]="폴드"; }
        else if(raise && CanRaise)
        {
            int increment=Math.Clamp(raiseBy,Unit,MaxRaise);
            Pay(i,ToCall+increment);
            Last[i]=Stack[i]==0?"올인":high==0?"베팅":"레이즈";
            if(increment>=lastFullRaise)lastFullRaise=increment;
            high=StreetBet[i];
            ResetPending();
        }
        else
        {
            int call=ToCall;
            Pay(i,call);
            Last[i]=Stack[i]==0?"올인":call==0?"체크":"콜";
        }
        actedAt[i]=high;
        pending[i]=false;
        Next(i);
    }

    private void Next(int previous)
    {
        int live=Enumerable.Range(0,4).Count(i=>!Folded[i]);
        if(live>1)
        {
            int funded=Enumerable.Range(0,4).Count(i=>!Folded[i] && Stack[i]>0);
            for(int n=1;n<=4;n++)
            {
                int i=(previous+n)%4;
                if(pending[i] && (funded>1 || StreetBet[i]<high)) {Actor=i;return;}
            }
            if(Board.Count<5)
            {
                drawn++; // burn before every street
                int count=Board.Count==0?3:1;
                for(int n=0;n<count;n++) Board.Add(deck[drawn++]);
                Array.Clear(StreetBet,0,4);
                for(int i=0;i<4;i++) if(!Folded[i]) Last[i]=Stack[i]==0?"올인":"";
                high=0; lastFullRaise=2;
                Array.Fill(actedAt,-1);
                ResetPending();
                Next(Dealer);
                return;
            }
        }
        Settle();
    }

    private void Settle()
    {
        Done=true;
        Showdown=Folded.Count(f=>!f)>1;
        int[] score=new int[4], awards=Awards;
        if(Showdown)
            for(int i=0;i<4;i++) if(!Folded[i]) score[i]=Rank(Hole[i].Concat(Board));
        if(Showdown)
        {
            WinningRank=score.Max();
            var cards=Hole[Array.IndexOf(score,WinningRank)].Concat(Board).ToArray();
            for(int a=0;a<6 && WinningFive==null;a++)
                for(int b=a+1;b<7;b++)
                {
                    var five=cards.Where((card,index)=>index!=a && index!=b).ToArray();
                    if(Rank(five)==WinningRank){WinningFive=five;break;}
                }
        }
        ResultDetail=Showdown?string.Join("   ·   ",Enumerable.Range(0,4).Where(i=>!Folded[i]).Select(i=>Names[i]+" "+Ranks[score[i]/CategoryDivisor])):"다른 플레이어가 모두 폴드했습니다.";
        int previous=0, contested=0;
        int feeOffset=CasinoRake.DrawOffset(random);
        foreach(int level in Paid.Where(p=>p>0).Distinct().OrderBy(p=>p))
        {
            var contributors=Enumerable.Range(0,4).Where(i=>Paid[i]>=level).ToArray();
            int amount=(level-previous)*contributors.Length;
            previous=level;
            if(contributors.Length==1)
            {
                awards[contributors[0]]+=amount;
                continue;
            }
            // Use the same rounding offset across the whole hand so splitting the pot
            // into side pots cannot change the total fee.
            contested+=amount;
            int cumulativeFee=(int)CasinoRake.Fee(contested,feeOffset);
            amount-=cumulativeFee-HouseFee;
            HouseFee=cumulativeFee;
            var eligible=contributors.Where(i=>!Folded[i]).ToArray();
            if(eligible.Length==0) eligible=contributors;
            int best=eligible.Max(i=>score[i]);
            var winners=eligible.Where(i=>score[i]==best).OrderBy(i=>(i-Dealer+3)%4).ToArray();
            for(int n=0;n<winners.Length;n++) awards[winners[n]]+=amount/winners.Length+(n<amount%winners.Length?1:0);
        }
        for(int i=0;i<4;i++) Stack[i]=(int)Math.Min(int.MaxValue,(long)Stack[i]+awards[i]+offTable[i]);
        Result=string.Join("   ·   ",Enumerable.Range(0,4).Where(i=>awards[i]>0).Select(i=>Names[i]+" +"+awards[i]));
    }

    // Rank the best five out of up to seven cards. Base 15 preserves kicker order.
    internal static int Rank(IEnumerable<int> cards)
    {
        int[] ranks=new int[15], masks=new int[4], suits=new int[4];
        int mask=0;
        foreach(int card in cards)
        {
            int r=card%13+2, s=card/13;
            ranks[r]++; suits[s]++; masks[s]|=1<<r; mask|=1<<r;
        }
        static int Straight(int m)
        {
            if((m & (1<<14))!=0) m|=2;
            for(int hi=14;hi>=5;hi--) if(((m>>(hi-4))&31)==31)return hi;
            return 0;
        }
        static int Pack(int category,params int[] values)
        {
            for(int i=0;i<5;i++) category=category*15+(i<values.Length?values[i]:0);
            return category;
        }
        var order=Enumerable.Range(2,13).Where(r=>ranks[r]>0).OrderByDescending(r=>ranks[r]).ThenByDescending(r=>r).ToArray();
        int flush=Array.FindIndex(suits,v=>v>=5);
        if(flush>=0 && Straight(masks[flush])>0) return Pack(8,Straight(masks[flush]));
        if(ranks[order[0]]==4)return Pack(7,order[0],order[1]);
        if(ranks[order[0]]==3 && ranks[order[1]]>=2)return Pack(6,order[0],order[1]);
        if(flush>=0)return Pack(5,Enumerable.Range(2,13).Reverse().Where(r=>(masks[flush]&(1<<r))!=0).Take(5).ToArray());
        if(Straight(mask)>0)return Pack(4,Straight(mask));
        if(ranks[order[0]]==3)return Pack(3,order[0],order[1],order[2]);
        if(ranks[order[0]]==2 && ranks[order[1]]==2)
            return Pack(2,order[0],order[1],order.Skip(2).Max());
        if(ranks[order[0]]==2)return Pack(1,order.Take(4).ToArray());
        return Pack(0,order.Take(5).ToArray());
    }

    internal void PlayBot()
    {
        // Sample unknown cards from this seat's perspective; opponents' actual cards stay hidden.
        int i=Actor;
        var pool=Enumerable.Range(0,52).Except(Board).Except(Hole[i]).ToArray();
        int rivals=Folded.Count(f=>!f)-1;
        double equity=0;
        const int trials=48;
        for(int t=0;t<trials;t++)
        {
            Shuffle(pool,random);
            var board=Board.Concat(pool.Take(5-Board.Count)).ToArray();
            int mine=Rank(board.Concat(Hole[i])), ties=1, k=5-Board.Count;
            for(int j=0;j<rivals;j++)
            {
                int other=Rank(board.Concat(new[]{pool[k++],pool[k++]}));
                if(other>mine){ties=0;break;}
                if(other==mine)ties++;
            }
            if(ties>0)equity+=1.0/ties;
        }
        equity/=trials;
        double odds=(double)ToCall/Math.Max(1,Pot+ToCall);
        double margin=i==1?.10:i==2?.02:.06;
        bool bluff=random.NextDouble()<(i==2?.12:.035);
        bool raise=CanRaise && (equity>.50+margin || bluff);
        int sizing=equity>.85 && random.NextDouble()<.3 ? MaxRaise : (int)(Pot*(i==2?.85:.45));
        Act(!raise && ToCall>0 && equity+random.NextDouble()*.09<odds+margin,raise,sizing);
    }
}
