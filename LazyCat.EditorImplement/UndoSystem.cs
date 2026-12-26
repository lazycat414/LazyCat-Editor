using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using System.Collections.Concurrent;
using System.Runtime.Loader;

namespace LazyCat.EditorImplement
{

    [ManagedSystem(work = RunningMode.DevPlay | RunningMode.Editor)]
    internal class UndoSystem : BasicSystem
        , IEventHandler<UndoEvent>
        , IEventHandler<RedoEvent>
        , IEventHandler<NewUndoTypeActionEvent>
        , IEventHandler<ALCUnloadEvent>
    {

        public UndoSystem()
        {
            RegeistHandler();
        }

        bool need_note;

        public override void Update()
        {
            NotifyHistoryChanged();
        }

        private void RegeistHandler()
        {

            var hs = CEM.GetAllTypeBaseOn<IUndoHandler>(AssemblyLoadContext.Default.Assemblies.Where(t => t.ContainLazyCatElements()), false, false);

            foreach (var t in hs)
            {
                if (t.IsInterface) continue;

                var inst = Activator.CreateInstance(t) as IUndoHandler;

                try
                {
                    handlers.Add(inst.HandleType, inst);
                }
                catch (Exception ex)
                {
                    GlobalLogger.Error(ex, 88745);
                }
            }
        }

        readonly Dictionary<Type, IUndoHandler> handlers = new();

        readonly ConcurrentStack<IUndoType> undoRecords = new();
        readonly ConcurrentStack<IUndoType> redoRecords = new();

        static ILogger GlobalLogger => ILogger.GlobalLogger;

        void Add(IUndoType record)
        {
            undoRecords.Push(record);

            if (LOG)
            {
                GlobalLogger.Info($"Add {undoRecords.Count}");
                GlobalLogger.Info(CEM.SerializeObj(record));
            }

            // 产生新操作时，必须清空 Redo 历史
            redoRecords.Clear();

            need_note = true;
        }

        const bool LOG = false;

        void Undo()
        {
            if (LOG)
            {
                GlobalLogger.Info($"Undo {undoRecords.Count}");
            }

            if (undoRecords.IsEmpty) return;

            // 1. 弹出最近的操作
            if (undoRecords.TryPop(out var record))
            {
                if (handlers.TryGetValue(record.GetType(), out var h))
                {
                    h.ExecuteUndo(record);
                    // 2. 撤销成功后，将记录转移至 Redo 栈
                    redoRecords.Push(record);
                }
                else
                {
                    GlobalLogger.Warning($"no undo handler for {record.GetType()}");
                }
            }

            need_note = true;
        }

        void Redo()
        {
            if (LOG)
            {
                GlobalLogger.Info($"Redo {redoRecords.Count}");
            }

            if (redoRecords.IsEmpty) return;

            // 1. 弹出最近被撤销的操作
            if (redoRecords.TryPop(out var record))
            {
                if (handlers.TryGetValue(record.GetType(), out var h))
                {
                    h.ExecuteRedo(record);
                    // 2. 重做成功后，将记录压回 Undo 栈
                    undoRecords.Push(record);
                }
                else
                {
                    GlobalLogger.Warning($"no redo handler for {record.GetType()}");
                }
            }

            need_note = true;
        }

        void IEventHandler<UndoEvent>.Handle(UndoEvent e)
        {
            _isProcessing = true;
            try
            {
                Undo();
            }
            finally
            {
                _isProcessing = false;
            }
        }

        void IEventHandler<RedoEvent>.Handle(RedoEvent e)
        {
            _isProcessing = true;
            try
            {
                Redo();
            }
            finally
            {
                _isProcessing = false;
            }
        }

        private bool _isProcessing = false;

        void IEventHandler<NewUndoTypeActionEvent>.Handle(NewUndoTypeActionEvent e)
        {
            if (_isProcessing) return;

            Add(e.t);
        }

        public void Handle(ALCUnloadEvent e)
        {
            undoRecords.Clear();
            redoRecords.Clear();

            need_note = true;
        }

        void NotifyHistoryChanged()
        {
            if (!need_note) return;

            using var tl = CEM.TempList<UserOperHisItem>();

            // 1. 添加所有已生效的历史操作（从最早发生到最近发生）
            // ConcurrentStack.Reverse() 会从栈底遍历到栈顶（正序时间线）
            foreach (var record in undoRecords.Reverse())
            {
                tl.Add(new UserOperHisItem
                {
                    Info = record.Info,
                    Type = 0 // 0: undo (有效操作)
                });
            }

            // 2. 添加所有被撤销的操作（从最近被撤销的到最远被撤销的）
            // ConcurrentStack 默认遍历从栈顶到栈底，刚好接在有效操作之后
            foreach (var record in redoRecords)
            {
                tl.Add(new UserOperHisItem
                {
                    Info = record.Info,
                    Type = 1 // 1: redo (已撤销操作)
                });
            }

            CmdCenter.Instance.Add(new UndoHistoryChangedNote { items = tl.ToArray() });

            need_note = false;
        }

    }
}
