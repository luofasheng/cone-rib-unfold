using System.Windows.Forms;
using FsUnfold;

namespace Cover
{
    /// <summary>超市购物台：带折边的方形 / 矩形 / L 形盖板，连同花孔板一起展开。</summary>
    public class CoverHoleModule : IUnfoldModule
    {
        public string Id { get { return "cover-hole"; } }
        public string DisplayName { get { return "超市购物台"; } }
        public Control CreatePanel() { return new CoverPanel(); }
        public void Persist(Control panel)
        {
            CoverPanel p = panel as CoverPanel;
            if (p != null) p.Persist();
        }
    }
}
