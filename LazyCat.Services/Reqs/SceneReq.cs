using LazyCat.Core;
using LazyCat.Core.Event;

namespace LazyCat.Services.Reqs
{


    internal class HSceneReq : BaseReqHandler<SceneReq>, IEventHandler<SaveSceneEvent>
    {
        protected override BaseRes OnHandle(SceneReq cmd)
        {
            switch (cmd.mode)
            {
                case 1: // Save Scene
                    if (cmd.save_all)
                    {
                        int count = SceneService.SaveAllScenes();
                        ILogger.GlobalLogger.Info($"SaveAllScenes finished. Total saved: {count}");
                    }
                    else
                    {
                        bool saved = SceneService.SaveScene(cmd.scene_id);

                        if (!saved)
                            ILogger.GlobalLogger.Info($"Scene {cmd.scene_id} was not changed, skipped.");
                    }
                    break;

                case 2: // Close Scene
                    bool closed = SceneService.CloseScene(cmd.scene_id);
                    break;

                case 3: // Active Scene
                    SceneService.ActivateScene(cmd.scene_id);
                    break;

                case 4: // Load Scene (整合原 LoadSceneReq)
                    var loadedScene = SceneService.LoadAndOpenScene(cmd.scene_id, cmd.active);
                    break;

                default:
                    throw new NotSupportedException($"Unsupported SceneCMD mode: {cmd.mode}");
            }

            return Success();
        }

        public void Handle(SaveSceneEvent e)
        {
            bool saved = SceneService.SaveScene(e.scene_id);
            if (!saved)
            {
                ILogger.GlobalLogger.Info($"Scene {e.scene_id} was not changed, skipped.");
            }
        }
    }
}
