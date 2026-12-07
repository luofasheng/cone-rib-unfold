using System.Windows.Forms;
using FsUnfold;

namespace ConeRib
{
    /// <summary>压筋圆锥模块（原「大肥鱼压筋圆锥展开」升级后保留的页面）。</summary>
    public class ConeRibModule : IUnfoldModule
    {
        public string Id { get { return "cone-rib"; } }
        public string DisplayName { get { return "压筋圆锥"; } }
        public Control CreatePanel() { return new ConeRibPanel(); }
        public void Persist(Control panel)
        {
            ConeRibPanel p = panel as ConeRibPanel;
            if (p != null) p.Persist();
        }
    }
}
