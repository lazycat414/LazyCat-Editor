using LazyCat.Core.Multilingual;
using System.Windows.Markup;

namespace LazyCat.Editor.Exts
{
    [MarkupExtensionReturnType(typeof(string))]
    public class LExtension : MarkupExtension
    {
        public LangKey Key { get; set; }

        public LExtension()
        {

        }

        public LExtension(LangKey key)
        {
            this.Key = key;
        }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            // 2. 设计器运行期间，直接返回 Key，绝对不会卡死设计器
            if (System.ComponentModel.DesignerProperties.GetIsInDesignMode(new System.Windows.DependencyObject()))
            {
                return Key.ToString().Split("_").Last();
            }

            return LanguageHandler.T(Key);
        }
    }
}
