using BossRush;

internal static class DrillTests
{
    internal static void Run()
    {
        string metrics,reason;
        Program.Check(MyriadDrillJudges.Assembly(28,48,48,16,140,140,4,out metrics,out reason),"assembled");
        Program.Check(!MyriadDrillJudges.Assembly(28,48,48,16,140,140,3,out metrics,out reason),"shared graph");
        Program.Check(!MyriadDrillJudges.Assembly(28,48,48,16,139,140,4,out metrics,out reason),"missing house");
        Program.Check(!MyriadDrillJudges.Roster(111,11,0,0,111,out metrics,out reason),"missing chief");
        Program.Check(!MyriadDrillJudges.Roster(111,12,17,0,111,out metrics,out reason),"too many active");
        Program.Check(!MyriadDrillJudges.Board(112,111,94,94,out metrics,out reason),"inverse");
        Program.Check(!MyriadDrillJudges.Board(112,112,94,93,out metrics,out reason),"closed doorway");
        int checkedPairs=0,longest=0;
        foreach (var board in new[] { new MyriadGrid(),MyriadGrid.DealSafe(new System.Random(1227),0,true),
            MyriadGrid.DealSafe(new System.Random(90721),0,false) })
            for (int i=0;i<48;i++) for (int j=0;j<48;j++)
            {
                var moves=MyriadDrillJudges.Bring(board,i,j);
                if (i==j) { Program.Check(moves==null,"same house");continue; }
                if (moves==null)
                {
                    for (int side=1;side<=8;side<<=1)
                        Program.Check((board.Doors(i)&side)==0 || (board.Doors(j)&(side<4?side<<2:side>>2))==0,"missed legal pairing");
                    moves=MyriadDrillJudges.Bring(board,i,j,false);
                    Program.Check(moves!=null,"cannot stage outside door");
                    var outside=board.Copy();
                    foreach (var step in moves) outside.Shift(step);
                    Program.Check(MyriadGrid.Touching(outside.CellOf(i),outside.CellOf(j)),"outside door");
                    ++checkedPairs;
                    continue;
                }
                var copy=board.Copy();
                foreach (var move in moves)
                {
                    Program.Check(System.Math.Abs(move.Steps)<=2,"move too far");
                    copy.Shift(move);
                    Program.Check(copy.CellOf(i)==board.CellOf(i),"player moved");
                }
                bool door=false;
                for (int side=1;side<=8;side<<=1)
                    door|=copy.LinkedRoom(i,side)==j && copy.LinkedRoom(j,side<4?side<<2:side>>2)==i;
                Program.Check(door,"closed door "+i+" "+j);
                if (moves.Length>longest) longest=moves.Length;
                ++checkedPairs;
            }
        System.Console.WriteLine("F3 door checks="+checkedPairs+" longest="+longest);
    }
}
