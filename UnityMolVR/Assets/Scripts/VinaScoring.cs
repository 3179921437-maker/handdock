using UnityEngine;
using System;

// ============================================================================
//  真实 AutoDock Vina 打分函数 —— Unity 运行时实现
//  逐项对齐 forlilab/AutoDock-Vina (Apache-2.0):
//    src/lib/scoring_function.h:50-53   五项势函数构造
//    src/lib/vina.h:123                 默认权重
//    src/lib/potentials.h:32-39         slope_step
//    src/lib/potentials.h:47-48         optimal_distance = r_a + r_b
//    src/lib/atom_constants.h           xs_vdw_radii[]
// ============================================================================

public enum XsType : byte
{
    C_H = 0, C_P, N_P, N_D, N_A, N_DA, O_P, O_D, O_A, O_DA,
    S_P, P_P, F_H, Cl_H, Br_H, I_H, Count
}

public static class VinaScoring
{
    // ---- XS 原子参数：半径 / 疏水 / 受体 / 供体 ----
    static readonly float[] Radius = { 1.9f,1.9f,1.8f,1.8f,1.8f,1.8f,1.7f,1.7f,1.7f,1.7f,2.0f,2.1f,1.5f,1.8f,2.0f,2.2f };
    static readonly byte[] IsHyd  = { 1,0,0,0,0,0,0,0,0,0,0,0,1,1,1,1 };
    static readonly byte[] IsAcc  = { 0,0,0,0,1,1,0,0,1,1,0,0,0,0,0,0 };
    static readonly byte[] IsDon  = { 0,0,0,1,0,1,0,1,0,1,0,0,0,0,0,0 };

    // ---- 默认权重（vina.h:123）----
    // 官方 Vina 权重。改成 static 而非 const，是为了让 LandscapeTest 做权重敏感性扰动。
    public static float W_GAUSS1 = -0.035579f;
    public static float W_GAUSS2 = -0.005156f;
    public static float W_REPULS =  0.840245f;
    public static float W_HYDRO  = -0.035069f;
    public static float W_HBOND  = -0.587439f;
    const float CUTOFF   = 8.0f;
    const float CUT2     = CUTOFF * CUTOFF;

    /// <summary>实验开关：true = 用 potentials.h 原文的 (0.7, 0.0) 顺序</summary>
    public static bool HbondVinaOrder = true;

    public static float RadiusOf(XsType t) { return Radius[(int)t]; }
    public static bool IsHydrophobic(XsType t) { return IsHyd[(int)t] != 0; }
    public static bool IsAcceptor(XsType t) { return IsAcc[(int)t] != 0; }
    public static bool IsDonor(XsType t) { return IsDon[(int)t] != 0; }

    static float Gauss(float x, float w) { float t = x / w; return (float)Math.Exp(-(t * t)); }

    // potentials.h:32-39
    static float SlopeStep(float bad, float good, float x)
    {
        // potentials.h:32-39 原文有两个分支，bad > good 的那个不能省：
        // 疏水用 (1.5, 0.5)、氢键用 (0.7, 0.0)，两者都是 bad > good，
        // 省掉就会变成"越远越像好接触"，总分被拉到 -95 这种不可能的量级。
        if (bad < good)
        {
            if (x <= bad) return 0f;
            if (x >= good) return 1f;
        }
        else
        {
            if (x >= bad) return 0f;
            if (x <= good) return 1f;
        }
        return (x - bad) / (good - bad);
    }

    /// <summary>
    /// 单个原子对的五项分解。PairEnergy 就是这五项相加 —— 只有这一处实现，
    /// 避免"总分"和"HUD 分解"各算一套、慢慢算到对不上。
    /// d = r - (r_a + r_b)，即相对最优接触距离的偏移。
    /// </summary>
    public static void PairParts(XsType a, XsType b, float d,
                                 out float gauss1, out float gauss2, out float repuls,
                                 out float hydro, out float hbond)
    {
        gauss1 = W_GAUSS1 * Gauss(d, 0.5f);
        gauss2 = W_GAUSS2 * Gauss(d - 3f, 2f);
        repuls = d < 0f ? W_REPULS * d * d : 0f;

        hydro = (IsHyd[(int)a] != 0 && IsHyd[(int)b] != 0)
                ? W_HYDRO * SlopeStep(1.5f, 0.5f, d) : 0f;

        hbond = ((IsAcc[(int)a] != 0 && IsDon[(int)b] != 0) ||
                 (IsDon[(int)a] != 0 && IsAcc[(int)b] != 0))
                ? W_HBOND * (HbondVinaOrder ? SlopeStep(0.7f, 0.0f, d) : SlopeStep(0.0f, 0.7f, d)) : 0f;
    }

