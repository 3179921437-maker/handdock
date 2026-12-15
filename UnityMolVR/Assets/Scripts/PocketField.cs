using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// ============================================================================
//  口袋能量云：用"碳探针"在口袋周围逐点采样打分，把有利位置画成发光点。
//  这不是装饰——每个点的亮度就是它自己的 Vina 能量，所以云的形状
//  就是这张打分函数在这个口袋里"想要配体去哪儿"的地图。
//
//  只保留能量为负（有利）的点：这样云会贴着口袋内壁长，
//  而不是把蛋白内部也糊满。
// ============================================================================
public class PocketField : MonoBehaviour
{
    public GlowPoints Points;

    /// <summary>采样间距（Å）。0.9 Å 在 24 Å 见方的口袋里约 1.5 万个候选点。</summary>
    public float Spacing = 0.9f;

    /// <summary>采样半径（Å），以口袋中心为球心。</summary>
    public float Radius = 13.5f;

    /// <summary>只保留能量低于该值的点（kcal/mol，负数才有利）。</summary>
    public float Cutoff = -0.08f;

    /// <summary>到这个能量就算"满亮"。</summary>
    public float FullBrightEnergy = -0.45f;

    public XsType Probe = XsType.C_P;
    public int MaxPoints = 20000;

    public int PointCount { get; private set; }
    public float BuildMs { get; private set; }
    public float MinEnergy { get; private set; }
    public float MaxEnergy { get; private set; }

    public static string Log = "";

    readonly List<Vector3> _pos = new List<Vector3>(12000);
    readonly List<float> _size = new List<float>(12000);
    readonly List<Color> _col = new List<Color>(12000);

    public void Build(AtomGrid grid, Vector3 center)
    {
        if (grid == null) { Log = "没有网格，能量云跳过"; return; }

        var sw = Stopwatch.StartNew();
        _pos.Clear(); _size.Clear(); _col.Clear();

        int side = Mathf.CeilToInt(Radius / Spacing);
        int sampled = 0, kept = 0;
        MinEnergy = 0f; MaxEnergy = -999f;

        // 确定性抖动：打破规则格点的"棋盘感"，又保证每次构建结果一致
        float j = Spacing * 0.28f;

        for (int ix = -side; ix <= side; ix++)
        for (int iy = -side; iy <= side; iy++)
        for (int iz = -side; iz <= side; iz++)
        {
            var p = center + new Vector3(ix, iy, iz) * Spacing;
            if ((p - center).sqrMagnitude > Radius * Radius) continue;

            sampled++;
            float e = grid.ProbeEnergy(p, Probe);
            if (e >= Cutoff) continue;
            if (kept >= MaxPoints) continue;

            // 抖动只用来错开位置，能量仍是该点处的真值
            float h = Hash(ix, iy, iz);
            p += new Vector3((h - 0.5f) * j, (Hash(iy, iz, ix) - 0.5f) * j, (Hash(iz, ix, iy) - 0.5f) * j);

            float t = Mathf.Clamp01(e / (FullBrightEnergy == 0f ? -1f : FullBrightEnergy));
            _pos.Add(p);
            _size.Add(0.052f + 0.070f * t);
            _col.Add(Color.Lerp(new Color(0.10f, 0.42f, 0.55f), new Color(0.22f, 1.00f, 0.62f), t));

            if (kept == 0) { DebugMin = p; DebugMax = p; }
            else { DebugMin = Vector3.Min(DebugMin, p); DebugMax = Vector3.Max(DebugMax, p); }
            kept++;
            if (e < MinEnergy) MinEnergy = e;
            if (e > MaxEnergy) MaxEnergy = e;
        }
        sw.Stop();
        BuildMs = (float)sw.Elapsed.TotalMilliseconds;
        PointCount = kept;

        if (Points != null) Points.SetData(_pos, _size, _col);

        Log = "能量云 " + kept + "/" + sampled + " 点（" + Spacing + "Å 间距，" + BuildMs.ToString("F1") + " ms）"
              + "  e ∈ [" + MinEnergy.ToString("F2") + ", " + MaxEnergy.ToString("F2") + "]";
    }

    public Vector3 DebugMin, DebugMax;

    /// <summary>显隐切换，不重新采样</summary>
    public void SetVisible(bool on)
    {
        if (Points == null) return;
        if (on && _pos.Count > 0) Points.SetData(_pos, _size, _col);
        else Points.Clear();
    }

    static float Hash(int a, int b, int c)
    {
        unchecked
        {
            int h = a * 73856093 ^ b * 19349663 ^ c * 83492791;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h >> 8) & 0xFFFF) / 65535f;
        }
    }
}