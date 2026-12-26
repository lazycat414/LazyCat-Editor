using LazyCat.Core;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace LazyCat.EditorImplement
{
    internal class EditorKeyBoard2 : IEditorKeyboard
    {

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        public void Update()
        {

        }

        public bool IsKeyPressed(Core.Key key)
        {
            byte vk = Map(key);
            if (vk == 0) return false;

            // 瞬间返回当前物理按键状态
            var re = (GetAsyncKeyState(vk) & 0x8000) != 0;

            return re;
        }

        static byte Map(Core.Key key)
        {
            // 这里的映射表完全不变，保持原样即可
            return key switch
            {
                >= Core.Key.A and <= Core.Key.Z => (byte)key,
                >= Core.Key.Number0 and <= Core.Key.Number9 => (byte)key,
                Core.Key.Space => 0x20,
                Core.Key.Escape => 0x1B,
                Core.Key.Enter => 0x0D,
                Core.Key.Tab => 0x09,
                Core.Key.Backspace => 0x08,
                >= Core.Key.F1 and <= Core.Key.F24 => (byte)(0x70 + (key - Core.Key.F1)),
                >= Core.Key.Keypad0 and <= Core.Key.Keypad9 => (byte)(0x60 + (key - Core.Key.Keypad0)),
                Core.Key.KeypadDecimal => 0x6E,
                Core.Key.KeypadDivide => 0x6F,
                Core.Key.KeypadMultiply => 0x6A,
                Core.Key.KeypadSubtract => 0x6D,
                Core.Key.KeypadAdd => 0x6B,
                Core.Key.KeypadEnter => 0x0D,
                Core.Key.Up => 0x26,
                Core.Key.Down => 0x28,
                Core.Key.Left => 0x25,
                Core.Key.Right => 0x27,
                Core.Key.PageUp => 0x21,
                Core.Key.PageDown => 0x22,
                Core.Key.Home => 0x24,
                Core.Key.End => 0x23,
                Core.Key.Insert => 0x2D,
                Core.Key.Delete => 0x2E,
                Core.Key.CapsLock => 0x14,
                Core.Key.ScrollLock => 0x91,
                Core.Key.NumLock => 0x90,
                Core.Key.PrintScreen => 0x2C,
                Core.Key.Pause => 0x13,
                Core.Key.Menu => 0x5D,
                Core.Key.ShiftLeft => 0xA0,
                Core.Key.ShiftRight => 0xA1,
                Core.Key.ControlLeft => 0xA2,
                Core.Key.ControlRight => 0xA3,
                Core.Key.AltLeft => 0xA4,
                Core.Key.AltRight => 0xA5,
                Core.Key.SuperLeft => 0x5B,
                Core.Key.SuperRight => 0x5C,
                Core.Key.Semicolon => 0xBA,
                Core.Key.Equal => 0xBB,
                Core.Key.Comma => 0xBC,
                Core.Key.Minus => 0xBD,
                Core.Key.Period => 0xBE,
                Core.Key.Slash => 0xBF,
                Core.Key.GraveAccent => 0xC0,
                Core.Key.LeftBracket => 0xDB,
                Core.Key.BackSlash => 0xDC,
                Core.Key.RightBracket => 0xDD,
                Core.Key.Apostrophe => 0xDE,
                Core.Key.World1 => 0xE2,
                _ => 0
            };
        }
    }
}
