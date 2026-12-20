using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Diagnostics;

static class Lang {
 static readonly string pref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"duelnote","ConnectorCloud3","language.txt");
 public static int index=Read();
 static int Read(){try{int i=Int32.Parse(File.ReadAllText(pref));return i>=0&&i<3?i:0;}catch{return 0;}}
 public static bool Save(){try{File.WriteAllText(pref,index.ToString());return true;}catch{return false;}}
 static readonly Dictionary<string,string[]> labels=new Dictionary<string,string[]>();
 static readonly Dictionary<string,string[]> names;
 static readonly string[] phrases;
 static Lang(){
  var asm=typeof(Lang).Assembly;
  using(var sr=new StreamReader(asm.GetManifestResourceStream("labels"))){
   string line;
   while((line=sr.ReadLine())!=null){
    if(line.Length==0)continue;
    var v=line.Split('|');labels.Add(v[0],v);
   }
  }
  phrases=labels.Keys.Where(x=>x.Length>1).OrderByDescending(x=>x.Length).ToArray();
  using(var sr=new StreamReader(asm.GetManifestResourceStream("names")))
   names=new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<Dictionary<string,string[]>>(sr.ReadToEnd());
 }
 public static string T(string s){
  if(index==0||String.IsNullOrEmpty(s))return s;
  if(labels.ContainsKey(s))return labels[s][index];
  foreach(var k in phrases)if(s.Contains(k))s=s.Replace(k,labels[k][index]);
  return s;
 }
 public static string Card(int id){
  string[] v;
  if(!names.TryGetValue(id.ToString(),out v))return "#"+id;
  return String.IsNullOrEmpty(v[index])?v[0]:v[index];
 }
}
class LocalLabel:Label{
 string raw="";
 public override string Text{get{return base.Text;}set{raw=value;base.Text=Lang.T(value);}}
 public void Translate(){base.Text=Lang.T(raw);}
}
partial class App{
 LocalLabel status=new LocalLabel(),summary=new LocalLabel(),cloud=new LocalLabel();
 Button pause,clip,namesButton;
 ComboBox languages=new ComboBox();
 ContextMenuStrip menu=new ContextMenuStrip();
 const string hint="每 5 秒檢查日誌。關閉視窗會結束程式，縮至系統列可繼續記錄。";
 const string privacy="配對後傳送 Companion 狀態、日誌更新時間、新對局的主牌與額外牌表、手牌、公開卡、動作和時間。回放需手動傳送，原始日誌不上傳。";
 static string T(string s){return Lang.T(s);}
 Button Tool(string key,Action action){
  var b=new Button{FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=ForeColor,Tag=key,Dock=DockStyle.Fill,Margin=new Padding(4)};
  b.FlatAppearance.BorderColor=Color.FromArgb(60,85,105);b.Click+=(s,e)=>action();return b;
 }
 TableLayoutPanel Columns(params float[] widths){
  var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=widths.Length,RowCount=1,Margin=Padding.Empty};
  foreach(var w in widths)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
  grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));return grid;
 }
 void Translate(){
  foreach(var label in new[]{status,summary,cloud})label.Translate();
  foreach(Control x in tools.Controls)x.Text=T((string)x.Tag);
  diagnose.Text=L("連線診斷","Diagnostics","接続診断");pause.Text=T(paused?"繼續讀取":"暫停讀取");
  pair.Text=T(bridge!=null&&bridge.device!=null?"解除配對":"配對裝置");
  monitor.Text=L("傳送管理","Delivery queue","送信管理");clip.Text=T("傳送最近回放");namesButton.Text=T("對手名稱設定");
  help.Text=T(hint);notice.Text=T(privacy);ShowVersion();
  menu.Items[0].Text=T("開啟 Connector");menu.Items[1].Text=T("結束");
  RefreshList();
 }
 TableLayoutPanel tools;
 Label help=new Label(),notice=new Label();
 public App(){
  Text="duelnote Connector  ·  0.5.0";
  AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
  Font=new Font("Segoe UI",12);BackColor=Color.FromArgb(12,21,33);ForeColor=Color.WhiteSmoke;
  StartPosition=FormStartPosition.CenterScreen;AutoScroll=true;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  ClientSize=new Size(Math.Min(1020,area.Width-50),Math.Min(790,area.Height-65));
  var root=Columns(100);root.Padding=new Padding(18,10,18,8);root.MinimumSize=new Size(900,660);
  root.RowCount=9;root.RowStyles.Clear();
  foreach(int h in new[]{58,32,34,0,55,36,60,54,76})
   root.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
  Controls.Add(root);
  var head=Columns(80,20);root.Controls.Add(head,0,0);
  head.Controls.Add(new Label{Text="duelnote  /  Connector    0.5.0",Font=new Font("Segoe UI",18,FontStyle.Bold),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
  languages.DropDownStyle=ComboBoxStyle.DropDownList;languages.Dock=DockStyle.Fill;languages.Margin=new Padding(4,12,4,4);
  languages.FlatStyle=FlatStyle.Flat;languages.BackColor=panel;languages.ForeColor=mint;
  languages.Items.AddRange(new object[]{"繁體中文","English","日本語"});languages.SelectedIndex=Lang.index;head.Controls.Add(languages);
  status.ForeColor=cloud.ForeColor=mint;status.Text="正在檢查 Untapped 日誌…";
  root.Controls.Add(status,0,1);root.Controls.Add(summary,0,2);
  var body=Columns(39,61);root.Controls.Add(body,0,3);
  list.BorderStyle=BorderStyle.None;list.BackColor=panel;list.IntegralHeight=false;list.HorizontalScrollbar=true;
  list.FormattingEnabled=true;list.Format+=(s,e)=>{var g=(Game)e.ListItem;e.Value=g.date.Substring(5,11).Replace("T"," ")+"    "+T(g.result==""?"未結算":g.result)+"    "+g.deck;};
  detail.Multiline=true;detail.ReadOnly=true;detail.BackColor=panel;detail.BorderStyle=BorderStyle.None;detail.ScrollBars=ScrollBars.Vertical;
  list.ForeColor=detail.ForeColor=ForeColor;list.Dock=detail.Dock=DockStyle.Fill;
  body.Controls.Add(list);body.Controls.Add(detail);list.SelectedIndexChanged+=(s,e)=>ShowGame();
  tools=Columns(16,17,19,18,17,13);diagnose=Tool("",Diagnose);root.Controls.Add(tools,0,4);
  pause=Tool("暫停讀取",()=>{paused=!paused;pause.Text=T(paused?"繼續讀取":"暫停讀取");stamp=null;if(paused)status.Text="已暫停，保留現有紀錄";else Check();});
  tools.Controls.AddRange(new Control[]{pause,diagnose,Tool("重新檢查",()=>{if(!paused){stamp=null;Check();}}),Tool("開啟資料夾",()=>Process.Start("explorer.exe","\""+output+"\"")),Tool("縮至系統列",Hide),Tool("結束",Close)});
  root.Controls.Add(help,0,5);root.Controls.Add(cloud,0,6);root.Controls.Add(notice,0,8);
  help.ForeColor=notice.ForeColor=Color.LightSteelBlue;
  foreach(Label l in new Label[]{status,summary,cloud,help,notice}){l.Dock=DockStyle.Fill;l.TextAlign=ContentAlignment.MiddleLeft;}
  var actions=Columns(26,26,24,24);monitor=Tool("",Monitor8);monitor.ForeColor=mint;root.Controls.Add(actions,0,7);
  clip=Tool("傳送最近回放",ClipClick);namesButton=Tool("對手名稱設定",NameClick);pair=Tool("配對裝置",PairClick);
  actions.Controls.AddRange(new Control[]{monitor,clip,namesButton,pair});
  menu.Font=Font;menu.Items.Add("",null,(s,e)=>Restore());menu.Items.Add("",null,(s,e)=>Close());
  InitLink();Translate();Shown+=(s,e)=>StartVersions();
  languages.SelectedIndexChanged+=(s,e)=>{Lang.index=languages.SelectedIndex;Translate();if(!Lang.Save())cloud.Text="設定未儲存";};
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Icon=Icon;tray.Text="duelnote Connector";
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Restore();tray.Visible=true;
  FormClosed+=(s,e)=>{poll.Stop();tray.Dispose();};
  poll.Tick+=(s,e)=>Check();Shown+=(s,e)=>{RefreshList();poll.Start();Check();};
 }
 void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
 void ShowGame(){
  var g=list.SelectedItem as Game;
  if(g==null){detail.Text="\r\n  "+T("等待對局資料");return;}
  var sep=Lang.index==1?", ":"、";
  detail.Text=(Issue(g)==""?"":"  !  "+Issue(g)+"\r\n\r\n")+"  "+g.date.Substring(0,19).Replace("T"," ")+"   ·   "+T("回合數")+" "+g.turns+
   "\r\n  "+g.deck+"   /   "+T(g.result==""?"未結算":g.result)+"   /   "+T("硬幣")+" "+(g.coin==""?"—":T(g.coin))+"   /   "+T(g.turn==""?"順序未知":g.turn+"手")+
   "\r\n\r\n  "+T("起手五張")+"\r\n  "+(g.handIds.Count==0?T("資料不足"):String.Join(sep,g.handIds.Select(Lang.Card)))+
   (g.turn=="後"?"\r\n\r\n  "+T("第六張")+"    "+(g.sixthId==0?T("未觀察到"):Lang.Card(g.sixthId)):"")+
   "\r\n\r\n  "+T("對手公開卡")+"\r\n  "+(g.opponentIds.Count==0?T("尚無資料"):String.Join(sep,g.opponentIds.Select(Lang.Card)));
 }
}
