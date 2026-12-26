using DirectXTexNet;
using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Graphic;
using LazyCat.Shared;
using System.Numerics;

namespace LazyCat.EditorImplement
{





    internal partial class ImageImporter : IImageImporter
    {

        static private TextureFormat MapDxgiToTextureFormat(DXGI_FORMAT dxgiFormat)
        {

            return dxgiFormat switch
            {
                DXGI_FORMAT.BC1_UNORM_SRGB => TextureFormat.BC1,
                DXGI_FORMAT.BC3_UNORM_SRGB => TextureFormat.BC3,
                DXGI_FORMAT.BC4_UNORM => TextureFormat.BC4,
                DXGI_FORMAT.BC5_UNORM => TextureFormat.BC5,
                DXGI_FORMAT.BC6H_UF16 => TextureFormat.BC6H,
                DXGI_FORMAT.BC7_UNORM_SRGB => TextureFormat.BC7,
                DXGI_FORMAT.R8_UNORM => TextureFormat.R8,
                DXGI_FORMAT.R8G8B8A8_UNORM_SRGB => TextureFormat.Rgba8,
                DXGI_FORMAT.R8G8B8A8_UNORM => TextureFormat.Rgba8,
                _ => throw new NotImplementedException(),
            };
        }


        static private DXGI_FORMAT MapToDxgiFormat(TextureFormat format)
        {
            // 根据你的 TextureFormat 枚举定义进行修改
            return format switch
            {
                TextureFormat.R8 => DXGI_FORMAT.R8_UNORM,
                TextureFormat.Rgba8 => DXGI_FORMAT.R8G8B8A8_UNORM,
                TextureFormat.BC1 => DXGI_FORMAT.BC1_UNORM_SRGB,
                TextureFormat.BC3 => DXGI_FORMAT.BC3_UNORM_SRGB,
                TextureFormat.BC4 => DXGI_FORMAT.BC4_UNORM,
                TextureFormat.BC5 => DXGI_FORMAT.BC5_UNORM,
                TextureFormat.BC6H => DXGI_FORMAT.BC6H_UF16,
                TextureFormat.BC7 => DXGI_FORMAT.BC7_UNORM_SRGB,
                TextureFormat.Rgba16f => DXGI_FORMAT.R16G16B16A16_FLOAT,
                _ => DXGI_FORMAT.R8G8B8A8_UNORM,
            };
        }

        public void GenThumbnail(ReadOnlySpan<byte> bytes, int width, int height, TextureFormat foramt, string targetFile, int size)
        {
            var sourceImage = Create(bytes, width, height, foramt);
            GenThumbnail(sourceImage, targetFile, size);
        }

        static ScratchImage Create(ReadOnlySpan<byte> bytes, int width, int height, TextureFormat foramt)
        {

            DXGI_FORMAT format = MapToDxgiFormat(foramt);
            var sourceImage = TexHelper.Instance.Initialize2D(format, width, height, 1, 1, CP_FLAGS.NONE);
            IntPtr pixels = sourceImage.GetPixels();

            var pxs = sourceImage.GetPixelsSize();

            if (bytes.Length < pxs)
            {
                throw new Exception("字节数组长度与指定的宽高及格式不匹配");
            }

            unsafe
            {
                fixed (byte* srcPtr = bytes)
                {
                    // 2. 在两块内存指针之间进行高速复制
                    // 参数依次为：源指针、目标指针、目标缓冲区大小（字节）、要复制的字节数
                    Buffer.MemoryCopy(srcPtr, (void*)pixels, pxs, pxs);
                }
            }

            return sourceImage;
        }

        /// <summary>
        /// 保存为缩略图
        /// </summary>
        /// <param name="sourceFile"></param>
        /// <param name="targetFile"></param>
        /// <param name="size"></param>
        public void GenThumbnail(string sourceFile, string targetFile, int size)
        {            // 1. 获取 TexHelper 单例
            var texHelper = DirectXTexNet.TexHelper.Instance;

            ScratchImage sourceImage = null;

            // 2. 加载源文件
            string ext = Path.GetExtension(sourceFile).ToLower();
            if (ext == ".tga")
                sourceImage = texHelper.LoadFromTGAFile(sourceFile);
            else if (ext == ".dds")
                sourceImage = texHelper.LoadFromDDSFile(sourceFile, DDS_FLAGS.NONE);
            else
                sourceImage = texHelper.LoadFromWICFile(sourceFile, WIC_FLAGS.NONE);

            GenThumbnail(sourceImage, targetFile, size);
        }


