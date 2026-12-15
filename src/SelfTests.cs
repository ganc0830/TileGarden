using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
namespace TileGarden;
public static class SelfTests
{
    public static string Run()
    {
        int checks=0,replayed=0;var log=new StringBuilder();void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);checks++;log.AppendLine("PASS "+name);}
        // An independent geometry implementation is used for generation/solver proofs.
        static bool Free(List<Tile> tiles,HashSet<int> remaining,int id){if(!remaining.Contains(id))return false;var t=tiles[id];bool covered=tiles.Any(x=>remaining.Contains(x.Id)&&x.X==t.X&&x.Y==t.Y&&x.Z>t.Z);bool l=tiles.Any(x=>remaining.Contains(x.Id)&&x.Z==t.Z&&x.Y==t.Y&&x.X==t.X-1),r=tiles.Any(x=>remaining.Contains(x.Id)&&x.Z==t.Z&&x.Y==t.Y&&x.X==t.X+1);return !covered&&(!l||!r);}
        void Replay(List<Tile> tiles,IEnumerable<Move> path,HashSet<int>? remaining=null){remaining??=tiles.Select(x=>x.Id).ToHashSet();foreach(var m in path){if(m.A==m.B||!Free(tiles,remaining,m.A)||!Free(tiles,remaining,m.B)||tiles[m.A].Face!=tiles[m.B].Face)throw new Exception("Invalid independently replayed pair");remaining.Remove(m.A);remaining.Remove(m.B);replayed++;}if(remaining.Count!=0)throw new Exception("Incomplete clearing proof");}
        for(int layout=0;layout<3;layout++){for(int seed=0;seed<100;seed++){var g=Engine.Create(layout,20261209+seed);Replay(g.Tiles,g.Solution);if(g.Tiles.Count!=new[]{72,80,108}[layout]||g.Tiles.GroupBy(t=>t.Face).Any(x=>x.Count()!=4))throw new Exception("Bad deck");}Check(true,$"布局 {layout}：100 个随机种子独立回放完整清盘，牌数与每面四张正确");}
        var game=Engine.Create(0,42);var clone=Engine.Create(0,42);Check(JsonSerializer.Serialize(game)==JsonSerializer.Serialize(clone),"相同种子和布局生成相同牌序");Check(!game.Tiles.SequenceEqual(Engine.Create(0,43).Tiles),"不同种子改变牌面分配");
        var geometry=new Board([new(0,0,0,0,0),new(1,1,0,0,0),new(2,2,0,0,0),new(3,0,0,1,0)]);
        Check(!geometry.Free(geometry.Full,0)&&!geometry.Free(geometry.Full,1)&&geometry.Free(geometry.Full,2)&&geometry.Free(geometry.Full,3),"上层遮挡和左右双阻准确，其他两端开放");
        Check(!geometry.Legal(geometry.Full,new(2,2))&&!geometry.Legal(geometry.Full,new(-1,2))&&!geometry.Legal(geometry.Full,new(2,40)),"同一张牌和越界编号不可配对");
        var board=new Board(game.Tiles);var full=game.Mask;Check(Engine.Play(game,game.Solution[0])&&game.Remaining==70&&game.Started,"合法配对移除两张并开始计时标记");Check(!Engine.Play(game,game.Solution[0]),"已移除的牌不能重复移除");
        Check(Engine.Undo(game)&&game.Mask==full&&game.Redo.Count==1,"撤销准确恢复牌面");Check(Engine.Redo(game)&&game.History.Count==1&&game.Redo.Count==0,"重做准确恢复落子");Engine.Undo(game);Engine.Play(game,game.Solution[0]);Check(game.Redo.Count==0,"撤销后新落子清空旧重做分支");
        for(int i=1;i<10;i++)Engine.Play(game,game.Solution[i]);var proof=Engine.Solve(board,game.Mask,game.Solution);Check(proof.Status=="solved"&&proof.Path.Count==26,"开局证明可复用为剩余安全提示");Replay(game.Tiles,proof.Path,game.Tiles.Where(t=>board.Present(game.Mask,t.Id)).Select(t=>t.Id).ToHashSet());Check(true,"提示返回的每一步经独立几何规则回放");
        var single=new Board([new(0,0,0,0,0),new(1,1,0,0,0)]);var solved=Engine.Solve(single,single.Full);Check(solved.Status=="solved"&&solved.Path.Count==1,"搜索找到简单配对解");
        var stuck=new Board([new(0,0,0,0,0),new(1,0,0,1,0)]);Check(Engine.Solve(stuck,stuck.Full).Status=="impossible","单列两层无法配对时证明无解");Check(Engine.Solve(single,single.Full,nodeLimit:0).Status=="limit","预算耗尽与无解明确区分");Check(Engine.Solve(single,BigInteger.Zero).Status=="solved","空盘已完成，不返回虚假提示");
        using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{Engine.Solve(single,single.Full,cancellation:canceled.Token);throw new Exception("should cancel");}catch(OperationCanceledException){Check(true,"后台搜索支持取消");}}
        int solvedRandom=0,unknown=0,impossible=0;
        for(int seed=0;seed<30;seed++){var g=Engine.Create(seed%3,1000+seed);var b=new Board(g.Tiles);var rng=new Random(seed);for(int i=0;i<10;i++){var pairs=b.Pairs(g.Mask);if(pairs.Count==0)break;Engine.Play(g,pairs[rng.Next(pairs.Count)]);}Engine.Validate(g);var hint=Engine.Solve(b,g.Mask,g.Solution,2000,80);if(hint.Status=="solved"){Replay(g.Tiles,hint.Path,g.Tiles.Where(t=>b.Present(g.Mask,t.Id)).Select(t=>t.Id).ToHashSet());solvedRandom++;}else if(hint.Status=="limit")unknown++;else impossible++;}
        Check(true,$"30 个随机游玩状态：找到解 {solvedRandom}，搜索未完成 {unknown}，证明无解 {impossible}；返回解均独立回放");
        var bad=Engine.Create(0,5);bad.History.Add(new(0,0));try{Engine.Validate(bad);throw new Exception("should reject");}catch(InvalidDataException){Check(true,"拒绝非法落子存档");}
        bad=Engine.Create(0,5);bad.Solution.RemoveAt(0);try{Engine.Validate(bad);throw new Exception("should reject");}catch(InvalidDataException){Check(true,"拒绝缺失初始证明的存档");}
        bad=Engine.Create(0,5);bad.Seconds=double.NaN;try{Engine.Validate(bad);throw new Exception("should reject");}catch(InvalidDataException){Check(true,"拒绝非有限时间");}
        string? prior=Environment.GetEnvironmentVariable("TILEGARDEN_DATA");string root=Path.Combine(Path.GetTempPath(),"TileGarden-tests",Guid.NewGuid().ToString("N"));Environment.SetEnvironmentVariable("TILEGARDEN_DATA",root);
        try {
            var profile=new Profile();for(int i=0;i<3;i++)profile.Games[i]=Engine.Create(i,42+i);Engine.Play(profile.Games[0],profile.Games[0].Solution[0]);profile.ActiveLayout=1;Store.Save(profile);var restored=Store.Load();Check(restored.ActiveLayout==1&&restored.Games[0].History.Count==1&&restored.Games[1].History.Count==0,"三种布局独立保存和恢复");
            Engine.Play(profile.Games[0],profile.Games[0].Solution[1]);Store.Save(profile);File.WriteAllText(Path.Combine(root,"profile.json"),"{broken");restored=Store.Load();Check(restored.Games[0].History.Count==1&&Store.Warning.Contains("备份")&&Directory.GetFiles(root,"profile-corrupt-*.json").Length==1,"主文件损坏时留档并恢复最后备份");Store.Save(restored);File.WriteAllText(Path.Combine(root,"profile.json"),"{broken again");Check(Store.Load().Games[0].History.Count==1,"恢复后首次保存仍保留原有效备份");
            var winner=Engine.Create(2,99);foreach(var p in winner.Solution)Engine.Play(winner,p);winner.Seconds=123;winner.Hints=2;Store.RecordWin(restored,winner);Store.RecordWin(restored,winner);Check(restored.Records[2].Wins==1&&winner.WonRecorded,"重复完成回调不重复累计成绩");Engine.Undo(winner);Engine.Redo(winner);Store.RecordWin(restored,winner);Check(restored.Records[2].Wins==1,"胜利后撤销重做不重复累计");
            // Separate GUI fixture: one remaining legal pair, never used as a personal save.
            string fixture=Path.Combine(root,"gui-near-win");Environment.SetEnvironmentVariable("TILEGARDEN_DATA",fixture);var near=Engine.Create(0,4242);foreach(var p in near.Solution.Take(near.Solution.Count-1))Engine.Play(near,p);near.Seconds=87;Store.Save(new Profile{Games=new(){{0,near}}});Check(near.Remaining==2,"独立GUI夹具仅余一对，未写入个人目录");
        }finally{Environment.SetEnvironmentVariable("TILEGARDEN_DATA",prior);}
        log.AppendLine($"{checks} checks passed; independently replayed {replayed} legal pairs. GUI fixture is synthetic test progress. {root}");return log.ToString();
    }
}
