using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;

class Game {
 public Snapshot deckList;
 public bool replay,ended;
 public int me=-1;
 public List<object[]> moves=new List<object[]>(),rounds=new List<object[]>();
 public string id,date,deckId,deck,coin="",turn="",result="",hand="",sixth="";
 public int turns,sixthId;
 public List<int> handIds=new List<int>(),opponentIds=new List<int>();
 public string[] opponentCards;
 public override string ToString(){return date.Substring(5,11).Replace("T"," ")+"     "+(result==""?"未結算":result)+"     "+deck;}
}
class Snapshot {
 public int size;
 public Dictionary<string,int> counts,extra;
 static Dictionary<string,int> Read(Dictionary<string,object> raw){
  var cards=new Dictionary<string,int>();
  foreach(var item in raw){
   if(!Regex.IsMatch(item.Key,"^[1-9][0-9]{0,6}$")||!(item.Value is int)||(int)item.Value<1||(int)item.Value>3)return null;
   cards.Add(item.Key,(int)item.Value);
  }
  return cards;
 }
 public static Snapshot At(Dictionary<string,object> deck,DateTimeOffset start){
  if(deck==null)return null;
  object m,e,t;long edited;
  if(!deck.TryGetValue("edited",out t)||!long.TryParse(Convert.ToString(t),out edited)||edited<=0||
    edited>(start.UtcDateTime-new DateTime(1970,1,1)).TotalSeconds||
    !deck.TryGetValue("main",out m)||!deck.TryGetValue("extra",out e)||
    !(m is Dictionary<string,object>)||!(e is Dictionary<string,object>))return null;
  var a=Read((Dictionary<string,object>)m);var b=Read((Dictionary<string,object>)e);
  if(a==null||b==null||b.Values.Sum()>15||a.Values.Sum()<40||a.Values.Sum()>60)return null;
  return new Snapshot{size=a.Values.Sum(),counts=a,extra=b};
 }
 public bool Fits(Game game){
  var left=new Dictionary<string,int>(counts);
  foreach(var id in game.handIds.Concat(new[]{game.sixthId})){
   if(id==0)continue;
   var k=id.ToString();if(!left.ContainsKey(k)||--left[k]<0)return false;
  }
  return true;
 }
}
class Reader {
 internal static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=16777216};
 static Dictionary<string,string> names;
 public List<Game> games=new List<Game>();
 public List<Game> clips=new List<Game>();
 public int skipped;
 public bool stopped;
 public DateTime last;
 public static string Stamp(string dir){
  return String.Join("|",new[]{"log.old.log","log.log","ygom/decks.json"}.Select(n=>{
   var f=new FileInfo(Path.Combine(dir,n));return f.Exists?f.Length+"-"+f.LastWriteTimeUtc.Ticks:"-";
  }));
 }
 static string Card(int n){string s;return names.TryGetValue(n.ToString(),out s)?s:"卡片 #"+n;}
 static string Id(string s){
  using(var sha=SHA256.Create())return "untapped-"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s)),0,12).Replace("-","").ToLowerInvariant();
 }
 static Regex R(string s){return new Regex(s,RegexOptions.CultureInvariant);}
 static readonly Regex time=R(@"^\[([\d-]+) ([\d:.]+)\]"),start=R(@"\[Ygom.handleScryEvent\] Starting Duel with deckId=([^,]+),"),
 turn=R(@"\[YgomDuelState.handleAction\] Turn (\d+) for player ([01])"),
 move=R(@"\[YgomDuelState.handleAction\] (\w+): cardId=(\d+) source=(\S+) target=(\S+)"),
 ended=R(@"\[Ygom.handleScryEvent\] Game ended: result=(\w+)");
 public Reader(string dir){
  if(names==null)using(var sr=new StreamReader(typeof(Reader).Assembly.GetManifestResourceStream("cards")))names=Json.Deserialize<Dictionary<string,string>>(sr.ReadToEnd());
  var decks=new Dictionary<string,object>();
  try{decks=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(dir,"ygom","decks.json")))??decks;}
  catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
  var lines=new List<string>();bool found=false;
  foreach(string n in new[]{"log.old.log","log.log"}){
   var p=Path.Combine(dir,n);if(!File.Exists(p))continue;
   using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    found=true;long len=f.Length;f.Position=Math.Max(0,len-8388608);
    using(var br=new BinaryReader(f)){
     var batch=Encoding.UTF8.GetString(br.ReadBytes((int)(len-f.Position))).Split('\n').Where(x=>x.Length>0).ToList();
     int overlap=0;
     if(batch.Count>0)for(int i=lines.IndexOf(batch[0]);i>=0;i=lines.IndexOf(batch[0],i+1)){
      if(lines.Count-i<=batch.Count&&lines.Skip(i).SequenceEqual(batch.Take(lines.Count-i))){overlap=lines.Count-i;break;}
     }
     lines.AddRange(batch.Skip(overlap));
    }
    var dt=File.GetLastWriteTime(p);if(dt>last)last=dt;
   }
  }
  if(!found)throw new FileNotFoundException();
  string coin="";bool replay=false,normal=false,scry=false;
  Game g=null;int first=-1,active=-1;
  var hands=new[]{new List<int>(),new List<int>()};
  var seen=new[]{new List<int>(),new List<int>()};var draws=new int[2];
  Action finish=()=>{
   if(g==null)return;
   int a=hands[0].Count(x=>x>0),b=hands[1].Count(x=>x>0);
   int me=a==5&&b==0?0:b==5&&a==0?1:-1;
   if(me>=0){
    g.turn=first<0?"":me==first?"先":"後";
    g.handIds=hands[me].ToList();g.hand=String.Join("，",g.handIds.Select(Card));
    if(g.turn=="後"&&draws[me]>0){g.sixthId=draws[me];g.sixth=Card(g.sixthId);}
    g.opponentIds=seen[1-me].Distinct().ToList();
   }
   if(g.deckList!=null&&!g.deckList.Fits(g))g.deckList=null;
   g.me=me;g.opponentCards=g.opponentIds.Select(Card).ToArray();(g.replay?clips:games).Add(g);g=null;
  };
  foreach(var line in lines.Select(x=>x.TrimEnd('\r'))){
   if(line.IndexOf("Scry context not found",StringComparison.OrdinalIgnoreCase)>=0)scry=true;
   if(line.Contains("Reached max error count")&&line.Contains("stopping watcher"))stopped=true;
   if(!line.Contains("[Ygom"))continue;
   if(line.Contains("[Ygom.ygomCurrentViewWatcher]")||line.Contains("[Ygom.handleScryEvent]")||line.Contains("[YgomDuelState"))stopped=false;
   var ts=time.Match(line);if(!ts.Success)continue;
   if(line.Contains("[Ygom.ygomCurrentViewWatcher]")){
    var view=line.Substring(line.LastIndexOf("] ",StringComparison.Ordinal)+2);
    if(Regex.IsMatch(view,@"->\s*(?:[\w]+\.)*DuelStartViewController$"))coin="";
    if(Regex.IsMatch(view,@"(?:->\s*|^)(?:[\w]+\.)*DuelStartViewController(?:\s*->|$)"))replay=false;
    if(Regex.IsMatch(view,@"(?:Replay|Solo|HistoryViewController).* -> .*DuelClient(?:\s|$)")){replay=true;coin="";}
   }
   if(line.Contains("[Ygom.handleScryEvent] Player is deciding whether to go first"))coin="正";
   if(line.Contains("[Ygom.handleScryEvent] Opponent is deciding whether to go first"))coin="反";
   var m=start.Match(line);
   if(m.Success){
    finish();var d=m.Groups[1].Value;var c=coin;coin="";
    if(replay||d=="null")skipped++;
    var date=ts.Groups[1].Value+"T"+ts.Groups[2].Value;
    DateTime dt;if(!DateTime.TryParse(date,out dt))continue;
    date=new DateTimeOffset(dt).ToString("yyyy-MM-ddTHH:mm:ss.fffzzz",System.Globalization.CultureInfo.InvariantCulture);

    object info;var dict=decks.TryGetValue(d,out info)?info as Dictionary<string,object>:null;
    g=new Game{date=date,id=Id(date+"|"+d),deckId=d,coin=c,deck=dict!=null&&dict.ContainsKey("name")?Convert.ToString(dict["name"]):d};
    g.replay=replay||d=="null";
    if(!g.replay)g.deckList=Snapshot.At(dict,new DateTimeOffset(dt));
    first=active=-1;normal=false;foreach(var list in hands.Concat(seen))list.Clear();Array.Clear(draws,0,2);continue;
   }
   if(g==null)continue;
   m=turn.Match(line);if(m.Success){
    int t;if(!Int32.TryParse(m.Groups[1].Value,out t))continue;
    g.turns=Math.Max(t,g.turns);active=int.Parse(m.Groups[2].Value);g.rounds.Add(new object[]{t,active,ts.Groups[2].Value});if(t==1)first=active;normal=t==2;continue;
   }
   m=move.Match(line);if(m.Success){
    var src=m.Groups[3].Value;var dest=m.Groups[4].Value;
    var side=Regex.Match(src,@"^P([01])-");if(!side.Success)side=Regex.Match(dest,@"^P([01])-");
    int id;if(!side.Success||!Int32.TryParse(m.Groups[2].Value,out id))continue;
    int s=int.Parse(side.Groups[1].Value);
    if(Regex.IsMatch(src,@"^P[01]-\w+$")&&Regex.IsMatch(dest,@"^(null|P[01]-\w+)$"))
     g.moves.Add(new object[]{g.turns,m.Groups[1].Value,id,src,dest,ts.Groups[2].Value});
    if(m.Groups[1].Value=="DRAW"&&src=="P"+s+"-Deck"&&dest=="P"+s+"-Hand"){
     if(g.turns==0&&hands[s].Count<5)hands[s].Add(id);
     else if(normal&&s==active&&id>0){draws[s]=id;normal=false;}
    }else if(g.turns>=2)normal=false;
    if(id>0)seen[s].Add(id);
   }
   m=ended.Match(line);if(m.Success){var r=m.Groups[1].Value;g.result=r=="Win"?"勝":r=="Lose"?"負":r=="Draw"?"平手":"";}
   if(line.Contains("[Ygom.handleScryEvent] End Duel with")){g.ended=true;finish();}
  }
  finish();stopped&=scry;
 }
}