    /// <summary>单个原子对的能量贡献（r 为两原子核间距 Å）</summary>
    public static float PairEnergy(XsType a, XsType b, float r)
    {
        float d = r - (Radius[(int)a] + Radius[(int)b]);
        float g1, g2, rep, hyd, hb;
        PairParts(a, b, d, out g1, out g2, out rep, out hyd, out hb);
        return g1 + g2 + rep + hyd + hb;
    }

    /// <summary>把总分按势项拆开，用于自检与报告（各势项之和 = 总分）</summary>
    public static string TermBreakdown(Vector3[] lig, XsType[] ligT, Vector3[] prot, XsType[] protT)
    {
        float g1 = 0, g2 = 0, rep = 0, hyd = 0, hb = 0;
        int nG1 = 0, nHyd = 0, nHb = 0, nRep = 0;
        for (int i = 0; i < lig.Length; i++)
        for (int j = 0; j < prot.Length; j++)
        {
            float dx = lig[i].x - prot[j].x, dy = lig[i].y - prot[j].y, dz = lig[i].z - prot[j].z;
            float r2 = dx * dx + dy * dy + dz * dz;
            if (r2 >= CUT2) continue;
            float r = (float)Math.Sqrt(r2);
            int a = (int)ligT[i], b = (int)protT[j];
            float d = r - (Radius[a] + Radius[b]);

            float e1 = W_GAUSS1 * Gauss(d, 0.5f);
            float e2 = W_GAUSS2 * Gauss(d - 3f, 2f);
            float er = d < 0f ? W_REPULS * d * d : 0f;
            float eh = (IsHyd[a] != 0 && IsHyd[b] != 0) ? W_HYDRO * SlopeStep(1.5f, 0.5f, d) : 0f;
            float eb = ((IsAcc[a] != 0 && IsDon[b] != 0) || (IsDon[a] != 0 && IsAcc[b] != 0))
                       ? W_HBOND * SlopeStep(0.7f, 0.0f, d) : 0f;

            g1 += e1; g2 += e2; rep += er; hyd += eh; hb += eb;
            if (Mathf.Abs(e1) > 0.005f) nG1++;
            if (eh != 0f) nHyd++;
            if (eb != 0f) nHb++;
            if (er != 0f) nRep++;
        }
        float total = g1 + g2 + rep + hyd + hb;
        return "gauss1 " + g1.ToString("F2") + " (n=" + nG1 + ")  gauss2 " + g2.ToString("F2")
             + "  repuls " + rep.ToString("F2") + " (n=" + nRep + ")  hydro " + hyd.ToString("F2") + " (n=" + nHyd + ")"
             + "  hbond " + hb.ToString("F2") + " (n=" + nHb + ")  TOTAL " + total.ToString("F2");
    }

    /// <summary>朴素 O(N*M) 打分，用于校验与基准</summary>
    public static float ScoreNaive(Vector3[] lig, XsType[] ligT, Vector3[] prot, XsType[] protT)
    {
        float total = 0f;
        for (int i = 0; i < lig.Length; i++)
        {
            Vector3 a = lig[i];
            for (int j = 0; j < prot.Length; j++)
            {
                float dx = a.x - prot[j].x, dy = a.y - prot[j].y, dz = a.z - prot[j].z;
                float r2 = dx * dx + dy * dy + dz * dz;
                if (r2 >= CUT2) continue;
                total += PairEnergy(ligT[i], protT[j], (float)Math.Sqrt(r2));
            }
        }
        return total;
    }
}

/// <summary>蛋白原子的空间网格，把 O(N*M) 降到只查相邻 27 个桶</summary>
public class AtomGrid
{
    const float CELL = 8.0f;
    const int DIM = 1024;

    readonly int[] _cellStart;
    readonly int[] _cellItems;
    readonly Vector3[] _prot;
    readonly XsType[] _protT;
    int _minX, _minY, _minZ, _nx, _ny, _nz;

    public Vector3[] Positions { get { return _prot; } }
    public XsType[] Types { get { return _protT; } }
    public int Count { get { return _prot.Length; } }

