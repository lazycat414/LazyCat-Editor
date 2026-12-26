using LazyCat.Core;
using LazyCat.Core.GlobalSystem;
using System;
using System.Collections.Generic;
using System.Text;

namespace LazyCat.Services
{
    internal static class UndoRedoService
    {
        /// <summary>
        /// 触发全局撤销
        /// </summary>
        public static void Undo()
        {
            EngineShared.EventBus.Publish(new UndoEvent());
        }

        /// <summary>
        /// 触发全局重做
        /// </summary>
        public static void Redo()
        {
            EngineShared.EventBus.Publish(new RedoEvent());
        }
    }
}
