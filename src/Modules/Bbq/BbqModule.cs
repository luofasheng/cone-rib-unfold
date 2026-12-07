using System.Windows.Forms;
using FsUnfold;

namespace Bbq
{
    /// <summary>烧烤炉整套展开模块。</summary>
    public class BbqModule : IUnfoldModule
    {
        public string Id { get { return "bbq"; } }
        public string DisplayName { get { return "烧烤炉"; } }
        public Control CreatePanel() { return new BbqPanel(); }
        public void Persist(Control panel)
        {
            BbqPanel p = panel as BbqPanel;
            if (p != null) p.Persist();
        }
    }
}
