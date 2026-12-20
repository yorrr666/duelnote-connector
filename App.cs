using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

class Store {
 public readonly string dir;
 public Dictionary<string,Game> all=new Dictionary<string,Game>();
 public Store(string path){
  dir=path;Directory.CreateDirectory(dir);
  foreach(var file in Directory.GetFiles(dir,"untapped-*.json")){
   var g=Reader.Json.Deserialize<Game>(File.ReadAllText(file));
   if(g==null||g.id!=Path.GetFileNameWithoutExtension(file))throw new InvalidDataException();
   all[g.id]=g;
  }
 }
 public void Merge(Reader r){
  foreach(var g in r.games){
   Game old;
   if(all.TryGetValue(g.id,out old)){
    if(old.deckList!=null&&old.deckList.Fits(g))g.deckList=old.deckList;if(old.moves.Count>g.moves.Count||old.result!=""&&g.result==""||old.handIds.Count>g.handIds.Count||old.turns>g.turns)continue;
    if(g.coin=="")g.coin=old.coin;
    if(g.deck==g.deckId)g.deck=old.deck;
    if(Reader.Json.Serialize(g)==Reader.Json.Serialize(old))continue;
   }
   var path=Path.Combine(dir,g.id+".json");
   File.WriteAllText(path+".tmp",Reader.Json.Serialize(g),new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
   all[g.id]=g;
  }
 }
}
partial class App:Form {
 static readonly string input=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"untapped-companion");
 static readonly string output=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"duelnote","ConnectorCloud3","matches");
 [STAThread] static int Main(string[] args){
  if(args.Length>0&&args[0]=="--check-testuser1")return LiveTest(); Application.EnableVisualStyles();
  if(args.Length==1&&args[0]=="--verify"){
   try{var r=new Reader(input);using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)))writer.Write(Reader.Json.Serialize(new{games=r.games,skipped=r.skipped,stopped=r.stopped}));return 0;}catch(Exception err){using(var w=new StreamWriter(Console.OpenStandardError()))w.Write(err.ToString());return 1;}
  }
  bool first;using(var instance=new Mutex(true,@"Local\duelnote-Connector-Cloud-v3",out first)){
   if(!first){MessageBox.Show(Lang.T("Connector 已在執行中。請雙擊系統列的圖示。"),"duelnote");return 0;}
   try{Application.Run(new App());return 0;}catch(Exception e){MessageBox.Show(Lang.T("無法開啟獨立資料夾，請檢查檔案與權限。\n")+output+"\n"+e.GetType().Name,"duelnote Connector");return 1;}
  }
 }
 Store store=new Store(output);
 NotifyIcon tray=new NotifyIcon();
 System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer{Interval=5000};
 ListBox list=new ListBox();
 TextBox detail=new TextBox();
 Color mint=Color.FromArgb(101,226,190),panel=Color.FromArgb(25,39,57);
 bool busy,paused;string stamp;
 void RefreshList(){
  var keep=list.SelectedIndex>0?((Game)list.SelectedItem).id:null;
  list.BeginUpdate();list.Items.Clear();
  foreach(var g in store.all.Values.OrderByDescending(g=>g.date))list.Items.Add(g);
  if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,list.Items.Cast<Game>().ToList().FindIndex(g=>g.id==keep));
  list.EndUpdate();ShowGame();
 }
 async void Check(){
  if(busy||paused)return;busy=true;
  try{
   var key=Reader.Stamp(input);if(key==stamp)return;
   var r=await Task.Run(()=>new Reader(input));if(IsDisposed||paused)return;
   store.Merge(r);stamp=key;RefreshList();
   status.Text=r.stopped?"Untapped 監聽已停止，請檢查 Companion 更新":"●   日誌可讀      最近寫入  "+r.last.ToString("yyyy-MM-dd HH:mm:ss");
   summary.Text="獨立紀錄  "+store.all.Count+"       日誌內  "+r.games.Count+"       已略過回放等  "+r.skipped;
  }catch(FileNotFoundException){status.Text="找不到日誌，請啟動 Untapped Companion 並開啟 Master Duel。";}
   catch(Exception ex){status.Text="讀取或儲存失敗，稍後重試   ·   "+ex.GetType().Name;}
   finally{busy=false;}
 }
}

