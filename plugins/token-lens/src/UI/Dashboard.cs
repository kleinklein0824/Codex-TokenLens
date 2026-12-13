using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace TokenLens
{
    internal class Dashboard
    {
        public readonly Border Card;
        public bool Pinned, MenuOpen;
        public Action Changed=delegate {}, Close=delegate {}, Exit=delegate {}, Refresh=delegate {};
        public Action<string> Select=delegate {};
        public bool Settings { get { return Find<StackPanel>("Settings").Visibility==Visibility.Visible; } }
        public bool Pricing { get { return Find<StackPanel>("Pricing").Visibility==Visibility.Visible; } }
        readonly Options options;
        readonly string store;
        Reading reading=new Reading();
        bool yuan;
        string priceModel;
        public T Find<T>(string name) where T:FrameworkElement { return (T)Card.FindName(name); }
        Button B(string name) { return Find<Button>(name); }
        Brush Ink(string name) { return (Brush)Card.Resources[name]; }
        void Label(string name,string value) { var t=Find<TextBlock>(name); if (t.Text!=value) t.Text=value; }
        static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US");
        const string Dash="—";
        public static string N(long? v) { return v.HasValue ? v.Value.ToString("N0",En) : Dash; }
        public static string Pc(double? v) { return v.HasValue ? v.Value.ToString("0.#",En)+"%" : Dash; }
        static string Compact(long? v) { return v>=1000000 ? (v/1000000.0).Value.ToString("0.##",En)+"M" : v>=10000 ? (v/1000.0).Value.ToString("0.#",En)+"k" : N(v); }
        static string Elapsed(double? v)
        {
            if (!v.HasValue || v>3000000000) return Dash;
            var t=TimeSpan.FromSeconds(v.Value);
            if (t.TotalHours>=1) return ((int)t.TotalHours).ToString()+"h "+t.Minutes+"m";
            return t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");
        }
        public static BitmapImage Logo()
        {
            var image=new BitmapImage();
            using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("lens.png")) {
                image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad; image.StreamSource=s; image.EndInit(); image.Freeze();
            }
            return image;
        }
        public Dashboard(Options prefs,string dataFolder)
        {
            options=prefs; store=dataFolder;
            using (var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Dashboard.xaml")) Card=(Border)XamlReader.Load(s);
            Find<Image>("Brand").Source=Logo();
            // A static contour field, distinct from the data-driven request sparkline.
            var contours=Find<Canvas>("Contours");
            for (int i=0;i<13;i++) {
                var path=new System.Windows.Shapes.Path { StrokeThickness=.75,Opacity=.105 };
                var curve=new PathFigure { StartPoint=new Point(0,72+i*2) };
                curve.Segments.Add(new BezierSegment(new Point(72,98-i*5),new Point(132,4+i*7),new Point(197,18+i*4),true));
                path.Data=new PathGeometry(new [] {curve}); path.Data.Freeze();
                path.SetResourceReference(Shape.StrokeProperty,"Green"); contours.Children.Add(path);
            }
            Theme();
            B("Theme").Click+=delegate { options.Dark=!options.Dark; Theme(); Save(); };
            B("Proxy").Click+=delegate { Mode(false); };
            B("Direct").Click+=delegate { Mode(true); };
            B("ThisTurn").Click+=delegate { options.Session=false; Save(); };
            B("AllTurns").Click+=delegate { options.Session=true; Save(); };
            B("Keep").Click+=delegate { Pinned=!Pinned; SetToggle("Keep",Pinned); Changed(); };
            B("Close").Click+=delegate { Back(); };
            B("Pick").Click+=delegate { Sessions(); };
            B("Refresh").Click+=delegate { Refresh(); };
            B("More").Click+=delegate { Page(Settings?"Overview":"Settings"); };
            B("Done").Click+=delegate { Page("Overview"); };
            B("OnLeft").Click+=delegate { options.LeftSide=true; Save(); };
            B("OnRight").Click+=delegate { options.LeftSide=false; Save(); };
            B("Rates").Click+=delegate { EditPrice(); };
            B("Help").Click+=delegate { Explain(); };
            B("QuitApp").Click+=delegate { Exit(); };
            BindSwitch("ShowLogo",options.ShowLogo,delegate(bool value) { options.ShowLogo=value; });
            BindSwitch("StartOnSession",options.StartOnSession,delegate(bool value) { options.StartOnSession=value; });
            BindSwitch("ExitWithHost",options.ExitWithHost,delegate(bool value) { options.ExitWithHost=value; });
            B("Savings").Click+=delegate { EditPrice(); };
            B("Amount").Click+=delegate { EditPrice(); };
            B("Dollars").Click+=delegate { Currency(false); };
            B("Yuan").Click+=delegate { Currency(true); };
            B("SavePrice").Click+=delegate { SavePrice(); };
            B("CancelPrice").Click+=delegate { ShowPrice(false); };
            B("ClearPrice").Click+=delegate { options.Prices.Remove(options.PriceKey(priceModel)); ShowPrice(false); Save(); };
            Update(reading,DateTime.UtcNow);
        }
        void BindSwitch(string name,bool initial,Action<bool> change)
        {
            var toggle=Find<CheckBox>(name);
            toggle.IsChecked=initial;
            toggle.Click+=delegate { change(toggle.IsChecked==true); Save(); };
        }
        // Keep text at its native size. Spend vertical whitespace before allowing the body to scroll.
        readonly Dictionary<FrameworkElement, Thickness> spacing = new Dictionary<FrameworkElement, Thickness>();
        double lastLimit = -1, lastScale, measuredHeight;
        bool lastOfficial, lastPricing;
        public double FitHeight(double limit, double scale)
        {
            bool pricing = Pricing;
            if (lastLimit == limit && lastScale == scale && lastOfficial == options.Official && lastPricing == pricing)
                return measuredHeight;
            lastLimit = limit; lastScale = scale; lastOfficial = options.Official; lastPricing = pricing;
            if (spacing.Count == 0) {
                foreach (FrameworkElement row in Find<StackPanel>("Overview").Children)
                    if (row.Margin.Top >= 10 || row.Margin.Bottom >= 10) spacing.Add(row, row.Margin);
            }
            foreach (var row in spacing) row.Key.Margin = row.Value;
            var hero = Find<Border>("HeroCard");
            var header = Find<Grid>("Header");
            hero.Padding = new Thickness(14,13,18,13);
            header.Margin = new Thickness(21,17,17,12);
            var natural = new Size(Card.Width, double.PositiveInfinity);
            Card.UpdateLayout(); Card.Measure(natural);
            double deficit = Card.DesiredSize.Height + 2 - limit;
            if (!pricing && !Settings && deficit > 0) {
                int gaps = spacing.Where(r => r.Key.Visibility != Visibility.Collapsed)
                    .Sum(r => (r.Value.Top >= 10 ? 1 : 0) + (r.Value.Bottom >= 10 ? 1 : 0));
                // Tighten the frame first on short screens; never shrink text or crop the dial.
                if (deficit > gaps * 5) {
                    hero.Padding = new Thickness(14,6,18,6);
                    header.Margin = new Thickness(21,10,17,8);
                    deficit -= 25;
                }
                double trim = Math.Max(0, Math.Min(7, Math.Ceiling(deficit / Math.Max(1, gaps)) + 1));
                foreach (var row in spacing) {
                    var m = row.Value;
                    row.Key.Margin = new Thickness(m.Left, m.Top >= 10 ? m.Top - trim : m.Top,
                        m.Right, m.Bottom >= 10 ? m.Bottom - trim : m.Bottom);
                }
                Card.UpdateLayout(); Card.Measure(natural);
            }
            measuredHeight = Math.Min(limit, Card.DesiredSize.Height + 2);
            return measuredHeight;
        }
        public void Back() { if (Pricing || Settings) Page("Overview"); else Close(); }
        void Theme()
        {
            string[] keys={"Paper","Ink","Muted","Line","Soft","Hover","Hero","Purple","Green","GreenBar","Badge","Amber","Track","DialTrack","Indigo"};
            string[] hex=options.Dark ?
             new [] {"#171923","#F1F1FA","#A6A9BE","#303341","#232634","#35394B","#302A49","#B5A0FF","#72E2CC","#4FD3BB","#183B39","#FFCA83","#343747","#3A3D52","#7F6BEA"} :
             new [] {"#FCFCFF","#20223A","#686D86","#E3E4EE","#F1F1F8","#E5E6F2","#EFEBFF","#5D4CCF","#087D70","#21A991","#DDF7F0","#A95B15","#E7E8F0","#D7D8E7","#5E50CE"};
            for (int i=0;i<keys.Length;i++) {
                var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex[i]));brush.Freeze(); Card.Resources[keys[i]]=brush;
            }
            var hero=new LinearGradientBrush();
            if (options.Dark) {
                hero.StartPoint=new Point(0,0); hero.EndPoint=new Point(1,1);
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#332C52"),0));
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#25293A"),.56));
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#1C3338"),1));
            } else {
                hero.StartPoint=new Point(0,0); hero.EndPoint=new Point(1,1);
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EEE9FF"),0));
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#EFF0FA"),.58));
                hero.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#E3F6F1"),1));
            }
            hero.Freeze(); Card.Resources["Hero"]=hero;
            var cache = new LinearGradientBrush(options.Dark ? Color.FromRgb(94,161,239) : Color.FromRgb(93,91,208),
                ((SolidColorBrush)Ink("GreenBar")).Color, 0);
            cache.Freeze(); Card.Resources["GreenBar"]=cache;
            B("Theme").Content=options.Dark?"\uE706":"\uE708";
            if (Pricing) Currency(yuan);
        }
        void SetToggle(string name,bool active)
        {
            var b=B(name); b.Foreground=Ink(active?"Purple":"Muted");
            b.Background=active ? Ink(name=="Proxy" || name=="Direct" ? "Paper" : "Hero") : Brushes.Transparent;
            b.FontWeight=active && name!="Keep" ? FontWeights.SemiBold : FontWeights.Normal;
        }
        void Mode(bool direct) { if (Pricing || Settings) Page("Overview"); options.Official=direct; Save(); }
        void Save()
        {
            bool ok=store==null || options.Save(store);
            Update(reading,DateTime.UtcNow); Changed();
            if (!ok) MessageBox.Show("当前设置只在本次运行期间生效。请检查本地应用数据目录的写入权限。","TokenLens");
        }
        void Currency(bool asYuan) { yuan=asYuan; SetToggle("Dollars",!yuan); SetToggle("Yuan",yuan); }
        void ShowPrice(bool show) { Page(show?"Pricing":"Overview"); }
        void Page(string page)
        {
            foreach (var name in new[]{"Overview","Pricing","Settings"})
                Find<StackPanel>(name).Visibility=name==page?Visibility.Visible:Visibility.Collapsed;
            lastLimit=-1;
            Find<ScrollViewer>("Viewport").ScrollToTop();
            B("Pick").IsEnabled=page=="Overview";
            Changed();
        }
        public void EditPrice()
        {
            priceModel=reading.Stats.Model;
            Price price=options.PriceFor(priceModel);
            Label("PriceModel",(options.Official?"官方模式   ":"中转模式   ")+(priceModel ?? "未知模型"));
            Label("Message",""); Currency(price.Yuan);
            Find<TextBox>("RegularPrice").Text=price.Input.HasValue?price.Input.Value.ToString(En):"";
            Find<TextBox>("OutputPrice").Text=price.Output.HasValue?price.Output.Value.ToString(En):"";
            Find<TextBox>("CachePrice").Text=price.Read.HasValue?price.Read.Value.ToString(En):"";
            Find<TextBox>("CacheWritePrice").Text=price.Write.HasValue?price.Write.Value.ToString(En):"";
            ShowPrice(true); Find<TextBox>("RegularPrice").Focus();
        }
        static bool ParsePrice(string text,out decimal n)
        {
            return decimal.TryParse(text.Trim().Replace('，','.').Replace(',','.'),NumberStyles.AllowDecimalPoint,En,out n) && n>=0 && n<=1000000;
        }
        static bool ParseOptionalPrice(string text,out decimal? value)
        {
            if (String.IsNullOrWhiteSpace(text)) { value=null; return true; }
            decimal parsed;
            if (!ParsePrice(text,out parsed)) { value=null; return false; }
            value=parsed; return true;
        }
        void SavePrice()
        {
            decimal? input,output,read,write;
            if (!ParseOptionalPrice(Find<TextBox>("RegularPrice").Text,out input) ||
                !ParseOptionalPrice(Find<TextBox>("OutputPrice").Text,out output) ||
                !ParseOptionalPrice(Find<TextBox>("CachePrice").Text,out read) ||
                !ParseOptionalPrice(Find<TextBox>("CacheWritePrice").Text,out write)) {
                Label("Message","单价请输入 0 到 1,000,000 之间的数字，或留空。"); return;
            }
            if (!input.HasValue && !output.HasValue && !read.HasValue && !write.HasValue) {
                Label("Message","请至少填写一项价格，或使用清除价格。"); return;
            }
            options.Prices[options.PriceKey(priceModel)]=new Price { Input=input, Output=output, Read=read, Write=write, Yuan=yuan };
            ShowPrice(false); Save();
        }
        ContextMenu NewMenu(string target)
        {
            var menu=new ContextMenu { PlacementTarget=B(target), Placement=PlacementMode.Top, FontFamily=new FontFamily("Microsoft YaHei UI"), FontSize=13 };
            menu.Opened+=delegate { MenuOpen=true; }; menu.Closed+=delegate { MenuOpen=false; };
            return menu;
        }
        static void Item(ContextMenu m,string text,Action click)
        {
            var mi=new MenuItem { Header=text, Padding=new Thickness(8,5,14,5) }; mi.Click+=delegate { click(); }; m.Items.Add(mi);
        }
        void Sessions()
        {
            var menu=NewMenu("Pick"); Item(menu,"自动跟随会话",delegate { Select(null); });
            if (reading.Choices.Count!=0) menu.Items.Add(new Separator());
            foreach (var row in reading.Choices) { var chat=row; Item(menu,chat.ToString()+(reading.Chat!=null && chat.Id==reading.Chat.Id?"    ✓":""),delegate { Select(chat.Id); }); }
            menu.IsOpen=true;
        }
        void Explain()
        {
            MenuOpen=true;
            try { MessageBox.Show("上下文按最后一次请求估算。缓存属于输入，推理通常已计入输出。\n\n平均 TPS 包含工具调用与等待时间。折线从左到右显示最近各次模型请求的输出量。首字延迟通常在本轮结束后更新。\n\n横线表示数据尚未上报或无法计算。官方额度取自该会话最近的快照，切换模式只改变显示。\n\n插件跟随最近打开或提交的会话。也可以点击左下角固定查看某个会话。","TokenLens  ·  统计说明"); }
            finally { MenuOpen=false; }
        }
        double? dialValue;
        bool dialDark;
        void Dial(double? value)
        {
            if (dialValue==value && dialDark==options.Dark && Find<Canvas>("Dial").Children.Count>0) return;
            dialValue=value; dialDark=options.Dark;
            var canvas=Find<Canvas>("Dial"); canvas.Children.Clear();
            const int count = 72;
            double fraction = Math.Max(0, Math.Min(1, (value ?? 0) / 100));
            int lit = (int)Math.Round(fraction * count);
            Color a = ((SolidColorBrush)Ink("Indigo")).Color;
            Color b = ((SolidColorBrush)Ink(value >= 90 ? "Amber" : "Green")).Color;
            for (int i=0; i<count; i++) {
                double angle = 2*Math.PI*i/count, x=Math.Sin(angle), y=-Math.Cos(angle);
                double inner = i%6==0 ? 45 : 48;
                Brush stroke = Ink("DialTrack");
                if (i < lit) {
                    double t = (i+1.0)/lit;
                    stroke = new SolidColorBrush(Color.FromRgb((byte)(a.R*(1-t)+b.R*t),
                        (byte)(a.G*(1-t)+b.G*t),(byte)(a.B*(1-t)+b.B*t)));
                }
                canvas.Children.Add(new Line { X1=60+x*inner,Y1=60+y*inner,X2=60+x*56,Y2=60+y*56,
                    Stroke=stroke,StrokeThickness=i<lit?2.9:2.3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round });
            }
            if (fraction <= 0) return;
            double end = 2*Math.PI*fraction;
            double cx = 60 + 52*Math.Sin(end), cy = 60 - 52*Math.Cos(end);
            var halo = new RadialGradientBrush(Color.FromArgb(154,b.R,b.G,b.B),Color.FromArgb(0,b.R,b.G,b.B));
            var glow = new Ellipse { Width=24,Height=24,Fill=halo };
            Canvas.SetLeft(glow,cx-12); Canvas.SetTop(glow,cy-12); canvas.Children.Add(glow);
            var tip = new Ellipse { Width=7,Height=7,Fill=Ink(value>=90?"Amber":"Green"),Stroke=Ink("Paper"),StrokeThickness=1 };
            Canvas.SetLeft(tip,cx-3.5); Canvas.SetTop(tip,cy-3.5); canvas.Children.Add(tip);
        }
        void Spark(List<long> series)
        {
            var canvas=Find<Canvas>("Trace"); canvas.Children.Clear();
            Find<TextBlock>("MissingTrace").Visibility=series.Count<2?Visibility.Visible:Visibility.Collapsed;
            if (series.Count<2) return;
            long high=Math.Max(1,series.Max());
            var line=new Polyline { Stroke=Ink("Purple"),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round, StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round };
            var area=new Polygon { Fill=Ink("Purple"),Opacity=.09 }; area.Points.Add(new Point(2,31));
            for (int i=0;i<series.Count;i++) {
                var point=new Point(2.0+66.0*i/(series.Count-1),28.0-24.0*Math.Sqrt((double)series[i]/high)); line.Points.Add(point);area.Points.Add(point);
            }
            area.Points.Add(new Point(68,31));canvas.Children.Add(area);canvas.Children.Add(line);
            var dot=new Ellipse { Width=5,Height=5,Fill=Ink("Purple") }; Canvas.SetLeft(dot,65.5); Canvas.SetTop(dot,line.Points.Last().Y-2.5);canvas.Children.Add(dot);
        }
        void Quota(string key,Limit limit,DateTime now)
        {
            bool past=limit!=null && limit.Reset<=now;
            double? value=limit==null || past ? null : (double?)limit.Remaining;
            Find<Border>(key+"Bar").Width=94*(value??0)/100;
            Label(key,value.HasValue?"余 "+Pc(value):Dash);
            Label(key+"Reset",limit==null?"未上报":past?"等待额度更新":!limit.Reset.HasValue?"重置时间未知":limit.Reset.Value.ToLocalTime().ToString("MM/dd HH:mm")+" 重置");
        }
        void Figure(string name,long? v)
        {
            var cell=Find<TextBlock>(name); string t=N(v); cell.ToolTip=t+" Token";
            cell.FontSize=t.Length<=8?23:t.Length<=10?18:16;cell.Text=t.Length>11?Compact(v):t;
        }
        public void Update(Reading data,DateTime now)
        {
            reading=data; var s=data.Stats; Usage u=(options.Session?s.Session:s.Turn) ?? new Usage();
            SetToggle("OnLeft",options.LeftSide); SetToggle("OnRight",!options.LeftSide);
            SetToggle("Proxy",!options.Official); SetToggle("Direct",options.Official); SetToggle("Keep",Pinned);
            SetToggle("ThisTurn",!options.Session); SetToggle("AllTurns",options.Session);
            B("Keep").Content=Pinned?"\uE77A":"\uE718";
            Label("State",s.Status); Label("Model",s.Model ?? "等待模型"); Find<TextBlock>("Model").ToolTip=s.Model;
            Brush status=Ink(s.Running || s.Status=="已完成"?"Green":s.Status=="出错"?"Amber":"Muted"); Find<Ellipse>("Dot").Fill=status; Find<TextBlock>("State").Foreground=status;
            Find<TextBlock>("Percent").FontSize=Pc(s.Context).Length>5?20:24; Label("Percent",Pc(s.Context)); Label("Used",Compact(s.Used)); Label("Capacity","/ "+Compact(s.Window));
            Label("Left","剩余 "+Compact(s.Left)); Label("Compacted","压缩 "+s.Compactions+" 次");
            Find<TextBlock>("Left").ToolTip="剩余 "+N(s.Left)+" Token"; Find<TextBlock>("Used").ToolTip=N(s.Used)+" / "+N(s.Window);
            Dial(s.Context); Label("Today","今日 "+Compact(data.Today)); Find<TextBlock>("Today").ToolTip="本机主会话当日已上报 Token，共 "+N(data.Today)+"。按事件本地日期归属，子 Agent 单独日志未计入。"; Label("Total",(options.Session?"会话合计  ":"本轮合计  ")+N(u.Total)); Figure("Input",u.Input); Figure("Output",u.Output); Figure("Reason",u.Reasoning); Label("Effort",s.Effort??"");
            Label("Hit",u.Hit.HasValue?u.Hit.Value.ToString("0.00",En)+"%":Dash); Label("Cached","已缓存  "+N(u.Cached));Label("Fresh","未缓存  "+N(u.Fresh));
            Find<Border>("CacheBar").Width=434*(u.Hit??0)/100;
            Price price=options.PriceFor(s.Model); bool mixed=options.Session?s.MixedModels:s.TurnMixed;
            decimal? saved=price.Saving(new UsageView { Cached=u.Fresh.HasValue?u.Cached:null,Mixed=mixed });
            decimal? savedAmount=saved.HasValue?Math.Abs(saved.Value):(decimal?)null;
            string savedMoney=savedAmount.HasValue?(price.Yuan?"¥":"$")+(savedAmount.Value>0 && savedAmount.Value<0.0001m?"<0.0001":savedAmount.Value.ToString("0.00##",En)):Dash;
            B("Savings").Content=mixed?"多模型 · 暂不估算":!price.Input.HasValue || !price.Read.HasValue?"设置缓存单价  ›":!saved.HasValue?"等待缓存用量  ›":saved.Value<0?"缓存额外成本  "+savedMoney+"  ›":"预估节省  "+savedMoney+"  ›";
            B("Savings").Foreground=Ink("Purple");
            CostSummary cost=options.Estimate(options.Session?s.SessionByModel:s.TurnByModel);
            string costText;
            if (!cost.HasAmount) costText=cost.Missing.Contains("暂无分模型用量")?"费用等待用量  ›":"设置单价查看费用  ›";
            else if (cost.Amounts.Count>1) costText=(options.Session?"会话费用  ":"本轮费用  ")+"多币种  ›";
            else {
                var entry=cost.Amounts.GetEnumerator(); entry.MoveNext(); decimal value=entry.Current.Value;
                string currency=entry.Current.Key=="CNY"?"¥":"$";
                string formatted=value>0 && value<0.0001m?"<0.0001":value.ToString("0.00##",En);
                costText=(cost.Missing.Count>0?"约 ":"")+(options.Session?"会话费用  ":"本轮费用  ")+currency+formatted;
            }
            B("Amount").Content=costText; B("Amount").Foreground=Ink("Purple"); B("Amount").ToolTip=cost.Details;
            var tps=s.Tps(now); Label("Speed",tps.HasValue?tps.Value.ToString(tps>=1000?"0":"0.0",En):Dash);
            Spark(s.Outputs);
            Label("Latency",s.FirstMs.HasValue?(s.FirstMs<1000?s.FirstMs.Value+" ms":(s.FirstMs.Value/1000.0).ToString("0.##",En)+" s"):Dash);
            Label("Elapsed",Elapsed(s.Seconds(now)));
            Find<StackPanel>("OfficialInfo").Visibility=options.Official?Visibility.Visible:Visibility.Collapsed;
            if (options.Official) {
                Label("QuotaTime",s.LimitsAt.HasValue?"快照  "+s.LimitsAt.Value.ToLocalTime().ToString("MM/dd HH:mm"):"暂无额度快照");
                Quota("Hours",s.Hours,now); Quota("Week",s.Week,now);
            }
            B("Pick").Content=(data.Chat==null?data.Note??"查找本地会话":data.Origin+"  #"+data.Chat.ShortId)+"   ⌄";
            Label("Stamp",s.Updated.HasValue?s.Updated.Value.ToLocalTime().ToString("HH:mm:ss")+" 更新":"等待上报");
        }
    }
}
