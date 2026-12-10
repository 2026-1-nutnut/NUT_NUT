using System;
using System.Collections.Generic;

// Each column has a fixed physical strip. Row 1 is the symbol on the stop.
internal sealed class AcornSlotRun
{
    internal const int Columns=5, Rows=3, StripLength=16;
    internal static readonly string[] Symbols={"도토리","버섯","단풍잎","밤","종","보석","일곱"};
    internal static readonly int[] Values={1,2,3,4,6,9,15};
    // Every consecutive horizontal, vertical, or diagonal line of three or more pays once.
    private static readonly int[,] Directions={{1,0},{0,1},{1,1},{1,-1}};
    private static readonly int[,] Strips={
        {0,0,0,2,4,3,2,1,5,2,0,3,1,6,4,1},
        {1,0,3,2,0,5,1,4,0,6,2,1,3,0,2,4},
        {2,4,0,1,3,2,1,0,6,3,0,4,1,5,0,2},
        {3,2,0,1,6,0,4,2,1,5,0,3,2,4,0,1},
        {0,5,2,0,1,1,1,0,6,4,2,0,4,3,3,2}};
    internal readonly int[] Stops={2,5,8,11,14};
    internal readonly List<int[]> Lines=new();
    internal long Progress {get;private set;}
    internal const int SpinsPerRound=5;
    internal int Deadline {get;private set;}=1;
    internal int Round {get;private set;}=1;
    internal int Spins {get;private set;}=SpinsPerRound;
    internal long Payout {get;private set;}
    internal int Goal=>36+(Deadline-1)*24;
    internal bool BetweenRounds {get;private set;}
    internal bool Failed {get;private set;}

    internal static int Symbol(int col,int stop)=>Strips[col,(stop%StripLength+StripLength)%StripLength];
    internal int At(int x,int y)=>Symbol(x,Stops[x]+y-1);

    internal void Draw(Random random,int stake)
    {
        if(Spins<=0 || Failed || stake<=0)throw new InvalidOperationException("Round is not spinning.");
        for(int i=0;i<Columns;i++)Stops[i]=random.Next(StripLength);
        Spins--;Lines.Clear();Payout=0;
        for(int y=0;y<Rows;y++)
            for(int x=0;x<Columns;x++)
                for(int dir=0;dir<4;dir++)ScoreLine(x,y,Directions[dir,0],Directions[dir,1]);
        Payout*=stake;
        Progress+=Payout;
        BetweenRounds=Spins==0;
    }

    internal static int LineMultiplier(int length)=>length==3?3:length==4?8:20;

    private static bool InBounds(int x,int y)=>x>=0 && x<Columns && y>=0 && y<Rows;
    private void ScoreLine(int x,int y,int dx,int dy)
    {
        int symbol=At(x,y);
        if(InBounds(x-dx,y-dy) && At(x-dx,y-dy)==symbol)return;
        int length=1;
        while(InBounds(x+length*dx,y+length*dy) && At(x+length*dx,y+length*dy)==symbol)length++;
        if(length<3)return;
        int[] cells=new int[length];
        for(int i=0;i<length;i++)cells[i]=(y+i*dy)*Columns+x+i*dx;
        Lines.Add(cells);
        Payout+=Values[symbol]*LineMultiplier(length);
    }

    internal void Advance()
    {
        if(!BetweenRounds || Failed)return;
        if(Round==3)
        {
            if(Progress<Goal){Failed=true;return;}
            Progress=0;Deadline++;Round=1;
        }
        else Round++;
        Spins=SpinsPerRound;
        Lines.Clear();
        Payout=0;
        BetweenRounds=false;
    }
}