        static void GenThumbnail(ScratchImage sourceImage, string targetFile, int size)
        {
            // 1. 获取 TexHelper 单例
            var texHelper = DirectXTexNet.TexHelper.Instance;

            ScratchImage resizedImage = null;
            ScratchImage convertedImage = null;

            try
            {
                // 2. 执行缩放
                resizedImage = sourceImage.Resize(size, size, TEX_FILTER_FLAGS.DEFAULT);

                // 3. 格式转换（兼容 WIC 保存，同时保留 SRGB 避免画面偏暗）
                var format = resizedImage.GetMetadata().Format;
                if (format != DXGI_FORMAT.R8G8B8A8_UNORM &&
                    format != DXGI_FORMAT.R8G8B8A8_UNORM_SRGB)
                {
                    convertedImage = resizedImage.Convert(DXGI_FORMAT.R8G8B8A8_UNORM, TEX_FILTER_FLAGS.DEFAULT, 0.5f);
                }

                // 4. 固定使用 JPEG 编码器，并确保扩展名为 .jpg/.jpeg
                Guid codecGuid = texHelper.GetWICCodec(WICCodecs.PNG);

                // 5. 保存结果（修复原代码未保存 convertedImage 的问题）
                ScratchImage imageToSave = convertedImage ?? resizedImage;
                imageToSave.SaveToWICFile(0, WIC_FLAGS.NONE, codecGuid, targetFile);
            }
            catch (Exception ex)
            {
                throw new Exception($"生成缩略图失败: {ex.Message}", ex);
            }
            finally
            {
                sourceImage?.Dispose();
                resizedImage?.Dispose();
                convertedImage?.Dispose();
            }
        }

        public RArray<byte> ReadAsPng(string path)
        {
            using IDDS dds = IDDSReader.Instance.LoadDDS(path);
            if (dds == null || dds.Levels == null || dds.Levels.Length == 0)
                return null;

            var level0 = dds.Levels[0];
            nint srcPtr = level0.GetImagePtr(0);
            if (srcPtr == nint.Zero)
                return null;

            var texHelper = TexHelper.Instance;
            ScratchImage srcImage = null;
            ScratchImage decompressedImage = null;
            ScratchImage finalImage = null;

            try
            {
                DXGI_FORMAT srcFormat = MapToDxgiFormat(dds.Format);

                // 1. 只初始化 1 层 Mip、ArraySize=1 的 2D 容器（只读封面，不需要复制其余 Mipmap 和数组层）
                srcImage = texHelper.Initialize2D(srcFormat, level0.Width, level0.Height, 1, 1, CP_FLAGS.NONE);

                unsafe
                {
                    var destImg = srcImage.GetImage(0, 0, 0);
                    long copySize = Math.Min(level0.DataLength, (long)destImg.SlicePitch);
                    Buffer.MemoryCopy(srcPtr.ToPointer(), destImg.Pixels.ToPointer(), (long)destImg.SlicePitch, copySize);
                }

                // 2. 如果是块压缩格式（BC1~BC7 / DXTn），先解压
                if (dds.IsCompressed || texHelper.IsCompressed(srcFormat))
                {
                    // 传入 UNKNOWN 会自动解压为对应的标准未压缩格式（如 BC7_SRGB -> R8G8B8A8_UNORM_SRGB，BC6H -> R16G16B16A16_FLOAT）
                    decompressedImage = srcImage.Decompress(DXGI_FORMAT.UNKNOWN);
                }
                else
                {
                    decompressedImage = srcImage;
                    srcImage = null; // 转移所有权
                }

                // 3. 确保像素格式被 WIC JPEG 编码器支持（例如将 BC6H 解压出的浮点格式、BC4/BC5 单双通道转为 8-bit RGBA）
                var currentFormat = decompressedImage.GetMetadata().Format;
                bool isWicFriendly =
                    currentFormat == DXGI_FORMAT.R8G8B8A8_UNORM ||
                    currentFormat == DXGI_FORMAT.R8G8B8A8_UNORM_SRGB ||
                    currentFormat == DXGI_FORMAT.B8G8R8A8_UNORM ||
                    currentFormat == DXGI_FORMAT.B8G8R8A8_UNORM_SRGB ||
                    currentFormat == DXGI_FORMAT.B8G8R8X8_UNORM ||
                    currentFormat == DXGI_FORMAT.B8G8R8X8_UNORM_SRGB;

                if (isWicFriendly)
                {
                    finalImage = decompressedImage;
                    decompressedImage = null; // 转移所有权
                }
                else
                {
                    DXGI_FORMAT targetFormat = texHelper.IsSRGB(currentFormat)
                        ? DXGI_FORMAT.R8G8B8A8_UNORM_SRGB
                        : DXGI_FORMAT.R8G8B8A8_UNORM;

                    finalImage = decompressedImage.Convert(targetFormat, TEX_FILTER_FLAGS.DEFAULT, 0.5f);
                }

                // 4. 在内存中直接编码为 JPG 流
                using var jpgStream = finalImage.SaveToWICMemory(0, WIC_FLAGS.NONE, texHelper.GetWICCodec(WICCodecs.PNG));

                // 5. 写入 receiver
                int length = (int)jpgStream.Length;

                var result = CEM.TempArray<byte>(length, false);

                jpgStream.Position = 0;

                int totalRead = 0;
                while (totalRead < length)
                {
                    int n = jpgStream.Read(result.Buffer, totalRead, length - totalRead);
                    if (n == 0) break;
                    totalRead += n;
                }

                return result;
            }
            finally
            {
                srcImage?.Dispose();
                decompressedImage?.Dispose();
                finalImage?.Dispose();
            }
        }
    }


