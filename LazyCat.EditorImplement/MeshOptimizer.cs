using System.Runtime.InteropServices;

namespace LazyCat.EditorImplement
{
    internal static unsafe class MeshOptimizer
    {

        private const string DllName = "meshoptimizer";

        /// <summary>
        /// 1. QEM 三角形简化
        /// </summary>
        [DllImport(DllName, EntryPoint = "meshopt_simplify", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern nuint Simplify(
            uint* destination,
            uint* indices,
            nuint indexCount,
            float* vertexPositions,
            nuint vertexCount,
            nuint vertexPositionsStride,
            nuint targetIndexCount,
            float targetError,
            uint options = 0,
            float* outResultError = null
        );


        /// <summary>
        /// 带顶点属性（如颜色 RGB、UV、法线等 6维/多维）的 QEM 三角形简化 API
        /// </summary>
        [DllImport(DllName, EntryPoint = "meshopt_simplifyWithAttributes", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern nuint SimplifyWithAttributes(
            uint* destination,              // 精简后输出索引指针
            uint* indices,                  // 原始索引指针
            nuint indexCount,               // 原始索引数量
            float* vertexPositions,         // 顶点位置 (XYZ 3维)
            nuint vertexCount,              // 顶点总数
            nuint vertexPositionsStride,    // 顶点位置字节跨度 (sizeof(Vector3))
            float* vertexAttributes,        // 【新增】属性数组指针 (如颜色 RGB 或 RGBA)
            nuint vertexAttributesStride,   // 【新增】属性字节跨度 (如 sizeof(Vector3) 或 sizeof(Vector4))
            float* attributeWeights,        // 【新增】各个属性维度的权重指针 (例如 float[3] {1.0f, 1.0f, 1.0f})
            nuint attributeCount,           // 【新增】属性维度数 (RGB 填 3，RGBA 填 4)
            byte* vertexLock,               // 锁定顶点掩码 (不锁定传 null)
            nuint targetIndexCount,         // 目标索引数
            float targetError,              // 最大允许误差
            uint options = 0,               // 选项标志
            float* outResultError = null    // 实际误差输出
        );
    }
}
