using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;

namespace LazyCat.Services
{
    /// <summary>
    /// 场景核心业务服务层
    /// 统一管理场景的查找、加载、激活、关闭、保存及缩略图生成
    /// 供 Req 与 ConsoleCMD 共同复用
    /// </summary>
    internal static class SceneService
    {
        #region 1. 查找与获取

        /// <summary>
        /// 获取场景对象
        /// </summary>
        /// <param name="sceneId">场景 ID，为 0 时返回当前激活场景</param>
        /// <param name="fallbackToActive">若指定 ID 未找到，是否回退为当前激活场景</param>
        public static SceneBase GetScene(LCID sceneId, bool fallbackToActive = true)
        {
            if (sceneId.IsZero)
            {
                return SceneManager.Instance.ActiveScene;
            }

            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == sceneId);

            if (scene == null && fallbackToActive)
            {
                scene = SceneManager.Instance.ActiveScene;
            }

            return scene;
        }

        /// <summary>
        /// 获取当前激活场景
        /// </summary>
        public static SceneBase GetActiveScene()
        {
            return SceneManager.Instance.ActiveScene;
        }

        #endregion

        #region 2. 生命周期管理 (Load / Activate / Close)

        /// <summary>
        /// 根据资源 RID 加载场景，可选自动激活
        /// </summary>
        public static SceneBase LoadAndOpenScene(LCID resId, bool active = false)
        {
            var scene = ResourceManager.Instance.Load(resId) as SceneBase;
            if (scene == null)
            {
                throw new InvalidOperationException($"Failed to load scene with res_id: {resId}");
            }

            if (active)
            {
                scene.Active();
            }

            return scene;
        }

        /// <summary>
        /// 激活指定场景
        /// </summary>
        public static void ActivateScene(LCID sceneId)
        {
            var scene = SceneManager.Instance.Opened.FirstOrDefault(t => t.SceneID == sceneId);
            if (scene == null)
            {
                throw new InvalidOperationException($"Cannot activate scene. Scene not found: {sceneId}");
            }

            scene.Active();
        }

        /// <summary>
        /// 关闭指定场景并广播事件
        /// </summary>
        public static bool CloseScene(LCID sceneId)
        {
            if (SceneManager.Instance.CloseScene(sceneId))
            {
                EngineShared.EventBus.Publish(new SceneClosedNote { scene_id = sceneId });
                return true;
            }

            return false;
        }

        #endregion

        #region 3. 场景保存与缩略图截取 (Save & Thumbnail)

        /// <summary>
        /// 保存指定场景
        /// </summary>
        /// <param name="sceneId">场景 ID，传 0 默认保存当前激活场景</param>
        /// <param name="force">是否强制保存（无视 AnyChaned 脏标记）</param>
        /// <param name="generateThumbnail">是否同步截取并更新资源缩略图</param>
        /// <returns>是否实际执行了保存</returns>
        public static bool SaveScene(LCID sceneId, bool force = false, bool generateThumbnail = true)
        {
            var scene = GetScene(sceneId, fallbackToActive: false);

            if (scene == null)
            {
                throw new InvalidOperationException($"Scene not found to save. scene_id: {sceneId}");
            }

            return SaveScene(scene, force, generateThumbnail);
        }

        /// <summary>
        /// 保存指定场景实例
        /// </summary>
        public static bool SaveScene(SceneBase scene, bool force = false, bool generateThumbnail = true)
        {
            if (EngineShared.RunningMode != RunningMode.Editor)
            {
                ILogger.GlobalLogger.Warning("Scene save only works in RunningMode.Edit");
                return false;
            }

            if (!scene.AnyChanged && !force)
            {
                return false; // 场景没有修改且未强制保存，跳过
            }

            // 1. 广播保存前全局事件（让各子系统刷盘/脱离暂态）
            EngineShared.EventBus.Publish(new SaveEvent());

            // 2. 持久化场景资源并清除脏标记
            scene.Version++;
            IAssetManager.Instance.UpdateRes(scene);
            scene.AnyChanged = false;
 
            ILogger.GlobalLogger.Info($"Scene '{scene.Name}' saved successfully.");

            // 3. 生成视口缩略图
            if (generateThumbnail)
            {
                GenerateAndSaveThumbnail(scene);
            }

            return true;
        }

        /// <summary>
        /// 保存所有已加载且发生变更的场景
        /// </summary>
        /// <returns>实际保存的场景数量</returns>
        public static int SaveAllScenes(bool force = false, bool generateThumbnail = true)
        {
            if (EngineShared.RunningMode != RunningMode.Editor)
            {
                ILogger.GlobalLogger.Warning("Scene save only works in RunningMode.Edit");
                return 0;
            }

            // 广播一次全局保存事件
            EngineShared.EventBus.Publish(new SaveEvent());

            int savedCount = 0;
            foreach (var scene in SceneManager.Instance.Opened)
            {
                if (scene.AnyChanged || force)
                {
                    scene.Version++;
                    IAssetManager.Instance.UpdateRes(scene);
                    scene.AnyChanged = false;
                    ILogger.GlobalLogger.Info($"Scene '{scene.Name}' saved successfully.");

                    if (generateThumbnail)
                    {
                        GenerateAndSaveThumbnail(scene);
                    }

                    savedCount++;
                }
            }

            return savedCount;
        }

        /// <summary>
        /// 截取视口中心正方形图像，下采样为 64x64 BMP 作为场景资源缩略图
        /// </summary>
        private static void GenerateAndSaveThumbnail(SceneBase scene)
        {
            if (!MDB.Instance.Resource.Query(scene.ResID, out var r))
            {
                return;
            }

            try
            {
                var size = CEM.GetWindowsSize();
                var min = (int)Math.Min(size.X, size.Y);
                if (min <= 0) return;

                int x = (int)((size.X - min) / 2);
                int y = (int)((size.Y - min) / 2);

                var re = EngineShared.Engine.ScreenShoot(x, y, min, min);
                if (re.ba == null || re.ba.Length == 0) return;

                var resize = CEM.ResizeBilinearRgba(re.ba, re.w, re.h, 64, 64);

                var rd = new ResDto(r);
                if (rd.thum.rp == null)
                {
                    rd.NewThum();
                    r.thum = rd.thum.rp;
                    MDB.Instance.Resource.Update(r);
                }

                CEM.SaveRgbaToBmp(resize, 64, 64, CEM.ToFilePath(rd.thum.fp));
            }
            catch (Exception ex)
            {
                ILogger.GlobalLogger.Warning($"Failed to generate thumbnail for scene {scene.Name}: {ex.Message}");
            }
        }

        #endregion
    }
}
