using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace TokenLens
{
    internal static class Program
    {
        [STAThread] public static int Main(string[] args)
        {
            try {
                bool automatic = Array.IndexOf(args,"--session-start") >= 0;
                bool quit = Array.IndexOf(args,"--quit") >= 0;
                if (quit) {
                    try { using (var stop = EventWaitHandle.OpenExisting(@"Local\TokenLens.021.Quit")) stop.Set(); }
                    catch (WaitHandleCannotBeOpenedException) { }
                    return 0;
                }
                bool first;
                using (var instance = new Mutex(true, @"Local\TokenLens.021.Desktop", out first)) {
                    if (!first) {
                        if (automatic) return 0;
                        try { using (var wake = EventWaitHandle.OpenExisting(@"Local\TokenLens.021.Show")) wake.Set(); }
                        catch (WaitHandleCannotBeOpenedException) { }
                        return 0;
                    }
                    try {
                        if (automatic && (!Options.Read(Desktop.StorePath(args)).StartOnSession || !DesktopAnchor.HostConfirmed() || Desktop.OlderRunning())) return 0;
                        using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TokenLens.021.Quit"))
                        using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TokenLens.021.Show")) {
                            return new Desktop(args, wake, stop, automatic).Run();
                        }
                    } finally { instance.ReleaseMutex(); }
                }
            } catch (Exception error) {
                MessageBox.Show("TokenLens 启动失败。\n\n"+error.GetType().Name+"\n请确认运行目录可以访问，并已启用 Windows .NET Framework 4.8。", "TokenLens");
                return 1;
            }
        }
    }

    internal sealed class Desktop : Application
    {
        readonly string store;
        readonly Options options;
        readonly Feed feed;
        readonly Dashboard view;
        readonly Window logo, panel;
        readonly PanelSurface surface;
        readonly Border logoFace;
        readonly DispatcherTimer timer;
        readonly RegisteredWaitHandle wake, stop;
        readonly HostLifetime lifetime = new HostLifetime();
        DateTime lastHostCheck;
        bool checkingHost;
        Reading reading = new Reading();
        Anchor anchor;
        IntPtr opener;
        bool awaitingActivation;
        Rect logoBounds = Rect.Empty;
        string chosen;
        bool feedBusy, anchorBusy, stopping, forceRead = true, layoutQueued;
        DateTime lastRead, lastAnchor, lastPaint;

        static string Argument(string[] args, string flag, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == flag) return Path.GetFullPath(args[i+1]);
            return fallback;
        }
        internal static string StorePath(string[] args)
        {
            return Argument(args, "--data", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TokenLens-0.2.1"));
        }
        public Desktop(string[] args, EventWaitHandle signal, EventWaitHandle stopSignal, bool automatic)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            store = StorePath(args);
            Directory.CreateDirectory(store);
            string home = Argument(args, "--codex-home", Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex"));
            options = Options.Read(store);
            feed = new Feed(home, store);
            view = new Dashboard(options, store);
            panel = Shell("TokenLens 0.2.2 · 夜航遥测", 504, 660, true);
            surface = new PanelSurface(view);
            panel.Content = surface;
            AutomationProperties.SetName(panel, "TokenLens 面板");
            panel.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { view.Back(); e.Handled = true; } };
            panel.Deactivated += delegate { Dispatcher.BeginInvoke(new Action(CollapseIfInactive), DispatcherPriority.Background); };
            panel.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!stopping) { e.Cancel = true; ClosePanel(); } };
            panel.SourceInitialized += delegate { Native.Style(panel, false); };
            logo = Shell("TokenLens 按钮", 28, 28, false);
            logo.ShowActivated = false;
            var button = new Button { Focusable = false, IsTabStop = false, Cursor = Cursors.Hand, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
            AutomationProperties.SetName(button, "打开 TokenLens");
            AutomationProperties.SetAutomationId(button, "TokenLensToggle");
            var factory = new FrameworkElementFactory(typeof(ContentPresenter));
            factory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            factory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Stretch);
            button.Template = new ControlTemplate(typeof(Button)) { VisualTree = factory };
            var mark = new Grid();
            mark.Children.Add(new Image { Source = Dashboard.Logo(), Width = 23, Height = 23, IsHitTestVisible = false });
            logoFace = new Border { CornerRadius = new CornerRadius(8), Child = mark, Margin = new Thickness(1) };
            button.Content = logoFace; logo.Content = button;
            var press = new ScaleTransform();
            mark.RenderTransform = press; mark.RenderTransformOrigin = new Point(.5, .5);
            button.IsMouseCapturedChanged += delegate {
                if (!SystemParameters.ClientAreaAnimation) return;
                double target = button.IsMouseCaptured ? .86 : 1;
                var pulse = new DoubleAnimation(press.ScaleX, target, TimeSpan.FromMilliseconds(button.IsMouseCaptured ? 85 : 165)) {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
                };
                press.ScaleX = press.ScaleY = target;
                press.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
                press.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
            };
            button.Click += delegate { if (surface.IsOpen) ClosePanel(); else OpenPanel(); };
            button.MouseEnter += delegate { logoFace.Background = new SolidColorBrush(Color.FromArgb(28, 128, 128, 128)); };
            button.MouseLeave += delegate { ColorLogo(); };
            logo.SourceInitialized += delegate { Native.AttachNoActivate(logo); };
            view.Close = ClosePanel;
            view.Exit = Quit;
            view.Changed = Changed;
            view.Refresh = delegate { forceRead = true; Poll(); };
            view.Select = delegate(string id) { chosen = id; forceRead = true; Poll(); };
            stop = ThreadPool.RegisterWaitForSingleObject(stopSignal, delegate { Dispatch(Quit); }, null, Timeout.Infinite, false);
            if (automatic) lifetime.ShouldExit(true,true,DateTime.UtcNow);
            wake = ThreadPool.RegisterWaitForSingleObject(signal, delegate { Dispatch(OpenPanel); }, null, Timeout.Infinite, false);
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += delegate {
                CheckHost(); Poll(); Track(); Visibility();
                if (panel.IsVisible && !view.Pricing && (DateTime.UtcNow-lastPaint).TotalMilliseconds >= 500) {
                    lastPaint = DateTime.UtcNow; view.Update(reading, lastPaint);
                }
            };
            Startup += delegate { timer.Start(); Poll(); Track(); if (!automatic && (Array.IndexOf(args, "--dashboard") >= 0 || !options.ShowLogo || OlderRunning())) OpenPanel(); };
            SessionEnding += delegate { Quit(); };
            Exit += delegate {
                stopping = true; timer.Stop(); wake.Unregister(null); stop.Unregister(null);
            };
            ColorLogo();
        }
        static Window Shell(string title, double width, double height, bool focus)
        {
            return new Window { Title = title, Width = width, Height = height, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, ShowActivated = focus,
                UseLayoutRounding = true, SnapsToDevicePixels = true, WindowStartupLocation = WindowStartupLocation.Manual };
        }
        void Dispatch(Action action)
        {
            if (!stopping && !Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(delegate { if (!stopping) action(); }));
        }
        void Poll()
        {
            if (!panel.IsVisible && !logo.IsVisible) return;
            if (feedBusy || (!forceRead && (DateTime.UtcNow-lastRead).TotalSeconds < 1)) return;
            feedBusy = true; bool refresh = forceRead; forceRead = false; string selected = chosen;
            Task.Factory.StartNew(delegate {
                Reading next;
                try { next = feed.Poll(selected, refresh); }
                catch (Exception) { next = new Reading { Note = "读取暂不可用，请点击刷新" }; }
                Dispatch(delegate {
                    feedBusy = false; lastRead = DateTime.UtcNow; reading = next;
                    if (panel.IsVisible) view.Update(reading, DateTime.UtcNow);
                    var percent = reading.Stats.Context;
                    logo.ToolTip = "TokenLens 0.2.2\n上下文 "+Dashboard.Pc(percent)+"\n"+(options.Official ? "官方模式" : "中转模式")+" · 点击查看用量";
                });
            });
        }
        void CheckHost()
        {
            if (!options.ExitWithHost) { lifetime.ShouldExit(false,false,DateTime.UtcNow); return; }
            if (checkingHost || (DateTime.UtcNow-lastHostCheck).TotalSeconds < 2) return;
            checkingHost = true;
            Task.Factory.StartNew(delegate {
                bool running;
                try { running=DesktopAnchor.HostRunning(); }
                catch (Exception) { running=true; } // Never quit on a probe error.
                Dispatch(delegate {
                    checkingHost=false; lastHostCheck=DateTime.UtcNow;
                    if (lifetime.ShouldExit(options.ExitWithHost,running,lastHostCheck)) Quit();
                });
            });
        }
        internal static bool OlderRunning()
        {
            return HasMarker(@"Local\TokenLens.Desktop") || HasMarker(@"Local\TokenLens.020.Desktop");
        }
        static bool HasMarker(string name)
        {
            Mutex marker;
            try {
                if (!Mutex.TryOpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize, out marker)) return false;
                marker.Dispose(); return true;
            } catch (UnauthorizedAccessException) { return true; }
        }
        void Track()
        {
            if (!options.ShowLogo) { anchor=null; logoBounds=Rect.Empty; return; }
            if (anchorBusy || (DateTime.UtcNow-lastAnchor).TotalMilliseconds < 900) return;
            if (OlderRunning()) {
                lastAnchor = DateTime.UtcNow; anchor = null; logoBounds = Rect.Empty;
                return;
            }
            anchorBusy = true; IntPtr previous = anchor == null ? IntPtr.Zero : anchor.Handle;
            Task.Factory.StartNew(delegate {
                var watch=System.Diagnostics.Stopwatch.StartNew();
                Anchor next = null;
                try { next = DesktopAnchor.Capture(previous); }
                catch (Exception) { }
                Dispatch(delegate { anchorBusy = false; lastAnchor = DateTime.UtcNow; anchor = !options.ShowLogo || OlderRunning() || watch.ElapsedMilliseconds>2000 ? null : next; Position(); Visibility(); });
            });
        }
        void Visibility()
        {
            bool available = options.ShowLogo && (DateTime.UtcNow-lastAnchor).TotalSeconds<2.5 && anchor != null && !logoBounds.IsEmpty && Native.IsWindowVisible(anchor.Handle) && !Native.IsIconic(anchor.Handle) && Native.Bounds(anchor.Handle) == anchor.Window;
            IntPtr foreground = Native.GetForegroundWindow();
            bool active = anchor != null && foreground == anchor.Handle || Native.Ours(foreground);
            if (available && active) {
                if (!logo.IsVisible) { logo.Show(); Position(); }
            } else if (logo.IsVisible) logo.Hide();
            // A second-instance request may show the panel without receiving focus.
            // Do not collapse it until the foreground window actually changes.
            if (awaitingActivation && foreground==opener) return;
            if (foreground!=IntPtr.Zero) awaitingActivation=false;
            if (panel.IsVisible && !view.Pinned && !view.MenuOpen && !active) ClosePanel();
        }
        void CollapseIfInactive()
        {
            if (stopping || view.Pinned || view.MenuOpen || !panel.IsVisible) return;
            IntPtr handle = new WindowInteropHelper(logo).Handle;
            if (logo.IsVisible && Native.PointerIn(handle)) return;
            if (!panel.IsActive) ClosePanel();
        }
        void Changed()
        {
            if (layoutQueued) return;
            layoutQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate { layoutQueued = false; Position(); }), DispatcherPriority.Loaded);
        }
        void ColorLogo()
        {
            logoFace.Background = new SolidColorBrush(Color.FromArgb(1, 128, 128, 128));
        }
        void Position()
        {
            if (options.ShowLogo && anchor != null && !anchor.Composer.IsEmpty) {
                logoBounds = DesktopAnchor.Logo(anchor, options.LeftSide);
                if (logo.IsVisible && !logoBounds.IsEmpty) Native.Place(logo, logoBounds);
            } else logoBounds = Rect.Empty;
            if (!panel.IsVisible) return;
            IntPtr handle = new WindowInteropHelper(panel).Handle;
            Rect work = anchor == null ? Native.WorkArea(handle) : anchor.Work;
            double scale = anchor == null ? Native.Scale(handle) : anchor.Scale;
            Rect bounds = surface.Fit(logoBounds, work, scale, anchor==null ? Rect.Empty : anchor.Composer);
            panel.Width = bounds.Width/scale; panel.Height = bounds.Height/scale;
            Native.Place(panel, bounds);
        }
        void OpenPanel()
        {
            if (stopping) return;
            view.Update(reading, DateTime.UtcNow);
            opener=Native.GetForegroundWindow(); awaitingActivation=!Native.Ours(opener);
            if (!panel.IsVisible) {
                view.Find<ScrollViewer>("Viewport").ScrollToTop();
                panel.Show();
            }
            Position();
            panel.UpdateLayout();
            surface.Transition(true, SystemParameters.ClientAreaAnimation, panel.Hide);
            Native.Activate(panel);
            forceRead = true; Poll();
        }
        void ClosePanel()
        {
            surface.Transition(false, SystemParameters.ClientAreaAnimation, panel.Hide);
        }
        void Quit()
        {
            if (stopping) return;
            stopping = true; Shutdown();
        }
    }
}
