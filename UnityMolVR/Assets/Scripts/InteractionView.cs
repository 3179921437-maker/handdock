using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  「关键接触」——把当前位姿下的氢键 / 疏水接触 / 冲突数出来（v0.2.0）
//
//    · 氢键：供体-受体原子对，距离 ≤ 3.5 Å，且 Vina 氢键项为负（hbond < -0.05）。
//      和总分用的是同一个 PairParts，不存在"看的和算的不一致"。
//    · 疏水：两侧都是疏水原子，且 Vina 疏水项为负（hydro < 0）的原子对。
//    · 冲突：逐配体原子的贡献 > 阈值 —— 与 EnergyView.ClashCount 完全同口径。
//    · 把最强的至多 8 条氢键做成等距小光点（两端各收 ~12%，不插进原子球里）。
//    · 纯 C#，不持有场景对象；DockingDemo 每帧喂当前位置，测试可直接 new 一个。
// ============================================================================
public class InteractionView
{
    public const float HbondMaxDistance = 3.5f;
    public const float HbondMinEnergy = -0.05f;
    public const int MaxDrawnHbonds = 8;
    public const int DotsPerHbond = 8;
    public const float EndTrim = 0.12f;
    public const float DotSize = 0.08f;
    public static readonly Color DotColor = new Color(0.30f, 0.95f, 1.00f, 1f);

    /// <summary>每颗氢键对端多留一点余量，保证光点中心落在渲染球之外。</summary>
    const float DotSphereMargin = 0.04f;

    public struct HbondContact
    {
        public int LigandAtom;
        public int ProteinAtom;
        public float Distance;
        public float Energy;
        public string Residue;
    }

    public struct ResidueContribution
    {
        public string Residue;
        public float Energy;
        public int Count;
    }

    public bool Enabled = true;

    public readonly List<HbondContact> Hbonds = new List<HbondContact>(16);
    public readonly List<ResidueContribution> TopResidues = new List<ResidueContribution>(3);
    public readonly List<Vector3> Dots = new List<Vector3>(MaxDrawnHbonds * DotsPerHbond);
    public readonly List<float> DotSizes = new List<float>(MaxDrawnHbonds * DotsPerHbond);
    public readonly List<Color> DotColors = new List<Color>(MaxDrawnHbonds * DotsPerHbond);

    public int HydrophobicCount { get; private set; }
    public int ClashCount { get; private set; }

    readonly Dictionary<string, ResidueContribution> _byResidue = new Dictionary<string, ResidueContribution>(32);
    readonly List<ResidueContribution> _residueList = new List<ResidueContribution>(32);

    public void Clear()
    {
        Hbonds.Clear();
        TopResidues.Clear();
        Dots.Clear();
        DotSizes.Clear();
        DotColors.Clear();
        HydrophobicCount = 0;
        ClashCount = 0;
    }