    internal partial class ImageImporter
    {

        public void SaveToBC6H(TextureCubeMap ibl_pfem, string save_path)
        {
            if (ibl_pfem == null)
                throw new ArgumentNullException(nameof(ibl_pfem), "输入的 TextureCubeMap 不能为 null");

            var texHelper = TexHelper.Instance;

            // 获取 Cubemap 的尺寸与 Mipmap 层级数（若你的类中属性名不同，请自行替换为 ilb_pfem.Width 或 ilb_pfem.Size）
            int baseSize = ibl_pfem.Size;
            int mipLevels = ibl_pfem.MipLevels;

            ScratchImage uncompressedImage = null;
            ScratchImage compressedImage = null;

            try
            {
                // 1. 创建 DirectXTex 针对 Cubemap 的 RGBA16F 容器
                // InitializeCube 会自动设置 ArraySize = 6 并且赋予 TEX_MISC_FLAG.TEXTURECUBE 标志
                uncompressedImage = texHelper.InitializeCube(
                    DXGI_FORMAT.R16G16B16A16_FLOAT,
                    baseSize,
                    baseSize,
                    1,          // 1 个 Cubemap (即 6 个面)
                    mipLevels,
                    CP_FLAGS.NONE
                );

                // 2. 逐 Mip 提取 GPU 纹理数据并填充到 ScratchImage
                for (int m = 0; m < mipLevels; m++)
                {
                    int currentMipSize = Math.Max(1, baseSize >> m);

                    // RGBA16F 格式：4 通道 * 2 字节(HalfFloat) = 每像素 8 字节
                    int pixelByteSize = 8;
                    int faceSlicePitch = currentMipSize * currentMipSize * pixelByteSize;
                    int totalMipByteSize = faceSlicePitch * 6; // 6 个面连在一起的总字节数

                    byte[] data = new byte[totalMipByteSize];

                    unsafe
                    {
                        fixed (byte* ptr = data)
                        {
                            // 一次性拉取当前 Mip 下所有 6 个面 (layers = 6) 的 RGBA16F 数据
                            GI.instance.GetTextureSubImage(
                                ibl_pfem,
                                m,
                                0, 0, 0,                           // x, y, zOffset
                                currentMipSize, currentMipSize, 6, // width, height, layers
                                ImagePixelChannel.Rgba,
                                ImagePixelType.HalfFloat,
                                data.Length,
                                ptr
                            );

                            // 将拉取到的 6 个面数据依次拷贝到 DirectXTex 各个 Face (ArraySlice) 的对应 Mip 中
                            for (int face = 0; face < 6; face++)
                            {
                                var destImg = uncompressedImage.GetImage(m, face, 0);
                                byte* srcFacePtr = ptr + (face * faceSlicePitch);
                                byte* destPtr = (byte*)destImg.Pixels.ToPointer();

                                // 拷贝单面数据
                                Buffer.MemoryCopy(srcFacePtr, destPtr, (long)destImg.SlicePitch, faceSlicePitch);
                            }
                        }
                    }
                }

                // 3. 压缩为 BC6H 格式 (DXGI_FORMAT.BC6H_UF16)
                DXGI_FORMAT targetFormat = DXGI_FORMAT.BC6H_UF16;
                TEX_COMPRESS_FLAGS compressFlags = TEX_COMPRESS_FLAGS.DEFAULT;

                // 保持与你 ConvertToDDS 方法一致的压缩逻辑（优先 D3D11 硬件加速）
                if (SharedCom.D11Device2 != nint.Zero)
                {
                    compressedImage = uncompressedImage.Compress(SharedCom.D11Device2, targetFormat, compressFlags, 1.0f);
                }
                else
                {
                    compressedImage = uncompressedImage.Compress(targetFormat, compressFlags, 0.5f);
                }

                // 4. 调用你代码里写好的 Write 方法保存文件
                Write(compressedImage, save_path, true);
            }
            catch (Exception ex)
            {
                throw new Exception($"SaveToBC6H 保存为 BC6H 失败: {ex.Message}", ex);
            }
            finally
            {
                // 5. 释放临时 CPU 内存资源
                uncompressedImage?.Dispose();
                compressedImage?.Dispose();
            }
        }


