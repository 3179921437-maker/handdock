using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  把"打分"翻译成"看得见的东西"：
//    · 配体每颗原子按自己那份能量上色（好=绿，无接触=钢蓝，撞=红）
//    · 撞得最狠的几颗原子冒出橙红火花，越狠越大
//    · 顺手把撞击强度推给音效层
//  颜色取的是 Σcontrib 之前的逐原子分量，所以和 HUD 上的总分是同一套数字，
//  不存在"动画在骗人"的问题。
// ============================================================================
public class EnergyView : MonoBehaviour
{
    public DockingController Controller;
    public MoleculeRenderer Ligand;
    public GlowPoints Sparks;
    public EnergyAudio Audio;

    public bool ColorByEnergy = true;

    /// <summary>总开关（关掉后原子恢复元素本色，用于对比调试）</summary>
    public bool Enabled = true;

    /// <summary>
    /// 配体的常驻底光（青蓝）。没有它的话，配体在满屏灰白蛋白球里就是"又一组小球"，
    /// 玩家看不出哪个才是要拖的东西——这是可用性问题，不是审美问题。
    /// 与按能量算出来的红/绿光叠加，弱接触时也能一眼认出配体。
    /// </summary>
    public Color LigandBaseGlow = new Color(0.015f, 0.045f, 0.075f);

    /// <summary>
    /// 配体的身份色。满屏灰白蛋白球里，玩家必须先认出"哪一坨是要拖的东西"，
    /// 这是可用性不是审美。做法是给配体底色掺一层固定青色，再叠能量热度——
    /// 元素色（氧红/氮蓝）仍然透得出来，只是整体偏青。
    /// </summary>
    public Color LigandTint = new Color(0.26f, 0.86f, 1.00f);
    public float LigandTintAmount = 0.45f;

    /// <summary>能量到多少算"满分好接触"（kcal/mol，负数为好）</summary>
    public float GoodFull = -2.0f;

    /// <summary>逐原子贡献超过这个值算一次撞击</summary>
    public float ClashThreshold = 1.0f;

    public int MaxSparks = 16;

    public int ClashCount { get; private set; }
    public float PeakClash { get; private set; }

    public static string InitLog = "";

    static readonly Color Neutral = new Color(0.62f, 0.68f, 0.78f);
    static readonly Color Good = new Color(0.16f, 1.00f, 0.52f);
    static readonly Color GoodDeep = new Color(0.05f, 0.95f, 0.75f);
    static readonly Color Bad = new Color(1.00f, 0.20f, 0.10f);

    Color[] _colors = new Color[0];
    Color[] _glow = new Color[0];
    float[] _smooth = new float[0];

    readonly List<Vector3> _sp = new List<Vector3>(64);
    readonly List<float> _ss = new List<float>(64);
    readonly List<Color> _sc = new List<Color>(64);

    static readonly List<int> _hitIdx = new List<int>(256);

    float _t;
    float _lastBest = float.PositiveInfinity;

