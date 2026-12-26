using LazyCat.Core;
using LazyCat.Core.Settings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LazyCat.Editor
{
    internal static class GlobalKeyHandler
    {

        static DependencyObject? GetRawElementUnderMouse()
        {
            if (Mouse.DirectlyOver is not DependencyObject directlyOver)
                return null;

            // 借 Mouse.DirectlyOver 拿到当前所在的 Window 或 Popup 根节点（兼容多窗口和 Popup）
            var rootVisual = directlyOver is Visual v
                ? PresentationSource.FromVisual(v)?.RootVisual
                : null;

            if (rootVisual is not IInputElement inputRoot)
                return directlyOver;

            var pt = Mouse.GetPosition(inputRoot);
            DependencyObject? rawHit = null;

            VisualTreeHelper.HitTest(
                rootVisual,
                // 只过滤掉不可见(Hidden/Collapsed)和 IsHitTestVisible=false 的元素，不过滤 IsEnabled=false
                target =>
                {
                    if (target is UIElement uie && (!uie.IsVisible || !uie.IsHitTestVisible))
                        return HitTestFilterBehavior.ContinueSkipSelfAndChildren;
                    if (target is UIElement3D uie3d && (!uie3d.IsVisible || !uie3d.IsHitTestVisible))
                        return HitTestFilterBehavior.ContinueSkipSelfAndChildren;
                    return HitTestFilterBehavior.Continue;
                },
                result =>
                {
                    rawHit = result.VisualHit;
                    return HitTestResultBehavior.Stop;
                },
                new PointHitTestParameters(pt));

            return rawHit ?? directlyOver;
        }


        static IEnumerable<T> GetAll<T>(DependencyObject child)
        {
            while (child != null)
            {
                if (child is T parent)
                    yield return parent;

                if (child is Visual)
                {
                    child = VisualTreeHelper.GetParent(child);
                }
                else
                {
                    break;
                }
            }
        }

        public static bool IsValid(this KeyShortcut s, System.Windows.Input.KeyEventArgs e)
        {
            var ms = EEM.GetCurrentModifiers();

            if (s.Modifiers != ms) return false;

            if(EEM.TryConvertKey(e.Key,out var ck))
            {
                if(ck==s.Key)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsTextInputFocused(IInputElement? focused)
        {
            if (focused is null)
                return false;

            // 1. 覆盖 TextBox、RichTextBox、DatePickerTextBox、可编辑 ComboBox 内部的 TextBox、DataGrid 编辑框
            if (focused is TextBoxBase)
                return true;

            // 2. PasswordBox 不继承自 TextBoxBase，需单独判断
            if (focused is PasswordBox)
                return true;

            // 3. 可编辑 ComboBox（偶尔焦点停在 ComboBox 本身而非内部 TextBox）
            if (focused is ComboBox { IsEditable: true })
                return true;

            // 4. 嵌入的 Win32/WebView2/WinForms 控件（如有）
            if (focused is HwndHost)
                return true;

            return false;
        }

        public static void GlobalKeyHandle(LCID? select_scene_id, object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (IsTextInputFocused(Keyboard.FocusedElement)) return;

            var ss = DB.Settings.Get<ShortcutSetting>();

            if (IsValid(ss.General.SaveScene,e))
            {
                EEM.LocalRPC(new SceneReq { mode = 1, save_all = false, scene_id = select_scene_id ?? LCID.Zero });
                e.Handled = true;
            }
            else if(IsValid(ss.General.SaveAllScene, e))
            {
                EEM.LocalRPC(new SceneReq { mode = 1, save_all = true});
                e.Handled = true;
            }
            else if (IsValid(ss.General.Undo, e))
            {
                Socket.Send(new UndoReq());
                e.Handled = true;
            }
            else if (IsValid(ss.General.Redo, e))
            {
                Socket.Send(new RedoReq());
                e.Handled = true;
            }
            else if (IsValid(ss.General.Copy, e))
            {
                if (GetRawElementUnderMouse() is DependencyObject hoveredElement)
                {
                    OnCopy(hoveredElement, e);
                }

            }
            else if (IsValid(ss.General.Paste, e))
            {
                if (Mouse.DirectlyOver is DependencyObject hoveredElement)
                {
                    OnPaste(hoveredElement, e);
                }
            }
            else if (IsValid(ss.Viewport.FrontView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 1 });
                e.Handled = true;
            }
            else if (IsValid(ss.Viewport.LeftView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 2 });
                e.Handled = true;
            }
            else if (IsValid(ss.Viewport.RightView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 3 });
                e.Handled = true;
            }
            else if (IsValid(ss.Viewport.BackView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 4 });
                e.Handled = true;
            }
            else if (IsValid(ss.Viewport.TopView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 5 });
                e.Handled = true;
            }
            else if (IsValid(ss.Viewport.BottomView, e))
            {
                EditorShared.EventBus.Publish(new EditorCameraViewEvent { view = 6 });
                e.Handled = true;
            }


     
            //else if (e.Key == System.Windows.Input.Key.F11 && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            //{
            //    // Socket.Send(new ScreenshotReq { path = DateTime.Now.ToString("yyyyMMddHHmmssfff") + ".bmp" });
            //}

        }

        static void OnCopy(DependencyObject hoveredElement, KeyEventArgs e)
        {
            foreach (var p in GetAll<IHandlePaste>(hoveredElement))
            {
                var objects = p.OnCopy(e);

                if (objects?.Length > 0 == true)
                {
                    EditorShared.CopySource = objects;

                    foreach (var v in objects)
                    {
                        ILogger.GlobalLogger.Info($"{v} Copy");
                    }
                }

                if (e.Handled) break;
            }
        }



        static void OnPaste(DependencyObject hoveredElement, KeyEventArgs e)
        {
            foreach (var p in GetAll<IHandlePaste>(hoveredElement))
            {
                p.OnPaste(EditorShared.CopySource, e);

                if (e.Handled) break;
            }
        }
    }
}