        public DDSBasicInfo ConvertToDDS(ReadOnlySpan<byte> bytes, int width, int height, string dds_path, TextureFormat format, float qu, int min_size)
        {
            var sourceImage = Create(bytes, width, height, format);
            return ConvertToDDS([sourceImage], dds_path, format, qu, min_size, 0, null);
        }

        public DDSBasicInfo ImageGrid(string[] input_imgs, string save_path, int row, int col, Vector2 grid_size, TextureFormat format, float qu, int min_size)
        {
            int[] indexs = GetFrameSequence(input_imgs.Length, row * col);

            string[] imgs = new string[indexs.Length];

            for (int i = 0; i < indexs.Length; i++)
            {
                imgs[i] = input_imgs[indexs[i]];
            }

            var combined = Combine(imgs, row, col, grid_size);

            return ConvertToDDS([combined], save_path, format, qu, min_size, 2, null);
        }


        static int[] GetFrameSequence(int exist, int target)
        {
            if (exist <= 0 || target <= 0) return new int[0];
            if (target == 1) return new int[] { 0 };

            int[] sequence = new int[target];
            int maxExist = exist - 1;
            int maxTarget = target - 1;

            for (int i = 0; i < target; i++)
            {
                // 纯整数实现四舍五入 round(A / B) -> (2*A + B) / (2*B)
                sequence[i] = (2 * i * maxExist + maxTarget) / (2 * maxTarget);
            }

            return sequence;
        }


