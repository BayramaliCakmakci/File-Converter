using System;
using System.IO;
using FileConverter.Core.Models;
using SkiaSharp;

namespace FileConverter.Core.Infrastructure
{
    internal static class SkiaImageHelper
    {
        public static byte[] NormalizeToPngBytes(string inputPath, int extraRotationDegrees = 0)
        {
            using (var stream = File.OpenRead(inputPath))
            {
                return NormalizeToPngBytes(stream, extraRotationDegrees);
            }
        }

        public static byte[] NormalizeToPngBytes(byte[] rawBytes, int extraRotationDegrees = 0)
        {
            using (var stream = new MemoryStream(rawBytes))
            {
                return NormalizeToPngBytes(stream, extraRotationDegrees);
            }
        }

        public static byte[] CreateThumbnailPngBytes(string inputPath, int maxDimension = 260)
        {
            using (var stream = File.OpenRead(inputPath))
            using (SKBitmap oriented = DecodeWithAutoOrient(stream))
            {
                int targetWidth = oriented.Width;
                int targetHeight = oriented.Height;

                if (oriented.Width > maxDimension || oriented.Height > maxDimension)
                {
                    double scale = Math.Min((double)maxDimension / oriented.Width, (double)maxDimension / oriented.Height);
                    targetWidth = Math.Max(1, (int)Math.Round(oriented.Width * scale));
                    targetHeight = Math.Max(1, (int)Math.Round(oriented.Height * scale));
                }

                using (var resized = new SKBitmap(targetWidth, targetHeight, oriented.ColorType, oriented.AlphaType))
                using (var canvas = new SKCanvas(resized))
                using (SKImage srcImage = SKImage.FromBitmap(oriented))
                {
                    canvas.Clear(SKColors.Transparent);
                    canvas.DrawImage(srcImage, new SKRect(0, 0, targetWidth, targetHeight), SKSamplingOptions.Default);
                    canvas.Flush();

                    using (SKImage thumbImage = SKImage.FromBitmap(resized))
                    using (SKData? data = thumbImage.Encode(SKEncodedImageFormat.Png, 90))
                    {
                        if (data == null)
                        {
                            throw new InvalidOperationException("Önizleme görseli oluşturulamadı.");
                        }

                        return data.ToArray();
                    }
                }
            }
        }

        public static void ConvertImageFile(string inputPath, string outputPath, TargetFormat targetFormat)
        {
            using (var inputStream = File.OpenRead(inputPath))
            using (SKBitmap orientedBitmap = DecodeWithAutoOrient(inputStream))
            using (SKImage image = SKImage.FromBitmap(orientedBitmap))
            {
                (SKEncodedImageFormat encodedFormat, int quality) = targetFormat switch
                {
                    TargetFormat.Png => (SKEncodedImageFormat.Png, 100),
                    TargetFormat.Jpg => (SKEncodedImageFormat.Jpeg, 90),
                    TargetFormat.Webp => (SKEncodedImageFormat.Webp, 85),
                    _ => throw new NotSupportedException($"Desteklenmeyen hedef görsel biçimi: {targetFormat}")
                };

                using (SKData? encoded = image.Encode(encodedFormat, quality))
                {
                    if (encoded == null)
                    {
                        throw new InvalidOperationException($"Görsel '{targetFormat}' biçimine kodlanamadı.");
                    }

                    using (var outputStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        encoded.SaveTo(outputStream);
                    }
                }
            }
        }

        private static byte[] NormalizeToPngBytes(Stream inputStream, int extraRotationDegrees)
        {
            int normalizedRotation = ((extraRotationDegrees % 360) + 360) % 360;
            using (SKBitmap orientedBitmap = DecodeWithAutoOrient(inputStream))
            using (SKBitmap finalBitmap = normalizedRotation == 0
                       ? orientedBitmap.Copy()
                       : RotateBitmap(orientedBitmap, normalizedRotation))
            using (SKImage image = SKImage.FromBitmap(finalBitmap))
            using (SKData? pngData = image.Encode(SKEncodedImageFormat.Png, 100))
            {
                if (pngData == null)
                {
                    throw new InvalidOperationException("Görsel PNG biçimine dönüştürülemedi.");
                }

                return pngData.ToArray();
            }
        }

