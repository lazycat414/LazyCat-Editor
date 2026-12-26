using LazyCat.Core;
using LazyCat.Graphic;
using System.Numerics;

namespace LazyCat.EditorImplement
{
    internal interface IAudioImporter
    {
        void Import(string source, string save_path, AudioType t);

        public static readonly IAudioImporter Instance = DI.Resolve<IAudioImporter>();
    }


    internal interface IMeshImporter
    {
        public static readonly IMeshImporter Instance = DI.Resolve<IMeshImporter>();

        void Import(string source_path, string save_path);

        void ImportScene(string source_path, string save_floder, string name, float mesh_optimize_target_error = -1);

        IMeshData Simplify(IMeshData input, float mesh_optimize_target_error, bool color_refer = false);

        void Write(string save_path, IMeshData md);
    }

    public interface IImageImporter
    {
        public static readonly IImageImporter Instance = DI.Resolve<IImageImporter>();

        DDSBasicInfo ConvertToDDS(ReadOnlySpan<byte> bytes, int width, int height, string dds_path, TextureFormat format, float qu, int min_size);

        DDSBasicInfo ImportDDS(string img_path, string dds_path);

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
        DDSBasicInfo ConvertToDDS(string[] sourceFiles, string targetFile, TextureFormat format, float quality, int min_size, byte type, Vector2? limit_size = null);

        void GenThumbnail(string sourceFile, string targetFile, int size);

        void GenThumbnail(ReadOnlySpan<byte> bytes, int width, int height, TextureFormat foramt, string targetFile, int size);

        DDSBasicInfo ImageGrid(string[] input_imgs, string save_path, int row, int col, Vector2 grid_size, TextureFormat format, float qu, int min_size);


        void SaveToBC6H(TextureCubeMap ibl_pfem, string save_path);

        RArray<byte> ReadAsPng(string path);

      
    }
}
