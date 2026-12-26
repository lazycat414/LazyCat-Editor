using LazyCat.Core;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// resource tree node
    /// </summary>
    public interface IRTNode
    {
        ResourceType RT { get; }

        bool IsDir { get; }
    }


}
