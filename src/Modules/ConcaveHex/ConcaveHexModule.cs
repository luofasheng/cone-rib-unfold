using System.Windows.Forms;
using FsUnfold;

namespace ConcaveHex
{
    /// <summary>凹弧六边筒。显示名就是这五个字。</summary>
    public class ConcaveHexModule : IUnfoldModule
    {
        public string Id { get { return "concave-hex"; } }
        public string DisplayName { get { return "凹弧六边筒"; } }
        public Control CreatePanel() { return new ConcaveHexPanel(); }
        public void Persist(Control panel)
        {
            ConcaveHexPanel p = panel as ConcaveHexPanel;
            if (p != null) p.Persist();
        }
    }
}
