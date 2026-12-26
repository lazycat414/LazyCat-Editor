using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Launcher
{
    public enum LangKey : int
    {
        /// <name>
        /// 查询结果:{0}
        /// </name>
        XmlDoc_SearchResultHeader,
        /// <name>
        /// 类
        /// </name>
        XmlDoc_Class,
        /// <name>
        /// 名称
        /// </name>
        XmlDoc_Name,
        /// <name>
        /// 继承
        /// </name>
        XmlDoc_Inherit,
        /// <name>
        /// 说明
        /// </name>
        XmlDoc_Summary,
        /// <name>
        /// (暂无说明)
        /// </name>
        XmlDoc_NoSummary,
        /// <name>
        /// 备注
        /// </name>
        XmlDoc_Remarks,
        /// <name>
        /// 字段
        /// </name>
        XmlDoc_Field,
        /// <name>
        /// 属性
        /// </name>
        XmlDoc_Property,
        /// <name>
        /// 方法
        /// </name>
        XmlDoc_Method,
        /// <name>
        /// 无
        /// </name>
        XmlDoc_None,
        /// <name>
        /// 构造函数
        /// </name>
        XmlDoc_Constructor,
        /// <name>
        /// 参数
        /// </name>
        XmlDoc_Param,
        /// <name>
        /// 无说明
        /// </name>
        XmlDoc_NoDesc,
        /// <name>
        /// 返回
        /// </name>
        XmlDoc_Returns,
        /// <name>
        /// 重写
        /// </name>
        XmlDoc_Override,
        /// <name>
        /// 基类
        /// </name>
        XmlDoc_BaseClass,
        /// <name>
        /// 新建项目
        /// </name>
        MainWindow_NewProject,
        /// <name>
        /// 游戏引擎 - 项目管理器
        /// </name>
        MainWindow_Title,
        /// <name>
        /// 最近项目
        /// </name>
        MainWindow_RecentProjects,
        /// <name>
        /// 最后修改:
        /// </name>
        MainWindow_LastModified,
        /// <name>
        /// 打开项目
        /// </name>
        MainWindow_OpenProject,
        /// <name>
        /// 找不到编辑器路径: {0}
        /// </name>
        MainWindow_Error_EditorNotFound,
        /// <name>
        /// 编辑器启动超时或崩溃！
        /// </name>
        MainWindow_Error_EditorTimeout,
        /// <name>
        /// 启动过程抛出异常: {0}
        /// </name>
        MainWindow_Error_LaunchException,
        /// <name>
        /// 项目 {0} 已成功创建！
        /// </name>
        MainWindow_Info_ProjectCreated,
        /// <name>
        /// 新建项目
        /// </name>
        NewProjectWindow_Title,
        /// <name>
        /// 项目名称
        /// </name>
        NewProjectWindow_ProjectName,
        /// <name>
        /// 保存位置
        /// </name>
        NewProjectWindow_SaveLocation,
        /// <name>
        /// 浏览...
        /// </name>
        NewProjectWindow_Browse,
        /// <name>
        /// 创建
        /// </name>
        NewProjectWindow_Create,
        /// <name>
        /// 取消
        /// </name>
        NewProjectWindow_Cancel,
        /// <name>
        /// 项目名称长度不能超过 100 个字符。
        /// </name>
        NewProjectWindow_Error_NameTooLong,
        /// <name>
        /// 不能包含文件系统非法字符（如 \ / : * ? " &lt; &gt; |）。
        /// </name>
        NewProjectWindow_Error_InvalidFileNameChars,
        /// <name>
        /// 不能使用 Windows 系统保留名称（{0}）。
        /// </name>
        NewProjectWindow_Error_WindowsReservedName,
        /// <name>
        /// 不能以 '.' 开头或结尾，也不能包含连续的 '..'。
        /// </name>
        NewProjectWindow_Error_InvalidDots,
        /// <name>
        /// "{0}" 不符合 C# 命名规范（只能包含字母、数字、下划线，且不能以数字开头）。
        /// </name>
        NewProjectWindow_Error_InvalidCSharpIdentifier,
        /// <name>
        /// "{0}" 是 C# 保留关键字，不能作为项目或命名空间名称。
        /// </name>
        NewProjectWindow_Error_CSharpKeyword,
        /// <name>
        /// 请填写完整的项目名称和路径。
        /// </name>
        NewProjectWindow_Error_EmptyNameOrPath,
        /// <name>
        /// 项目名称不合法：{0}
        /// </name>
        NewProjectWindow_Error_InvalidProjectName,
        /// <name>
        /// 该目录下已存在同名文件夹。
        /// </name>
        NewProjectWindow_Error_FolderAlreadyExists,
        /// <name>
        /// 创建项目失败: {0}
        /// </name>
        NewProjectWindow_Error_CreateFailed,
        /// <name>
        /// 解压内置插件 RedPanda.zip 失败: {0}
        /// </name>
        NewProjectWindow_Warning_ExtractPluginFailed,
        /// <name>
        /// 确定要从列表中移除项目 \"{0}\" 吗？（不会删除本地文件）
        /// </name>
        MainWindow_Confirm_DeleteProject,
        /// <name>
        /// 确认删除
        /// </name>
        MainWindow_Confirm_Title,
        /// <name>
        /// 删除
        /// </name>
        MainWindow_DeleteProject,
        /// <name>
        /// 添加现有项目
        /// </name>
        MainWindow_AddExistingProject,
        /// <name>
        /// 选择 LazyCat 项目文件
        /// </name>
        MainWindow_AddProjectDialog_Title,
        /// <name>
        /// 所选文件不是有效的 LazyCat 项目：{0}
        /// </name>
        MainWindow_Error_InvalidLazyCatProject,
        /// <name>
        /// 请选择有效的.csproj 文件。
        /// </name>
        MainWindow_Error_NotCsprojFile,
        /// <name>
        /// 项目文件 XML 格式无效。
        /// </name>
        MainWindow_Error_InvalidCsprojXml,
        /// <name>
        /// 未在项目中检测到 LazyCat 引擎引用。
        /// </name>
        MainWindow_Error_MissingLazyCatReference,
        /// <name>
        /// 项目 "{0}" 已在列表中。
        /// </name>
        MainWindow_Info_ProjectAlreadyExists,
        /// <name>
        /// 已添加项目 "{0}"。
        /// </name>
        MainWindow_Info_ProjectAdded,
    }
}
