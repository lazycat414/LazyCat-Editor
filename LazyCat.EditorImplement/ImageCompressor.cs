using DirectXTexNet;
using LazyCat.Core;
using System.Numerics;
using System.Runtime.InteropServices;

namespace LazyCat.EditorImplement
{
    internal class ImageCompressor : IImageCompressor
    {

        /// <summary>
        /// 
        /// </summary>
        /// <param name="bytes">rgba字节</param>
        /// <param name="size">输入尺寸</param>
        /// <param name="m_pixel">目标像素(百万像素)</param>
        /// <param name="path">保存路径</param>
        public void SaveAsJpg(byte[] bytes, Vector2 size, float m_pixel, string path)
        {
            if (bytes == null || bytes.Length == 0)
                throw new ArgumentException("Image byte array cannot be null or empty.", nameof(bytes));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Save path cannot be null or empty.", nameof(path));

            int srcWidth = (int)size.X;
            int srcHeight = (int)size.Y;
            if (srcWidth <= 0 || srcHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(size), "Image dimensions must be positive.");

            int srcRowPitch = srcWidth * 4; // RGBA8 每像素 4 字节
            if (bytes.Length < srcRowPitch * srcHeight)
                throw new ArgumentException("Byte array length is smaller than expected for the given size.", nameof(bytes));

            // 计算目标尺寸（按百万像素等比例缩小，不放大）
            int dstWidth = srcWidth;
            int dstHeight = srcHeight;
            if (m_pixel > 0f)
            {
                double currentPixels = (double)srcWidth * srcHeight;
                double targetPixels = m_pixel * 1_000_000.0;
                if (currentPixels > targetPixels)
                {
                    double scale = Math.Sqrt(targetPixels / currentPixels);
                    dstWidth = Math.Max(1, (int)Math.Round(srcWidth * scale));
                    dstHeight = Math.Max(1, (int)Math.Round(srcHeight * scale));
                }
            }

            // 确保目标目录存在
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var texHelper = TexHelper.Instance;
            using ScratchImage srcImage = texHelper.Initialize2D(
                DXGI_FORMAT.R8G8B8A8_UNORM,
                srcWidth,
                srcHeight,
                1,
                1,
                CP_FLAGS.NONE);

            Image rawImage = srcImage.GetImage(0, 0, 0);
            if (rawImage.RowPitch == srcRowPitch)
            {
                Marshal.Copy(bytes, 0, rawImage.Pixels, srcRowPitch * srcHeight);
            }
            else
            {
                for (int y = 0; y < srcHeight; y++)
                {
                    Marshal.Copy(
                        bytes,
                        y * srcRowPitch,
                        IntPtr.Add(rawImage.Pixels, y * (int)rawImage.RowPitch),
                        srcRowPitch);
                }
            }

            Guid jpegCodec = texHelper.GetWICCodec(WICCodecs.JPEG);

            if (dstWidth != srcWidth || dstHeight != srcHeight)
            {
                using ScratchImage resizedImage = srcImage.Resize(dstWidth, dstHeight, TEX_FILTER_FLAGS.DEFAULT);
                resizedImage.SaveToWICFile(0, WIC_FLAGS.NONE, jpegCodec, path);
            }
            else
            {
                srcImage.SaveToWICFile(0, WIC_FLAGS.NONE, jpegCodec, path);
            }
        }

    }
}
