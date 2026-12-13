using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TokenLens
{
    class Tests
    {
        static int Count;
        static void Check(bool condition,string label) { if (!condition) throw new Exception("FAIL: "+label); Count++; }
        static string Msg(string body) { return "{\"timestamp\":\"2026-01-05T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{"+body+"}}"; }
        static string Start=Msg("\"type\":\"task_started\",\"turn_id\":\"a\",\"model_context_window\":1000");
        static string UsageA="{\"input_tokens\":200,\"cached_input_tokens\":140,\"output_tokens\":50,\"reasoning_output_tokens\":14,\"total_tokens\":250}";
        static string UsageB="{\"input_tokens\":500,\"cached_input_tokens\":300,\"output_tokens\":100,\"reasoning_output_tokens\":35,\"total_tokens\":600}";
        static string Raw="{\"timestamp\":\"2026-01-05T10:00:00Z\",\"type\":\"token_usage_record\",\"payload\":{\"model\":\"test-model\",\"response_id\":\"1\",\"usage\":"+UsageA+",\"turn_token_usage\":"+UsageA+",\"thread_token_usage\":"+UsageA+"}}";
        static string Counts(string a,string b) { return Msg("\"type\":\"token_count\",\"info\":{\"last_token_usage\":"+a+",\"total_token_usage\":"+b+"}"); }
        static void Data(string folder)
        {
            var r=new Reducer();var m=r.State;
            r.Accept(Start);r.Accept(Raw);r.Accept(Raw);r.Accept(Counts(UsageA,UsageA));
            Check(m.Running && m.Status=="运行中","started");
            Check(m.Turn.Input==200 && m.Session.Input==200 && m.Outputs.Count==1,"raw + event deduplication");
            Check(m.Left==750 && m.Context==25,"context");Check(m.Turn.Hit==70 && m.Turn.Fresh==60,"cache fraction");
            Check(m.Turn.Total==250 && m.Turn.Reasoning==14,"reasoning excluded from sum");
            Check(m.Tps(m.Start.Value.AddSeconds(2))==25,"live TPS");
            r.Accept(Msg("\"type\":\"task_complete\",\"duration_ms\":4000,\"time_to_first_token_ms\":300"));
            Check(!m.Running && m.Tps(DateTime.UtcNow)==12.5 && m.FirstMs==300,"task timing");
            r.Accept(Start.Replace("\"a\"","\"b\"")); r.Accept(Counts(UsageA,UsageA));
            Check(m.Turn==null && m.FirstMs==null,"stale totals between turns");
            r.Accept(Counts(UsageA,UsageB)); Check(m.Turn.Input==300 && m.Turn.Output==50 && m.Session.Input==500 && m.Used==250,"turn delta and context");
            r.Accept(Msg("\"type\":\"context_compacted\""));r.Accept("{\"timestamp\":\"2026-01-05T10:00:01Z\",\"type\":\"compacted\",\"payload\":{}}");
            Check(m.Compactions==1 && m.Used==null,"compact pair");
            r.Accept(Counts(UsageA,UsageB)); Check(m.Used==null,"stale usage after compaction stays unknown");
            Check(m.Daily.Values.Sum()==600,"daily cumulative deltas are deduplicated");
            var large=new Reducer(); large.Accept(Start); large.Accept(Raw.Replace("\"model\":", "\"padding\":\""+new string('x',400000)+"\",\"model\":"));
            Check(large.State.Session.Input==200,"large usage record");
            r.Accept(Msg("\"type\":\"turn_aborted\""));Check(!m.Running && m.Status=="已中断","abort");
            r.Accept(Msg("\"type\":\"token_count\",\"rate_limits\":{\"primary\":{\"window_minutes\":10080,\"used_percent\":24.5,\"resets_at\":1800000000},\"secondary\":{\"window_minutes\":300,\"used_percent\":60}}"));
            Check(m.Hours.Remaining==40 && m.Week.Remaining==75.5 && m.Week.Reset.HasValue,"quota by window");
            r.Accept(Msg("\"type\":\"token_count\",\"rate_limits\":{\"primary\":{\"window_minutes\":60,\"used_percent\":10}}"));Check(m.Hours==null && m.Week==null,"unrelated windows");
            Check(new Usage{Input=0,Cached=0}.Hit==null && new Usage{Input=3}.Hit==null && new Usage{Input=3,Cached=4}.Fresh==null,"missing metrics");
            Check(new Price { Input=2.5m, Read=.5m }.Saving(new UsageView{Cached=125000})==.25m,"cache savings");
            Check(new Price { Input=2.5m, Read=.5m }.Saving(new UsageView{Cached=125000,Mixed=true})==null,"mixed price");
            Check(new Price().Saving(new UsageView { Cached=200 })==null,"missing price");
            var file=Path.Combine(folder,"tail.fixture"); var tail=new Tail(file);
            File.WriteAllText(file,Start+"\ninvalid\n"+new string('X',400000)+"\n"+Raw.Substring(0,84));
            Check(tail.Read().Session==null,"partial line");File.AppendAllText(file,Raw.Substring(84)+"\n");
            Check(tail.Read().Turn.Output==50 && tail.Read().Outputs.Count==1,"tail resumes");
            File.WriteAllText(file,Start+"\n"); Check(tail.Read().Session==null,"truncation");
            var prefs=new Options { Official=true }; prefs.Prices[prefs.PriceKey("alpha")]=new Price{Input=1,Read=0};prefs.Save(folder);
            var loaded=Options.Read(folder);Check(loaded.Official && loaded.PriceFor("alpha").Input==1,"local settings");loaded.Official=false;Check(loaded.PriceFor("alpha").Input==null,"mode-specific rates");
        }
        static void ReadingSessions(string folder)
        {
            var root=Path.Combine(folder,"fixture-home");var dir=Path.Combine(root,"sessions");Directory.CreateDirectory(dir);
            string a="aa000000-0000-0000-0000-000000000001", b="bb000000-0000-0000-0000-000000000002", sub="cc000000-0000-0000-0000-000000000003";
            string stamp="2026-01-05T10:00:00Z", today=DateTime.UtcNow.ToString("o"), yesterday=DateTime.Today.AddHours(-1).ToUniversalTime().ToString("o");
            string file=Path.Combine(dir,a+".jsonl");
            File.WriteAllText(file,Start+"\n"+Raw.Replace(stamp,yesterday)+"\n"+Counts(UsageA,UsageB).Replace(stamp,today)+"\n");
            File.SetLastWriteTime(file,DateTime.Today.AddDays(-2));
            File.WriteAllText(Path.Combine(dir,b+".jsonl"),Start+"\n"+Raw.Replace(stamp,today)+"\n");
            File.WriteAllText(Path.Combine(dir,sub+".jsonl"),"{\"type\":\"session_meta\",\"payload\":{\"source\":{\"subagent\": {}}}}\n"+Raw.Replace(stamp,today)+"\n");
            File.WriteAllText(Path.Combine(root,"follow.txt"),b);
            var feed=new Feed(root,root); var item=feed.Poll(null,true);
            Check(item.Chat.Id==b && item.Choices.Count==2 && item.Origin=="插件跟随","follow, exclude child logs");
            Check(item.Today==600,"local day includes a stale last-write timestamp and omits previous day");
            item=feed.Poll(a,false);Check(item.Chat.Id==a && item.Stats.Session.Total==600 && item.Today==600,"manual selection and idempotent polling");
            File.AppendAllText(file,Counts(UsageA,UsageB).Replace(stamp,today)+"\n");
            Check(feed.Poll(null,true).Today==600,"repeated usage on append");
            File.Delete(file); item=feed.Poll(a,true);
            Check(item.Chat==null && item.Today==250,"removed log is evicted");
        }
        static void Anchoring()
        {
            var a = new Anchor { Window = new Rect(0,0,1920,1020), Work = new Rect(0,0,1920,1040), Composer = new Rect(521,877,920,123), Editor = new Rect(536,895,890,50), ControlsKnown = true };
            a.Occupied.Add(new Rect(531,955,35,35));
            a.Occupied.Add(new Rect(566,955,82,35));
            a.Occupied.Add(new Rect(1281,955,105,35));
            a.Occupied.Add(new Rect(1396,955,35,35));
            Rect logo = DesktopAnchor.Logo(a,true);
            Check(!logo.IsEmpty && a.Composer.Contains(logo) && logo.Left > 648 && logo.Right < a.Composer.Left+a.Composer.Width/2,"left composer space");
            Check(!a.Occupied.Any(r => r.IntersectsWith(logo)) && !a.Editor.IntersectsWith(logo),"avoid official controls and typing");
            Check(!DesktopAnchor.Logo(a,false).IsEmpty,"right composer space");
            a.ControlsKnown=false; Check(DesktopAnchor.Logo(a,true).IsEmpty,"unknown controls hide logo"); a.ControlsKnown=true;
            a.Occupied.Add(new Rect(521,950,920,50));Check(DesktopAnchor.Logo(a,true).IsEmpty,"full toolbar hides logo"); a.Occupied.RemoveAt(a.Occupied.Count-1);
            a.Editor=a.Composer;Check(DesktopAnchor.Logo(a,true).IsEmpty,"editor-only layout hides logo");
            a.Editor=new Rect(536,895,890,50);a.Work=new Rect(0,0,700,900);Check(DesktopAnchor.Logo(a,true).IsEmpty,"no offscreen relocation");
            a.Work=a.Window; a.Scale=1.5; a.Window=new Rect(0,0,2880,1530);a.Work=a.Window;
            a.Composer=new Rect(781.5,1315.5,1380,184.5);a.Editor=new Rect(804,1342.5,1335,75);a.Occupied.Clear();a.Occupied.Add(new Rect(796.5,1432.5,175.5,52.5));
            logo=DesktopAnchor.Logo(a,true);Check(!logo.IsEmpty && logo.Width==42 && !logo.IntersectsWith(a.Editor),"scaled composer placement");
            Rect panel=DesktopAnchor.Panel(logo,a.Work,a.Scale,705,a.Composer);
            Check(panel.Bottom<=a.Composer.Top && a.Work.Contains(panel),"panel above editor");
            Check(new Options().LeftSide && new Options().ShowLogo,"left is default");
            var usage=new Usage { Input=50 };Check(Usage.Plus(usage,null)==usage,"missing usage preserves cumulative");
        }
        static Reading Fixture(DateTime now)
        {
            var turn=new Usage{ Input=128540,Cached=115200,Output=6320,Reasoning=2064 };
            return new Reading { Today=2360000, Origin="插件跟随",Chat=new Chat {Id="00000000-0000-0000-0000-000000e75d49"}, Stats=new Metrics {
                Start=now.AddSeconds(-126),DurationMs=126000,FirstMs=1230,Model="GPT-6",Effort="high",Status="已完成",Window=258400,
                Last=new Usage { Reported=84000 }, Turn=turn,Session=new Usage{Input=1015223,Cached=738120,Output=68816,Reasoning=14205},
                Compactions=2,Updated=now,Hours=new Limit {Remaining=78,Reset=now.AddMinutes(192)},Week=new Limit{Remaining=65,Reset=now.AddDays(3)},LimitsAt=now,
                Outputs=new List<long>{20,88,3,165,312,82,40,105,380,214,40,82,132,400,20,70,320,196,470}
            } };
        }
        static void Render(FrameworkElement element,string path)
        {
            element.InvalidateMeasure();element.UpdateLayout();element.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));element.Arrange(new Rect(element.DesiredSize)); element.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth*2),(int)Math.Ceiling(element.ActualHeight*2),192,192,PixelFormats.Pbgra32);
            bmp.Render(element); var enc=new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp)); using (var file=File.Create(path)) enc.Save(file);
        }
        static void Click(Dashboard view,string name) { view.Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void PanelLayout(string folder, Reading reading, DateTime now)
        {
            var ui = new Dashboard(new Options { Official=true, Dark=true }, null);
            ui.Update(reading,now);
            var shell = new PanelSurface(ui);
            Check(ui.Card.Resources["Hero"] is System.Windows.Media.LinearGradientBrush,"telemetry gradient palette");
            Check(ui.Card.Width==480,"expanded hi-density dashboard");
            var viewport = ui.Find<ScrollViewer>("Viewport");
            shell.Transition(true,false,delegate {});
            foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 }) {
                foreach (double height in new[] { 760.0, 683.0, 410.0, 760.0 }) {
                    var work = new Rect(0,0,1440*scale,1000*scale);
                    var composer = new Rect(140*scale,(height+8)*scale,840*scale,128*scale);
                    var logo = new Rect(160*scale,composer.Top+75*scale,28*scale,28*scale);
                    viewport.ScrollToTop();
                    var box = shell.Fit(logo,work,scale,composer);
                    Size size = new Size(box.Width/scale,box.Height/scale);
                    shell.Measure(size);shell.Arrange(new Rect(size));shell.UpdateLayout();
                    Check(box.Bottom<=composer.Top && box.Top>=work.Top && shell.RenderTransformOrigin.X<.05,"anchor and height "+scale);
                    if(height>=500) Check(viewport.VerticalOffset==0,"no clipped top after resizing "+scale);
                    Check(viewport.ComputedVerticalScrollBarVisibility!=Visibility.Visible && viewport.ActualWidth>=476,"full-width viewport "+scale);
                    Check(height<500 ? viewport.ScrollableHeight>150 : viewport.ScrollableHeight<1,"scroll threshold "+height+" @ "+scale+" overflow "+viewport.ScrollableHeight);
                    if (height<500) {
                        var footer = ui.Find<Button>("More");
                        var before=footer.TranslatePoint(new Point(),shell);
                        viewport.ScrollToEnd();shell.UpdateLayout();
                        Check(viewport.VerticalOffset>0 && before==footer.TranslatePoint(new Point(),shell),"fixed footer "+scale);
                        var week=ui.Find<TextBlock>("Week");
                        Check(week.TranslatePoint(new Point(0,week.ActualHeight),viewport).Y<=viewport.ActualHeight,"last row reachable "+scale);
                    }
                    if (scale==1.25 && height==683) {
                        var bmp = new RenderTargetBitmap((int)box.Width,(int)box.Height,120,120,PixelFormats.Pbgra32);
                        bmp.Render(shell);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                        using(var file=File.Create(Path.Combine(folder,"official-125.png"))) png.Save(file);
                    }
                }
            }
            int hides=0;
            shell.Transition(false,false,delegate { hides++; });
            Check(!shell.IsOpen && shell.Opacity==0 && hides==1,"reduced motion close");
        }
        static void Lifetime()
        {
            var t=DateTime.UtcNow;
            var l=new HostLifetime();
            Check(!l.ShouldExit(true,false,t),"standalone launch remains usable");
            Check(!l.ShouldExit(true,true,t) && !l.ShouldExit(true,false,t.AddSeconds(1)),"host seen before exit");
            Check(!l.ShouldExit(true,false,t.AddSeconds(5)),"host restart grace");
            Check(!l.ShouldExit(true,true,t.AddSeconds(6)),"restart cancels pending exit");
            Check(!l.ShouldExit(true,false,t.AddSeconds(12)) && l.ShouldExit(true,false,t.AddSeconds(18)),"exit after sustained absence");
            Check(!l.ShouldExit(false,false,t.AddSeconds(19)) && !l.ShouldExit(true,false,t.AddSeconds(35)),"disabled exit resets state");
            const string app=@"C:\Program Files\WindowsApps\OpenAI.Codex_123_x64__test\app\";
            Check(DesktopAnchor.IsHostPath(app+"ChatGPT.exe") && DesktopAnchor.IsHostPath(app+"Codex.exe"),"packaged hosts");
            Check(!DesktopAnchor.IsHostPath(app+@"resources\codex.exe") && !DesktopAnchor.IsHostPath(@"C:\bin\codex.exe"),"CLI excluded");
            Check(!typeof(Desktop).Assembly.GetReferencedAssemblies().Any(n=>n.Name=="System.Windows.Forms"),"no tray library");
        }
        static void Ui(string root)
        {
            var app=new Application();var now=DateTime.UtcNow;
            Check(new Options().Dark,"Nightshift starts in dark mode");
            var prefs=new Options { Dark=false };var ui=new Dashboard(prefs,null);var fixture=Fixture(now);
            PanelLayout(root,fixture,now);
            var rate=new Price{Input=2.5m,Read=.25m};prefs.Prices[prefs.PriceKey(fixture.Stats.Model)]=rate;
            ui.Update(fixture,now);Render(ui.Card,Path.Combine(root,"relay.png"));
            Check(ui.Find<TextBlock>("Hit").Text=="89.62%" && ui.Find<TextBlock>("Today").Text=="今日 2.36M","cache precision and daily display");
            double relayHeight=ui.Card.ActualHeight;Check(ui.Find<StackPanel>("OfficialInfo").Visibility==Visibility.Collapsed,"relay layout");
            Click(ui,"Theme");Render(ui.Card,Path.Combine(root,"relay-dark.png"));
            var stress=Fixture(now); stress.Stats.Model=new string('W',80); stress.Stats.DurationMs=1;
            ui.Update(stress,now); ui.Card.UpdateLayout();
            var model=ui.Find<TextBlock>("Model"); var badge=ui.Find<Border>("StatusBadge");
            Check(model.TranslatePoint(new Point(model.ActualWidth,0),badge).X<=0,"long model avoids status badge");
            var speed=ui.Find<TextBlock>("Speed"); var trace=ui.Find<Canvas>("Trace");
            Check(speed.TranslatePoint(new Point(speed.ActualWidth,0),trace).X<=0,"high TPS avoids sparkline");
            ui.Update(fixture,now); Click(ui,"Direct");prefs.Prices[prefs.PriceKey(fixture.Stats.Model)]=rate;
            ui.Update(fixture,now); Render(ui.Card,Path.Combine(root,"official.png"));
            Click(ui,"Theme");Render(ui.Card,Path.Combine(root,"official-light.png"));Click(ui,"Theme");
            Check(ui.Card.ActualHeight>relayHeight+90 && ui.Find<StackPanel>("OfficialInfo").ActualHeight>75,"two quota rows visible");Check(ui.Find<TextBlock>("Week").Text.Contains("65%") && ui.Find<TextBlock>("Hours").Text.Contains("78%"),"official layout");
            ui.Update(fixture,now.AddDays(4));Check(ui.Find<TextBlock>("Week").Text=="—","expired limit");
            Click(ui,"AllTurns");Check(ui.Find<TextBlock>("Input").Text=="1,015,223","session selector");
            Click(ui,"Savings");Render(ui.Card,Path.Combine(root,"pricing.png"));
            ui.Find<TextBox>("CachePrice").Text="invalid";Click(ui,"SavePrice");Check(ui.Pricing,"validate rates");
            ui.Find<TextBox>("CachePrice").Text="4";Click(ui,"Yuan");Click(ui,"SavePrice");Check(!ui.Pricing && prefs.PriceFor(fixture.Stats.Model).Yuan && prefs.PriceFor(fixture.Stats.Model).Read==4,"save higher cache read rate");
            Click(ui,"Proxy");Click(ui,"Theme");ui.Update(new Reading(),now);Render(ui.Card,Path.Combine(root,"waiting.png"));
            Check(ui.Find<TextBlock>("Hit").Text=="—","empty state");
            var defaults=new Options(); var settings=new Dashboard(defaults,root);
            Click(settings,"More");
            Check(settings.Settings && !settings.Pricing,"settings accessible");
            Render(settings.Card,Path.Combine(root,"settings.png"));
            Check(settings.Find<CheckBox>("ShowLogo").IsChecked==true && !defaults.ExitWithHost && defaults.StartOnSession,"logo only by default");
            foreach (string key in new[]{"ShowLogo","StartOnSession","ExitWithHost"}) {
                var cb=settings.Find<CheckBox>(key); cb.IsChecked=!(cb.IsChecked==true); cb.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
            Click(settings,"OnRight"); var saved=Options.Read(root);
            Check(!saved.ShowLogo && !saved.LeftSide && !saved.StartOnSession && saved.ExitWithHost,"persist independent controls");
            bool quit=false; settings.Exit=delegate {quit=true;}; Click(settings,"QuitApp"); Check(quit,"exit without tray");
            Click(settings,"Rates"); Check(settings.Pricing && !settings.Settings,"settings to rates");
            settings.Back(); Click(settings,"More"); settings.Back(); Check(!settings.Pricing && !settings.Settings,"escape returns home");
        }
        [STAThread] public static int Main(string[] args)
        {
            try {
                string folder=args[0];Directory.CreateDirectory(folder);Data(folder);ReadingSessions(folder);Anchoring();Lifetime();Ui(folder);
                if (args.Length>1) {
                    var m=new Tail(args[1]).Read();
                    Console.WriteLine("Live file: model={0}, used={1}, window={2}, turn={3}, cumulative={4}, cache={5}, events={6}",m.Model,m.Used,m.Window,m.Turn==null?null:m.Turn.Total,m.Session==null?null:m.Session.Total,m.Turn==null?null:m.Turn.Cached,m.Outputs.Count);
                    Check(m.Turn!=null && m.Window>0 && m.Session!=null,"real session");
                    Console.WriteLine("Compactions={0}, status={1}, today={2}",m.Compactions,m.Status,m.Daily.Where(k=>k.Key==DateTime.Today).Sum(k=>k.Value));
                }
                Console.WriteLine("PASS: "+Count+" tests");return 0;
            } catch(Exception e) { Console.WriteLine(e);return 1; }
        }
    }
}
