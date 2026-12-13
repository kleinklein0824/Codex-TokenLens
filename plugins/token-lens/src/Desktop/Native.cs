using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;

namespace TokenLens
{
    internal sealed class Anchor
    {
        public IntPtr Handle;
        public Rect Window, Editor, Composer, Work;
        public readonly List<Rect> Occupied = new List<Rect>();
        public bool ControlsKnown;
        public double Scale = 1;
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Box { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Box Monitor, Work; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Cursor { public int X, Y; }
        internal delegate bool WindowVisitor(IntPtr handle, IntPtr state);
        [DllImport("user32.dll")] internal static extern bool EnumWindows(WindowVisitor visitor, IntPtr state);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Box bounds);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Cursor point);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        static Rect Rectangle(Box box) { return new Rect(box.Left, box.Top, Math.Max(0, box.Right-box.Left), Math.Max(0, box.Bottom-box.Top)); }
        public static Rect Bounds(IntPtr window) { Box bounds; return GetWindowRect(window, out bounds) ? Rectangle(bounds) : Rect.Empty; }
        public static Rect WorkArea(IntPtr window)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            return GetMonitorInfo(MonitorFromWindow(window, 2), ref info) ? Rectangle(info.Work) : new Rect(0, 0, 1280, 720);
        }
        public static double Scale(IntPtr window)
        {
            try { return Math.Max(1, GetDpiForWindow(window)) / 96.0; }
            catch (EntryPointNotFoundException) { return 1; }
        }
        public static uint ProcessId(IntPtr window)
        {
            uint process; GetWindowThreadProcessId(window, out process); return process;
        }
        static readonly uint OwnId=(uint)Process.GetCurrentProcess().Id;
        public static bool Ours(IntPtr window)
        {
            uint process; GetWindowThreadProcessId(window, out process);
            return process == OwnId;
        }
        public static bool PointerIn(IntPtr window)
        {
            Cursor point;
            return GetCursorPos(out point) && Bounds(window).Contains(new Point(point.X, point.Y));
        }
        public static void Style(Window window, bool noActivate)
        {
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
            int style = GetWindowLong(handle, -20) | 0x80;
            if (noActivate) style |= 0x08000000;
            SetWindowLong(handle, -20, style);
        }
        public static void AttachNoActivate(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
            Style(window, true);
            HwndSource source = HwndSource.FromHwnd(handle);
            if (source != null) source.AddHook(NoActivate);
        }
        static IntPtr NoActivate(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == 0x0021) {
                handled = true;
                return new IntPtr(3);
            }
            return IntPtr.Zero;
        }
        public static void Place(Window window, Rect bounds)
        {
            if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
            SetWindowPos(new WindowInteropHelper(window).Handle, new IntPtr(-1), (int)Math.Round(bounds.X), (int)Math.Round(bounds.Y),
                (int)Math.Ceiling(bounds.Width), (int)Math.Ceiling(bounds.Height), 0x0010 | 0x0040);
        }
        public static void Activate(Window window)
        {
            window.Activate(); SetForegroundWindow(new WindowInteropHelper(window).Handle);
        }
    }

    internal static class DesktopAnchor
    {
        // Only the desktop package's app executable counts. Ignore resources\codex.exe and the CLI.
        internal static bool IsHostPath(string path)
        {
            if (String.IsNullOrEmpty(path)) return false;
            int package=path.LastIndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase);
            if (package<0) return false;
            int app=path.IndexOf('\\',package+1);
            if (app<0) return false;
            string suffix=path.Substring(app);
            return suffix.Equals(@"\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase) ||
                   suffix.Equals(@"\app\Codex.exe",StringComparison.OrdinalIgnoreCase);
        }
        static HashSet<uint> HostProcesses(out bool uncertain)
        {
            uncertain=false;
            var ids=new HashSet<uint>();
            int session;
            using (var self=Process.GetCurrentProcess()) session=self.SessionId;
            foreach (var process in Process.GetProcessesByName("ChatGPT").Concat(Process.GetProcessesByName("Codex"))) {
                using (process) {
                    try {
                        if (process.SessionId==session && IsHostPath(process.MainModule.FileName)) ids.Add((uint)process.Id);
                    } catch (System.ComponentModel.Win32Exception) { uncertain=true; }
                      catch (InvalidOperationException) { }
                }
            }
            return ids;
        }
        internal static bool HostConfirmed()
        {
            bool uncertain;
            return HostProcesses(out uncertain).Count>0;
        }
        internal static bool HostRunning()
        {
            bool uncertain;
            return HostProcesses(out uncertain).Count>0 || uncertain;
        }
        public static Anchor Capture(IntPtr preferred)
        {
            IntPtr selected = IntPtr.Zero, foreground = Native.GetForegroundWindow();
            bool uncertain;
            var processes=HostProcesses(out uncertain);
            double best = 0;
            Native.EnumWindows(delegate(IntPtr handle, IntPtr state) {
                if (!processes.Contains(Native.ProcessId(handle)) || !Native.IsWindowVisible(handle) || Native.IsIconic(handle)) return true;
                Rect bounds = Native.Bounds(handle);
                if (bounds.IsEmpty || bounds.Width < 300 || bounds.Height < 200) return true;
                double score = bounds.Width * bounds.Height;
                if (handle == preferred) score += 1e12;
                if (handle == foreground) score += 2e12;
                if (score > best) { selected = handle; best = score; }
                return true;
            }, IntPtr.Zero);
            return Inspect(selected);
        }
        internal static Anchor Inspect(IntPtr selected)
        {
            if (selected == IntPtr.Zero || Native.IsIconic(selected) || !Native.IsWindowVisible(selected)) return null;
            var anchor = new Anchor { Handle = selected, Window = Native.Bounds(selected), Work = Native.WorkArea(selected), Scale = Native.Scale(selected), Composer = Rect.Empty };
            try {
                var root = AutomationElement.FromHandle(selected);
                AutomationElement composerElement = null;
                var editors = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
                foreach (AutomationElement editor in editors) {
                    var current = editor.Current;
                    if (current.ClassName.IndexOf("ProseMirror", StringComparison.OrdinalIgnoreCase) < 0 || current.IsOffscreen) continue;
                    Rect editorBounds = current.BoundingRectangle;
                    if (editorBounds.IsEmpty || editorBounds.Width < 100 || editorBounds.Height < 10) continue;
                    Rect bounds = editorBounds;
                    AutomationElement container = editor;
                    var parent = TreeWalker.ControlViewWalker.GetParent(editor);
                    if (parent != null) {
                        Rect enclosing = parent.Current.BoundingRectangle;
                        if (!enclosing.IsEmpty && enclosing.Contains(editorBounds) && enclosing.Height < anchor.Window.Height * .6) { bounds = enclosing; container = parent; }
                    }
                    if (anchor.Composer.IsEmpty || bounds.Bottom > anchor.Composer.Bottom) {
                        anchor.Editor = editorBounds;
                        anchor.Composer = bounds;
                        composerElement = container;
                    }
                }
                if (!anchor.Composer.IsEmpty) {
                    var controls = composerElement.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
                    foreach (AutomationElement control in controls) {
                        var current = control.Current;
                        if (current.IsOffscreen) continue;
                        var kind = current.ControlType;
                        bool interactive = current.IsKeyboardFocusable || kind == ControlType.Button || kind == ControlType.Hyperlink || kind == ControlType.ComboBox || kind == ControlType.MenuItem;
                        Rect bounds = current.BoundingRectangle;
                        if (interactive && !bounds.IsEmpty && !bounds.Contains(anchor.Composer) && bounds.IntersectsWith(anchor.Composer)) anchor.Occupied.Add(bounds);
                    }
                    anchor.ControlsKnown = anchor.Occupied.Any(r => r.Top >= anchor.Editor.Bottom && r.Height > 0) && Native.Bounds(selected) == anchor.Window && composerElement.Current.BoundingRectangle == anchor.Composer;
                }
            } catch (ElementNotAvailableException) { }
              catch (InvalidOperationException) { }
              catch (System.Runtime.InteropServices.COMException) { }
            return anchor;
        }
        public static Rect Logo(Anchor anchor, bool left)
        {
            if (anchor == null || !anchor.ControlsKnown || anchor.Composer.IsEmpty || anchor.Editor.IsEmpty) return Rect.Empty;
            Rect composer = anchor.Composer;
            double size = 28 * anchor.Scale, inset = 8 * anchor.Scale, gap = 4 * anchor.Scale;
            double y = composer.Bottom - size - inset;
            double first = left ? composer.Left + inset : composer.Right - size - inset;
            double middle = composer.Left + (composer.Width - size) / 2;
            double step = (left ? 2 : -2) * anchor.Scale;
            for (double x = first; left ? x <= middle : x >= middle; x += step) {
                Rect candidate = new Rect(x, y, size, size);
                if (!composer.Contains(candidate) || !anchor.Work.Contains(candidate) || !anchor.Window.Contains(candidate)) continue;
                Rect padded = candidate;
                padded.Inflate(gap, gap);
                if (padded.IntersectsWith(anchor.Editor) || anchor.Occupied.Any(bounds => padded.IntersectsWith(bounds))) continue;
                return candidate;
            }
            return Rect.Empty;
        }
        public static Rect Panel(Rect logo, Rect work, double scale, double height, Rect composer)
        {
            double gap = 8 * scale, width = Math.Ceiling(504 * scale);
            double x = logo.IsEmpty ? work.Right - width - gap : logo.Left - 12 * scale;
            double bottom = Math.Floor(logo.IsEmpty ? work.Bottom-gap : (composer.IsEmpty ? logo.Top : composer.Top));
            double room = work.Height - gap * 2;
            if (bottom-work.Top-gap>=260*scale) room=Math.Min(room,bottom-work.Top-gap);
            double h = Math.Min(Math.Ceiling(height * scale), Math.Floor(room));
            double y = bottom-h;
            return Clamp(new Rect(x, y, width, h), work, gap);
        }
        static Rect Clamp(Rect rect, Rect work, double gap)
        {
            double x = Math.Max(work.Left+gap, Math.Min(rect.Left, work.Right-rect.Width-gap));
            double y = Math.Max(work.Top+gap, Math.Min(rect.Top, work.Bottom-rect.Height-gap));
            return new Rect(x, y, rect.Width, rect.Height);
        }
    }
}
