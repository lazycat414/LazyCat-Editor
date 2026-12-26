using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Services.Reqs;
using System.Numerics;
using System.Windows.Input;

namespace LazyCat.Editor.ViewModel
{

    internal struct LocalEditState
    {
        public EditorCameraData camera;

        public LCID selected_node;

        public static readonly LocalEditState Default = new LocalEditState
        {
            camera = new EditorCameraData
            {
                LocalEuler = new Vector3(-30, 0, 0),
                LocalPosition = new Vector3(0, 10, 10)
            }
        };
    }


    public partial class SceneViewModel : ViewModelBase
    {

        public LCID SceneID { get; set; }


        internal LocalEditState local_state;


        public static EditorMoveData mouse_data;

        public string Name
        {
            get => AnyChanged ? $"{_Name}*" :_Name;
            set => _Name = value;
        }

        string _Name;

        public bool AnyChanged
        {
            get => _AnyChanged;

            set
            {
                if (_AnyChanged == value) return;

                _AnyChanged = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        bool _AnyChanged;


        public override void OnNeedUpdate()
        {

        }


        public void UVChanged()
        {
            mouse_data.mode = 0;
            UpdateRemote();
        }

        public void Move(Vector3 p,Vector3 d)
        {
            p.X = -p.X;

            var r = CEM.FromEulerDegrees(local_state.camera.LocalEuler);

            var pt = Vector3.Transform(p, r);

            mouse_data.move += pt;
            mouse_data.mode = 0;
            mouse_data.delta = d;

            UpdateRemote();
        }

        public void RotateTo(Vector3 e)
        {
            mouse_data.roat = e;
            mouse_data.mode = 1;

            UpdateRemote();
        }

        public void Rotate(Vector3 e)
        {
            Vector3 rotationAmount = new Vector3(-e.Y, -e.X, 0);

            mouse_data.roat+= rotationAmount;
            mouse_data.mode = 0;

            UpdateRemote();
        }

        internal void Init(LocalEditState data)
        {
            local_state = data;
            mouse_data.move = data.camera.LocalPosition;
            mouse_data.roat = data.camera.LocalEuler;
            mouse_data.mode = 1;
            UpdateRemote();
        }

        internal void UpdateRemote()
        {
            //mouse_data.ctrl_pressed = (Keyboard.Modifiers & ModifierKeys.Control) > 0;
            //mouse_data.shift_pressed = (Keyboard.Modifiers & ModifierKeys.Shift) > 0;
            //mouse_data.alt_pressed = (Keyboard.Modifiers & ModifierKeys.Alt) > 0;

            mouse_data.leftbtn_pressed = Mouse.LeftButton == MouseButtonState.Pressed;
            mouse_data.modifier = (LModifierKeys)Keyboard.Modifiers;


            Socket.Send(new UpdateEditorInfoReq
            {
                scene_id=SceneID,
                mouseData=mouse_data
            });

            mouse_data.move = Vector3.Zero;
            mouse_data.roat = Vector3.Zero;
            mouse_data.delta = Vector3.Zero;
        }
    }
}
