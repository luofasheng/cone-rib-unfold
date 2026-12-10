using System.Windows.Forms;
using FsUnfold;

namespace HexFrustum
{
    /// <summary>六边锥台 / 直筒。显示名不含 DBX。边数可改，默认六边。</summary>
    public class HexModule : IUnfoldModule
    {
        public string Id { get { return "hex-frustum"; } }
        public string DisplayName { get { return "六边锥台 / 直筒"; } }
        public Control CreatePanel() { return new HexPanel(); }
        public void Persist(Control panel)
        {
            HexPanel p = panel as HexPanel;
            if (p != null) p.Persist();
        }
    }
}
