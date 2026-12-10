using System.Collections.Generic;

namespace FsUnfold
{
    /// <summary>已注册的展开模块列表。新增类型时在这里加一行。</summary>
    static class ModuleRegistry
    {
        public static IList<IUnfoldModule> All()
        {
            List<IUnfoldModule> list = new List<IUnfoldModule>();
            list.Add(new Cover.CoverHoleModule());
            list.Add(new PlainCone.PlainConeModule());
            list.Add(new HexFrustum.HexModule());
            list.Add(new CornerHex.CornerHexModule());
            list.Add(new ConcaveHex.ConcaveHexModule());
            list.Add(new ConeRib.ConeRibModule());
            list.Add(new Bbq.BbqModule());
            return list;
        }

        public static IUnfoldModule Find(string id)
        {
            foreach (IUnfoldModule m in All())
                if (m.Id == id) return m;
            return All()[0];
        }
    }
}
