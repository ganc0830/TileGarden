using System.IO;
using System.Text;
using System.Text.Json;
namespace TileGarden;
public record Record(int Wins,double BestSeconds,int BestHints);
public class Profile
{
    public int Version {get;set;}=1;
    public int ActiveLayout {get;set;}
    public Dictionary<int,Game> Games {get;set;}=[];
    public Dictionary<int,Record> Records {get;set;}=[];
}
public static class Store
{
    public static string Root=>Environment.GetEnvironmentVariable("TILEGARDEN_DATA")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TileGarden","data");
    public static string Warning {get;private set;}="";
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true};
    public static void Validate(Profile profile){if(profile.Version!=1||profile.ActiveLayout<0||profile.ActiveLayout>2||profile.Games==null||profile.Records==null||profile.Games.Count>3)throw new InvalidDataException("游戏库格式不正确。");foreach(var pair in profile.Games){if(pair.Key!=pair.Value.Layout)throw new InvalidDataException("布局存档对应不一致。");Engine.Validate(pair.Value);}foreach(var p in profile.Records)if(p.Key<0||p.Key>2||p.Value.Wins<1||!double.IsFinite(p.Value.BestSeconds)||p.Value.BestSeconds<0||p.Value.BestHints<0)throw new InvalidDataException("完成记录格式不正确。");}
    public static Profile Load()
    {
        Warning="";string path=Path.Combine(Root,"profile.json");
        foreach(string file in new[]{path,path+".bak"}) {
            if(!File.Exists(file))continue;
            try{var profile=JsonSerializer.Deserialize<Profile>(File.ReadAllText(file))??throw new InvalidDataException("空存档。");Validate(profile);if(file!=path)Warning="已从备份恢复进度。";return profile;}
            catch(Exception ex)when(ex is JsonException or InvalidDataException or IOException or ArgumentException or NullReferenceException){Warning="存档未通过校验，已尝试备份。";if(file==path){Directory.CreateDirectory(Root);File.Copy(path,Path.Combine(Root,"profile-corrupt-"+DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+".json"),false);}}
        }
        if(Warning.Length>0)Warning="原存档已留档，当前建立新游戏库。";return new();
    }
    public static void Save(Profile profile)
    {
        Validate(profile);Directory.CreateDirectory(Root);string path=Path.Combine(Root,"profile.json"),temp=path+".tmp";using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(profile,Json));file.Write(bytes);file.Flush(true);}
        if(!File.Exists(path)){File.Move(temp,path);return;}
        bool valid=true;try{Validate(JsonSerializer.Deserialize<Profile>(File.ReadAllText(path))??throw new InvalidDataException("空存档。"));}catch(Exception ex)when(ex is JsonException or InvalidDataException or ArgumentException or NullReferenceException){valid=false;}
        if(valid)File.Replace(temp,path,path+".bak");else{File.Copy(path,Path.Combine(Root,"profile-corrupt-"+Guid.NewGuid().ToString("N")+".json"));File.Move(temp,path,true);}
    }
    public static void RecordWin(Profile profile,Game game)
    {
        if(game.Remaining!=0||game.WonRecorded)return;game.WonRecorded=true;profile.Records.TryGetValue(game.Layout,out var previous);
        profile.Records[game.Layout]=previous==null?new(1,game.Seconds,game.Hints):new(previous.Wins+1,Math.Min(previous.BestSeconds,game.Seconds),Math.Min(previous.BestHints,game.Hints));
    }
}
