using AvalonDock.Layout.Serialization;
using LazyCat.Core;
using LazyCat.Editor.ViewModel;
using LazyCat.Shared;
using System.IO;

namespace LazyCat.Editor
{

    abstract internal class EditorStateHandler
    {
        public static EditorStateHandler Instance
        {
            get
            {
                return EditorShared.Mode == 0 ? local : remote;
            }
        }

        static readonly RemoteEditorStateHandler remote = new();

        static readonly LocalEditorStateHandler local = new();


        abstract public LCID ActiveScene { get; set; }

        abstract public IReadOnlyList<LCID> OpenedScenes { get; }

        abstract public void Load();

        abstract public void Save();

        abstract public bool OnSceneOpened(LCID sceneId, out LocalEditState savedCameraData);

        abstract public void OnSceneClosed(LCID sceneId, LocalEditState currentCameraData);

        abstract public void UpdateLocalState(LCID sceneId, LocalEditState cameraData);

    }


    internal class RemoteEditorStateHandler : LocalEditorStateHandler
    {
        public override LCID ActiveScene { get; set; }

        public override IReadOnlyList<LCID> OpenedScenes => [];


        public override void OnSceneClosed(LCID sceneId, LocalEditState currentCameraData)
        {

        }

        public override bool OnSceneOpened(LCID sceneId, out LocalEditState savedCameraData)
        {
            if (_data.local_state.TryGetValue(sceneId, out var _s))
            {
                savedCameraData = _s;
            }
            else
            {
                savedCameraData = LocalEditState.Default;
            }

            return true;

        }

        public override void Save()
        {

        }

        public override void UpdateLocalState(LCID sceneId, LocalEditState cameraData)
        {

        }
    }


    internal class LocalEditorStateHandler: EditorStateHandler
    {
        public class StateData
        {
            public List<LCID> opened_scene = new();
            public Dictionary<LCID, LocalEditState> local_state = new();
            public LCID active_scene;

            public string editor_layout;
        }

        protected StateData _data = new();

        // 暴露只读属性给外部使用，保证数据安全性
        public override IReadOnlyList<LCID> OpenedScenes => _data.opened_scene;

        public override LCID ActiveScene
        {
            get => _data.active_scene;
            set => _data.active_scene = value;
        }

        private const string FN = "local_editor_state";
        private string FilePath => Path.Combine(SharedCom.Project.work_dir, FN);

        /// <summary>
        /// 初始化或加载本地数据
        /// </summary>
        public override void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    var loadedData = CEM.DeSerialize<StateData>(json);
                    if (loadedData != null)
                    {
                        _data = loadedData;
                        LoadLayout(_data.editor_layout);
                    }
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 54476);
            }
        }

        static void LoadLayout(string editor_layout)
        {

            try
            {
                if (!string.IsNullOrEmpty(editor_layout))
                {
                    var s = new XmlLayoutSerializer(MainWindow.Instance.dockingManager);

                    using StringReader sr = new(editor_layout);

                    s.Deserialize(sr);
                }
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 54477);
            }
        }

        static string GetLayout()
        {
            using StringWriter sw = new();

            var s = new XmlLayoutSerializer(MainWindow.Instance.dockingManager);

            s.Serialize(sw);

            return sw.ToString();
        }

        /// <summary>
        /// 保存当前状态到本地
        /// </summary>
        public override void Save()
        {
            try
            {
                _data.editor_layout = GetLayout();

                // 确保目录存在
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = CEM.Serialize(_data);
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                GlobalLogger.Error(ex, 54477);
            }
        }

        /// <summary>
        /// 打开场景时的处理：记录并尝试获取该场景的历史相机数据
        /// </summary>
        public override bool OnSceneOpened(LCID sceneId, out LocalEditState savedCameraData)
        {
            if (!_data.opened_scene.Contains(sceneId))
            {
                _data.opened_scene.Add(sceneId);
            }

            if(_data.local_state.TryGetValue(sceneId, out var _s))
            {
                savedCameraData = _s;
            }
            else
            {
                savedCameraData = LocalEditState.Default;
            }

            return true;
        }

        /// <summary>
        /// 关闭场景时的处理：更新编辑器相机状态，并移出已打开列表
        /// </summary>
        public override void OnSceneClosed(LCID sceneId, LocalEditState currentCameraData)
        {
            // 1. 记录/更新当前相机的最新状态
            UpdateLocalState(sceneId, currentCameraData);

            // 2. 从已打开列表中移除
            _data.opened_scene.Remove(sceneId);
        }

        /// <summary>
        /// 主动更新特定场景的相机状态
        /// </summary>
        public override void UpdateLocalState(LCID sceneId, LocalEditState cameraData)
        {
            _data.local_state[sceneId] = cameraData;
        }

   
    }
}
