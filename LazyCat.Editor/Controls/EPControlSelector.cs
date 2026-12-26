using LazyCat.Core;
using LazyCat.Core.UI;
using LazyCat.Editor.ViewModel;
using System.Collections.Frozen;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace LazyCat.Editor.Controls
{
    public class EPControlSelector : DataTemplateSelector
    {
        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is not EPNP kvnp) return null;

            if (kvnp.EPType != EPType.None)
            {
                if (dict2.TryGetValue(kvnp.EPType, out var t))
                {
                    return t;
                }
            }
            else
            {
                if (typeof(Enum).IsAssignableFrom(TypeMapper.Map(kvnp.Type)))
                {
                    return EnumControl(kvnp);
                }
                else if (typeof(Resource).IsAssignableFrom(TypeMapper.Map(kvnp.Type)))
                {
                    return ResourceControl(kvnp);
                }

                if (dict.TryGetValue(kvnp.Type, out var t))
                {
                    return t;
                }
            }

            return yaml;
            // return JsonControl(kvnp);
        }



        public EPControlSelector()
        {
            var dict = new Dictionary<string, DataTemplate>();

            dict.Add(TypeMapper.Map<string>(), StringControl(null));
            dict.Add(TypeMapper.Map<bool>(), boolControl(null));
            dict.Add(TypeMapper.Map<float>(), floatControl(null));
            dict.Add(TypeMapper.Map<int>(), intControl(null));
            dict.Add(TypeMapper.Map<byte>(), byteControl(null));
            dict.Add(TypeMapper.Map<uint>(), uintControl(null));
            dict.Add(TypeMapper.Map<ulong>(), ulongControl(null));
            dict.Add(TypeMapper.Map<vec2>(), vec2Control(null));
            dict.Add(TypeMapper.Map<vec3>(), vec3Control(null));
            dict.Add(TypeMapper.Map<vec4>(), vec4Control(null));
            dict.Add(TypeMapper.Map<Vector2>(), Vector2Control(null));
            dict.Add(TypeMapper.Map<Vector3>(), Vector3Control(null));
            dict.Add(TypeMapper.Map<Vector4>(), Vector4Control(null));
            dict.Add(TypeMapper.Map<LVector2>(), LVector2Control(null));
            dict.Add(TypeMapper.Map<LVector3>(), LVector3Control(null));
            dict.Add(TypeMapper.Map<LVector4>(), LVector4Control(null));
            dict.Add(TypeMapper.Map<mat4>(), mat4Control(null));
            dict.Add(TypeMapper.Map<sampler2D>(), ResourceControl(null));
            dict.Add(TypeMapper.Map<sampler3D>(), ResourceControl(null));
            dict.Add(TypeMapper.Map<samplerCube>(), ResourceControl(null));
            dict.Add(TypeMapper.Map<sampler2DArray>(), ResourceControl(null));
            dict.Add(TypeMapper.Map<ObjectRef>(), ObjectRefControl(null));
            dict.Add(TypeMapper.Map<LCID>(), LCIDControl(null));


            var dict2 = new Dictionary<EPType, DataTemplate>();

            dict2.Add(EPType.Enum, EnumControl2(null));
            dict2.Add(EPType.Lines, TextAreaControl(null));
            dict2.Add(EPType.Btn, BtnControl(null));
            dict2.Add(EPType.Group, GroupControl(null));
            dict2.Add(EPType.Range, RangeControl(null));
            dict2.Add(EPType.Dict, DictControl(null));
            dict2.Add(EPType.BitMask, BitMaskControl(null));
            dict2.Add(EPType.Color, ColorControl(null));
            dict2.Add(EPType.Resource, ResourceControl(null));
            dict2.Add(EPType.Shader, ShaderControl(null));

            dict2.Add(EPType.Struct, StructControl(null));

            dict2.Add(EPType.Image, TexturePreviewControl(null));
            dict2.Add(EPType.Material, MaterialPreviewControl(null));
            dict2.Add(EPType.Mesh, MeshPreviewContorl(null));
            dict2.Add(EPType.Audio, MediaControl(null));
            dict2.Add(EPType.Tags, TagGroupControl(null));
            dict2.Add(EPType.Icon, IconControl(null));

            yaml = YamlControl(null);

            this.dict = dict.ToFrozenDictionary();
            this.dict2 = dict2.ToFrozenDictionary();
        }

        readonly DataTemplate yaml;

        readonly FrozenDictionary<string, DataTemplate> dict;

        readonly FrozenDictionary<EPType, DataTemplate> dict2;

        static DataTemplate IconControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(icoControl));

            f.SetBinding(Controls.icoControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetValue(Controls.icoControl.IsEnabledProperty, true);

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate TagGroupControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(TagGroupControl));

            f.SetBinding(Controls.TagGroupControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.OneWay
            });

            f.SetValue(Controls.TagGroupControl.IsEnabledProperty, true);

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate MediaControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(MediaControl));

            f.SetBinding(Controls.MediaControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.MediaControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate TexturePreviewControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(TexturePreviewControl));

            f.SetBinding(Controls.TexturePreviewControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.TexturePreviewControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate MeshPreviewContorl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(MeshPreviewContorl));

            f.SetBinding(Controls.MeshPreviewContorl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.MeshPreviewContorl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate MaterialPreviewControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(MaterialPreviewControl));

            f.SetBinding(Controls.MaterialPreviewControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.MaterialPreviewControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate StructControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(StructControl));

            f.SetBinding(Controls.StructControl.HeaderProperty, new Binding(nameof(EPNP.Name)));

            f.SetBinding(Controls.StructControl.ValueProperty, new Binding()
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.StructControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate ShaderControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(ShaderControl));

            f.SetBinding(Controls.ShaderControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.ShaderControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate YamlControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(YamlControl));

            f.SetBinding(Controls.YamlControl.TooBigProperty, new Binding(nameof(EPNP.TooBig)));

            f.SetBinding(Controls.YamlControl.YamlProperty, new Binding(nameof(EPNP.Yaml))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.YamlControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate RangeControl(EPNP data)
        {

            var f = new FrameworkElementFactory(typeof(FloatSliderControl));

            f.SetBinding(Controls.FloatSliderControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.FloatSliderControl.MinimumProperty, new Binding(nameof(EPNP.Minimum)));

            f.SetBinding(Controls.FloatSliderControl.MaximumProperty, new Binding(nameof(EPNP.Maximum)));

            f.SetBinding(Controls.FloatSliderControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.FloatSliderControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate ColorControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(ColorControl2));

            f.SetBinding(Controls.ColorControl2.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.ColorControl2.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.ColorControl2.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate BitMaskControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(BitMaskControl));


            f.SetBinding(Controls.BitMaskControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.BitMaskControl.BitCountProperty, new Binding(nameof(EPNP.BitCount)));

            f.SetBinding(Controls.BitMaskControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.BitMaskControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate EnumControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(EnumControl));

            f.SetBinding(Controls.EnumControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.EnumControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.EnumControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate EnumControl2(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(EnumControl2));


            f.SetBinding(Controls.EnumControl2.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.EnumControl2.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.EnumControl2.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate boolControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(boolControl));

            f.SetBinding(Controls.boolControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.boolControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.boolControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });



            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate floatControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(floatControl));

            f.SetBinding(Controls.floatControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.floatControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.floatControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate TextAreaControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(TextAreaControl));

            f.SetBinding(Controls.TextAreaControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.TextAreaControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }



        static DataTemplate StringControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(StringControl));

            f.SetBinding(Controls.StringControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.StringControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.StringControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });


            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate intControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(intControl));


            f.SetBinding(Controls.intControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.intControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.intControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });


            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate byteControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(byteControl));

            f.SetBinding(Controls.byteControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.byteControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.byteControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate ulongControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(ulongControl));

            f.SetBinding(Controls.ulongControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.ulongControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.ulongControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate uintControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(uintControl));

            f.SetBinding(Controls.uintControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.uintControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.uintControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }



        static DataTemplate vec2Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(vec2Control));


            f.SetBinding(Controls.vec2Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.vec2Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.vec2Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate vec3Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(vec3Control));

            f.SetBinding(Controls.vec3Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.vec3Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.vec3Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate LCIDControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(LCIDControl));

            f.SetBinding(Controls.LCIDControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.LCIDControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate ObjectRefControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(ObjectRefControl));

            f.SetBinding(Controls.ObjectRefControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.ObjectRefControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate vec4Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(vec4Control));

            f.SetBinding(Controls.vec4Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.vec4Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.vec4Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate mat4Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(mat4Control));

            f.SetBinding(Controls.mat4Control.MatrixProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.mat4Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate DictControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(DictControl));


            f.SetBinding(Controls.DictControl.HeaderProperty, new Binding(nameof(EPNP.Name)));

            f.SetBinding(Controls.DictControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));



            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate GroupControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(GroupControl));

            f.SetBinding(Controls.GroupControl.HeaderProperty, new Binding(nameof(EPNP.Group)));


            f.SetBinding(Controls.GroupControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate BtnControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(BtnControl));

            f.SetBinding(Controls.BtnControl.BtnTextProperty, new Binding(nameof(EPNP.Name)));

            f.SetBinding(Controls.BtnControl.CommandProperty, new Binding(nameof(EPNP.Command))
            {
                Mode = BindingMode.OneWay
            });

            f.SetBinding(Controls.BtnControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate Vector3Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(Vector3Control));

            f.SetBinding(Controls.Vector3Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.Vector3Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.Vector3Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate LVector4Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(LVector4Control));

            f.SetBinding(Controls.LVector4Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });


            f.SetBinding(Controls.LVector4Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));


            f.SetBinding(Controls.LVector4Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }

        static DataTemplate LVector2Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(LVector2Control));


            f.SetBinding(Controls.LVector2Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.LVector2Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.LVector2Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate LVector3Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(LVector3Control));


            f.SetBinding(Controls.LVector3Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.LVector3Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.LVector3Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate Vector4Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(Vector4Control));

            f.SetBinding(Controls.Vector4Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.Vector4Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.Vector4Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate Vector2Control(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(Vector2Control));

            f.SetBinding(Controls.Vector2Control.VectorProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });

            f.SetBinding(Controls.Vector2Control.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            f.SetBinding(Controls.Vector2Control.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            return new DataTemplate { VisualTree = f };
        }


        static DataTemplate ResourceControl(EPNP data)
        {
            var f = new FrameworkElementFactory(typeof(ResourceControl));

            f.SetBinding(Controls.ResourceControl.ThumbnailProperty, new Binding(nameof(EPNP.Thumbnail)));

            f.SetBinding(Controls.ResourceControl.TypeProperty, new Binding(nameof(EPNP.ResourceType)));

            f.SetBinding(Controls.ResourceControl.ResNameProperty, new Binding(nameof(EPNP.ResName)));

            f.SetBinding(Controls.ResourceControl.ValueProperty, new Binding(nameof(EPNP.Value))
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });


            f.SetBinding(Controls.ResourceControl.BatchableProperty, new Binding(nameof(EPNP.Batchable))
            {
                Mode = BindingMode.OneWayToSource
            });

            // f.SetBinding(Controls.ResourceControl.IsEnabledProperty, new Binding(nameof(EPNP.IsEnabled)));

            return new DataTemplate { VisualTree = f };
        }
    }
}
