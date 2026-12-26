using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.Net;
using LazyCat.Core.Tool;
using LazyCat.Editor.Controls;
using LazyCat.Editor.ViewModel;
using LazyCat.EditorImplement;
using LazyCat.Net;
using LazyCat.Reqs;
using LazyCat.Services;
using LazyCat.Services.Reqs;
using System.Windows;

namespace LazyCat.Editor.CmdHandle
{

    sealed class BaseResHandler : BaseCmdHandler<BaseRes>
    {
        protected override void OnHandle(BaseRes ev)
        {
          
        }
    }

    //sealed class LoadPrefab2SecneResHandler : BaseCmdHandler<LoadRes2SecneRes>
    //{
    //    protected override void OnHandle(LoadRes2SecneRes ev)
    //    {
    //        EditorShared.EventBus.Publish(new SelecteNodeEvent
    //        {
    //            scene_id = ev.scene_id,
    //            node_id = ev.new_res_node_id
    //        });
    //    }
    //}

    sealed class OpenToolNoteHandler : BaseCmdHandler<OpenToolNote>
    {
        protected override void OnHandle(OpenToolNote ev)
        {
            var dia = new ToolDialog();

            dia.Owner = MainWindow.Instance;
            dia.Width = ev.win_size.X;
            dia.MaxHeight = ev.win_size.Y;
            dia.Show();
            dia.Focus();
            ToolVM vm = new ToolVM(ev);
            dia.DataContext = vm;
        }
    }

    sealed class GetSubTreeResHandler : BaseCmdHandler<GetSubTreeRes>
    {
        protected override void OnHandle(GetSubTreeRes ev)
        {
            if(ev.success)
            {
                Clipboard.SetText(CEM.Serialize(ev.node));
                GlobalLogger.Info("Set tree hierarchy to clipboard success");
            }
        }
    }

    sealed class LogNoteHandler : BaseCmdHandler<LogNote>
    {
        protected override void OnHandle(LogNote ev)
        {
            ILogger.GlobalLogger.PushLog(ev.LogEntry);
        }
    }

   
    sealed class DisConnectNoteHandler : BaseCmdHandler<DisConnectNote>
    {
        protected override void OnHandle(DisConnectNote ev)
        {
            SocketManager.Instance.ChangeMode(0);
        }
    }

    abstract class ForwardMessageHandler<T> : BaseCmdHandler<T> where T : BaseCmd, IEvent
    {
        protected override void OnHandle(T ev)
        {
            EditorShared.EventBus.Publish(ev);
        }
    }

    //  class GetTransformResHandler : ForwardMessageHandler<GetTransformRes> { }

    sealed class LoadRes2SecneResHandler : BaseCmdHandler<SpawnAssetRes>
    {
        protected override void OnHandle(SpawnAssetRes cmd)
        {
            if (cmd.success)
            {
                EditorShared.EventBus.Publish(new SelectNodeEvent
                {
                    scene_id = cmd.scene_id,
                    node_id = cmd.new_res_node_id
                });
            }
        }
    }

    sealed class BuildProjectNoteHandler : BaseCmdHandler<BuildProjectNote>
    {
        protected override void OnHandle(BuildProjectNote cmd)
        {
            EEM.BuildProject();
        }
    }

    sealed class PackageGameNoteHandler : BaseCmdHandler<PackageGameNote>
    {
        protected override void OnHandle(PackageGameNote cmd)
        {
            Task.Run(() =>
            {
                ExportHanlder.Instance.Export(cmd.folder);
            });
        }
    }

    sealed class RunGameInstanceNoteHandler : BaseCmdHandler<RunGameInstanceNote>
    {
        protected override void OnHandle(RunGameInstanceNote cmd)
        {
            EEM.RunInstance();
        }
    }

    //sealed class GetShaderTypesResHandler : BaseCmdHandler<GetNodeDetailRes>
    //{
    //    protected override void OnHandle(GetNodeDetailRes cmd)
    //    {
    //        ILogger.GlobalLogger.Info(CEM.Serialize(cmd));
    //    }
    //}


    sealed class ShareViewResHandler : ForwardMessageHandler<ShareViewRes> { }
    sealed class GetNodeResHandler : ForwardMessageHandler<GetNodeRes> { }

    sealed class GetComponentDataResHandler : ForwardMessageHandler<GetComponentDataRes> { }

    sealed class NewNodeNoteHandler : ForwardMessageHandler<NewNodeNote> { }

    sealed class NodeUpdatedNoteHandler : ForwardMessageHandler<NodeUpdatedNote> { }

    sealed class TagUpdatedNoteHandler : ForwardMessageHandler<TagUpdatedNote> { }

    sealed class CloseToolNoteHandler : ForwardMessageHandler<CloseToolNote> { }

    sealed class EngineInitedHandler : ForwardMessageHandler<EngineInited> { }

    sealed class GetResourceDataResHandler : ForwardMessageHandler<GetResDataRes> { }

    sealed class GetGlobalParasResHandler : ForwardMessageHandler<GetGlobalParasRes> { }

    sealed class NodeRemovedNoteHandler : ForwardMessageHandler<NodeRemovedNote> { }


    sealed class NodeActiveChangedNoteHandler : ForwardMessageHandler<NodeActiveChangedNote> { }

    sealed class SceneActivedNoteHandler : ForwardMessageHandler<SceneActivedNote> { }

    sealed class GetComponentIDSResHandler : ForwardMessageHandler<GetComponentIDSRes> { }

    sealed class NodeMovedNoteHandler : ForwardMessageHandler<NodeMovedNote> { }

    sealed class UndoHistoryChangedNoteHandler : ForwardMessageHandler<UndoHistoryChangedNote> { }

    //sealed class AnimaRecordResHandler : ForwardMessageHandler<AnimaRecordRes> { }

    sealed class RecomNodeNoteHandler : ForwardMessageHandler<RecomNodeNote> { }

    sealed class PlayeAnimationFrameResHandler : ForwardMessageHandler<PlayAnimationFrameRes> { }

    sealed class SceneResHandler : ForwardMessageHandler<GetOpenedSceneRes> { }

    sealed class RaycastResHandler : ForwardMessageHandler<RaycastRes> { }

    sealed class LookAtResHandler : ForwardMessageHandler<LookAtRes> { }

    sealed class GetHierarchyTreeResHandler : ForwardMessageHandler<GetHierarchyTreeFlatRes> { }

    //sealed class LoadSceneResHandler : ForwardMessageHandler<LoadSceneRes> { }

    sealed class NewResNoteHandler : ForwardMessageHandler<NewResNote> { }

    sealed class EditorCameraNoteHandler : ForwardMessageHandler<EditorCameraNote> { }
}
