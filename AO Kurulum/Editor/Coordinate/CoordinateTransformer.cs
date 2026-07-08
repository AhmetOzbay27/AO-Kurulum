using System;
using System.Windows;
using System.Windows.Media;

namespace AOKurulum
{
    internal class CoordinateTransformer
    {
        public double EditorWidth { get; set; }
        public double EditorHeight { get; set; }
        public double PreviewWidth { get; set; }
        public double PreviewHeight { get; set; }

        public Matrix GetEditorToPreviewMatrix()
        {
            double ew = Math.Max(1.0, EditorWidth);
            double eh = Math.Max(1.0, EditorHeight);
            double pw = Math.Max(1.0, PreviewWidth);
            double ph = Math.Max(1.0, PreviewHeight);
            double sx = pw / ew;
            double sy = ph / eh;
            double s = Math.Min(sx, sy);
            double tx = (pw - ew * s) / 2.0;
            double ty = (ph - eh * s) / 2.0;
            var m = Matrix.Identity;
            m.Scale(s, s);
            m.Translate(tx, ty);
            return m;
        }

        public Point EditorToPreview(Point p)
        {
            return GetEditorToPreviewMatrix().Transform(p);
        }

        public Rect VirtualRectToNormalized(Rect virtualRect)
        {
            double vw = Math.Max(1.0, EditorWidth);
            double vh = Math.Max(1.0, EditorHeight);
            return new Rect(virtualRect.X / vw, virtualRect.Y / vh, virtualRect.Width / vw, virtualRect.Height / vh);
        }

        public Rect NormalizedToVirtualRect(Rect normRect)
        {
            double vw = Math.Max(1.0, PreviewWidth);
            double vh = Math.Max(1.0, PreviewHeight);
            return new Rect(normRect.X * vw, normRect.Y * vh, normRect.Width * vw, normRect.Height * vh);
        }
    }
}
