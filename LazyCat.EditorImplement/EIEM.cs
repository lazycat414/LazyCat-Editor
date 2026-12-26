using LazyCat.Core;
using LazyCat.Core.Dto;
using LazyCat.Core.Settings;
using System.Numerics;

namespace LazyCat.EditorImplement
{
    internal static class EIEM
    {
        public static bool IsValid(this KeyShortcut s, ref KeyState state)
        {
            state.pressed = IEditorKeyboard.Instance.IsKeyPressed(s.Key);

            state.UpdateKeyState();

            if (!state.keyup) return false;

            uint a = 0;
            uint b = 0;

            if (s.Modifiers.HasFlag(LModifierKeys.Alt)) a |= 1;

            if (IEditorKeyboard.Instance.IsKeyPressed(Key.AltLeft)) b |= 1;

            if (s.Modifiers.HasFlag(LModifierKeys.Control)) a |= 2;

            if (IEditorKeyboard.Instance.IsKeyPressed(Key.ControlLeft)) b |= 2;

            if (s.Modifiers.HasFlag(LModifierKeys.Shift)) a |= 4;

            if (IEditorKeyboard.Instance.IsKeyPressed(Key.ShiftLeft)) b |= 4;

            return a==b;
        }


        public static string CovPackagePath(string dir, string package_path)
        {
            // TrimStart(string) 是按字符集裁剪（"Export/" 中任意字符开头的部分都会被删掉），
            // 必须按完整前缀裁剪
            const string export_prefix = "Export/";

            var rela_path = package_path;

            if (rela_path.StartsWith(export_prefix, StringComparison.Ordinal))
            {
                rela_path = rela_path[export_prefix.Length..];
            }

            if (string.IsNullOrEmpty(dir))
            {
                return rela_path;
            }

            return $"{dir}/{rela_path}";
        }

        public static (List<PosRes> l, BoundingBox fov) CollRes(this SceneBase sb)
        {
            Dictionary<(Vector3 pos, bool ui), ResourceCollContext> dict = [];

            foreach (var n in sb.Nodes)
            {
                Vector3 celled_pos = n.IsUINode ? Vector3.Zero : Vector3.Round(n.Position);

                var key = (celled_pos, n.IsUINode);

                if (!dict.TryGetValue(key, out var hs))
                {
                    hs = new();

                    dict[key] = hs;
                }

                hs.Coll(n);
            }

            List<PosRes> re = [];

            foreach (var kv in dict)
            {
                var rids = kv.Value.ids.Where(t => t.IsValid && !t.IsBuiltIn).ToArray();

                if (rids.Length > 0)
                {
                    re.Add(new PosRes { pos = kv.Key.pos, ui = kv.Key.ui, rids = rids });
                }
            }

            //fov
            BoundingBox fov = BoundingBox.Zero;
            {
                Camera main_camera = sb.Context.CameraSystem.MainCamera;

                if (main_camera != null)
                {
                    fov = main_camera.Frustum.aabb;
                }
            }

            return (re, fov);
        }
    }
}
