using UnityEngine;

namespace Escape.Net
{
    /// <summary>临时文字界面（IMGUI）用的公共样式。正式界面做好后可以整体替换。</summary>
    public static class NetGui
    {
        static Font s_Font;
        static GUIStyle s_Box;
        static GUIStyle s_Center;

        /// <summary>
        /// 界面字体：Unity 默认字体（LegacyRuntime），保证可读。
        /// 默片风格的 Limelight 只用在字幕卡上（IntertitleRoot 里的 Text 直接引用）。
        /// </summary>
        public static Font UiFont
        {
            get
            {
                if (s_Font == null)
                    s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return s_Font;
            }
        }

        /// <summary>每个 OnGUI 开头调用，设置界面字体。</summary>
        public static void Begin()
        {
            var font = UiFont;
            if (GUI.skin.font != font) { s_Box = null; s_Center = null; }
            GUI.skin.font = font;
            GUI.skin.label.fontSize = 18;
            GUI.skin.button.fontSize = 18;
            GUI.skin.textField.fontSize = 18;
        }

        public static GUIStyle Box
        {
            get
            {
                if (s_Box == null)
                {
                    s_Box = new GUIStyle(GUI.skin.box)
                    {
                        alignment = TextAnchor.UpperLeft,
                        fontSize = 18,
                        wordWrap = true,
                        padding = new RectOffset(12, 12, 10, 10),
                    };
                    s_Box.normal.textColor = Color.white;
                }
                return s_Box;
            }
        }

        public static GUIStyle Center
        {
            get
            {
                if (s_Center == null)
                {
                    s_Center = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 22,
                        wordWrap = true,
                    };
                    s_Center.normal.textColor = Color.white;
                }
                return s_Center;
            }
        }
    }
}
