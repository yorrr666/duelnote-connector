using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

partial class Device {
 public Dictionary<string,string> rejected=new Dictionary<string,string>();
 public List<string> duplicates=new List<string>();
}
enum Delivery { Ignore, Queued, MissingEvents, Invalid, Delivered, Duplicate }
static class Dispatch {
 public static int Delay(int failures){return Math.Min(300,10*(1<<Math.Min(5,Math.Max(0,failures-1))));}
 static string Fingerprint(Game g){
  using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Reader.Json.Serialize(g))));
 }
 public static bool BadHand(Game g){return g.handIds==null||g.handIds.Count!=5||g.handIds.Any(id=>id<=0);}
 public static Delivery Status(Device d,Game g){
  DateTimeOffset since,at;
  if(d==null||g==null||g.replay||!g.ended||String.IsNullOrEmpty(g.id)||String.IsNullOrEmpty(g.result)||
     String.IsNullOrEmpty(g.deckId)||g.deckId=="null"||!DateTimeOffset.TryParse(d.since,out since)||
     !DateTimeOffset.TryParse(g.date,out at)||at<since)return Delivery.Ignore;
  if(d.sent.Contains(g.id))return d.duplicates.Contains(g.id)?Delivery.Duplicate:Delivery.Delivered;
  if(g.moves==null||g.moves.Count==0)return Delivery.MissingEvents;
  string previous;
  if(d.rejected.TryGetValue(g.id,out previous)&&previous==Fingerprint(g))return Delivery.Invalid;
  return Delivery.Queued;
 }
 public static Game[] Ready(Device d,IEnumerable<Game> games){
  return games.Where(g=>Status(d,g)==Delivery.Queued).OrderBy(g=>DateTimeOffset.Parse(g.date))
   .GroupBy(g=>g.id).Select(group=>group.First()).Take(10).ToArray();
 }
 public static void Ack(Device d,Game g,string reply,Action<Device> save){
  if(d.sent.Contains(g.id))return;
  if(reply=="invalid"){d.rejected[g.id]=Fingerprint(g);save(d);return;}
  if(reply!="ok"&&reply!="duplicate")throw new InvalidDataException();
  d.rejected.Remove(g.id);
  if(reply=="duplicate")d.duplicates.Add(g.id);
  d.sent.Add(g.id);save(d);
 }
}
