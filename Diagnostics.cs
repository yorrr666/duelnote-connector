using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

#if !OFFLINE
partial class Bridge {
 public string Ping(bool running,string modified){
  return json.Deserialize<string>(Rpc("heartbeat",new{device.secret,running,modified}));
 }
}
#endif
partial class App {
 Button diagnose;
 static bool Valid(string v){
  Version parsed;
  return v!=null && Regex.IsMatch(v,@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") && Version.TryParse(v,out parsed);
 }
 static bool Newer(string v,string current){return Valid(v)&&new Version(v)>new Version(current);}
#if OFFLINE
 void Diagnose(){}
 void StartVersions(){}
 void ShowVersion(){}
#else
 static string Latest(){
  try{
   if(ServicePointManager.SecurityProtocol!=0)ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   var req=(HttpWebRequest)WebRequest.Create("https://duelnote.pages.dev/connector-version.txt");
   req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=6000;
   req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   using(var res=(HttpWebResponse)req.GetResponse())
   using(var reader=new StreamReader(res.GetResponseStream())){
    if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>64)return "";
    var buf=new char[65];int n=reader.ReadBlock(buf,0,65);
    var v=new string(buf,0,n).Trim();
    return n<=64&&Valid(v)?v:"";
   }
  }catch{return "";}
 }
 string latest;
 Task<string> pendingVersion;
 Task<string> FetchVersion(){
  if(pendingVersion==null||pendingVersion.IsCompleted)pendingVersion=Task.Run(()=>Latest());
  return pendingVersion;
 }
 string VersionText(){
  if(String.IsNullOrEmpty(latest))return L("暫時無法檢查更新","Update check unavailable","更新を確認できません");
  return Newer(latest,Current)?L("有新版本，請向管理員取得更新包","Update available. Ask the admin for the package","新版があります。管理者から入手してください")+" · "+latest:
   L("已是最新版本","Up to date","最新版です");
 }
 void ShowVersion(){
  help.Text=Newer(latest,Current)?VersionText():T(hint);
  help.ForeColor=Newer(latest,Current)?mint:System.Drawing.Color.LightSteelBlue;
 }
 async void StartVersions(){
  while(!IsDisposed){
   latest=await FetchVersion();
   if(IsDisposed)return;
   ShowVersion();
   await Task.Delay(TimeSpan.FromHours(6));
  }
 }
 static string Probe(Bridge client){
  bool running=false;
  foreach(var p in System.Diagnostics.Process.GetProcessesByName("Untapped.gg Companion")){running=true;p.Dispose();}
  var file=new[]{"log.log","log.old.log"}.Select(n=>Path.Combine(input,n)).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
  var stamp=file==null?null:File.GetLastWriteTimeUtc(file).ToString("o");
  string log=L("找不到日誌","Log missing","ログなし");
  if(file!=null){
   try{using(var f=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    log=(f.ReadByte()<0?L("空白","Empty","空"):L("可讀","Readable","読取可"))+" · "+File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm");
   }}catch{log=L("無法讀取，請檢查權限","Unreadable. Check permissions","読取不可。権限を確認してください");}
  }
  var state=L("未配對，請先配對裝置","Pair the device first","先にペアリングしてください");
  if(client==null)state=L("無法讀取配對設定","Cannot read pairing","ペアリング情報を読み込めません");
  else if(client.device!=null){
   try{
    var r=client.Ping(running,stamp);
    state=r=="ok"?"OK":r=="denied"?L("授權失效，請核對配對","Access denied. Check pairing","認証失敗。ペアリングを確認してください"):L("服務回應異常","Unexpected response","応答エラー");
   }catch(Exception e){state=Lang.T(Bridge.Failure(e));}
  }
  return "Companion  ·  "+(running?L("執行中","Running","起動中"):L("未啟動","Stopped","停止中"))+
   "\n"+L("日誌","Log","ログ")+"  ·  "+log+"\nSupabase  ·  "+state;
 }
 async void Diagnose(){
  if(working||busy){cloud.Text=L("請稍後再試","Try again shortly","しばらくお待ちください");return;}
  working=true;diagnose.Enabled=false;
  diagnose.Text=L("檢查中…","Checking…","確認中…");
  try{
   var check=FetchVersion();
   string result=await Task.Run(()=>Probe(bridge));
   latest=await check;
   if(IsDisposed)return;
   ShowVersion();
   int count=store.all.Values.Count(g=>Dispatch.Status(bridge==null?null:bridge.device,g)==Delivery.Queued);
   MessageBox.Show(this,result+"\n"+State8(Delivery.Queued)+"  ·  "+count+"\nConnector "+Current+"  ·  "+VersionText(),
    L("連線診斷","Diagnostics","接続診断"),MessageBoxButtons.OK,MessageBoxIcon.Information);
  }catch{if(!IsDisposed)cloud.Text=L("診斷失敗，請檢查權限","Check device permissions","アクセス権を確認してください");}
  finally{working=false;if(!IsDisposed){diagnose.Enabled=true;diagnose.Text=L("連線診斷","Diagnostics","接続診断");}}
 }
 // Exit before constructing App, starting polling, merging logs or sending any matches.
 static int LiveTest(){
  using(var w=new StreamWriter(Console.OpenStandardOutput(),System.Text.Encoding.UTF8)){
   try{
    bool first;
    using(var m=new System.Threading.Mutex(true,@"Local\duelnote-Connector-Cloud-v3",out first)){
     if(!first){w.WriteLine("busy");return 2;}
     var b=new Bridge(output);
     if(b.device==null||b.device.account!="testuser1"){w.WriteLine("not paired to testuser1");return 3;}
     var games=Directory.GetFiles(output,"untapped-*.json").Select(f=>Reader.Json.Deserialize<Game>(File.ReadAllText(f))).ToArray();
     w.WriteLine("testuser1 "+String.Join(" ",games.GroupBy(g=>Dispatch.Status(b.device,g)).Select(x=>x.Key+"="+x.Count())));
     if(Dispatch.Ready(b.device,games).Any(g=>b.device.sent.Contains(g.id)))return 4;
     string response=Probe(b),v=Latest();
     w.WriteLine(response);w.WriteLine("version="+v);
     return response.EndsWith("Supabase  ·  OK")&&v==Current?0:5;
    }
   }catch(Exception e){w.WriteLine(e.GetType().Name);return 6;}
  }
 }
#endif
}
