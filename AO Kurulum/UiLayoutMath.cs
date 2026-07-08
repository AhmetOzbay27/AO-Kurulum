using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AOKurulum
{
    internal static class UiLayoutMath
    {
        public static Stretch ResolveBackgroundStretchMode(string mode)
        {
            if (string.Equals(mode, BackgroundStretchModes.Fill, StringComparison.OrdinalIgnoreCase))
                return Stretch.Fill;
            return Stretch.Uniform;
        }

        public static bool TryClampSourceCrop(CropLayout crop, int imagePixelWidth, int imagePixelHeight, out Rect clampedCropRect)
        {
            clampedCropRect = Rect.Empty;
            if (crop == null || imagePixelWidth <= 0 || imagePixelHeight <= 0)
                return false;

            double sourceX = Math.Max(0, crop.X);
            double sourceY = Math.Max(0, crop.Y);
            double sourceW = Math.Max(1, crop.Width);
            double sourceH = Math.Max(1, crop.Height);

            if (sourceX >= imagePixelWidth || sourceY >= imagePixelHeight)
                return false;

            sourceW = Math.Min(sourceW, imagePixelWidth - sourceX);
            sourceH = Math.Min(sourceH, imagePixelHeight - sourceY);
            if (sourceW <= 0 || sourceH <= 0)
                return false;

            clampedCropRect = new Rect(sourceX, sourceY, sourceW, sourceH);
            return true;
        }

        public static bool TryGetImageRenderRect(int imagePixelWidth, int imagePixelHeight, double controlWidth, double controlHeight, Stretch stretch, out Rect renderRect)
        {
            renderRect = Rect.Empty;
            if (imagePixelWidth <= 0 || imagePixelHeight <= 0 || controlWidth <= 0 || controlHeight <= 0)
                return false;

            if (stretch == Stretch.Fill)
            {
                renderRect = new Rect(0, 0, controlWidth, controlHeight);
                return true;
            }

            double scale = Math.Min(controlWidth / imagePixelWidth, controlHeight / imagePixelHeight);
            double renderedWidth = imagePixelWidth * scale;
            double renderedHeight = imagePixelHeight * scale;
            double offsetX = (controlWidth - renderedWidth) / 2.0;
            double offsetY = (controlHeight - renderedHeight) / 2.0;
            renderRect = new Rect(offsetX, offsetY, renderedWidth, renderedHeight);
            return true;
        }

        public static bool TryMapSourceCropToDisplayRect(Rect sourceCropRect, int imagePixelWidth, int imagePixelHeight, double controlWidth, double controlHeight, Stretch stretch, out Rect displayCropRect)
        {
            displayCropRect = Rect.Empty;
            if (!TryGetImageRenderRect(imagePixelWidth, imagePixelHeight, controlWidth, controlHeight, stretch, out Rect imageRenderRect))
                return false;

            double scaleX = imageRenderRect.Width / Math.Max(1, imagePixelWidth);
            double scaleY = imageRenderRect.Height / Math.Max(1, imagePixelHeight);
            if (scaleX <= 0 || scaleY <= 0)
                return false;

            displayCropRect = new Rect(
                imageRenderRect.X + sourceCropRect.X * scaleX,
                imageRenderRect.Y + sourceCropRect.Y * scaleY,
                sourceCropRect.Width * scaleX,
                sourceCropRect.Height * scaleY);
            return displayCropRect.Width > 0 && displayCropRect.Height > 0;
        }

        public static bool TryMapDisplayCropToSourceRect(Rect displayCropRect, int imagePixelWidth, int imagePixelHeight, double controlWidth, double controlHeight, Stretch stretch, out Rect sourceCropRect)
        {
            sourceCropRect = Rect.Empty;
            if (!TryGetImageRenderRect(imagePixelWidth, imagePixelHeight, controlWidth, controlHeight, stretch, out Rect imageRenderRect))
                return false;

            Rect clippedDisplayRect = Rect.Intersect(displayCropRect, imageRenderRect);
            if (clippedDisplayRect.IsEmpty || clippedDisplayRect.Width <= 0 || clippedDisplayRect.Height <= 0)
                return false;

            double scaleX = imageRenderRect.Width / Math.Max(1, imagePixelWidth);
            double scaleY = imageRenderRect.Height / Math.Max(1, imagePixelHeight);
            if (scaleX <= 0 || scaleY <= 0)
                return false;

            sourceCropRect = new Rect(
                Math.Max(0, (clippedDisplayRect.X - imageRenderRect.X) / scaleX),
                Math.Max(0, (clippedDisplayRect.Y - imageRenderRect.Y) / scaleY),
                Math.Max(1, clippedDisplayRect.Width / scaleX),
                Math.Max(1, clippedDisplayRect.Height / scaleY));

            sourceCropRect.Width = Math.Min(sourceCropRect.Width, Math.Max(1, imagePixelWidth - sourceCropRect.X));
            sourceCropRect.Height = Math.Min(sourceCropRect.Height, Math.Max(1, imagePixelHeight - sourceCropRect.Y));
            return sourceCropRect.Width > 0 && sourceCropRect.Height > 0;
        }

        public static (HorizontalAlignment HorizontalAlignment, VerticalAlignment VerticalAlignment, Thickness Margin) BuildAnchoredPlacement(ControlLayout layout, double containerWidth, double containerHeight)
        {
            string preset = string.IsNullOrWhiteSpace(layout?.AnchorPreset) ? "TopLeft" : layout.AnchorPreset;
            double width = Math.Max(1, layout?.Width ?? 1);
            double height = Math.Max(1, layout?.Height ?? 1);
            double left = layout?.Left ?? 0;
            double top = layout?.Top ?? 0;
            double centerX = left + width / 2.0;
            double centerY = top + height / 2.0;
            double right = Math.Max(0, containerWidth - (left + width));
            double bottom = Math.Max(0, containerHeight - (top + height));
            double centerOffsetX = centerX - containerWidth / 2.0;
            double centerOffsetY = centerY - containerHeight / 2.0;

            return preset switch
            {
                "Center" => (HorizontalAlignment.Center, VerticalAlignment.Center, new Thickness(centerOffsetX, centerOffsetY, 0, 0)),
                "TopCenter" => (HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(centerOffsetX, top, 0, 0)),
                "TopRight" => (HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, top, right, 0)),
                "MiddleLeft" => (HorizontalAlignment.Left, VerticalAlignment.Center, new Thickness(left, centerOffsetY, 0, 0)),
                "MiddleRight" => (HorizontalAlignment.Right, VerticalAlignment.Center, new Thickness(0, centerOffsetY, right, 0)),
                "BottomCenter" => (HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(centerOffsetX, 0, 0, bottom)),
                _ => (HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(left, top, 0, 0))
            };
        }

        public static Rect ComputeElementPixelRect(ControlLayout layout, double virtualWidth, double virtualHeight, double actualWidth, double actualHeight)
        {
            if (layout == null)
                return Rect.Empty;

            double vw = Math.Max(1.0, virtualWidth);
            double vh = Math.Max(1.0, virtualHeight);
            double aw = Math.Max(1.0, actualWidth);
            double ah = Math.Max(1.0, actualHeight);

            bool isNormalized = layout.Left >= 0.0 && layout.Top >= 0.0 && layout.Width > 0.0 && layout.Height > 0.0
                && layout.Left <= 1.0 && layout.Top <= 1.0 && layout.Width <= 1.0 && layout.Height <= 1.0;

            double left, top, w, h;
            if (isNormalized)
            {
                left = layout.Left * aw;
                top = layout.Top * ah;
                w = layout.Width * aw;
                h = layout.Height * ah;
            }
            else
            {
                // Backward compatibility with absolute pixel-based config values.
                left = (layout.Left / vw) * aw;
                top = (layout.Top / vh) * ah;
                w = (layout.Width / vw) * aw;
                h = (layout.Height / vh) * ah;
            }

            left = Math.Max(0.0, left);
            top = Math.Max(0.0, top);
            w = Math.Max(1.0, w);
            h = Math.Max(1.0, h);

            return new Rect(left, top, w, h);
        }

        public static (HorizontalAlignment HorizontalAlignment, VerticalAlignment VerticalAlignment, Thickness Margin) BuildAnchoredPlacementScaled(ControlLayout layout, double virtualWidth, double virtualHeight, double actualWidth, double actualHeight)
        {
            if (layout == null)
                return (HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(0));

            Rect rect = ComputeElementPixelRect(layout, virtualWidth, virtualHeight, actualWidth, actualHeight);
            string preset = string.IsNullOrWhiteSpace(layout?.AnchorPreset) ? "TopLeft" : layout.AnchorPreset;

            double left = rect.Left;
            double top = rect.Top;
            double width = rect.Width;
            double height = rect.Height;
            double centerX = left + width / 2.0;
            double centerY = top + height / 2.0;
            double right = Math.Max(0, actualWidth - (left + width));
            double bottom = Math.Max(0, actualHeight - (top + height));
            double centerOffsetX = centerX - actualWidth / 2.0;
            double centerOffsetY = centerY - actualHeight / 2.0;

            return preset switch
            {
                "Center" => (HorizontalAlignment.Center, VerticalAlignment.Center, new Thickness(centerOffsetX, centerOffsetY, 0, 0)),
                "TopCenter" => (HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(centerOffsetX, top, 0, 0)),
                "TopRight" => (HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0, top, right, 0)),
                "MiddleLeft" => (HorizontalAlignment.Left, VerticalAlignment.Center, new Thickness(left, centerOffsetY, 0, 0)),
                "MiddleRight" => (HorizontalAlignment.Right, VerticalAlignment.Center, new Thickness(0, centerOffsetY, right, 0)),
                "BottomCenter" => (HorizontalAlignment.Center, VerticalAlignment.Bottom, new Thickness(centerOffsetX, 0, 0, bottom)),
                _ => (HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(left, top, 0, 0))
            };
        }
    }
}
