using LazyCat.Core;

using LazyCat.Services.Reqs;
using LazyCat.Shared;
using System.Windows;
using System.Windows.Markup;

namespace LazyCat.Editor.Controls.SceneTree
{
    abstract public class NodeMenuVM : MenuVM
    {
        public LCID SceneID { get; set; }

        public SceneHierarchyNode SHN => (SceneHierarchyNode)Data;

        public static List<MenuVM> Create()
        {
            List<MenuVM> re = new List<MenuVM>();
            re.Add(new CreateNode());
            re.Add(new CreateChildNode());
            re.Add(new RenameNode());
            re.Add(new OpenPrefabNode());
            re.Add(new SaveAsPrefab());
            re.Add(new InstancePrefab());
            re.Add(new RevertPrefabInstance());
            re.Add(new GetTree());
            //re.Add(new SeparatorVM());
            re.Add(new CreateUINode());

            re.Add(UI());

            re.Add(new DeleteNode());

            return re;
        }

        static SubMenuVM UI()
        {
            UIMenuVM re = new()
            {
                SubTitle = T(LangKey.Editor_STM_UI),
            };

            re.Children.Add(new NewUIImage());
            re.Children.Add(new NewUIButton());
            re.Children.Add(new NewUIPanel());
            re.Children.Add(new NewUILabel());

            re.Children.Add(new NewUICheckbox());
            re.Children.Add(new NewUITextBox());
            re.Children.Add(new NewUIDropdown());
            re.Children.Add(new NewUIScrollView());

            re.Children.Add(new NewUIVerticalScrollBar());
            re.Children.Add(new NewUIHorizontalScrollBar());
            re.Children.Add(new NewUISlider());

            return re;
        }
    }

    internal class UIMenuVM: SubMenuVM
    {
        public override Visibility Visible
        {
            get
            {
                if(Data is SceneHierarchyNode shn)
                {
                    return shn.AddUINode;
                }

                return Visibility.Collapsed;
            }
        }
    }

    internal class CreateNode : NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_NewNode);//"新建节点";

        public override Visibility Visible => SHN?.node_id.IsValid==true ? Visibility.Collapsed : Visibility.Visible;

        protected override void OnClick(object _data)
        {
            Socket.Send(new NodeCURD { scene_id = SceneID, parent_node_id = LCID.Zero , mode=0 });
        }
    }

    internal class CreateUINode : NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_NewUINode);

        public override Visibility Visible => SHN?.node_id.IsValid==true ? Visibility.Collapsed : Visibility.Visible;

        protected override void OnClick(object _data)
        {
            Socket.Send(new NodeCURD { scene_id = SceneID, parent_node_id = LCID.Zero, is_ui_node = true , mode=0 });
        }
    }

    internal class OpenPrefabNode : NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_OpenPrefabNode);

        public override Visibility Visible => SHN?.IsPrefab == true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            //Socket.Send(new LoadSceneReq {  rid= SHN.Data.prefab_res_id, active=true });

            if (EditorShared.Mode == 0)
            {
                //SharedCom.CMD(new SceneCMD { mode = 4, scene_id = SHN.Data.prefab_res_id, active = true });
                EEM.LocalRPC(new SceneReq { mode = 4, scene_id = SHN.Data.prefab_res_id, active = true });
            }
        }
    }

    internal class CreateChildNode : NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_NewChildNode);

        public override Visibility Visible => SHN?.node_id.IsValid == true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            LCID pid = LCID.Zero;

            if (_data is SceneHierarchyNode data) pid = data.node_id;

            Socket.Send(new NodeCURD { scene_id = SceneID, parent_node_id = pid , mode=0 });
        }
    }

    internal class RenameNode : NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_ReName);

        public override Visibility Visible => SHN?.node_id.IsValid == true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                EEM.RenameNode(data, SceneID);
            }
        }
    }

    internal class GetTree: NodeMenuVM
    {
        public override string Header => T(LangKey.Editor_STM_GetTree);

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                Socket.Send(new GetSubTreeReq { max_depth = -1, root_node = data.node_id, scene_id = LCID.Zero });
            }
        }
    }

    internal class DeleteNode : NodeMenuVM
    {    
        public override string Header => T(LangKey.Editor_STM_DelNode);

        public override Visibility Visible => SHN?.RemoveNode ?? Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                if (!EEM.DeleteWarn()) return;

                Socket.Send(new NodeCURD { mode = 2, scene_id = SceneID, node_id = data.node_id });
            }
        }
    }

    internal class SaveAsPrefab : NodeMenuVM
    {

        public override string Header => T(LangKey.Editor_STM_SaveAsPrefab);

        public override Visibility Visible => SHN?.node_id.IsValid == true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                var save_to_path = EEM.SaveTo(data.Name, ".res");

                if (save_to_path != null)
                {
                    EEM.LocalRPC(new SaveAsPrefabReq
                    {
                        scene_id = SceneID,
                        node_id = data.node_id,
                        save_path = CEM.ToResPath(save_to_path)
                    });

                    //SharedCom.CMD(new SaveAsPrefabCMD
                    //{
                    //    scene_id = SceneID,
                    //    node_id = data.node_id,
                    //    save_path = CEM.ToResPath(save_to_path)
                    //});
                }
            }
        }
    }

    internal class InstancePrefab : NodeMenuVM
    {

        public override string Header => T(LangKey.Editor_STM_InstancePrefab);

        public override Visibility Visible => SHN?.IsPrefab==true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                Socket.Send(new InstancePrefabReq { scene_id = SceneID, node_id = data.node_id });
            }
        }
    }


    internal class RevertPrefabInstance : NodeMenuVM
    {

        public override string Header => T(LangKey.Editor_STM_RevertPrefabInstance);

        public override Visibility Visible => SHN?.IsPrefab == true ? Visibility.Visible : Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                Socket.Send(new RevertPrefabInstanceReq { scene_id = SceneID, node_id = data.node_id });
            }
        }
    }


    internal abstract class NewUINodeBase : NodeMenuVM
    {
        abstract protected int Type { get; }

        public override Visibility Visible => SHN?.AddUINode ?? Visibility.Collapsed;

        protected override void OnClick(object _data)
        {
            if (_data is SceneHierarchyNode data)
            {
                Socket.Send(new CreateUIReq { scene_id = SceneID, parent_node_id = data.node_id, type = Type });
            }
        }
    }

    internal class NewUIImage : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIImage);

        protected override int Type => 0;
    }

    internal class NewUITextBox : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUITextBox);

        protected override int Type => 3;
    }

    internal class NewUIScrollView : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIScrollView);

        protected override int Type => 4;
    }

    internal class NewUIDropdown : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIDropdown);

        protected override int Type => 5;
    }

    internal class NewUILabel : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUILabel);

        protected override int Type => 6;
    }

    internal class NewUIPanel : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIPanel);

        protected override int Type => 7;
    }


    internal class NewUICheckbox : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUICheckbox);

        protected override int Type => 1;
    }

    internal class NewUIVerticalScrollBar : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIVerticalScrollBar);

        protected override int Type => 8;
    }

    internal class NewUIHorizontalScrollBar : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIHorizontalScrollBar);

        protected override int Type => 9;
    }

    internal class NewUISlider : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUISlider);

        protected override int Type => 10;
    }

    internal class NewUIButton : NewUINodeBase
    {
        public override string Header => T(LangKey.Editor_STM_NewUIButton);

        protected override int Type => 11;
    }
}
