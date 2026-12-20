using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class App{
 int failures;
 Button monitor;
 static string L(string zh,string en,string ja){return Lang.index==0?zh:Lang.index==1?en:ja;}
 static string State8(Delivery s){
  switch(s){
   case Delivery.Queued:return L("待傳送","Queued","送信待ち");
   case Delivery.MissingEvents:return L("缺少事件","No events","イベントなし");
   case Delivery.Invalid:return L("資料被拒","Rejected","データ不備");
   case Delivery.Duplicate:return L("已略過重複","Duplicate skipped","重複除外");
   case Delivery.Delivered:return L("已送達","Delivered","送信済み");
   default:return "—";
  }
 }
 static string Issue(Game g){
  if(!g.ended)return "";
  if(g.moves==null||g.moves.Count==0)return L("缺少事件，請檢查日誌或保存回放。","No events. Check the log or save the replay.","イベントなし。ログを確認するかリプレイを保存してください。");
  return Dispatch.BadHand(g)?L("起手不完整，請保存回放。","Opening hand incomplete. Save the replay.","初手が不完全です。リプレイを保存してください。"):"";
 }
 void Monitor8(){
  if(working||busy){cloud.Text=L("正在處理，請稍後再開啟。","Busy. Try again shortly.","処理中です。しばらくお待ちください。");return;}
  if(bridge==null||bridge.device==null){cloud.Text=T("請先配對並等待同步完成");return;}
  var d=bridge.device;
  var rows=store.all.Values.Select(g=>new{game=g,state=Dispatch.Status(d,g)}).Where(r=>r.state!=Delivery.Ignore)
    .OrderBy(r=>r.state>=Delivery.Delivered).ThenByDescending(r=>r.game.date).ToArray();
  bool again=false;
  working=true;
  try{
   using(var dialog=new Form{Text="duelnote  /  "+monitor.Text,Font=Font,BackColor=BackColor,ForeColor=ForeColor,
    ClientSize=new Size(940,545),MinimumSize=new Size(785,455),StartPosition=FormStartPosition.CenterParent}){
    var grid=Columns(100);grid.RowCount=5;grid.RowStyles.Clear();grid.Padding=new Padding(16);
    foreach(int h in new[]{48,55,0,70,54})grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
    dialog.Controls.Add(grid);
    int pending=rows.Count(r=>r.state==Delivery.Queued),failed=rows.Count(r=>r.state==Delivery.Invalid),missing=rows.Count(r=>r.state==Delivery.MissingEvents);
    grid.Controls.Add(new Label{Text=d.account+"    /    "+State8(Delivery.Queued)+"  "+pending+"      "+State8(Delivery.Invalid)+"  "+failed+"      "+State8(Delivery.MissingEvents)+"  "+missing,ForeColor=mint,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
    var info=new Label{Dock=DockStyle.Fill,ForeColor=Color.LightSteelBlue};
    grid.Controls.Add(info);
    var table=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,Dock=DockStyle.Fill,BackColor=panel,ForeColor=ForeColor,BorderStyle=BorderStyle.None};
    grid.Controls.Add(table);
    table.OwnerDraw=true;
    table.DrawColumnHeader+=(s,e)=>{
     using(var bg=new SolidBrush(Color.FromArgb(34,53,75)))e.Graphics.FillRectangle(bg,e.Bounds);
     TextRenderer.DrawText(e.Graphics,e.Header.Text,table.Font,new Rectangle(e.Bounds.Left+6,e.Bounds.Top,e.Bounds.Width-8,e.Bounds.Height),Color.LightSteelBlue,TextFormatFlags.VerticalCenter|TextFormatFlags.Left);
    };
    table.DrawItem+=(s,e)=>e.DrawDefault=true;
    table.DrawSubItem+=(s,e)=>e.DrawDefault=true;
    table.Columns.Add(L("開局","Started","開始"),145);table.Columns.Add(L("牌組","Deck","デッキ"),225);
    table.Columns.Add(L("狀態","Delivery","送信状態"),170);table.Columns.Add(L("起手","Hand","初手"),85);
    table.Columns.Add(L("對手名稱","Opponent name","相手名"),220);
    foreach(var r in rows){
     var g=r.game;
     string name=r.state==Delivery.Duplicate?"—":d.named.Contains(g.id)?L("已處理","Processed","処理済み"):
      String.IsNullOrEmpty(d.profile)?L("未設定","Not configured","未設定"):
      r.state<Delivery.Delivered?"—":DateTimeOffset.Parse(g.date)<DateTimeOffset.UtcNow.AddDays(-2)?L("超過兩天","Over 2 days","2日超"):L("等待比對","Awaiting match","照合待ち");
     var item=new ListViewItem(new[]{DateTimeOffset.Parse(g.date).ToLocalTime().ToString("MM/dd HH:mm"),g.deck??"",State8(r.state),Dispatch.BadHand(g)?"! "+(g.handIds==null?0:g.handIds.Count(id=>id>0))+"/5":"5/5",name});
     item.Tag=g;
     if(r.state==Delivery.Invalid||r.state==Delivery.MissingEvents||Dispatch.BadHand(g))item.ForeColor=Color.FromArgb(255,206,128);
     table.Items.Add(item);
    }
    table.SizeChanged+=(s,e)=>table.Columns[4].Width=Math.Max(180,table.ClientSize.Width-table.Columns.Cast<ColumnHeader>().Take(4).Sum(c=>c.Width));
    var hint8=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.LightSteelBlue};
    grid.Controls.Add(hint8);
    var actions=Columns(40,36,24);grid.Controls.Add(actions);
    var retry=Tool("",()=>{again=true;dialog.Close();});
    retry.Text=L("立即重連並檢查佇列","Reconnect and check queue","再接続して確認");
    retry.Enabled=!paused;
    var one=Tool("",()=>{
     if(table.SelectedItems.Count==0)return;
     var g=(Game)table.SelectedItems[0].Tag;
     if(Dispatch.Status(d,g)!=Delivery.Invalid)return;
     d.rejected.Remove(g.id);again=true;dialog.Close();
    });
    one.Text=L("重試選取的拒收對局","Retry selected rejection","選択した不備を再試行");
    one.Visible=false;
    var close=Tool("",dialog.Close);close.Text=L("關閉","Close","閉じる");
    actions.Controls.Add(retry,0,0);actions.Controls.Add(one,1,0);actions.Controls.Add(close,2,0);
    string guide=L("只傳送配對後未送達的實戰。已送達不代表已計入統計。","Only unsent live games after pairing are queued. Delivery does not mean confirmed.","連携後の未送信の実戦のみ対象。送信済みでも集計前の場合があります。");
    hint8.Text=guide;
    table.SelectedIndexChanged+=(s,e)=>{
     var g=table.SelectedItems.Count==0?null:(Game)table.SelectedItems[0].Tag;
     bool rejected=!paused&&g!=null&&Dispatch.Status(d,g)==Delivery.Invalid;
     one.Visible=rejected;
     hint8.Text=g==null?guide:Issue(g)+(Issue(g)==""?"":"  ")+(rejected?L("核對時間及日誌後再重試。","Check the clock and log before retrying.","時刻とログを確認して再試行してください。"):guide);
    };
    Action refresh=()=>{
     int seconds=(int)Math.Max(0,Math.Ceiling((next-DateTime.UtcNow).TotalSeconds));
     info.Text=(paused?T("已暫停，保留現有紀錄"):failures>0?L("關閉視窗後重試，剩餘 ","Retry after closing, in ","閉じた後の再試行まで ")+seconds+" s":cloud.Text)
      +"   ·   "+L("檢視期間暫停傳送","Transfers paused while viewing","表示中は送信を一時停止");
    };
    using(var timer=new Timer{Interval=1000}){timer.Tick+=(s,e)=>refresh();refresh();timer.Start();dialog.ShowDialog(this);}
   }
  }finally{working=false;}
  if(again){next=DateTime.MinValue;bridge.Reconnect();Upload();}
 }
}