        private static SKBitmap RotateBitmap(SKBitmap source, int degrees)
        {
            bool swap = degrees == 90 || degrees == 270;
            int w = swap ? source.Height : source.Width;
            int h = swap ? source.Width : source.Height;

            var rotated = new SKBitmap(w, h, source.ColorType, source.AlphaType);
            using (var canvas = new SKCanvas(rotated))
            using (SKImage srcImage = SKImage.FromBitmap(source))
            {
                if (degrees == 90)
                {
                    canvas.Translate(w, 0);
                    canvas.RotateDegrees(90);
                }
                else if (degrees == 180)
                {
                    canvas.Translate(w, h);
                    canvas.RotateDegrees(180);
                }
                else if (degrees == 270)
                {
                    canvas.Translate(0, h);
                    canvas.RotateDegrees(270);
                }

                canvas.DrawImage(srcImage, 0, 0, SKSamplingOptions.Default);
                canvas.Flush();
            }

            return rotated;
        }

        private static SKBitmap DecodeWithAutoOrient(Stream inputStream)
        {
            using (SKCodec? codec = SKCodec.Create(inputStream))
            {
                if (codec == null)
                {
                    throw new InvalidOperationException("Görsel dosyası okunamadı veya desteklenmeyen/bozuk bir biçimde.");
                }

                SKEncodedOrigin origin = codec.EncodedOrigin;
                SKBitmap? decoded = SKBitmap.Decode(codec);
                if (decoded == null)
                {
                    throw new InvalidOperationException("Görsel dosyası çözümlenemedi.");
                }

                if (origin == SKEncodedOrigin.TopLeft || origin == SKEncodedOrigin.Default)
                {
                    return decoded;
                }

                using (decoded)
                {
                    return ApplyOrientation(decoded, origin);
                }
            }
        }

        private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
        {
            bool swapDimensions = origin == SKEncodedOrigin.LeftTop
                                  || origin == SKEncodedOrigin.RightTop
                                  || origin == SKEncodedOrigin.RightBottom
                                  || origin == SKEncodedOrigin.LeftBottom;

            int targetWidth = swapDimensions ? source.Height : source.Width;
            int targetHeight = swapDimensions ? source.Width : source.Height;

            var rotated = new SKBitmap(targetWidth, targetHeight, source.ColorType, source.AlphaType);
            using (var canvas = new SKCanvas(rotated))
            {
                switch (origin)
                {
                    case SKEncodedOrigin.TopRight:
                        canvas.Scale(-1, 1);
                        canvas.Translate(-source.Width, 0);
                        break;
                    case SKEncodedOrigin.BottomRight:
                        canvas.RotateDegrees(180, targetWidth / 2f, targetHeight / 2f);
                        break;
                    case SKEncodedOrigin.BottomLeft:
                        canvas.Scale(1, -1);
                        canvas.Translate(0, -source.Height);
                        break;
                    case SKEncodedOrigin.LeftTop:
                        canvas.Translate(targetWidth, 0);
                        canvas.RotateDegrees(90);
                        canvas.Scale(1, -1);
                        canvas.Translate(0, -source.Height);
                        break;
                    case SKEncodedOrigin.RightTop:
                        canvas.Translate(targetWidth, 0);
                        canvas.RotateDegrees(90);
                        break;
                    case SKEncodedOrigin.RightBottom:
                        canvas.Translate(0, targetHeight);
                        canvas.RotateDegrees(270);
                        canvas.Scale(1, -1);
                        canvas.Translate(0, -source.Height);
                        break;
                    case SKEncodedOrigin.LeftBottom:
                        canvas.Translate(0, targetHeight);
                        canvas.RotateDegrees(270);
                        break;
                }

                using (SKImage sourceImage = SKImage.FromBitmap(source))
                {
                    canvas.DrawImage(sourceImage, 0, 0, SKSamplingOptions.Default);
                }
                canvas.Flush();
            }

            return rotated;
        }
    }
}
