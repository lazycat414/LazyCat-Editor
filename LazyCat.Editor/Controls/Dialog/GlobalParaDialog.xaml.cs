using LazyCat.Core;
using LazyCat.Core.Event;
using LazyCat.Editor.ViewModel;
using LazyCat.Graphic;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace LazyCat.Editor.Controls
{
    public struct ShaderParaTypeDto
    {
        public string Name { get; set; }
        public Type type;
        public BufferType Buffer { get; set; }

        public ShaderParaTypeDto(Type type, string name)
        {
            this.type = type;
            Name = name;
        }

        public ShaderParaTypeDto(Type type) : this()
        {
            this.type = type;
            Name = type.Name;
        }
    }

    public partial class GlobalParaDialog : Window, IEventHandler<GetGlobalParasRes>, IAdaptiveControlCompatible
    {
        // 所有支持的 BufferType
        static readonly BufferType[] bufferTypes = [BufferType.SSBO, BufferType.UBO, BufferType.Uniform];

        // 完整类型清单（含纹理）
        static readonly ShaderParaTypeDto[] all_shader_para_types = [
            new ShaderParaTypeDto(typeof(int), "int"),
            new ShaderParaTypeDto(typeof(uint), "uint"),
            new ShaderParaTypeDto(typeof(bool), "bool"),
            new ShaderParaTypeDto(typeof(float), "float"),
            new ShaderParaTypeDto(typeof(vec2)),
            new ShaderParaTypeDto(typeof(vec3)),
            new ShaderParaTypeDto(typeof(vec4)),
            new ShaderParaTypeDto(typeof(mat4)),
            new ShaderParaTypeDto(typeof(sampler2D)),
            new ShaderParaTypeDto(typeof(sampler3D)),
            new ShaderParaTypeDto(typeof(samplerCube)),
            new ShaderParaTypeDto(typeof(sampler2DArray))
        ];

        // 过滤掉所有纹理 sampler 的清单（供 SSBO / UBO 使用）
        static readonly ShaderParaTypeDto[] non_texture_para_types = all_shader_para_types
            .Where(t => !IsTextureType(t.type))
            .ToArray();

        private static bool IsTextureType(Type? type)
        {
            if (type == null) return false;
            return type.Name.StartsWith("sampler", StringComparison.OrdinalIgnoreCase);
        }

        public GlobalParaDialog()
        {
            InitializeComponent();
            DataContext = this;

            // 初始设置：默认 SSBO
            BufferType = BufferType.SSBO;
            // 初始下拉列表根据 SSBO 过滤（不含纹理）
            ShaderParaTypes = non_texture_para_types;
            ShaderParaType = ShaderParaTypes[0];

            Items.CollectionChanged += Items_CollectionChanged;

            EditorShared.EventBus.Reg(this);
            Socket.Send(new GetGlobalParasReq());
        }

        public BufferType[] BufferTypes => bufferTypes;

        public ObservableCollection<EPNP> Items { get; } = new ObservableCollection<EPNP>();

        public Visibility Removeable => Visibility.Collapsed;

        public Visibility Cloneable => Visibility.Collapsed;

        public ICommand RemoveCommand => null;

        public ICommand CopyCommand => null;


        #region Dependency Properties

        // 1. IsArray
        public bool IsArray
        {
            get => (bool)GetValue(IsArrayProperty);
            set => SetValue(IsArrayProperty, value);
        }
        public static readonly DependencyProperty IsArrayProperty =
            DependencyProperty.Register(nameof(IsArray), typeof(bool), typeof(GlobalParaDialog), new PropertyMetadata(false));

        // 2. ParaName
        public string ParaName
        {
            get => (string)GetValue(ParaNameProperty);
            set => SetValue(ParaNameProperty, value);
        }
        public static readonly DependencyProperty ParaNameProperty =
            DependencyProperty.Register(nameof(ParaName), typeof(string), typeof(GlobalParaDialog), new PropertyMetadata(string.Empty));

        // 3. ShowArrayOption
        public Visibility ShowArrayOption
        {
            get => (Visibility)GetValue(ShowArrayOptionProperty);
            set => SetValue(ShowArrayOptionProperty, value);
        }
        public static readonly DependencyProperty ShowArrayOptionProperty =
            DependencyProperty.Register(nameof(ShowArrayOption), typeof(Visibility), typeof(GlobalParaDialog), new PropertyMetadata(Visibility.Visible));

        // 4. 当前 ComboBox 显示的可选类型列表（动态过滤）
        public ShaderParaTypeDto[] ShaderParaTypes
        {
            get => (ShaderParaTypeDto[])GetValue(ShaderParaTypesProperty);
            set => SetValue(ShaderParaTypesProperty, value);
        }
        public static readonly DependencyProperty ShaderParaTypesProperty =
            DependencyProperty.Register(nameof(ShaderParaTypes), typeof(ShaderParaTypeDto[]), typeof(GlobalParaDialog), new PropertyMetadata(non_texture_para_types));

        // 5. 当前选中的类型
        public ShaderParaTypeDto ShaderParaType
        {
            get => (ShaderParaTypeDto)GetValue(ShaderParaTypeProperty);
            set => SetValue(ShaderParaTypeProperty, value);
        }
        public static readonly DependencyProperty ShaderParaTypeProperty =
            DependencyProperty.Register(nameof(ShaderParaType), typeof(ShaderParaTypeDto), typeof(GlobalParaDialog), new PropertyMetadata(default(ShaderParaTypeDto)));

        // 6. 选中的 BufferType（切换时联动过滤类型）
        public BufferType BufferType
        {
            get => (BufferType)GetValue(BufferTypeProperty);
            set => SetValue(BufferTypeProperty, value);
        }
        public static readonly DependencyProperty BufferTypeProperty =
            DependencyProperty.Register(
                nameof(BufferType),
                typeof(BufferType),
                typeof(GlobalParaDialog),
                new FrameworkPropertyMetadata(BufferType.SSBO, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBufferTypeChanged));

        // 核心联动：改变容器类型时过滤 ParaType
        private static void OnBufferTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is GlobalParaDialog dialog && e.NewValue is BufferType newBufferType)
            {
                // 控制 IsArray 选项（仅 SSBO 可见）
                dialog.ShowArrayOption = newBufferType == BufferType.SSBO ? Visibility.Visible : Visibility.Collapsed;
                if (newBufferType != BufferType.SSBO)
                {
                    dialog.IsArray = false;
                }

                // 核心：如果是 Uniform，才显示纹理；否则只显示非纹理类型
                if (newBufferType == BufferType.Uniform)
                {
                    dialog.ShaderParaTypes = all_shader_para_types;
                }
                else
                {
                    dialog.ShaderParaTypes = non_texture_para_types;

                    // 如果之前选的是纹理，切到 SSBO/UBO 后必须重置回非纹理
                    if (IsTextureType(dialog.ShaderParaType.type))
                    {
                        dialog.ShaderParaType = non_texture_para_types[0];
                    }
                }
            }
        }

        #endregion

        private void Items_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (EPNP item in e.NewItems)
                    item.UpdateRemote.Content = Item_PropertyChanged;
            }

            if (e.OldItems != null)
            {
                foreach (EPNP item in e.OldItems)
                    item.Dispose();
            }
        }

        private void Item_PropertyChanged(EPNP kvnp)
        {
            Socket.Send(new UpdateGlobalParaReq
            {
                para = kvnp.data
            });

            Socket.Send(new GetGlobalParasReq());
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            EditorShared.EventBus.UnReg(this);

            base.OnClosing(e);

            Socket.Send(new UpdateGlobalParaReq
            {
                 mode=3
            });
        }

        private void RemovePara(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is EPNP kvnp)
            {
                Socket.Send(new UpdateGlobalParaReq { mode = 2, para = kvnp.data });
                Socket.Send(new GetGlobalParasReq());
            }
        }

        private void NewPara(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(ParaName)) return;

            Type final_type = ShaderParaType.type;

            if (IsArray)
            {
                final_type = final_type.MakeArrayType();
            }

            Socket.Send(new UpdateGlobalParaReq
            {
                mode = 1,
                bufferType = BufferType,
                para = new EPData
                {
                    name = ParaName,
                    type = TypeMapper.Map(final_type)
                }
            });

            Socket.Send(new GetGlobalParasReq());
        }

        void IEventHandler<GetGlobalParasRes>.Handle(GetGlobalParasRes e)
        {
          
            if (e.paras != null)
            {
                EEM.SyncEPS(Items, e.paras.OrderBy(t => t.name).ToArray());

                foreach(var item in Items)
                {
                    item.UpdateRemote.Content = Item_PropertyChanged;
                }
            }
        }

        

    }
}