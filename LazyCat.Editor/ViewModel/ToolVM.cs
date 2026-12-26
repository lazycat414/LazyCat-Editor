using LazyCat.Core.Tool;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;

namespace LazyCat.Editor.ViewModel
{


    public class ToolVM : ViewModelBase, IDisposable
    {

        public Guid ToolID => note.tool_id;

        public ToolVM(OpenToolNote note)
        {
            this.note = note;

            foreach (var ep in note.Properties)
            {
                var epnp = new EPNP(ep);

                epnp.UpdateRemote.Content = Update;

                _Items.Add(epnp);
            }
        }

        readonly OpenToolNote note;

        public ObservableCollection<EPNP> Items
        {
            get => _Items;
        }

        readonly ObservableCollection<EPNP> _Items = [];

        void Update(EPNP epnp)
        {
            Socket.Send(new ToolReq
            {
                note = note,
                changed_item = epnp.data,
                tool_id= ToolID
            });
        }

        public void OnClose()
        {
            Socket.Send(new ToolReq
            {
                note = note,
                mode = 1,
                tool_id = ToolID
            });
        }

        public void Dispose()
        {
            foreach (var p in Items)
            {
                p?.Dispose();
            }

            Items.Clear();
        }
    }
}