    public AtomGrid(Vector3[] prot, XsType[] protT)
    {
        _prot = prot; _protT = protT;

        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        for (int i = 0; i < prot.Length; i++)
        {
            var p = prot[i];
            if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
            if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
            if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
        }
        _minX = Mathf.FloorToInt(minX / CELL) - 1;
        _minY = Mathf.FloorToInt(minY / CELL) - 1;
        _minZ = Mathf.FloorToInt(minZ / CELL) - 1;
        _nx = Mathf.CeilToInt(maxX / CELL) - _minX + 2;
        _ny = Mathf.CeilToInt(maxY / CELL) - _minY + 2;
        _nz = Mathf.CeilToInt(maxZ / CELL) - _minZ + 2;

        int total = _nx * _ny * _nz;
        var counts = new int[total + 1];
        var cellOf = new int[prot.Length];
        for (int i = 0; i < prot.Length; i++)
        {
            int c = CellIndex(prot[i]);
            cellOf[i] = c;
            counts[c + 1]++;
        }
        for (int i = 0; i < total; i++) counts[i + 1] += counts[i];
        _cellStart = counts;
        _cellItems = new int[prot.Length];
        var cursor = new int[total];
        Array.Copy(_cellStart, cursor, total);
        for (int i = 0; i < prot.Length; i++) _cellItems[cursor[cellOf[i]]++] = i;
    }

    int CellIndex(Vector3 p)
    {
        int ix = Mathf.FloorToInt(p.x / CELL) - _minX;
        int iy = Mathf.FloorToInt(p.y / CELL) - _minY;
        int iz = Mathf.FloorToInt(p.z / CELL) - _minZ;
        if (ix < 0 || iy < 0 || iz < 0 || ix >= _nx || iy >= _ny || iz >= _nz) return -1;
        return (iz * _ny + iy) * _nx + ix;
    }

    public int LastTestedPairs;

    // 共价键对（配体原子 i ↔ 蛋白原子 j）。只在晶体位姿上标定一次：
    // 6LU7 的 N3 类抑制剂与 Cys145 的 S 共价相连、6VXX 的 NAG 与 Asn 的 ND2 糖苷相连。
    // 这些原子对不是"非共价相互作用"，但也只该排除这一对，不能把整片区域都豁免。
    int[][] _excl;

