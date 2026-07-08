using System;

namespace AOKurulum
{
    internal static class AnchorManager
    {
        public static void SetAnchorsAndPivot(ControlLayout layout, double anchorX, double anchorY, double containerWidth, double containerHeight)
        {
            if (layout == null)
                return;

            layout.AnchorPreset = DeterminePreset(anchorX, anchorY);

            // layout.Left/Top/Width/Height are normalized [0..1].
            // Compute normalized left/top so that the anchor point (anchorX,anchorY)
            // is positioned correctly relative to the container.
            layout.Left = Math.Max(0.0, Math.Min(1.0, anchorX - layout.Width * anchorX));
            layout.Top = Math.Max(0.0, Math.Min(1.0, anchorY - layout.Height * anchorY));
        }

        private static string DeterminePreset(double ax, double ay)
        {
            const double eps = 0.02;
            bool left = Math.Abs(ax - 0.0) < eps;
            bool centerX = Math.Abs(ax - 0.5) < eps;
            bool right = Math.Abs(ax - 1.0) < eps;
            bool top = Math.Abs(ay - 0.0) < eps;
            bool middle = Math.Abs(ay - 0.5) < eps;
            bool bottom = Math.Abs(ay - 1.0) < eps;

            if (centerX && middle) return "Center";
            if (centerX && top) return "TopCenter";
            if (centerX && bottom) return "BottomCenter";
            if (right && top) return "TopRight";
            if (right && middle) return "MiddleRight";
            if (right && bottom) return "BottomRight";
            if (left && top) return "TopLeft";
            if (left && middle) return "MiddleLeft";
            if (left && bottom) return "BottomLeft";
            return "TopLeft";
        }
    }
}
