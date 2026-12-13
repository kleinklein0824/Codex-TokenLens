using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Web.Script.Serialization;
using System.Globalization;

namespace TokenLens
{
    public class Price
    {
        public decimal? Input { get; set; }
        public decimal? Output { get; set; }
        public decimal? Read { get; set; }
        public decimal? Write { get; set; }
        public bool Yuan { get; set; }
        public decimal? Saving(UsageView usage)
        {
            if (usage.Mixed || !usage.Cached.HasValue || !Input.HasValue || !Read.HasValue || usage.Cached<0 || Input<0 || Read<0) return null;
            return Math.Round((Input.Value-Read.Value)*usage.Cached.Value/1000000m,8);
        }
        internal decimal Estimate(Usage usage,List<string> missing,out bool hasKnownAmount)
        {
            decimal amount=0; hasKnownAmount=false;
            if (usage==null) { missing.Add("用量尚未上报"); return amount; }
            long cached=usage.Cached ?? 0, written=usage.CacheWrite ?? 0;
            if (!usage.Input.HasValue) missing.Add("输入用量未上报");
            else if (!usage.Cached.HasValue) missing.Add("缓存读取用量未上报");
            else {
                long regular=usage.Input.Value-cached-written;
                if (regular<0) missing.Add("输入与缓存 Token 数不一致");
                else if (regular>0) {
                    if (Input.HasValue && Input.Value>=0) { amount+=Input.Value*regular/1000000m; hasKnownAmount=true; }
                    else missing.Add("未设置有效输入单价");
                }
            }
            if (usage.Cached.HasValue && cached>0) {
                if (Read.HasValue && Read.Value>=0) { amount+=Read.Value*cached/1000000m; hasKnownAmount=true; }
                else missing.Add("未设置有效缓存读取单价");
            }
            if (usage.CacheWrite.HasValue && written>0) {
                if (Write.HasValue && Write.Value>=0) { amount+=Write.Value*written/1000000m; hasKnownAmount=true; }
                else missing.Add("未设置有效缓存写入单价");
            } else if (!usage.CacheWrite.HasValue && usage.Input.HasValue && usage.Cached.HasValue && usage.Input.Value>cached) {
                // The known input subtotal includes any unreported cache-write tokens, so mark it approximate.
                missing.Add("缓存写入用量未上报；未缓存部分暂按输入单价估算");
            }
            if (usage.Output.HasValue && usage.Output.Value>0) {
                if (Output.HasValue && Output.Value>=0) { amount+=Output.Value*usage.Output.Value/1000000m; hasKnownAmount=true; }
                else missing.Add("未设置有效输出单价");
            } else if (!usage.Output.HasValue) missing.Add("输出用量未上报");
            return Math.Round(amount,8);
        }
    }
    internal class CostSummary
    {
        public Dictionary<string,decimal> Amounts=new Dictionary<string,decimal>();
        public List<string> Missing=new List<string>();
        public bool HasAmount;
        public string Details;
    }
    public struct UsageView { public long? Cached; public bool Mixed; }
    public class Options
    {
        public bool Official { get; set; }
        public bool Dark { get; set; }
        public bool Session { get; set; }
        public bool ShowLogo { get; set; }
        public bool StartOnSession { get; set; }
        public bool ExitWithHost { get; set; }
        public bool LeftSide { get; set; }
        public Dictionary<string,Price> Prices { get; set; }
        public Options() { Prices=new Dictionary<string,Price>(); LeftSide=true; Dark=true; ShowLogo=true; StartOnSession=true; }
        public string PriceKey(string model) { return (Official ? "official/" : "relay/")+(model ?? "default"); }
        public Price PriceFor(string model) { Price price; return Prices.TryGetValue(PriceKey(model),out price) && price!=null ? price : new Price(); }
        internal CostSummary Estimate(Dictionary<string,Usage> usageByModel)
        {
            var result=new CostSummary(); var details=new List<string>();
            if (usageByModel==null || usageByModel.Count==0) { result.Missing.Add("暂无分模型用量"); result.Details="等待 Token 用量上报"; return result; }
            foreach (var item in usageByModel) {
                var missing=new List<string>(); bool known;
                Price price=PriceFor(item.Key);
                decimal amount=price.Estimate(item.Value,missing,out known);
                string currency=price.Yuan?"CNY":"USD";
                if (known) { decimal existing; result.Amounts.TryGetValue(currency,out existing); result.Amounts[currency]=existing+amount; result.HasAmount=true; }
                foreach (string reason in missing) { string message=item.Key+"："+reason; if(!result.Missing.Contains(message)) result.Missing.Add(message); }
                if (known) details.Add(item.Key+"  "+(price.Yuan?"¥":"$")+amount.ToString("0.########",CultureInfo.InvariantCulture));
            }
            result.Details=(details.Count==0?"暂无可计算金额":String.Join("\n",details.ToArray()))+(result.Missing.Count==0?"":"\n\n部分用量无法计价：\n"+String.Join("\n",result.Missing.ToArray()));
            return result;
        }
        public static Options Read(string dir)
        {
            try {
                Options o=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(Path.Combine(dir,"settings.json")));
                if (o!=null && o.Prices!=null) return o;
            } catch (Exception) { }
            return new Options();
        }
        public bool Save(string dir)
        {
            try {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"settings.json"),new JavaScriptSerializer().Serialize(this));
                return true;
            } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
    }
    // Incomplete lines are kept as bytes, so UTF-8 characters may span writes safely.
    internal sealed class Tail
    {
        public readonly string FileName;
        [ThreadStatic] static byte[] buffer;
        readonly MemoryStream partial=new MemoryStream();
        long offset; bool tooBig;
        DateTime modified;
        Reducer reducer=new Reducer();
        public Tail(string file) { FileName=file; }
        public Metrics Read()
        {
            if (buffer==null) buffer=new byte[65536];
            var meta=new FileInfo(FileName);
            if (offset>meta.Length || (offset!=0 && meta.Length==offset && modified!=meta.LastWriteTimeUtc)) {
                offset=0; partial.SetLength(0); tooBig=false; reducer=new Reducer();
            }
            modified=meta.LastWriteTimeUtc;
            if (meta.Length>offset) {
                using(var input=new FileStream(FileName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)) {
                    input.Seek(offset,SeekOrigin.Begin);
                    int read;
                    while ((read=input.Read(buffer,0,buffer.Length))>0) {
                        int start=0;
                        while (start<read) {
                            int newline=Array.IndexOf(buffer,(byte)10,start,read-start);
                            int length=(newline<0 ? read : newline)-start;
                            if (length+partial.Length>8388608) tooBig=true;
                            if (!tooBig && length>0) partial.Write(buffer,start,length);
                            if (newline<0) break;
                            if (!tooBig && partial.Length>0) reducer.Accept(Encoding.UTF8.GetString(partial.GetBuffer(),0,(int)partial.Length));
                            partial.SetLength(0); if (partial.Capacity>65536) partial.Capacity=0;
                            tooBig=false; start=newline+1;
                        }
                        offset+=read;
                    }
                }
            }
            return reducer.State.Snapshot();
        }
    }
    internal class Chat
    {
        public string Id, FileName;
        public DateTime Modified, FileStamp;
        public long Length;
        public string ShortId { get { return Id.Substring(Id.Length-6); } }
        public override string ToString() { return Modified.ToLocalTime().ToString("MM/dd HH:mm")+"    #"+ShortId; }
    }
    internal sealed class Feed
    {
        readonly string sessions, signal;
        DateTime scanned=DateTime.MinValue;

        List<Chat> known=new List<Chat>();
        readonly Dictionary<string,Tail> dailyTails = new Dictionary<string,Tail>();
        string follow;
        DateTime followTime;
        public Feed(string codexHome,string store) { sessions=Path.Combine(codexHome,"sessions"); signal=Path.Combine(store,"follow.txt"); }
        IEnumerable<string> Files(string root,int depth)
        {
            if (depth>5 || !Directory.Exists(root)) yield break;
            foreach(var file in Directory.EnumerateFiles(root,"*.jsonl")) yield return file;
            foreach (var dir in Directory.EnumerateDirectories(root)) {
                if ((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) continue;
                foreach(var file in Files(dir,depth+1)) yield return file;
            }
        }
        // On Windows the last-write timestamp can lag until the writer closes its handle.
        // Inspect only a small suffix when the length changes, including across midnight.
        static Chat Inspect(FileInfo file, string id, Chat old)
        {
            if (old!=null && old.Length==file.Length && old.FileStamp==file.LastWriteTimeUtc) return old;
            if (file.Length==0 || (file.Attributes&FileAttributes.ReparsePoint)!=0) return null;
            try {
                using (var input=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                    byte[] bytes=new byte[8192];
                    int n=input.Read(bytes,0,bytes.Length), end=Array.IndexOf(bytes,(byte)10,0,n);
                    if (end<0 && n<bytes.Length) return null;
                    string prefix=Encoding.UTF8.GetString(bytes,0,end<0?n:end).TrimStart('\uFEFF');
                    var meta=Json.Read(prefix).Child("payload");
                    if (meta.Text("thread_source")=="subagent" || meta.Child("source").Get("subagent")!=null ||
                        prefix.Contains("\"subagent\":{")) return null;
                    var item=new Chat { Id=id, FileName=file.FullName, Length=file.Length, FileStamp=file.LastWriteTimeUtc, Modified=file.LastWriteTimeUtc };
                    if (file.Length>bytes.Length) {
                        input.Seek(-bytes.Length,SeekOrigin.End);
                        n=input.Read(bytes,0,bytes.Length);
                    }
                    string suffix=Encoding.UTF8.GetString(bytes,0,n);
                    int pos=suffix.LastIndexOf("\n{\"timestamp\":\"",StringComparison.Ordinal);
                    int start=pos>=0 ? pos+15 : suffix.StartsWith("{\"timestamp\":\"",StringComparison.Ordinal)?14:-1;
                    if (start>=0) {
                        int stop=suffix.IndexOf('"',start); DateTime eventTime;
                        if (stop>start && DateTime.TryParse(suffix.Substring(start,stop-start),CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out eventTime) && eventTime<=DateTime.UtcNow.AddMinutes(1))
                            item.Modified=eventTime;
                    }
                    if (old!=null && old.Length<file.Length && item.Modified<=old.Modified) item.Modified=DateTime.UtcNow;
                    return item;
                }
            } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }
        void ListChats()
        {
            var candidates=new List<Chat>();
            var previous=known.ToDictionary(c=>c.FileName);
            foreach (var path in Files(sessions,0)) {
                string name=Path.GetFileNameWithoutExtension(path); Guid id;
                if (name.Length<36 || !Guid.TryParse(name.Substring(name.Length-36),out id)) continue;
                Chat old; previous.TryGetValue(path,out old);
                var item=Inspect(new FileInfo(path),id.ToString(),old);
                if (item!=null) candidates.Add(item);
            }
            known=candidates.OrderByDescending(c=>c.Modified).ToList();
        }
        public Reading Poll(string pinned,bool force)
        {
            try {
                DateTime now=DateTime.UtcNow;
                if (File.Exists(signal)) {
                    var sent=File.GetLastWriteTimeUtc(signal);
                    if (sent!=followTime) {
                        Guid id; if (Guid.TryParse(File.ReadAllText(signal).Trim(),out id)) { follow=id.ToString(); followTime=sent; force=true; }
                    }
                } else follow=null;
                if (force || (now-scanned).TotalSeconds>4) { ListChats(); scanned=now; }
                Chat chat=null; string origin="最近活跃";
                if (pinned!=null) { chat=known.FirstOrDefault(c=>c.Id==pinned); origin="已固定"; }
                else {
                    if (follow!=null && (now-followTime).TotalHours<12) {
                        chat=known.FirstOrDefault(c=>c.Id==follow); if (chat!=null) origin="插件跟随";
                    }
                    if (chat==null) chat=known.FirstOrDefault();
                }
                var data=new Reading { Chat=chat, Origin=origin, Choices=known.Take(20).ToList() };
                DateTime day=DateTime.Today;
                var active=known.Where(c=>c==chat || c.Modified.ToLocalTime().Date>=day || c.FileStamp.ToLocalTime().Date>=day).ToList();
                var files=new HashSet<string>(active.Select(c=>c.FileName));
                foreach (string stale in dailyTails.Keys.Where(p=>!files.Contains(p)).ToList()) dailyTails.Remove(stale);
                bool complete=true;
                foreach (Chat item in active) {
                    Tail reader;
                    if (!dailyTails.TryGetValue(item.FileName,out reader)) dailyTails[item.FileName]=reader=new Tail(item.FileName);
                    try {
                        var metrics=reader.Read(); long count;
                        if (item==chat) data.Stats=metrics;
                        if (metrics.Daily.TryGetValue(day,out count)) data.Today=(data.Today ?? 0)+count;
                    } catch (IOException) { if (item==chat) throw; complete=false; }
                      catch (UnauthorizedAccessException) { if (item==chat) throw; complete=false; }
                }
                if (!complete) data.Today=null;
                if (chat==null) { data.Note=pinned==null?"等待本地会话":"会话已移走，请切换"; return data; }
                if (data.Stats.Running && (now-(data.Stats.Updated ?? chat.Modified)).TotalMinutes>15 && (now-chat.Modified).TotalMinutes>15) {
                    data.Stats.Running=false; data.Stats.Status="长时间未更新";
                }
                return data;
            } catch (IOException) { return new Reading { Note="等待日志可用" }; }
              catch (UnauthorizedAccessException) { return new Reading { Note="无法读取本地日志" }; }
        }
    }
    internal class Reading
    {
        public string Origin,Note;
        public long? Today;
        public Chat Chat;
        public List<Chat> Choices=new List<Chat>();
        public Metrics Stats=new Metrics();
    }
}
