using System.Windows.Forms;

namespace FsUnfold
{
    /// <summary>
    /// 展开类型模块接口。以后要加新展开，实现本接口并在 ModuleRegistry 里注册即可。
    /// </summary>
    public interface IUnfoldModule
    {
        /// <summary>稳定 id，写入 FsUnfold.ini 的 module=。</summary>
        string Id { get; }
        /// <summary>左侧列表显示名。</summary>
        string DisplayName { get; }
        /// <summary>创建模块内容面板（每次切换新建，切走时 Dispose 以触发保存）。</summary>
        Control CreatePanel();
        /// <summary>切走或关窗前再保存一次（面板 Persist）。</summary>
        void Persist(Control panel);
    }
}
