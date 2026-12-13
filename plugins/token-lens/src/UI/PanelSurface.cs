using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace TokenLens
{
    // Keep the native window stationary. Only the card and its shadow move.
    internal sealed class PanelSurface : Border
    {
        const double Inset = 12;
        const double FoldX = .925, FoldY = .895, Lift = 9;
        readonly Dashboard view;
        readonly ScaleTransform stretch = new ScaleTransform(FoldX, FoldY);
        readonly TranslateTransform slide = new TranslateTransform(0, Lift);
        int revision;
        public bool IsOpen { get; private set; }

        public PanelSurface(Dashboard dashboard)
        {
            view = dashboard;
            Child = view.Card;
            Margin = new Thickness(Inset);
            view.Card.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 5, Direction = 270,
                Opacity = .17, Color = Color.FromRgb(33, 24, 80) };
            RenderTransform = new TransformGroup { Children = { stretch, slide } };
            Opacity = 0;
        }
        public Rect Fit(Rect logo, Rect work, double scale, Rect composer)
        {
            Rect room = DesktopAnchor.Panel(logo, work, scale, double.PositiveInfinity, composer);
            double height = view.FitHeight(room.Height / scale - 2 * Inset, scale);
            Rect bounds = DesktopAnchor.Panel(logo, work, scale, height + 2 * Inset, composer);
            double origin = logo.IsEmpty ? .9 : ((logo.Left + logo.Width / 2 - bounds.Left) / scale - Inset) / view.Card.Width;
            RenderTransformOrigin = new Point(Math.Max(0, Math.Min(1, origin)), 1);
            return bounds;
        }
        static DoubleAnimationUsingKeyFrames Glide(double from, double to, int ms, KeySpline ease)
        {
            var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), ease));
            return animation;
        }
        public void Transition(bool open, bool animate, Action hide)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            int current = ++revision;
            IsHitTestVisible = open;
            // Snapshot the actual rendered values so a second click reverses in place.
            double x = stretch.ScaleX, y = stretch.ScaleY, offset = slide.Y, alpha = Opacity;
            stretch.ScaleX = open ? 1 : FoldX;
            stretch.ScaleY = open ? 1 : FoldY;
            slide.Y = open ? 0 : Lift;
            Opacity = open ? 1 : 0;
            if (!animate) {
                stretch.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                stretch.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                slide.BeginAnimation(TranslateTransform.YProperty, null);
                BeginAnimation(OpacityProperty, null);
                if (!open) hide();
                return;
            }
            int duration = open ? 265 : 165;
            var ease = open ? new KeySpline(.22, .88, .28, 1) : new KeySpline(.36, .06, .48, 1);
            var vertical = Glide(y, open ? 1 : FoldY, duration, ease);
            if (!open) vertical.Completed += delegate { if (current == revision && !IsOpen) hide(); };
            stretch.BeginAnimation(ScaleTransform.ScaleXProperty, Glide(x, open ? 1 : FoldX, duration, ease));
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty, vertical);
            slide.BeginAnimation(TranslateTransform.YProperty, Glide(offset, open ? 0 : Lift, duration, ease));
            BeginAnimation(OpacityProperty, Glide(alpha, open ? 1 : 0, open ? 130 : duration,
                open ? new KeySpline(.18, .65, .38, 1) : new KeySpline(.45, 0, .62, 1)));
        }
    }
}