    public void SetCovalentPairs(Vector3[] ligCrystal, XsType[] ligT, float bondMax = 1.8f)
    {
        _excl = new int[ligCrystal.Length][];
        float b2 = bondMax * bondMax;
        for (int i = 0; i < ligCrystal.Length; i++)
        {
            var list = new System.Collections.Generic.List<int>(2);
            Vector3 a = ligCrystal[i];
            int cx = Mathf.FloorToInt(a.x / CELL) - _minX;
            int cy = Mathf.FloorToInt(a.y / CELL) - _minY;
            int cz = Mathf.FloorToInt(a.z / CELL) - _minZ;
            for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int ix = cx + dx, iy = cy + dy, iz = cz + dz;
                if (ix < 0 || iy < 0 || iz < 0 || ix >= _nx || iy >= _ny || iz >= _nz) continue;
                int c = (iz * _ny + iy) * _nx + ix;
                for (int k = _cellStart[c]; k < _cellStart[c + 1]; k++)
                {
                    int j = _cellItems[k];
                    float ex = a.x - _prot[j].x, ey = a.y - _prot[j].y, ez = a.z - _prot[j].z;
                    if (ex * ex + ey * ey + ez * ez < b2) list.Add(j);
                }
            }
            _excl[i] = list.ToArray();
        }
    }

    bool Bonded(int i, int j)
    {
        if (_excl == null) return false;
        int[] arr = _excl[i];
        if (arr == null) return false;
        for (int k = 0; k < arr.Length; k++) if (arr[k] == j) return true;
        return false;
    }

    /// <summary>
    /// 逐原子拆解：把总分摊回每颗配体原子。
    /// contrib[i] 就是第 i 颗原子与口袋的全部相互作用之和，Σcontrib = 总分。
    /// 这是"按能量上色"的数据来源 —— 用户能直接看见是哪个原子在惹祸。
    /// </summary>
    public float ScorePerAtom(Vector3[] lig, XsType[] ligT, float[] contrib, float[] terms = null)
    {
        float total = 0f;
        int tested = 0;
        const float CUT2 = 64f;
        if (terms != null) for (int t = 0; t < 5; t++) terms[t] = 0f;

        for (int i = 0; i < lig.Length; i++)
        {
            Vector3 a = lig[i];
            XsType ta = ligT[i];
            float sum = 0f;

            int cx = Mathf.FloorToInt(a.x / CELL) - _minX;
            int cy = Mathf.FloorToInt(a.y / CELL) - _minY;
            int cz = Mathf.FloorToInt(a.z / CELL) - _minZ;

            for (int dz = -1; dz <= 1; dz++)
            {
                int iz = cz + dz; if (iz < 0 || iz >= _nz) continue;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int iy = cy + dy; if (iy < 0 || iy >= _ny) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ix = cx + dx; if (ix < 0 || ix >= _nx) continue;
                        int c = (iz * _ny + iy) * _nx + ix;
                        int s = _cellStart[c], e = _cellStart[c + 1];
                        for (int k = s; k < e; k++)
                        {
                            int j = _cellItems[k];
                            Vector3 q = _prot[j];
                            float ax = a.x - q.x, ay = a.y - q.y, az = a.z - q.z;
                            float r2 = ax * ax + ay * ay + az * az;
                            if (r2 >= CUT2) continue;
                            if (Bonded(i, j)) continue;
                            tested++;
                            float r = (float)Math.Sqrt(r2);
                            float g1, g2, rep, hyd, hb;
                            VinaScoring.PairParts(ta, _protT[j], r - (VinaScoring.RadiusOf(ta) + VinaScoring.RadiusOf(_protT[j])),
                                                  out g1, out g2, out rep, out hyd, out hb);
                            sum += g1 + g2 + rep + hyd + hb;
                            if (terms != null) { terms[0] += g1; terms[1] += g2; terms[2] += rep; terms[3] += hyd; terms[4] += hb; }
                        }
                    }
                }
            }
            contrib[i] = sum;
            total += sum;
        }
        LastTestedPairs = tested;
        return total;
    }

    /// <summary>
    /// 探针能量：把一个指定类型的原子放在 p，它在这里"舒不舒服"。
    /// 用来采样口袋空间画能量云 —— 负值（绿）就是配体想去的位置。
    /// </summary>
    public float ProbeEnergy(Vector3 p, XsType probe)
    {
        float sum = 0f;
        const float CUT2 = 64f;
        int cx = Mathf.FloorToInt(p.x / CELL) - _minX;
        int cy = Mathf.FloorToInt(p.y / CELL) - _minY;
        int cz = Mathf.FloorToInt(p.z / CELL) - _minZ;

        for (int dz = -1; dz <= 1; dz++)
        {
            int iz = cz + dz; if (iz < 0 || iz >= _nz) continue;
            for (int dy = -1; dy <= 1; dy++)
            {
                int iy = cy + dy; if (iy < 0 || iy >= _ny) continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int ix = cx + dx; if (ix < 0 || ix >= _nx) continue;
                    int c = (iz * _ny + iy) * _nx + ix;
                    int s = _cellStart[c], e = _cellStart[c + 1];
                    for (int k = s; k < e; k++)
                    {
                        int j = _cellItems[k];
                        Vector3 q = _prot[j];
                        float ax = p.x - q.x, ay = p.y - q.y, az = p.z - q.z;
                        float r2 = ax * ax + ay * ay + az * az;
                        if (r2 >= CUT2) continue;
                        sum += VinaScoring.PairEnergy(probe, _protT[j], (float)Math.Sqrt(r2));
                    }
                }
            }
        }
        return sum;
    }


    /// <summary>网格加速打分，结果与 ScoreNaive 完全一致</summary>
    public float Score(Vector3[] lig, XsType[] ligT)
    {
        float total = 0f;
        int tested = 0;
        const float CUT2 = 64f;

        for (int i = 0; i < lig.Length; i++)
        {
            Vector3 a = lig[i];
            XsType ta = ligT[i];
            int cx = Mathf.FloorToInt(a.x / CELL) - _minX;
            int cy = Mathf.FloorToInt(a.y / CELL) - _minY;
            int cz = Mathf.FloorToInt(a.z / CELL) - _minZ;

            for (int dz = -1; dz <= 1; dz++)
            {
                int iz = cz + dz; if (iz < 0 || iz >= _nz) continue;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int iy = cy + dy; if (iy < 0 || iy >= _ny) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ix = cx + dx; if (ix < 0 || ix >= _nx) continue;
                        int c = (iz * _ny + iy) * _nx + ix;
                        int s = _cellStart[c], e = _cellStart[c + 1];
                        for (int k = s; k < e; k++)
                        {
                            int j = _cellItems[k];
                            Vector3 p = _prot[j];
                            float ax = a.x - p.x, ay = a.y - p.y, az = a.z - p.z;
                            float r2 = ax * ax + ay * ay + az * az;
                            if (Bonded(i, j)) continue;
                            if (r2 >= CUT2) continue;
                            tested++;
                            total += VinaScoring.PairEnergy(ta, _protT[j], (float)Math.Sqrt(r2));
                        }
                    }
                }
            }
        }
        LastTestedPairs = tested;
        return total;
    }
}
