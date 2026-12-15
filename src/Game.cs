using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Text.Json.Serialization;
namespace TileGarden;

public record Tile(int Id,int X,int Y,int Z,int Face);
public record Move(int A,int B);
public record HintResult(string Status,List<Move> Path,int Nodes);
public class Game
{
    public int Version {get;set;}=1;
    public int Layout {get;set;}
    public int Seed {get;set;}
    public List<Tile> Tiles {get;set;}=[];
    public List<Move> Solution {get;set;}=[];
    public List<Move> History {get;set;}=[];
    public List<Move> Redo {get;set;}=[];
    public double Seconds {get;set;}
    public int Hints {get;set;}
    public bool Started {get;set;}
    public bool WonRecorded {get;set;}
    [JsonIgnore] public BigInteger Mask {get {var m=(BigInteger.One<<Tiles.Count)-1;foreach(var p in History)m&=~((BigInteger.One<<p.A)|(BigInteger.One<<p.B));return m;}}
    [JsonIgnore] public int Remaining=>Tiles.Count-2*History.Count;
}
public sealed class Board
{
    public readonly List<Tile> Tiles;
    public readonly BigInteger[] Bits,Covers;
    readonly int[] left,right;
    public Board(List<Tile> tiles)
    {
        Tiles=tiles;Bits=tiles.Select(x=>BigInteger.One<<x.Id).ToArray();Covers=new BigInteger[tiles.Count];left=new int[tiles.Count];right=new int[tiles.Count];
        foreach(var t in tiles){left[t.Id]=tiles.FindIndex(x=>x.Z==t.Z&&x.Y==t.Y&&x.X==t.X-1);right[t.Id]=tiles.FindIndex(x=>x.Z==t.Z&&x.Y==t.Y&&x.X==t.X+1);foreach(var above in tiles.Where(x=>x.X==t.X&&x.Y==t.Y&&x.Z>t.Z))Covers[t.Id]|=Bits[above.Id];}
    }
    public BigInteger Full=>(BigInteger.One<<Tiles.Count)-1;
    public bool Present(BigInteger mask,int id)=>id>=0&&id<Tiles.Count&&(mask&Bits[id])!=0;
    public bool Free(BigInteger mask,int id)=>Present(mask,id)&&(mask&Covers[id])==0&&(!Present(mask,left[id])||!Present(mask,right[id]));
    public bool Legal(BigInteger mask,Move pair)=>pair.A!=pair.B&&Free(mask,pair.A)&&Free(mask,pair.B)&&Tiles[pair.A].Face==Tiles[pair.B].Face;
    public BigInteger Remove(BigInteger mask,Move pair)=>mask&~(Bits[pair.A]|Bits[pair.B]);
    public List<Move> Pairs(BigInteger mask)
    {
        var pairs=new List<Move>();var free=Tiles.Where(t=>Free(mask,t.Id)).GroupBy(t=>t.Face);
        foreach(var group in free){var ids=group.Select(x=>x.Id).ToArray();for(int a=0;a<ids.Length;a++)for(int b=a+1;b<ids.Length;b++)pairs.Add(new(ids[a],ids[b]));}return pairs;
    }
}
public static class Engine
{
    public static readonly string[] LayoutNames=["庭院 · 72 张","长廊 · 80 张","叠山 · 108 张"];
    public static List<Tile> Layout(int kind)
    {
        var tiles=new List<Tile>();void Layer(int z,int x,int y,int width,int height){for(int row=y;row<y+height;row++)for(int col=x;col<x+width;col++)tiles.Add(new(tiles.Count,col,row,z,0));}
        switch(kind){case 0:Layer(0,0,1,10,6);Layer(1,2,3,6,2);break;case 1:Layer(0,1,0,8,8);Layer(1,3,2,4,4);break;case 2:Layer(0,0,0,10,8);Layer(1,2,2,6,4);Layer(2,4,3,2,2);break;default:throw new ArgumentOutOfRangeException(nameof(kind));}return tiles;
    }
    public static Game Create(int kind,int seed)
    {
        if(seed<0)throw new ArgumentOutOfRangeException(nameof(seed));
        var tiles=Layout(kind);var board=new Board(tiles);var rng=new Random(seed);var mask=board.Full;var order=new List<Move>();
        // Each level has an even tile count. At its highest remaining level there are
        // always at least two free ends. Cross-row pairing avoids mirrored face layouts.
        while(mask!=0){int top=tiles.Where(t=>board.Present(mask,t.Id)).Max(t=>t.Z);var free=tiles.Where(t=>t.Z==top&&board.Free(mask,t.Id)).Select(t=>t.Id).ToList();if(free.Count<2)throw new InvalidOperationException("布局没有可验证的生成顺序。");int a=rng.Next(free.Count),first=free[a];free.RemoveAt(a);var pair=new Move(first,free[rng.Next(free.Count)]);order.Add(pair);mask=board.Remove(mask,pair);}
        int faces=tiles.Count/4;var deck=Enumerable.Range(0,tiles.Count/2).Select(i=>i%faces).ToArray();for(int i=deck.Length-1;i>0;i--){int j=rng.Next(i+1);(deck[i],deck[j])=(deck[j],deck[i]);}
        for(int i=0;i<order.Count;i++){var p=order[i];tiles[p.A]=tiles[p.A] with{Face=deck[i]};tiles[p.B]=tiles[p.B] with{Face=deck[i]};}
        var game=new Game{Layout=kind,Seed=seed,Tiles=tiles,Solution=order};Validate(game);return game;
    }
    public static bool Play(Game game,Move pair){var board=new Board(game.Tiles);if(!board.Legal(game.Mask,pair))return false;game.History.Add(pair);game.Redo.Clear();game.Started=true;return true;}
    public static bool Undo(Game game){if(game.History.Count==0)return false;var pair=game.History[^1];game.History.RemoveAt(game.History.Count-1);game.Redo.Add(pair);return true;}
    public static bool Redo(Game game){if(game.Redo.Count==0)return false;var pair=game.Redo[^1];if(!new Board(game.Tiles).Legal(game.Mask,pair))return false;game.Redo.RemoveAt(game.Redo.Count-1);game.History.Add(pair);game.Started=true;return true;}
    public static HintResult Solve(Board board,BigInteger mask,IReadOnlyList<Move>? certificate=null,int nodeLimit=60000,int milliseconds=1800,CancellationToken cancellation=default)
    {
        if(mask<0||(mask&~board.Full)!=0)throw new ArgumentException("非法牌面状态。");
        if(mask==0)return new("solved",[],0);
        if(certificate!=null){var proof=new List<Move>();var test=mask;foreach(var p in certificate){if(!board.Present(test,p.A)&&!board.Present(test,p.B))continue;if(!board.Legal(test,p))break;proof.Add(p);test=board.Remove(test,p);}if(test==0)return new("solved",proof,0);}
        var clock=Stopwatch.StartNew();var failed=new HashSet<BigInteger>();var path=new List<Move>();int nodes=0;bool limited=false;
        bool Search(BigInteger state){cancellation.ThrowIfCancellationRequested();if(state==0)return true;if(nodes>=nodeLimit||clock.ElapsedMilliseconds>=milliseconds){limited=true;return false;}if(failed.Contains(state))return false;nodes++;
            foreach(var p in board.Pairs(state).OrderByDescending(p=>board.Tiles[p.A].Z+board.Tiles[p.B].Z)){path.Add(p);if(Search(board.Remove(state,p)))return true;path.RemoveAt(path.Count-1);if(limited)return false;}
            failed.Add(state);return false;
        }
        bool solved=Search(mask);return new(solved?"solved":limited?"limit":"impossible",solved?path:[],nodes);
    }
    public static void Validate(Game game)
    {
        if(game.Version!=1||game.Layout<0||game.Layout>2||game.Seed<0||!double.IsFinite(game.Seconds)||game.Seconds<0||game.Seconds>315576000||game.Hints<0||game.Hints>1000000||game.Tiles==null||game.History==null||game.Redo==null||game.Solution==null)throw new InvalidDataException("存档字段不合法。");
        var expected=Layout(game.Layout);if(game.Tiles.Count!=expected.Count||game.History.Count>expected.Count/2||game.Redo.Count>expected.Count/2||game.Solution.Count!=expected.Count/2)throw new InvalidDataException("存档牌数不合法。");
        for(int i=0;i<expected.Count;i++){var a=game.Tiles[i];var b=expected[i];if(a.Id!=b.Id||a.X!=b.X||a.Y!=b.Y||a.Z!=b.Z||a.Face<0||a.Face>=expected.Count/4)throw new InvalidDataException("存档布局不合法。");}
        if(game.Tiles.GroupBy(x=>x.Face).Any(g=>g.Count()!=4))throw new InvalidDataException("牌面数量不合法。");
        var board=new Board(game.Tiles);var full=board.Full;foreach(var p in game.Solution){if(!board.Legal(full,p))throw new InvalidDataException("初始清盘证明无效。");full=board.Remove(full,p);}if(full!=0)throw new InvalidDataException("初始清盘证明不完整。");
        var mask=board.Full;foreach(var p in game.History){if(!board.Legal(mask,p))throw new InvalidDataException("落子历史不合法。");mask=board.Remove(mask,p);}
        foreach(var p in game.Redo.AsEnumerable().Reverse()){if(!board.Legal(mask,p))throw new InvalidDataException("重做历史不合法。");mask=board.Remove(mask,p);}
    }
    public static string FaceName(int face)=>$"{face%9+1}{(face<9?"筒":face<18?"条":"万")}";
}
