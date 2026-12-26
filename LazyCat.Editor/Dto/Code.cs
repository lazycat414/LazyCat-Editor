using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Editor.Controls;
using System.IO;

namespace LazyCat.Editor.Dto
{


    internal struct SelectNodeEvent : IEvent
    {
        public LCID scene_id;

        public LCID node_id;
    }

    internal struct BeforeRunInstance : IEvent
    {

    }


    internal struct NodeSelectedEvent : IEvent
    {
        public LCID scene_id;

        public LCID node_id;
    }

    internal struct BeginALCUnloadEvent : IEvent
    {

    }

    internal struct AfterALCReloadEvent : IEvent
    {

    }


    struct ShowInspectorEvent : IEvent
    {
        public int slot;
    }

    struct TickEvent : IEvent { 

    }

    struct EditorCameraViewEvent : IEvent
    {
        /// <summary>
        ///  1 front 2 left 3 right 4 back 5 top 6 bottom
        /// </summary>
        public int view;
    }

    struct OpenAnimationEditor :IEvent
    {
        public LCID scene_id;

        public LCID node_id;
    }

    struct ResRenamedEvent:IEvent
    {
        public string new_name;
    }

    struct ExpandEvent : IEvent
    {
        public FileHierarchyNode n;
    }

    internal struct OpenAnimationEvent : IEvent
    {
        public RResource res;
    }

    internal struct AllSceneClosed : IEvent
    {

    }

}
