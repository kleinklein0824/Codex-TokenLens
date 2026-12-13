using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading.Tasks;

namespace TokenLens {
    // Local, non-activating fixture for testing Windows accessibility geometry.
    sealed class MockEditor : TextBox {
        protected override AutomationPeer OnCreateAutomationPeer() { return new EditorPeer(this); }
        class EditorPeer : TextBoxAutomationPeer {
            public EditorPeer(TextBox box) : base(box) { }
            protected override string GetClassNameCore() { return "ProseMirror"; }
        }
    }
    class Tests {
        [STAThread] public static int Main(string[] args) {
            var app=new Application();
            var window=new Window { Title="TokenLens layout test", Width=660, Height=370, ShowActivated=false,
                ShowInTaskbar=false, Opacity=.01, WindowStartupLocation=WindowStartupLocation.CenterScreen };
            var composer=new GroupBox { Height=122, VerticalAlignment=VerticalAlignment.Bottom, Margin=new Thickness(12) };
            var grid=new Grid(); composer.Content=grid;window.Content=composer;
            var editor=new MockEditor { Height=45, VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(6) };
            grid.Children.Add(editor);
            var left=new Button { Content="Attach",Width=95,Height=38,Margin=new Thickness(6),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom };
            var right=new Button {Content="Send",Width=60,Height=38,Margin=new Thickness(6),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom };
            grid.Children.Add(left);grid.Children.Add(right);
            var timeout=new DispatcherTimer { Interval=TimeSpan.FromSeconds(12) };
            timeout.Tick+=delegate { app.Shutdown(2); };timeout.Start();
            bool started=false;
            window.ContentRendered+=async delegate {
                if (started) return;
                started=true;
                try {
                    var handle=new WindowInteropHelper(window).Handle;
                    var a=await Task.Run(()=>DesktopAnchor.Inspect(handle));
                    var logo=DesktopAnchor.Logo(a,true);
                    Console.WriteLine("UIA editor={0}, composer={1}, occupied={2}, logo={3}",a.Editor,a.Composer,a.Occupied.Count,logo);
                    if (logo.IsEmpty || a.Occupied.Count<3) throw new Exception("No safe position");
                    left.Width=double.NaN;left.HorizontalAlignment=HorizontalAlignment.Stretch;window.UpdateLayout();
                    a=await Task.Run(()=>DesktopAnchor.Inspect(handle));
                    if (!DesktopAnchor.Logo(a,true).IsEmpty) throw new Exception("Button covers busy toolbar");
                    var surface = new PanelSurface(new Dashboard(new Options(),null));
                    window.Content=surface;
                    int hidden=0;Action hide=delegate { hidden++; };
                    surface.Transition(true,true,hide);
                    await Task.Delay(65);
                    if (surface.Opacity<=0) throw new Exception("Opening animation never started");
                    surface.Transition(false,true,hide);
                    await Task.Delay(65);
                    var opacity=surface.Opacity;
                    if (opacity<=0 || opacity>=1) throw new Exception("Missing transition frame");
                    surface.Transition(true,true,hide);
                    await Task.Delay(360);
                    if (hidden!=0 || surface.Opacity!=1 || !surface.IsOpen || !surface.RenderTransform.Value.IsIdentity)
                        throw new Exception("Interrupted exit hid or transformed the open card");
                    surface.Transition(false,true,hide);
                    surface.Transition(false,true,hide);
                    await Task.Delay(290);
                    if (hidden!=1 || surface.Opacity!=0 || surface.IsHitTestVisible) throw new Exception("Exit did not settle");
                    Console.WriteLine("PASS: animated open, reversal, close and duplicate close");
                    Console.WriteLine("PASS: real UIA layout and crowded toolbar"); app.Shutdown(0);
                } catch(Exception e) { Console.WriteLine(e); app.Shutdown(1); }
            };
            return app.Run(window);
        }
    }
}