    /// <summary>
    /// 按当前位姿重算全部关键接触。
    /// ligPos / ligTypes 与 Controller.CurrentPositions / LigandTypes3 同序；
    /// proteinAtoms 是蛋白原子表（只读）；atomContrib 是逐配体原子贡献（和 HUD 同一份）；
    /// ligandRenderRadius / proteinRenderRadius 是渲染球半径，用来决定光点两端收多少。
    /// </summary>
    public void Refresh(Vector3[] ligPos, XsType[] ligTypes, List<Atom> proteinAtoms,
                        float[] atomContrib, float clashThreshold,
                        float ligandRenderRadius, float proteinRenderRadius)
    {
        Clear();
        if (!Enabled || ligPos == null || ligTypes == null || proteinAtoms == null) return;

        int nl = Mathf.Min(ligPos.Length, ligTypes.Length);

        // 冲突：与 EnergyView.ClashCount 同口径 —— 逐配体原子的贡献 > 阈值
        if (atomContrib != null)
        {
            for (int i = 0; i < atomContrib.Length; i++)
                if (atomContrib[i] > clashThreshold) ClashCount++;
        }

        // 氢键 / 疏水：直接调用 VinaScoring.PairParts 的五项分解（与打分同源）
        const float scanCutoff2 = 6.1f * 6.1f;    // 覆盖最远的一对疏水原子（半径和 4.4 + 1.5）
        int np = proteinAtoms.Count;
        for (int i = 0; i < nl; i++)
        {
            Vector3 pi = ligPos[i];
            XsType ti = ligTypes[i];
            float ri = VinaScoring.RadiusOf(ti);

            for (int j = 0; j < np; j++)
            {
                Atom pa = proteinAtoms[j];
                float dx = pi.x - pa.Pos.x;
                float dy = pi.y - pa.Pos.y;
                float dz = pi.z - pa.Pos.z;
                float r2 = dx * dx + dy * dy + dz * dz;
                if (r2 > scanCutoff2) continue;

                float r = Mathf.Sqrt(r2);
                float g1, g2, rep, hydro, hb;
                VinaScoring.PairParts(ti, pa.Type,
                                      r - (ri + VinaScoring.RadiusOf(pa.Type)),
                                      out g1, out g2, out rep, out hydro, out hb);

                if (r <= HbondMaxDistance && hb < HbondMinEnergy)
                {
                    Hbonds.Add(new HbondContact
                    {
                        LigandAtom = i,
                        ProteinAtom = j,
                        Distance = r,
                        Energy = hb,
                        Residue = pa.ResName + pa.ResSeq + "." + pa.Chain,
                    });
                }

                if (hydro < 0f) HydrophobicCount++;
            }
        }

        // 最强 = 能量最负；并列时用距离 / 残基名做确定性的次序（测试可复现）
        Hbonds.Sort((x, y) =>
        {
            int c = x.Energy.CompareTo(y.Energy);
            if (c != 0) return c;
            c = x.Distance.CompareTo(y.Distance);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Residue, y.Residue);
            if (c != 0) return c;
            c = x.ProteinAtom.CompareTo(y.ProteinAtom);
            if (c != 0) return c;
            return x.LigandAtom.CompareTo(y.LigandAtom);
        });

        // 氢键贡献 residue 聚合：按残基求和（同一残基多条氢键合并），取最强的前 3 个
        _byResidue.Clear();
        for (int i = 0; i < Hbonds.Count; i++)
        {
            HbondContact h = Hbonds[i];
            ResidueContribution rc;
            if (!_byResidue.TryGetValue(h.Residue, out rc))
                rc = new ResidueContribution { Residue = h.Residue, Energy = 0f, Count = 0 };
            rc.Energy += h.Energy;
            rc.Count += 1;
            _byResidue[h.Residue] = rc;
        }
        _residueList.Clear();
        foreach (KeyValuePair<string, ResidueContribution> kv in _byResidue) _residueList.Add(kv.Value);
        _residueList.Sort((a, b) =>
        {
            int c = a.Energy.CompareTo(b.Energy);
            if (c != 0) return c;
            return string.CompareOrdinal(a.Residue, b.Residue);
        });
        for (int i = 0; i < _residueList.Count && i < 3; i++) TopResidues.Add(_residueList[i]);

        // 只画最强的最多 8 条氢键；每条 8 个等距光点，两端各收 ~12%（并保证不插进原子球里）
        int nd = Mathf.Min(Hbonds.Count, MaxDrawnHbonds);
        for (int k = 0; k < nd; k++)
        {
            HbondContact h = Hbonds[k];
            Vector3 a = ligPos[h.LigandAtom];
            Vector3 b = proteinAtoms[h.ProteinAtom].Pos;
            float dist = Vector3.Distance(a, b);
            if (dist < 0.2f) continue;

            float t0 = Mathf.Max(EndTrim, (ligandRenderRadius + DotSphereMargin) / dist);
            float t1 = 1f - Mathf.Max(EndTrim, (proteinRenderRadius + DotSphereMargin) / dist);
            if (t0 > t1 - 0.05f) { t0 = EndTrim; t1 = 1f - EndTrim; }

            for (int q = 0; q < DotsPerHbond; q++)
            {
                float t = Mathf.Lerp(t0, t1, q / (float)(DotsPerHbond - 1));
                Dots.Add(Vector3.Lerp(a, b, t));
                DotSizes.Add(DotSize);
                DotColors.Add(DotColor);
            }
        }
    }
}