        /// <summary>
        /// 指定网格单元大小 grid_size 进行拼图
        /// </summary>
        static ScratchImage Combine(string[] imgs, int row, int col, Vector2 grid_size)
        {
            if (imgs == null || imgs.Length == 0)
                throw new ArgumentException("图片路径列表不能为空", nameof(imgs));

            var texHelper = TexHelper.Instance;

            int cellW = (int)grid_size.X;
            int cellH = (int)grid_size.Y;

            if (cellW <= 0 || cellH <= 0)
                throw new ArgumentException("grid_size 尺寸必须大于 0");

            int totalW = cellW * col;
            int totalH = cellH * row;

            // 统一在大图容器中使用解压后的 RGBA 格式
            DXGI_FORMAT targetFormat = DXGI_FORMAT.R8G8B8A8_UNORM;

            // 1. 创建拼接目标大图容器
            ScratchImage resultImg = texHelper.Initialize2D(targetFormat, totalW, totalH, 1, 1, CP_FLAGS.NONE);
            var destSubImage = resultImg.GetImage(0, 0, 0);

            int maxCount = Math.Min(imgs.Length, row * col);

            // 2. 遍历图像填充到大图对应网格
            for (int i = 0; i < maxCount; i++)
            {
                int r = i / col; // 行
                int c = i % col; // 列

                int offsetX = c * cellW;
                int offsetY = r * cellH;

                using (ScratchImage loadedImg = LoadImage(imgs[i]))
                {
                    if (loadedImg == null) continue;

                    ScratchImage currentImg = loadedImg;
                    bool isTemporary = false;

                    try
                    {
                        var meta = currentImg.GetMetadata();

                        // Step A: 如果是压缩格式，调用 currentImg 自己的 Decompress 方法
                        if (texHelper.IsCompressed(meta.Format))
                        {
                            var decompressed = currentImg.Decompress(targetFormat);
                            if (isTemporary) currentImg.Dispose();
                            currentImg = decompressed;
                            isTemporary = true;
                            meta = currentImg.GetMetadata();
                        }

                        // Step B: 格式不一致时转换格式
                        if (meta.Format != targetFormat)
                        {
                            var converted = currentImg.Convert(targetFormat, TEX_FILTER_FLAGS.DEFAULT, 0.5f);
                            if (isTemporary) currentImg.Dispose();
                            currentImg = converted;
                            isTemporary = true;
                            meta = currentImg.GetMetadata();
                        }

                        // Step C: 尺寸不匹配时进行缩放
                        if ((int)meta.Width != cellW || (int)meta.Height != cellH)
                        {
                            var resized = currentImg.Resize(cellW, cellH, TEX_FILTER_FLAGS.DEFAULT);
                            if (isTemporary) currentImg.Dispose();
                            currentImg = resized;
                            isTemporary = true;
                        }

                        // Step D: 按行将像素指针拷贝到大图 offset 位置（高效且无 API 绑定报错）
                        var srcSubImg = currentImg.GetImage(0, 0, 0);

                        unsafe
                        {
                            byte* pSrc = (byte*)srcSubImg.Pixels.ToPointer();
                            byte* pDest = (byte*)destSubImage.Pixels.ToPointer();

                            long srcRowPitch = (long)srcSubImg.RowPitch;
                            long destRowPitch = (long)destSubImage.RowPitch;
                            long copyBytesPerRow = cellW * 4; // R8G8B8A8_UNORM 每像素 4 字节

                            for (int y = 0; y < cellH; y++)
                            {
                                byte* srcRow = pSrc + (y * srcRowPitch);
                                byte* destRow = pDest + ((offsetY + y) * destRowPitch) + (offsetX * 4);

                                Buffer.MemoryCopy(srcRow, destRow, copyBytesPerRow, copyBytesPerRow);
                            }
                        }
                    }
                    finally
                    {
                        // 清理转换/缩放过程中产生的临时内存
                        if (isTemporary)
                        {
                            currentImg.Dispose();
                        }
                    }
                }
            }

            return resultImg;
        }

        /// <summary>
        /// 通用文件加载辅助函数，按后缀自动识别加载方式
        /// </summary>
        private static ScratchImage LoadImage(string path)
        {
            var texHelper = TexHelper.Instance;
            string ext = Path.GetExtension(path).ToLower();

            switch (ext)
            {
                case ".dds":
                    return texHelper.LoadFromDDSFile(path, DDS_FLAGS.NONE);
                case ".tga":
                    return texHelper.LoadFromTGAFile(path);
                case ".hdr":
                    return texHelper.LoadFromHDRFile(path);
                default:
                    // 支持 PNG, JPG, BMP, TIFF, GIF 等常规格式
                    return texHelper.LoadFromWICFile(path, WIC_FLAGS.NONE);
            }
        }

        public DDSBasicInfo ImportDDS(string img_path, string dds_path)
        {
            var texHelper = TexHelper.Instance;

            ScratchImage sourceImage = null;

            try
            {
                string ext = Path.GetExtension(img_path).ToLower();

                if (ext != ".dds") throw new Exception("not dds");

                sourceImage = texHelper.LoadFromDDSFile(img_path, DDS_FLAGS.NONE);

                var meta = sourceImage.GetMetadata();

                Write(sourceImage, dds_path, texHelper.IsCompressed(meta.Format));

                // return (meta.Width, meta.Height, MapDxgiToTextureFormat(meta.Format));

                return new DDSBasicInfo { height = (ushort)meta.Height, width = (ushort)meta.Width, array_size = (ushort)meta.ArraySize, format = MapDxgiToTextureFormat(meta.Format), depth = (ushort)meta.Depth, mip_levels = (ushort)meta.MipLevels };
            }
            finally
            {
                sourceImage?.Dispose();
            }
        }

