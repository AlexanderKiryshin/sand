using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class GameDistributionMedia
{
    public static void Export(string project, string wideSource, string output)
    {
        Directory.CreateDirectory(output);
        string source = Path.Combine(project, "Marketing_Originals/gameplay-faithful-v1");
        Save(Path.Combine(source, "sand-icon-lake.png"), output, "icon-512x512.jpg", 512, 512);
        Save(Path.Combine(source, "sand-banner-lake.png"), output, "cover-200x120.jpg", 200, 120);
        Save(Path.Combine(source, "sand-banner-lake.png"), output, "cover-512x384.jpg", 512, 384);
        Save(Path.Combine(source, "sand-banner-lake.png"), output, "cover-1280x720.jpg", 1280, 720);
        Save(wideSource, output, "cover-1280x550.jpg", 1280, 550);
    }

    private static void Save(string source, string directory, string name, int width, int height)
    {
        using (var original = Image.FromFile(source))
        using (var result = new Bitmap(width, height, PixelFormat.Format24bppRgb))
        using (var graphics = Graphics.FromImage(result))
        {
            double scale = Math.Max((double)width / original.Width, (double)height / original.Height);
            float sourceWidth = (float)(width / scale), sourceHeight = (float)(height / scale);
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(original, new Rectangle(0, 0, width, height),
                new RectangleF((original.Width - sourceWidth) / 2, (original.Height - sourceHeight) / 2, sourceWidth, sourceHeight), GraphicsUnit.Pixel);
            var encoder = Array.Find(ImageCodecInfo.GetImageEncoders(), item => item.MimeType == "image/jpeg");
            using (var parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
                result.Save(Path.Combine(directory, name), encoder, parameters);
            }
        }
        using (var check = Image.FromFile(Path.Combine(directory, name)))
            if (check.Width != width || check.Height != height || check.RawFormat.Guid != ImageFormat.Jpeg.Guid)
                throw new Exception("Invalid media export: " + name);
    }
}
