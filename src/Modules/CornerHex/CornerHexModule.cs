using System.Windows.Forms;
using FsUnfold;

namespace CornerHex
{
    /// <summary>角柱六边筒。显示名就是这五个字。</summary>
    public class CornerHexModule : IUnfoldModule
    {
        public string Id { get { return "corner-hex"; } }
        public string DisplayName { get { return "角柱六边筒"; } }
        public Control CreatePanel() { return new CornerHexPanel(); }
        public void Persist(Control panel)
        {
            CornerHexPanel p = panel as CornerHexPanel;
            if (p != null) p.Persist();
        }
    }
}