        static void Write(ScratchImage finalImage, string targetFile, bool isCompressed)
        {
            var finalMeta = finalImage.GetMetadata();

            using FileStream fs = File.Create(targetFile);
            using BinaryWriter bw = new BinaryWriter(fs);

            DDSHeader header;
            header.Width = finalMeta.Width;
            header.Height = finalMeta.Height;
            header.Depth = finalMeta.Depth;
            header.Format = (int)MapDxgiToTextureFormat(finalMeta.Format);
            header.IsCompressed = isCompressed ? 1 : 0;
            header.MipLevels = finalMeta.MipLevels;
            header.ArraySize = finalMeta.ArraySize;

            header.Write(bw);

            for (int m = 0; m < finalMeta.MipLevels; m++)
            {
                var firstImg = finalImage.GetImage(m, 0, 0);

                // 统一计算单 Layer 的大小：SlicePitch * Depth
                long layerDataLength = (long)firstImg.SlicePitch * finalMeta.Depth;

                int mipWidth = Math.Max(1, finalMeta.Width >> m);
                int mipHeight = Math.Max(1, finalMeta.Height >> m);
                int mipDepth = Math.Max(1, finalMeta.Depth >> m);

                DDSMipLayerHeader mh;
                mh.Width = mipWidth;
                mh.Height = mipHeight;
                mh.Depth = mipDepth;
                mh.ArraySize = finalMeta.ArraySize;
                mh.DataLength = layerDataLength;

                mh.Write(bw);
            }

            // 统一的像素数据写入逻辑（支持多 Mip、多 Array、多 Depth）
            unsafe
            {
                for (int m = 0; m < finalMeta.MipLevels; m++)
                    for (int a = 0; a < finalMeta.ArraySize; a++)
                        for (int d = 0; d < finalMeta.Depth; d++)
                        {
                            var img = finalImage.GetImage(m, a, d);
                            var span = new ReadOnlySpan<byte>(img.Pixels.ToPointer(), (int)img.SlicePitch);
                            fs.Write(span);
                        }
            }

            fs.Flush();
        }


        static DXGI_FORMAT StripSrgb(DXGI_FORMAT fmt) => fmt switch
        {
            DXGI_FORMAT.R8G8B8A8_UNORM_SRGB => DXGI_FORMAT.R8G8B8A8_UNORM,
            DXGI_FORMAT.B8G8R8A8_UNORM_SRGB => DXGI_FORMAT.B8G8R8A8_UNORM,
            DXGI_FORMAT.B8G8R8X8_UNORM_SRGB => DXGI_FORMAT.B8G8R8X8_UNORM,
            _ => fmt
        };