    public void Refresh(float dt)
    {
        if (Controller == null || Ligand == null) return;
        var e = Controller.AtomContrib;
        if (e == null || e.Length == 0) return;

        if (_colors.Length != e.Length)
        {
            _colors = new Color[e.Length];
            _glow = new Color[e.Length];
            _smooth = new float[e.Length];
        }

        var baseCol = Ligand.BaseColors;
        float k = dt > 0f ? Mathf.Clamp01(dt * 16f) : 1f;
        ClashCount = 0;
        PeakClash = 0f;

        for (int i = 0; i < e.Length; i++)
        {
            float v = e[i];
            _smooth[i] = Mathf.Lerp(_smooth[i], v, k);

            if (v > ClashThreshold)
            {
                ClashCount++;
                if (v > PeakClash) PeakClash = v;
            }
            var c = Ramp(_smooth[i]);
            // 热度 = 相互作用强度；只在明显有相互作用时才染色，弱接触保留元素本色，
            // 否则整瓶药都糊成一片钢蓝，反而看不出谁是哪个原子。
            float heat = Mathf.Clamp01(Mathf.Abs(_smooth[i]) / 1.6f);
            Color bc = (baseCol != null && i < baseCol.Length) ? baseCol[i] : c;
            // 身份色：先把元素色往青里拉，让配体在一堆灰白球里能被一眼认出；
            // 再叠能量热度。顺序不能反——先染热度会把"这是配体"的信息盖掉。
            bc = Color.Lerp(bc, LigandTint, LigandTintAmount);
            // 只染到 45%：满额染色会把整瓶药糊成同一种绿，
            // 分不出哪个是氧、哪个是碳，也看不出球与球的分界。
            _colors[i] = Color.Lerp(bc, c, 0.45f * heat);

            // 强度：好接触 = 绿光，撞 = 红光，没接触 = 不发光。
            // 原子本身仍保留元素色，发光只是"透出来"的一层。
            // 上限刻意压得很低（0.28/0.55）：配体在正确姿态下每颗原子都"接触良好"，
            // 满强度自发光会把整瓶药顶成一块发白的薄荷色橡皮泥——元素色、球与球的
            // 分界全部消失，反而比不加还难读。绿光只做一层"透亮"的暗示。
            float w = _smooth[i] < 0f
                ? Mathf.Clamp01(-_smooth[i] / 0.8f) * 0.28f
                : Mathf.Clamp01(_smooth[i] / 1.5f) * 0.55f;
            _glow[i] = new Color(c.r * w, c.g * w, c.b * w, 1f) + LigandBaseGlow;
        }

        if (Enabled) { Ligand.SetColors(_colors); Ligand.SetGlowColors(_glow); }
        else { Ligand.SetColors(null); Ligand.SetGlowColors(null); }

        _t += dt;
        BuildSparks();
        ReportAudio();
    }

    /// <summary>能量 → 颜色。负能量越深越绿，正能量越深越红，零附近是钢蓝。</summary>
    public Color Ramp(float v)
    {
        if (v >= 0f)
        {
            float t = Mathf.Clamp01(v / 3f);
            return Color.Lerp(Neutral, Bad, Mathf.Pow(t, 0.7f));
        }
        float g = Mathf.Clamp01(v / (GoodFull == 0f ? -2f : GoodFull));
        var deep = Color.Lerp(Neutral, Good, g);
        // 极好的接触再往青里偏一点，和"中等好"区分开
        return Color.Lerp(deep, GoodDeep, Mathf.Clamp01((g - 0.7f) / 0.3f));
    }

    void BuildSparks()
    {
        _sp.Clear(); _ss.Clear(); _sc.Clear();
        if (Sparks == null) return;

        var e = Controller.AtomContrib;
        var p = Controller.CurrentPositions;
        if (e == null || p == null) return;

        _hitIdx.Clear();
        for (int i = 0; i < e.Length; i++)
            if (e[i] > ClashThreshold) _hitIdx.Add(i);

        if (_hitIdx.Count > MaxSparks)
            _hitIdx.Sort((a, b) => e[b].CompareTo(e[a]));

        int n = Mathf.Min(_hitIdx.Count, MaxSparks);
        float pulse = 0.78f + 0.30f * Mathf.Sin(_t * 11f);
        for (int k = 0; k < n; k++)
        {
            int i = _hitIdx[k];
            float v = e[i];
            _sp.Add(p[i]);
            _ss.Add((0.085f + 0.022f * Mathf.Min(v, 7f)) * pulse);
            _sc.Add(new Color(1.0f, 0.34f, 0.12f, 1f));
        }
        Sparks.SetData(_sp, _ss, _sc);
    }

    void ReportAudio()
    {
        if (Audio == null) return;

        // 靠近音：只有按住配体时发声，音调随 RMSD 由低到高（越对越高频）。
        // 没在操作时 active=false → 立即静音，不再有常驻底噪。
        Audio.SetProximity(Controller.Rmsd, Controller.IsHolding, ClashCount, PeakClash);

        // 新纪录：第一次打分不算，之后每次明显改善才"叮"一下
        float best = Controller.BestScore;
        if (float.IsPositiveInfinity(_lastBest) || float.IsNaN(_lastBest))
        {
            _lastBest = best;
        }
        else if (best < _lastBest - 0.5f)
        {
            float gain = Mathf.Clamp(_lastBest - best, 0f, 12f);
            Audio.Ding(gain);
            _lastBest = best;
        }
        else if (best > _lastBest + 0.001f)
        {
            _lastBest = Mathf.Min(_lastBest, best);
        }
    }
}
