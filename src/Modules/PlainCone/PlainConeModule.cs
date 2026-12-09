using System.Windows.Forms;
using FsUnfold;

namespace PlainCone
{
    /// <summary>普通圆锥：外径、外母线，一个圆锥分两片，带门洞、门板、弯条和竖条。</summary>
    public class PlainConeModule : IUnfoldModule
    {
        public string Id { get { return "plain-cone"; } }
        public string DisplayName { get { return "普通圆锥"; } }
        public Control CreatePanel() { return new PlainConePanel(); }
        public void Persist(Control panel)
        {
            PlainConePanel p = panel as PlainConePanel;
            if (p != null) p.Persist();
        }
    }
}