        static DDSBasicInfo ConvertToDDS(List<ScratchImage> loadedImages, string targetFile, TextureFormat format, float quality, int min_size, byte type, Vector2? limit_size = null)
        {
            if (loadedImages == null || loadedImages.Count == 0)
            {
                throw new ArgumentException("loadedImages 不能为空");
            }

            var texHelper = TexHelper.Instance;

            ScratchImage baseContainer = null;
            ScratchImage mipImage = null;
            ScratchImage finalImage = null;

            try
            {
                int fileCount = loadedImages.Count;

                // 1. 如果存在 limit_size，则将所有载入的图像 Resize 到指定大小
                if (limit_size.HasValue)
                {
                    int targetWidth = (int)limit_size.Value.X;
                    int targetHeight = (int)limit_size.Value.Y;

                    if (targetWidth <= 0 || targetHeight <= 0)
                    {
                        throw new ArgumentException("limit_size 尺寸必须大于 0");
                    }

                    for (int i = 0; i < fileCount; i++)
                    {
                        if (loadedImages[i] != null)
                        {
                            var meta = loadedImages[i].GetMetadata();
                            // 如果尺寸已经是目标尺寸，则跳过，避免重复处理带来的开销
                            if ((int)meta.Width == targetWidth && (int)meta.Height == targetHeight)
                            {
                                continue;
                            }

                            var oldImg = loadedImages[i];
                            // 使用 LINEAR（双线性过滤）进行缩放，也可以根据需要调整为其他过滤模式（如 TEX_FILTER_FLAGS.BOX 或 DEFAULT）
                            var resizedImg = oldImg.Resize(targetWidth, targetHeight, TEX_FILTER_FLAGS.LINEAR);

                            // 替换引用，并在 finally 中能被安全清理。同时立即手动释放旧图片资源，防止瞬时内存占用过高
                            loadedImages[i] = resizedImg;
                            oldImg.Dispose();
                        }
                    }
                }

                // 此时获取的 baseMeta 已经是缩放后的尺寸
                var baseMeta = loadedImages[0].GetMetadata();

                if (type == 1)
                {
                    if (baseMeta.Width != baseMeta.Height)
                    {
                        throw new Exception("cube map 需要图像的width=height");
                    }

                    // 如果只有 1 个输入且本身不是现成的 Cubemap（例如误传 1 张普通 PNG），直接拦截
                    bool isAlreadyCubemap = (fileCount == 1) && ((baseMeta.MiscFlags & TEX_MISC_FLAG.TEXTURECUBE) != 0);
                    if (!isAlreadyCubemap && fileCount % 6 != 0)
                    {
                        throw new Exception("cube map 需要图像数量为 6 的倍数");
                    }
                }

                // 2. 组织容器数据
                if (fileCount == 1)
                {
                    // 单张 2D 纹理（或已加载的完整 Cubemap DDS），直接将第一张图作为基准容器
                    baseContainer = loadedImages[0];
                    loadedImages[0] = null; // 转移所有权，避免在 finally 中被提前 Dispose
                }
                else
                {
                    // 多张图（Cubemap 或 2DArray）：在初始化阶段就直接决定容器类型
                    if (type == 1)
                    {
                        // 注意：InitializeCube 的第 4 个参数是 cubemap 个数（fileCount / 6），不是面数
                        baseContainer = texHelper.InitializeCube(baseMeta.Format, baseMeta.Width, baseMeta.Height, fileCount / 6, 1, CP_FLAGS.NONE);
                    }
                    else
                    {
                        baseContainer = texHelper.Initialize2D(baseMeta.Format, baseMeta.Width, baseMeta.Height, fileCount, 1, CP_FLAGS.NONE);
                    }

                    unsafe
                    {
                        var baseRawFmt = StripSrgb(baseMeta.Format);

                        for (int i = 0; i < fileCount; i++)
                        {
                            var srcMeta = loadedImages[i].GetMetadata();
                            if (srcMeta.Width != baseMeta.Width || srcMeta.Height != baseMeta.Height)
                            {
                                throw new Exception($"第 {i} 张图像尺寸与第 0 张不一致");
                            }

                            // 仅当剥离 sRGB 后格式依然不同（例如灰度 R8 vs RGBA8、或 BGRA vs RGBA）才做 Convert
                            if (StripSrgb(srcMeta.Format) != baseRawFmt)
                            {
                                var oldImg = loadedImages[i];
                                loadedImages[i] = texHelper.IsCompressed(srcMeta.Format)
                                    ? oldImg.Decompress(baseRawFmt)
                                    : oldImg.Convert(baseRawFmt, TEX_FILTER_FLAGS.DEFAULT, 0.5f);
                                oldImg.Dispose();
                            }

                            var srcImg = loadedImages[i].GetImage(0, 0, 0);
                            var destImg = baseContainer.GetImage(0, i, 0);
                            Buffer.MemoryCopy(srcImg.Pixels.ToPointer(), destImg.Pixels.ToPointer(), (long)destImg.SlicePitch, (long)srcImg.SlicePitch);
                        }
                    }
                }

                // 3. 生成 Mipmaps（统一两者的 Mip 逻辑，并保留 min_size < 0 的跳过机制）
                int mipLevels = 0;
                if (min_size > 0)
                {
                    int maxDim = Math.Max(baseMeta.Width, baseMeta.Height);
                    mipLevels = 1;
                    while (maxDim > min_size) { maxDim >>= 1; mipLevels++; }
                }

                if (min_size < 0 || mipLevels < 2)
                {
                    mipImage = baseContainer;
                    baseContainer = null; // 转移所有权
                }
                else
                {
                    mipImage = baseContainer.GenerateMipMaps(TEX_FILTER_FLAGS.LINEAR, mipLevels);
                }

                // 4. 格式转换与压缩
                DXGI_FORMAT dxgiFormat = MapToDxgiFormat(format);
                bool isCompressed = texHelper.IsCompressed(dxgiFormat);

                if (isCompressed)
                {
                    TEX_COMPRESS_FLAGS compressFlags = TEX_COMPRESS_FLAGS.DEFAULT;

                    if (SharedCom.D11Device2 != nint.Zero && (dxgiFormat == DXGI_FORMAT.BC6H_UF16 || dxgiFormat == DXGI_FORMAT.BC7_UNORM || dxgiFormat == DXGI_FORMAT.BC7_UNORM_SRGB))
                    {
                        finalImage = mipImage.Compress(SharedCom.D11Device2, dxgiFormat, compressFlags, 1.0f);
                    }
                    else
                    {
                        if ((dxgiFormat == DXGI_FORMAT.BC7_UNORM || dxgiFormat == DXGI_FORMAT.BC7_UNORM_SRGB) && quality < 0.5f)
                            compressFlags |= TEX_COMPRESS_FLAGS.BC7_QUICK | TEX_COMPRESS_FLAGS.PARALLEL;

                        finalImage = mipImage.Compress(dxgiFormat, compressFlags, 0.5f);
                    }
                }
                else
                {
                    if (mipImage.GetMetadata().Format != dxgiFormat)
                        finalImage = mipImage.Convert(dxgiFormat, TEX_FILTER_FLAGS.DEFAULT, 0.5f);
                    else
                    {
                        finalImage = mipImage;
                        mipImage = null; // 转移所有权
                    }
                }

                var finalMeta = finalImage.GetMetadata();

                Write(finalImage, targetFile, isCompressed);

                return new DDSBasicInfo
                {
                    height = (ushort)finalMeta.Height,
                    width = (ushort)finalMeta.Width,
                    array_size = (ushort)finalMeta.ArraySize,
                    format = format,
                    depth = (ushort)finalMeta.Depth,
                    mip_levels = (ushort)finalMeta.MipLevels
                };
            }
            finally
            {
                // 6. 安全清理所有临时分配的 ScratchImage 资源
                foreach (var img in loadedImages) img?.Dispose();
                baseContainer?.Dispose();
                mipImage?.Dispose();
                finalImage?.Dispose();
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="sourceFiles"></param>
        /// <param name="targetFile"></param>
        /// <param name="format"></param>
        /// <param name="quality"></param>
        /// <param name="min_size"></param>
        /// <param name="type">0:texture2d 1:cube map 2:texture2d array</param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public DDSBasicInfo ConvertToDDS(string[] sourceFiles, string targetFile, TextureFormat format, float quality, int min_size, byte type, Vector2? limit_size)
        {
            if (sourceFiles == null || sourceFiles.Length == 0)
                throw new ArgumentException("源文件列表不能为空。");

            if (type == 1 && sourceFiles.Length != 6)
                throw new ArgumentException("Cubemap 需要且仅需要 6 张源图片。");

            var texHelper = TexHelper.Instance;

            // 用于管理需要释放的临时图像资源
            List<ScratchImage> loadedImages = new List<ScratchImage>();

            try
            {
                foreach (var path in sourceFiles)
                {
                    loadedImages.Add(LoadImageHelper(texHelper, path));
                }

                return ConvertToDDS(loadedImages, targetFile, format, quality, min_size, type, limit_size);
            }
            finally
            {
                foreach (var img in loadedImages)
                    img?.Dispose();
            }


        }

        /// <summary>
        /// 统一的文件加载辅助函数
        /// </summary>
        static ScratchImage LoadImageHelper(TexHelper texHelper, string path)
        {
            string ext = Path.GetExtension(path).ToLower();
            if (ext == ".tga") return texHelper.LoadFromTGAFile(path);
            if (ext == ".dds") return texHelper.LoadFromDDSFile(path, DDS_FLAGS.NONE);
            return texHelper.LoadFromWICFile(path, WIC_FLAGS.NONE);
        }


    }

}
