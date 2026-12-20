using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;

partial class Device {
 public string profile="";
 public List<string> named=new List<string>();
 public string secret,account="",since="";
 public List<string> sent=new List<string>();
}
partial class Bridge {
 readonly string path;
 public Device device;
 static JavaScriptSerializer json=new JavaScriptSerializer();
 public Bridge(string dir){
  path=Path.Combine(dir,"device.bin");
  if(File.Exists(path))device=json.Deserialize<Device>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser)));
 }
 void Save(Device x){
  var data=ProtectedData.Protect(Encoding.UTF8.GetBytes(json.Serialize(x)),null,DataProtectionScope.CurrentUser);
  File.WriteAllBytes(path+".new",data);
  if(File.Exists(path))File.Replace(path+".new",path,null);else File.Move(path+".new",path);
  device=x;
 }
 static string Rpc(string op,object b){
  // Legacy .NET Framework defaults to SSL3/TLS1.0. Keep modern OS defaults.
  var protocols=ServicePointManager.SecurityProtocol;
  if(protocols!=0 && (protocols & SecurityProtocolType.Tls12)==0)
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var req=(HttpWebRequest)WebRequest.Create(Endpoint.Url+"/rest/v1/rpc/dn_connector_v3");
  req.Method="POST";req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=15000;
  req.Headers.Add("apikey",Endpoint.Key);
  req.ContentType="application/json";var bytes=Encoding.UTF8.GetBytes(json.Serialize(new{op,b}));
  req.ContentLength=bytes.Length;
  using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
  using(var res=(HttpWebResponse)req.GetResponse())
  using(var rd=new StreamReader(res.GetResponseStream())){
   if(res.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
   return rd.ReadToEnd();
  }
 }
 public static string Failure(Exception error){
  var web=error as WebException;
  if(web!=null){
   var response=web.Response as HttpWebResponse;
   if(response!=null)using(response){
    var status=(int)response.StatusCode;
    if(status==401||status==403)return "授權失敗，請確認程式版本與帳號權限";
    if(status==429)return "請求過於頻繁，請稍後再試";
    return "服務回應錯誤 HTTP "+status;
   }
   switch(web.Status){
    case WebExceptionStatus.Timeout:return "連線逾時，請稍後再試";
    case WebExceptionStatus.NameResolutionFailure:return "找不到伺服器，請檢查網路或 DNS";
    case WebExceptionStatus.TrustFailure:return "憑證驗證失敗，請檢查電腦日期與時間";
    case WebExceptionStatus.SecureChannelFailure:return "安全連線失敗，請確認 Windows 支援 TLS 1.2";
   }
   return "網路連線失敗 ("+web.Status+")";
  }
  if(error is UnauthorizedAccessException||error is CryptographicException||error is IOException)
   return "裝置授權存取失敗，請核對網站配對狀態";
  return "無法處理回應，請在網站核對配對狀態";
 }
 public string Pair(string code){
  byte[] bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
  string secret=BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
  var data=Rpc("pair",new{secret,code});
  if(data.Contains("\"denied\""))return "配對碼無效或已過期，請重新產生。";
  var x=json.Deserialize<Device>(data);DateTimeOffset.Parse(x.since);
  x.secret=secret;Save(x);return x.account+" 已配對，僅傳送配對後開始的新對局。";
 }
 public void Clear(){File.Delete(path);device=null;}
 public string Forget(){
  var v=json.Deserialize<string>(Rpc("forget",new{device.secret}));
  if(v!="ok"&&v!="denied")throw new IOException();
  Clear();return "已解除配對";
 }
 DateTime heartbeat,checkNames; public void Reconnect(){heartbeat=DateTime.MinValue;checkNames=DateTime.MinValue;}
 public string nameStatus="";
 public static string Profile(string value){
  var m=System.Text.RegularExpressions.Regex.Match(value.Trim(),@"^https://ygom\.untapped\.gg/(?:[a-zA-Z-]+/)?profile/([0-9a-fA-F-]{36})/([0-9]{1,20})/?(?:[?#].*)?$");
  Guid id;
  if(!m.Success||!Guid.TryParseExact(m.Groups[1].Value,"D",out id))throw new ArgumentException();
  return "https://ygom.untapped.gg/profile/"+id+"/"+m.Groups[2].Value;
 }
 public void SetProfile(string value){
  var previous=device.profile;
  device.profile=String.IsNullOrWhiteSpace(value)?"":Profile(value);
  try{Save(device);}catch{device.profile=previous;throw;}
  checkNames=DateTime.MinValue;nameStatus=device.profile==""?"已停止比對":"等待比對";
 }
 public class Duel {public int? first_player_id{get;set;}}
 public class MatchInfo {
  public double match_start{get;set;}
  public string opponent_player_name{get;set;}
  public object friendly_deck_id{get;set;}
  public int? friendly_team_id{get;set;}
  public Duel[] duels{get;set;}
  public int result_type{get;set;}
 }
 public static string MatchName(Game g,MatchInfo[] data){
  var start=(DateTimeOffset.Parse(g.date).UtcDateTime-new DateTime(1970,1,1)).TotalSeconds;
  var found=data.Where(x=>x!=null&&Math.Abs(start-x.match_start)<=20&&Convert.ToString(x.friendly_deck_id)==g.deckId
   &&x.duels!=null&&x.duels.Length==1&&x.duels[0]!=null&&(x.duels[0].first_player_id==0||x.duels[0].first_player_id==1)
   &&(x.friendly_team_id==0||x.friendly_team_id==1)&&(x.duels[0].first_player_id==x.friendly_team_id?"先":"後")==g.turn
   &&(x.result_type==1?"勝":x.result_type==2||x.result_type==4?"負":x.result_type==3?"平手":"?")==g.result).Take(2).ToArray();
  if(found.Length!=1)return null;
  var name=(found[0].opponent_player_name??"").Trim();
  return name.Length>0&&name.Length<=100&&!name.Any(Char.IsControl)?name:null;
 }
 void Names(Game[] games,Device d,DateTimeOffset since){
  if(String.IsNullOrEmpty(d.profile)||DateTime.UtcNow<checkNames)return;
  checkNames=DateTime.UtcNow.AddMinutes(1);
  var pending=games.Where(g=>!d.duplicates.Contains(g.id)&&g.ended&&!g.replay&&d.sent.Contains(g.id)&&!d.named.Contains(g.id)&&DateTimeOffset.Parse(g.date)>=since&&DateTimeOffset.Parse(g.date)>DateTimeOffset.UtcNow.AddDays(-2)).OrderByDescending(g=>g.date).Take(20).ToArray();
  if(pending.Length==0){nameStatus="已啟用";return;}
  var ids=Profile(d.profile).Split('/');
  var req=(HttpWebRequest)WebRequest.Create("https://api.ygom.untapped.gg/api/v1/games/users/"+ids[4]+"/players/"+ids[5]+"/free");
  req.Accept="application/json";req.Timeout=req.ReadWriteTimeout=12000;req.AllowAutoRedirect=false;
  MatchInfo[] data;
  using(var res=req.GetResponse())using(var reader=new StreamReader(res.GetResponseStream()))
   data=new JavaScriptSerializer{MaxJsonLength=8388608}.Deserialize<MatchInfo[]>(reader.ReadToEnd());
  int count=0;
  foreach(var g in pending){
   var name=MatchName(g,data);if(name==null)continue;
   var v=json.Deserialize<string>(Rpc("identify",new{d.secret,id=g.id,name}));
   if(v=="ok"||v=="duplicate"){d.named.Add(g.id);Save(d);count++;}
   else break;
  }
  nameStatus=count>0?"已比對 "+count+" 場":"等待網站紀錄";
 }
 public string Send(Game[] games,string directory=null){
  var d=device;int sent=0,invalid=0;var since=DateTimeOffset.Parse(d.since);
  if(DateTime.UtcNow>=heartbeat){
   var modified=directory==null?null:new[]{"log.old.log","log.log"}.Select(n=>Path.Combine(directory,n)).Where(File.Exists).Select(p=>File.GetLastWriteTimeUtc(p).ToString("o")).OrderByDescending(x=>x).FirstOrDefault();
   bool running=false;
   if(directory!=null)foreach(var p in System.Diagnostics.Process.GetProcessesByName("Untapped.gg Companion")){running=true;p.Dispose();}
   var health=json.Deserialize<string>(Rpc("heartbeat",new{d.secret,running,modified}));
   if(health=="denied"){Clear();return "授權已失效，已停止同步";}
   if(health!="ok")throw new InvalidOperationException();
   heartbeat=DateTime.UtcNow.AddSeconds(60);
  }
  foreach(var g in Dispatch.Ready(d,games)){
   var v=json.Deserialize<string>(Rpc("push",new{d.secret,game=g}));
   if(v=="denied"){Clear();return "授權已失效，已停止同步";}
   if(v=="full")return "收件匣已滿，請先到網頁確認對局";
   Dispatch.Ack(d,g,v,Save);
   if(v=="ok")sent++;
  }
  invalid=games.Count(g=>Dispatch.Status(d,g)==Delivery.Invalid);
  try{Names(games,d,since);}catch{nameStatus="比對失敗，稍後重試";}
  return d.account+"  ·  "+(invalid>0?"資料或時間異常，未傳送 "+invalid+" 場":sent>0?"已傳送 "+sent+" 場":"已配對，等待新結算")+(String.IsNullOrEmpty(d.profile)?"":" · 名稱："+nameStatus);
 }
 public string Clip(Game game){
  if(!game.replay||!game.ended||game.result==""||game.handIds.Count!=5||DateTimeOffset.Parse(game.date)<DateTimeOffset.Parse(device.since))return "回放不完整或早於配對，未送出";
  var r=json.Deserialize<string>(Rpc("clip",new{device.secret,game}));
  if(r=="denied"){Clear();return "配對已失效";}
  return r=="ok"?"回放已送到獨立清單，未計分":r=="duplicate"?"已有相同事件，未重複送出":"回放未送出，請檢查資料";
 }
}
partial class App {
 Bridge bridge; Button pair;bool working;DateTime next;
 void InitLink(){
  cloud.Text="未配對  ·  只在本機保存";
  try{
   bridge=new Bridge(output);
   if(bridge.device!=null){pair.Text=Lang.T("解除配對");cloud.Text=bridge.device.account+"  ·  已保存配對";}
  }catch{pair.Enabled=false;cloud.Text="無法讀取裝置授權，已停止同步";}
  poll.Tick+=(s,e)=>Upload();
 }
 void NameClick(){
  if(working||bridge==null||bridge.device==null){cloud.Text="請先配對並等待同步完成";return;}
  working=true;
  try{
   using(var form=new Form{Text=Lang.T("對手名稱設定"),ClientSize=new Size(660,300),AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),StartPosition=FormStartPosition.CenterParent,Font=Font}){
    var entry=new TextBox{Left=18,Top=178,Width=610,Text=bridge.device.profile};
    form.Controls.Add(new Label{Left=18,Top=14,Width=610,Height=154,Text=Lang.T("貼上自己的 Untapped Master Duel 公開個人頁網址。網址僅加密保存在本機。每分鐘比對配對後最近兩天的對局，只將符合的對手名稱送到測試帳號。清空並儲存即可關閉。")});
    form.Controls.Add(entry);
    form.Controls.Add(new Button{Text=Lang.T("儲存"),Left=410,Top=230,Width=210,Height=40,DialogResult=DialogResult.OK});
    if(form.ShowDialog(this)==DialogResult.OK){bridge.SetProfile(entry.Text);cloud.Text=bridge.nameStatus;next=DateTime.MinValue;}
   }
  }catch(ArgumentException){cloud.Text="請使用 ygom.untapped.gg 的個人資料頁網址";}catch{cloud.Text="設定未儲存";}
  finally{working=false;}
 }
 async void Upload(){
  if(paused||busy||working||bridge==null||bridge.device==null||DateTime.UtcNow<next)return;
  var games=store.all.Values.ToArray();monitor.Enabled=false;working=true;pair.Enabled=false;
  try{cloud.Text=await Task.Run(()=>bridge.Send(games,input));failures=0;next=DateTime.UtcNow.AddSeconds(10);}
  catch(Exception ex){int wait=Dispatch.Delay(++failures);cloud.Text=Bridge.Failure(ex)+" · "+Lang.T("稍後重試")+" "+wait+" s";next=DateTime.UtcNow.AddSeconds(wait);}
  finally{monitor.Enabled=true;working=false;pair.Text=Lang.T(bridge.device==null?"配對裝置":"解除配對");pair.Enabled=true;}
 }
 async void ClipClick(){
  if(paused||busy||working||bridge==null||bridge.device==null){cloud.Text="請先配對並等待同步完成";return;}
  working=true;pair.Enabled=false;
  try{
   var g=await Task.Run(()=>new Reader(input).clips.LastOrDefault());
   if(g==null){cloud.Text="日誌中沒有回放";return;}
   if(MessageBox.Show(Lang.T("將 "+g.date+" 播放的回放、起手及事件傳給 "+bridge.device.account+"？不會自動計分。"),"duelnote",MessageBoxButtons.YesNo)==DialogResult.Yes)
    cloud.Text=await Task.Run(()=>bridge.Clip(g));
  }catch(Exception ex){cloud.Text=Bridge.Failure(ex);}
  finally{working=false;pair.Enabled=true;pair.Text=Lang.T(bridge.device==null?"配對裝置":"解除配對");}
 }
 async void PairClick(){
  if(working)return;
  working=true;pair.Enabled=false;
  try{
   if(bridge.device!=null){
    if(MessageBox.Show(Lang.T("解除配對並停止此裝置上傳？"),"duelnote",MessageBoxButtons.YesNo)==DialogResult.Yes)cloud.Text=await Task.Run(()=>bridge.Forget());
    return;
   }
   using(var box=new Form{Text=Lang.T("duelnote  ·  裝置配對"),ClientSize=new Size(610,245),AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new SizeF(96,96),StartPosition=FormStartPosition.CenterParent,Font=Font,MaximizeBox=false}){
    var entry=new TextBox{Left=18,Top=115,Width=560,MaxLength=32,UseSystemPasswordChar=true};
    box.Controls.Add(new Label{Left=18,Top=14,Width=560,Height=96,Text=Lang.T("請在 duelnote 網頁登入自己的測試帳號，按 Connector 產生配對碼並貼上。請勿使用他人提供的配對碼。")});
    box.Controls.Add(entry);
    box.Controls.Add(new Button{Text=Lang.T("同意並配對"),Left=366,Top=166,Width=210,Height=40,DialogResult=DialogResult.OK});
    if(box.ShowDialog(this)!=DialogResult.OK)return;
    var code=entry.Text.Trim().ToLowerInvariant();entry.Clear();
    if(!System.Text.RegularExpressions.Regex.IsMatch(code,"^[a-f0-9]{32}$")){cloud.Text="請貼上完整配對碼";return;}
    cloud.Text="正在配對…";cloud.Text=await Task.Run(()=>bridge.Pair(code));next=DateTime.MinValue;
   }
  }catch(Exception ex){cloud.Text=Bridge.Failure(ex);}
  finally{working=false;pair.Enabled=true;pair.Text=Lang.T(bridge.device==null?"配對裝置":"解除配對");}
 }
}


