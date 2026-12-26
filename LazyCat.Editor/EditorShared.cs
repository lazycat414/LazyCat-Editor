using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls;
using LazyCat.Graphic;
using LazyCat.Interop;
using System.Windows.Interop;

namespace LazyCat.Editor
{
    internal static class EditorShared
    {
        public readonly static EventBus EventBus = new EventBus();

        public static LCID SelectNode => MainWindow.Instance.HierarchyTree.SelectNode;

        public static LCID SceneID => MainWindow.Instance.HierarchyTree.SceneID;

        public static D3DImage editor_main_d3dimage;

        public static D3DImage res_preview_d3dimage;

        public static LoopHandler loopHandler;

        public static FileTreeControl file_tree;

        public static nint WindowInteropHelperHandle;

        public static DX11Context dc2;

        public static SharedView editor_main_view;

        public static SharedView res_preview_view;

        public static SharedView remote_editor_main_view;

        public static readonly string[] RES_EXTS = [".res", ".cs"];

        public static readonly string[] MESH_EXTS = [".obj", ".fbx", ".glb"];

        public static readonly string[] AUDIO_EXTS =  [".mp3", ".wav"];

        public static readonly string[] IMAGE_EXTS = [".jpg", ".png", ".bmp"];

        public static string last_new_res_name;

        public static object[] CopySource;

        public static byte Mode => SocketManager.Instance.Mode;

        public static bool building;
    }

    


}
