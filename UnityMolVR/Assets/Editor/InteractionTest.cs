using System.Text;
using UnityEngine;

// ============================================================================
//  关键接触自检（v0.2.0）
//    1) 第 1 关晶体位姿的氢键数必须 > 0（数字不能是写死的）
//    2) 氢键光点：数量 = min(氢键数, 8) × 8，等距，两端不插进原子球里
//    3) 移远后氢键 / 疏水 / 冲突归零；H 开关能关掉再恢复，且不改分数
//    4) 冲突数 == EnergyView.ClashCount（同口径）
//    5) 打印四关晶体位姿的 氢键 / 疏水 / 冲突 数字
//  用法：-executeMethod InteractionTest.Run（不要加 -nographics）
// ============================================================================
public static class InteractionTest
{
    static readonly StringBuilder L = new StringBuilder();
    static int _bad;

    static void Check(bool ok, string what, string detail = "")
    {
        if (!ok) _bad++;
        L.AppendLine((ok ? "  PASS  " : "  FAIL  ") + what
                     + (detail.Length > 0 ? "   [" + detail + "]" : ""));
    }

    public static void Run()
    {
        L.Length = 0;
        _bad = 0;
        L.AppendLine("=== INTERACTION TEST ===");

        var root = new GameObject("InteractionRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        app.StartLevel(0);
        var demo = app.Demo;
        demo.RefreshHud();

        var iv = demo.Interactions;
        Check(iv != null && iv.Hbonds.Count > 0,
              "第 1 关晶体位姿氢键数 > 0", iv != null ? "氢键=" + iv.Hbonds.Count : "Interactions=null");
        Check(demo.InteractionsOn, "关键接触默认开启");

        int hb = iv.Hbonds.Count;
        Check(demo.InteractionDots != null && demo.InteractionDots.Count > 0,
              "氢键虚线光点已生成", "n=" + (demo.InteractionDots != null ? demo.InteractionDots.Count : -1));
        int expectDots = Mathf.Min(hb, InteractionView.MaxDrawnHbonds) * InteractionView.DotsPerHbond;
        Check(demo.InteractionDots.Count == expectDots,
              "光点数 = min(氢键数, 8) × 8",
              demo.InteractionDots.Count + " vs " + expectDots);

        // ---- 最强残基 / HUD 文案 ----
        Check(iv.TopResidues.Count > 0, "有氢键贡献残基", "n=" + iv.TopResidues.Count);
        string topRes = iv.TopResidues.Count > 0 ? iv.TopResidues[0].Residue : "";
        Check(demo.InteractionSummary.Contains("氢键 " + hb), "HUD 数字含氢键数", demo.InteractionSummary);
        Check(demo.InteractionSummary.Contains("疏水 " + iv.HydrophobicCount),
              "HUD 数字含疏水数", demo.InteractionSummary);
        Check(demo.InteractionSummary.Contains("冲突 " + iv.ClashCount),
              "HUD 数字含冲突数", demo.InteractionSummary);
        Check(demo.InteractionResidues.Contains(topRes), "HUD 显示最强残基", demo.InteractionResidues);
        Check(demo.HudLine.Contains("氢键 " + hb), "HudDump 含关键接触", demo.HudLine);

        // ---- 氢键口径：距离 ≤ 3.5、能量为负、供体-受体 ----
        bool allHb = true;
        float maxDist = 0f, maxEnergy = -99f;
        for (int i = 0; i < iv.Hbonds.Count; i++)
        {
            var c = iv.Hbonds[i];
            if (c.Distance > InteractionView.HbondMaxDistance + 0.001f) allHb = false;
            if (c.Energy >= InteractionView.HbondMinEnergy) allHb = false;
            if (c.Distance > maxDist) maxDist = c.Distance;
            if (c.Energy > maxEnergy) maxEnergy = c.Energy;
            XsType ta = demo.Controller.LigandTypes3[c.LigandAtom];
            XsType tb = demo.ProteinMol.Atoms[c.ProteinAtom].Type;
            bool donorAcceptor = (VinaScoring.IsAcceptor(ta) && VinaScoring.IsDonor(tb))
                              || (VinaScoring.IsDonor(ta) && VinaScoring.IsAcceptor(tb));
            if (!donorAcceptor) allHb = false;
        }
        Check(allHb, "氢键均为供体-受体对，距离 ≤ 3.5 Å，能量 < -0.05",
              "最大距离 " + maxDist.ToString("F2") + " Å，最大能量 " + maxEnergy.ToString("F3"));

        // ---- 光点：等距、都在连线上、两端不插进原子球 ----
        var h0 = iv.Hbonds[0];
        Vector3 a = demo.Controller.CurrentPositions[h0.LigandAtom];
        Vector3 b = demo.ProteinMol.Atoms[h0.ProteinAtom].Pos;
        float ligandRadius = demo.LigandAtomScale * 1.15f;
        float proteinRadius = demo.ProteinAtomScale;

        Vector3 d0 = iv.Dots[0];
        Vector3 dLast = iv.Dots[InteractionView.DotsPerHbond - 1];
        float len = Vector3.Distance(a, b);
        float t0 = Vector3.Dot(d0 - a, b - a) / (len * len);
        float t1 = Vector3.Dot(dLast - a, b - a) / (len * len);
        Check(Vector3.Distance(d0, a) > ligandRadius && Vector3.Distance(d0, b) > proteinRadius,
              "首个光点在原子球外", "d(a)=" + Vector3.Distance(d0, a).ToString("F2") + " / " + ligandRadius.ToString("F2"));
        Check(Vector3.Distance(dLast, a) > ligandRadius && Vector3.Distance(dLast, b) > proteinRadius,
              "末个光点在原子球外", "d(a)=" + Vector3.Distance(dLast, a).ToString("F2"));
        Check(t0 > 0.10f && t1 < 0.90f, "光点两端各留约 12%",
              "t0=" + t0.ToString("F3") + " t1=" + t1.ToString("F3"));

        bool even = true, onLine = true;
        float step0 = -1f;
        for (int i = 0; i < InteractionView.DotsPerHbond; i++)
        {
            Vector3 p = iv.Dots[i];
            float off = Vector3.Cross(b - a, p - a).magnitude / len;
            if (off > 0.01f) onLine = false;
            if (i > 0)
            {
                float st = Vector3.Distance(p, iv.Dots[i - 1]);
                if (step0 < 0f) step0 = st;
                else if (Mathf.Abs(st - step0) > 0.01f) even = false;
            }
        }
        Check(onLine, "光点都在氢键连线上");
        Check(even, "8 个光点等距", "step=" + step0.ToString("F3"));

        // ---- 冲突口径：与 EnergyView.ClashCount 相同 ----
        demo.Energy.Refresh(0.5f);
        Check(iv.ClashCount == demo.Energy.ClashCount,
              "冲突数 == EnergyView.ClashCount",
              iv.ClashCount + " vs " + demo.Energy.ClashCount);

        // ---- H 开关：关得掉、恢复得回来、不动分数 ----
        float s0 = demo.Controller.CurrentScore;
        int dots0 = demo.InteractionDots.Count;
        demo.ToggleInteractions();
        Check(!demo.InteractionsOn && demo.InteractionDots.Count == 0,
              "H 关闭：InteractionsOn=false，光点清空", "dots=" + demo.InteractionDots.Count);
        Check(demo.Interactions.Hbonds.Count == 0, "H 关闭：氢键数 0");
        Check(Mathf.Abs(demo.Controller.CurrentScore - s0) < 1e-3f, "H 关闭不改分数",
              s0.ToString("F3") + " -> " + demo.Controller.CurrentScore.ToString("F3"));
        Check(demo.InteractionSummary.Contains("已关闭"), "HUD 显示已关闭", demo.InteractionSummary);

        demo.ToggleInteractions();
        Check(demo.InteractionsOn && demo.InteractionDots.Count == dots0
              && demo.Interactions.Hbonds.Count == hb, "H 再开：氢键数与光点恢复",
              "dots " + demo.InteractionDots.Count + " hb " + demo.Interactions.Hbonds.Count);
        Check(Mathf.Abs(demo.Controller.CurrentScore - s0) < 1e-3f, "H 再开不改分数");

        // ---- 移远：接触全部归零 ----
        demo.Controller.MoveBy(new Vector3(40f, 0f, 0f));
        demo.RefreshHud();
        Check(demo.Interactions.Hbonds.Count == 0, "移远后氢键 0", "hb=" + demo.Interactions.Hbonds.Count);
        Check(demo.InteractionDots.Count == 0, "移远后光点 0");
        Check(demo.Interactions.HydrophobicCount == 0, "移远后疏水 0");
        Check(demo.Interactions.ClashCount == 0, "移远后冲突 0");
        demo.Controller.ResetToCrystal();
        demo.RefreshHud();
        Check(demo.Interactions.Hbonds.Count == hb, "回到晶体位姿氢键数恢复", "hb=" + demo.Interactions.Hbonds.Count);

        // ---- 四关晶体位姿：打印 氢键 / 疏水 / 冲突 ----
        L.AppendLine("  四关晶体位姿  氢键 / 疏水 / 冲突 / 光点 / 最强残基");
        for (int li = 0; li < DockingLevels.All.Length; li++)
        {
            if (li > 0) app.StartLevel(li);
            var d = app.Demo;
            d.RefreshHud();
            var v = d.Interactions;
            string top = v.TopResidues.Count > 0 ? v.TopResidues[0].Residue : "—";
            L.AppendLine("    L" + (li + 1) + " " + d.Level.Id
                         + "  hbond=" + v.Hbonds.Count
                         + "  hydro=" + v.HydrophobicCount
                         + "  clash=" + v.ClashCount
                         + "  dots=" + d.InteractionDots.Count
                         + "  top=" + top);
            Check(v.Hbonds.Count > 0, "第 " + (li + 1) + " 关晶体位姿氢键 > 0", "hb=" + v.Hbonds.Count);
            Check(d.InteractionDots.Count == Mathf.Min(v.Hbonds.Count, InteractionView.MaxDrawnHbonds)
                                               * InteractionView.DotsPerHbond,
                  "第 " + (li + 1) + " 关光点数正确", "n=" + d.InteractionDots.Count);
            d.Energy.Refresh(0.5f);
            Check(v.ClashCount == d.Energy.ClashCount,
                  "第 " + (li + 1) + " 关冲突数 == EnergyView.ClashCount",
                  v.ClashCount + " vs " + d.Energy.ClashCount);
        }

        L.AppendLine("  判定 " + (_bad == 0 ? "PASS" : "FAIL"));
        Debug.Log(L.ToString());
        System.Console.WriteLine(L.ToString());
    }
}
