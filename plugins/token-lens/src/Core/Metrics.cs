using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace TokenLens
{
    internal static class Json
    {
        public static Map Read(string line)
        {
            try { return new JavaScriptSerializer { RecursionLimit = 48, MaxJsonLength = 8388608 }.DeserializeObject(line) as Map; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }
        public static object Get(this Map map, string key) { object value; return map != null && map.TryGetValue(key, out value) ? value : null; }
        public static Map Child(this Map map, string key) { return map.Get(key) as Map; }
        public static string Text(this Map map, string key) { return map.Get(key) as string; }
        public static long? Num(this Map map, string key)
        {
            long v;
            return long.TryParse(Convert.ToString(map.Get(key), CultureInfo.InvariantCulture), out v) && v >= 0 && v < 9000000000000000L ? (long?)v : null;
        }
        public static DateTime? Epoch(long? s)
        {
            if (s > 100000000000L) s /= 1000;
            return s != null && s < 250000000000L ? (DateTime?)new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(s.Value) : null;
        }
    }

    internal class Usage
    {
        public long? Input, Cached, CacheWrite, Output, Reasoning, Reported;
        public long? Total { get { return Reported ?? (Input + Output); } }
        public long? Fresh { get { return Cached <= Input ? Input - Cached : null; } }
        public double? Hit { get { return Input > 0 && Cached <= Input ? 100.0 * Cached / Input : null; } }
        static long? CacheWriteTokens(Map usage)
        {
            long? direct=usage.Num("cache_write_input_tokens") ?? usage.Num("cache_write_tokens") ?? usage.Num("cache_creation_input_tokens");
            if (direct.HasValue) return direct;
            Map details=usage.Child("input_tokens_details");
            direct=details.Num("cache_write_tokens") ?? details.Num("cache_creation_tokens");
            if (direct.HasValue) return direct;
            Map lifetimes=details.Child("cache_write_tokens_details");
            long? shortTtl=lifetimes.Num("ttl_30m_tokens"), longTtl=lifetimes.Num("ttl_12h_tokens");
            return shortTtl.HasValue || longTtl.HasValue ? (long?)((shortTtl ?? 0)+(longTtl ?? 0)) : null;
        }
        public static Usage Parse(Map m)
        {
            if (m == null) return null;
            return new Usage { Input=m.Num("input_tokens"), Cached=m.Num("cached_input_tokens") ?? m.Num("cache_read_input_tokens") ?? m.Child("input_tokens_details").Num("cached_tokens"),
                CacheWrite=CacheWriteTokens(m), Output=m.Num("output_tokens"), Reasoning=m.Num("reasoning_output_tokens") ?? m.Child("output_tokens_details").Num("reasoning_tokens"), Reported=m.Num("total_tokens") };
        }
        static long? Delta(long? n, long? b) { return b == null ? n : n >= b ? n - b : null; }
        public Usage Since(Usage b)
        {
            if (b == null) return this;
            return new Usage { Input=Delta(Input,b.Input), Cached=Delta(Cached,b.Cached), CacheWrite=Delta(CacheWrite,b.CacheWrite), Output=Delta(Output,b.Output),
                Reasoning=Delta(Reasoning,b.Reasoning), Reported=Delta(Total,b.Total) };
        }
        public static Usage Plus(Usage a, Usage b)
        {
            if (a == null) return b;
            if (b == null) return a;
            return new Usage { Input=a.Input+b.Input, Cached=a.Cached+b.Cached, CacheWrite=a.CacheWrite+b.CacheWrite, Output=a.Output+b.Output, Reasoning=a.Reasoning+b.Reasoning, Reported=a.Total+b.Total };
        }
        public bool SameAs(Usage b) { return b != null && Input==b.Input && Output==b.Output && Total==b.Total && Reasoning==b.Reasoning && Cached==b.Cached && CacheWrite==b.CacheWrite; }
    }

    internal class Limit
    {
        public double Remaining;
        public DateTime? Reset;
        public static Limit Read(Map window)
        {
            double v;
            if (!double.TryParse(Convert.ToString(window.Get("used_percent"), CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out v) || double.IsNaN(v) || v < 0 || v > 100) return null;
            return new Limit { Remaining=100-v, Reset=Json.Epoch(window.Num("resets_at")) };
        }
    }

    internal class Metrics
    {
        public string Model, Effort, Status="等待记录";
        public Usage Session, Turn, Last;
        public Dictionary<string,Usage> SessionByModel = new Dictionary<string,Usage>();
        public Dictionary<string,Usage> TurnByModel = new Dictionary<string,Usage>();
        public DateTime? Start, End, Updated, LimitsAt;
        public long? Window, DurationMs, FirstMs;
        public int Compactions;
        public bool MixedModels, TurnMixed, Running;
        public Limit Hours, Week;
        public List<long> Outputs = new List<long>();
        public Dictionary<DateTime,long> Daily = new Dictionary<DateTime,long>();
        public long? Used { get { return Last == null ? null : Last.Total; } }
        public long? Left { get { return Used != null && Window > 0 ? (long?)Math.Max(0, Window.Value - Used.Value) : null; } }
        public double? Context { get { return Window > 0 ? Used * 100.0 / Window : null; } }
        public double? Seconds(DateTime now)
        {
            if (DurationMs.HasValue) return DurationMs / 1000.0;
            DateTime? end = Running ? now : End;
            return Start.HasValue && end >= Start ? (double?)(end.Value - Start.Value).TotalSeconds : null;
        }
        public double? Tps(DateTime now)
        {
            double? t=Seconds(now);
            return Turn != null && t > 0 && Turn.Output > 0 ? Turn.Output / t : null;
        }
        public Metrics Snapshot() { var copy=(Metrics)MemberwiseClone(); copy.Outputs=new List<long>(Outputs); copy.Daily=new Dictionary<DateTime,long>(Daily); copy.SessionByModel=new Dictionary<string,Usage>(SessionByModel); copy.TurnByModel=new Dictionary<string,Usage>(TurnByModel); return copy; }
    }

    internal sealed class Reducer
    {
        public Metrics State = new Metrics();
        Usage baseline;
        string turnId, firstModel, turnModel, lastResponse;
        DateTime? lastCompact;
        string compactKind;
        bool rawTurn;

        void Begin(string id, DateTime? at, long? window)
        {
            if (!String.IsNullOrEmpty(id) && id==turnId && State.Running) return;
            turnId=id; baseline=State.Session; rawTurn=false;
            State.Start=at; State.End=null; State.DurationMs=null; State.FirstMs=null;
            State.Turn=null; State.TurnByModel=new Dictionary<string,Usage>(); State.Status="运行中"; State.Running=true;
            turnModel=null; State.TurnMixed=false;
            if (window>0) State.Window=window;
        }
        void Finish(Map p, DateTime? at, string status)
        {
            if (turnId!=null && p.Text("turn_id")!=null && p.Text("turn_id")!=turnId) return;
            State.Status=status; State.Running=false; State.Start=Json.Epoch(p.Num("started_at")) ?? State.Start;
            State.End=Json.Epoch(p.Num("completed_at")) ?? at; State.DurationMs=p.Num("duration_ms"); State.FirstMs=p.Num("time_to_first_token_ms");
        }
        static void AddByModel(Dictionary<string,Usage> totals,string model,Usage usage)
        {
            if (usage==null) return;
            string key=String.IsNullOrEmpty(model)?"未知模型":model;
            Usage current; totals.TryGetValue(key,out current);
            totals[key]=Usage.Plus(current,usage);
        }
        void Record(Usage last, Usage total, Usage turn, DateTime? at)
        {
            var s=State;
            bool changed=total==null || !total.SameAs(s.Session);
            Usage costDelta=null;
            bool costChanged=false;
            if (total!=null) { costChanged=!total.SameAs(s.Session); if(costChanged) costDelta=total.Since(s.Session); }
            else if (last!=null && !last.SameAs(s.Last)) { costChanged=true; costDelta=last; }
            if (costChanged && costDelta!=null) { AddByModel(s.SessionByModel,s.Model,costDelta); AddByModel(s.TurnByModel,s.Model,costDelta); }
            if (changed && at.HasValue) {
                Usage delta = total == null ? last : total.Since(s.Session);
                long? count = delta == null ? null : delta.Total;
                if (count.HasValue) {
                    DateTime day = at.Value.ToLocalTime().Date;
                    long previous; s.Daily.TryGetValue(day, out previous);
                    s.Daily[day] = previous + count.Value;
                }
            }
            if (last != null && changed) {
                s.Last=last;
                if (last.Output.HasValue && changed) {
                    s.Outputs.Add(last.Output.Value);
                    if (s.Outputs.Count>28) s.Outputs.RemoveAt(0);
                }
            }
            if (total != null) s.Session=total;
            if (turn != null) { s.Turn=turn; rawTurn=true; }
            else if (total!=null && changed && s.Start.HasValue) { s.Turn=total.Since(baseline); rawTurn=false; }
            else if (total==null && last!=null && !rawTurn && s.Start.HasValue) s.Turn=last;
            if (changed && s.Model!=null) {
                firstModel=firstModel ?? s.Model; turnModel=turnModel ?? s.Model;
                s.MixedModels |= firstModel!=s.Model; s.TurnMixed |= turnModel!=s.Model;
            }
        }
        void ReadLimits(Map limits, DateTime? at)
        {
            if (limits==null) return;
            string id=limits.Text("limit_id");
            if (!String.IsNullOrEmpty(id) && !id.Equals("codex",StringComparison.OrdinalIgnoreCase)) return;
            var h=limits.Child("primary"); var w=limits.Child("secondary");
            if (h==null && w==null) return;
            State.Hours=State.Week=null; State.LimitsAt=at;
            foreach (var candidate in new [] { h,w }) {
                long? mins=candidate.Num("window_minutes") ?? candidate.Num("window_duration_mins") ?? candidate.Num("window_duration_minutes");
                if (mins==300) State.Hours=Limit.Read(candidate);
                if (mins==10080) State.Week=Limit.Read(candidate);
            }
        }
        void Compact(string kind, DateTime? at)
        {
            // A compaction can be serialized both as a replacement and as its notification.
            if (kind!=compactKind && lastCompact.HasValue && at.HasValue && Math.Abs((at.Value-lastCompact.Value).TotalSeconds)<5) return;
            State.Compactions++; lastCompact=at; compactKind=kind; State.Last=null;
        }
        public void Accept(string line)
        {
            // Never interpret JSON embedded in a chat message as an event.
            if (line.Length>8388608 || (line.IndexOf("token_usage_record",StringComparison.Ordinal)<0 && line.IndexOf("event_msg",StringComparison.Ordinal)<0 && line.IndexOf("turn_context",StringComparison.Ordinal)<0 && line.IndexOf("compacted",StringComparison.Ordinal)<0)) return;
            if (line.IndexOf("\"item_completed\"",StringComparison.Ordinal)>=0 && line.IndexOf("ompaction",StringComparison.Ordinal)<0) return;
            Map record=Json.Read(line), p=record.Child("payload"); if (p==null) return;
            string type=record.Text("type"), ev=p.Text("type");
            DateTime time; DateTime? at=DateTime.TryParse(record.Text("timestamp"), CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time) ? (DateTime?)time : null;
            if (type=="turn_context") { State.Model=p.Text("model") ?? State.Model; State.Effort=p.Text("effort"); return; }
            if (type=="compacted") { Compact(type,at); return; }
            if (type=="token_usage_record") {
                string response=p.Text("response_id"); if (response!=null && response==lastResponse) return;
                lastResponse=response; State.Model=p.Text("model") ?? State.Model;
                var last=Usage.Parse(p.Child("usage")); var total=Usage.Parse(p.Child("thread_token_usage"));
                Record(last, total ?? Usage.Plus(State.Session,last), Usage.Parse(p.Child("turn_token_usage")), at);
                State.Updated=at; return;
            }
            if (type!="event_msg") return;
            switch (ev) {
                case "task_started": case "turn_started": Begin(p.Text("turn_id"),Json.Epoch(p.Num("started_at")) ?? at,p.Num("model_context_window"));break;
                case "task_complete": case "turn_complete": Finish(p,at,"已完成");break;
                case "turn_aborted": case "task_aborted": case "turn_cancelled": Finish(p,at,"已中断");break;
                case "turn_failed": case "task_failed": case "error": Finish(p,at,"出错");break;
                case "context_compacted": Compact(ev,at);break;
                case "item_completed": if (p.Child("item").Text("type")=="ContextCompaction") Compact(ev,at); else return; break;
                case "token_count":
                    var info=p.Child("info"); long? limit=info.Num("model_context_window");
                    if (limit>0) State.Window=limit;
                    if (info!=null) Record(Usage.Parse(info.Child("last_token_usage")), Usage.Parse(info.Child("total_token_usage")), null, at);
                    ReadLimits(p.Child("rate_limits"),at); break;
                default: return;
            }
            State.Updated=at ?? State.Updated;
        }
    }
}
