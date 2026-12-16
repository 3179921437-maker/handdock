using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  对接控制器：把"人放配体 + 机器精修"的主循环做成可操作的东西
//
//  操作（桌面 / Unity Play，之后映射到手柄）：
//    鼠标左键拖动      —— 在垂直于视线的平面内平移配体
//    Shift+左键拖动    —— 绕配体中心旋转（右键已让给"转视角"，见 OrbitCamera）
//    滚轮              —— 沿视线方向推拉配体（Ctrl+滚轮＝相机缩放）
//    空格              —— 机器精修（局部坐标下降）
//    R                 —— 重置到起始位置
//
//  每帧都在算真实 Vina 打分，界面上的数字不是动画。
// ============================================================================

public class DockingController : MonoBehaviour
{
    [Header("场景引用")]
    public MoleculeRenderer ProteinRenderer;
    public MoleculeRenderer LigandRenderer;

    [Header("打分")]
    public float ScoreEveryNthFrame = 1f;

    // 数据
    Vector3[] _protPos; XsType[] _protTyp;
    Vector3[] _ligRest; XsType[] _ligTyp;
    AtomGrid _grid;

    // 配体当前位姿
    Vector3 _ligCenter;
    Vector3 _ligOffset = Vector3.zero;
    Quaternion _ligRot = Quaternion.identity;
    Vector3[] _ligCurrent;

    // 相机
    /// <summary>拾取用相机（由 DockingDemo.Build 指定；为空时退回 Camera.main）</summary>
    public Camera Cam;

    Camera _cam;

    // 逐原子能量贡献（Σ = CurrentScore），供能量上色与反馈使用
    float[] _contrib;
    /// <summary>五项分解：0 高斯1 1 高斯2 2 排斥 3 疏水 4 氢键（Σ = CurrentScore）</summary>
    public readonly float[] Terms = new float[5];
    public float[] AtomContrib { get { return _contrib; } }

    // 结果
    public float CurrentScore { get; private set; }
    public float BestScore { get; private set; }
    public int TestedPairs { get; private set; }
    public int RefineSteps { get; private set; }

    /// <summary>配体当前世界坐标（只读视图，用于测试与对账）</summary>
    public Vector3[] CurrentPositions { get { return _ligCurrent; } }
    public AtomGrid Grid { get { return _grid; } }
    public Vector3[] CrystalPositions { get { return _ligRest; } }
    public XsType[] LigandTypes3 { get { return _ligTyp; } }

    /// <summary>配体当前中心（世界坐标），供剖面/相机使用</summary>
    public Vector3 LigandCenter { get { return _ligCenter + _ligOffset; } }
    public Vector3 CrystalCenter { get { return _ligCenter; } }
    public Vector3 TranslationOffset { get { return _ligOffset; } }
    public Quaternion LigandRotation { get { return _ligRot; } }

    // 参考构象（晶体），用于 RMSD
    Vector3[] _ligCrystal;
    public bool HasCrystal { get; private set; }
    public float Rmsd { get; private set; }

    // 拖动状态
    bool _dragging;
    bool _rotating;
    /// <summary>VR 抓取状态（由 DockingVrInput 写入），用于配体抓取脉冲</summary>
    public bool VrGrabbing;
    /// <summary>正在按住配体（鼠标平移/旋转或 VR 抓取）——动画层据此做脉冲</summary>
    public bool IsHolding { get { return _dragging || _rotating || VrGrabbing; } }
    Vector3 _lastMouse;

    // 交互参数
    public float RotateDegPerPixel = 0.45f;

    public void Setup(Molecule protein, Molecule ligand, Molecule crystal)
    {
        _protPos = protein.Positions();
        _protTyp = protein.Types();
        _grid = new AtomGrid(_protPos, _protTyp);

        _ligRest = ligand.Positions();
        _ligTyp = ligand.Types();
        // 共价配体（6LU7 的 N3、6VXX 的 NAG）与蛋白之间有成键的一对原子：
        // 只把这一对标成"已连接"，其余接触照常打分 —— 玩家要是把配体压进蛋白，照样爆红。
        _grid.SetCovalentPairs(_ligRest, _ligTyp);
        _ligCurrent = new Vector3[_ligRest.Length];
        _contrib = new float[_ligRest.Length];
        Array.Copy(_ligRest, _ligCurrent, _ligRest.Length);

        _ligCenter = Molecule.CentroidOf(_ligRest);

        if (crystal != null && crystal.Atoms.Count == _ligTyp.Length)
        {
            _ligCrystal = crystal.Positions();
            HasCrystal = true;
        }

        BestScore = float.MaxValue;
        Recompute();
    }

    void Start()
    {
        _cam = Cam != null ? Cam : Camera.main;
    }

    void Update()
    {
        if (_grid == null) return;
        if (_cam == null) _cam = Cam != null ? Cam : Camera.main;
        if (_cam == null) return;

        HandleInput();
        Recompute();
    }

    // ------------------------------------------------------------------
    //  每帧用当前位姿重算真实分数
    // ------------------------------------------------------------------
    void Recompute()
    {
        // 把静止坐标先绕自身中心旋转，再平移到当前中心
        var c = _ligCenter;
        for (int i = 0; i < _ligRest.Length; i++)
            _ligCurrent[i] = c + _ligRot * (_ligRest[i] - c) + _ligOffset;

        CurrentScore = _grid.ScorePerAtom(_ligCurrent, _ligTyp, _contrib, Terms);
        TestedPairs = _grid.LastTestedPairs;
        if (CurrentScore < BestScore) BestScore = CurrentScore;

        // 关键：没有这一行，分数在变而画面上的配体一动不动
        if (LigandRenderer != null) LigandRenderer.SetPositions(_ligCurrent);

        if (HasCrystal)
        {
            // 刚性 RMSD（配体原子已按同一顺序对齐）
            float sum = 0f;
            for (int i = 0; i < _ligCurrent.Length; i++)
            {
                var d = _ligCurrent[i] - _ligCrystal[i];
                sum += d.sqrMagnitude;
            }
            Rmsd = Mathf.Sqrt(sum / _ligCurrent.Length);
        }
    }

    /// <summary>自动对接用：直接给定刚性位姿并重算（不做平滑，动画由调用方负责）</summary>
    public void SetPose(Vector3 offset, Quaternion rot)
    {
        _ligOffset = offset;
        _ligRot = rot;
        Recompute();
    }

    // ------------------------------------------------------------------
    //  输入
    // ------------------------------------------------------------------
    void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            _ligOffset = Vector3.zero;
            _ligRot = Quaternion.identity;
            BestScore = float.MaxValue;
            RefineSteps = 0;
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            Refine(30);
            return;
        }

        var m = Input.mousePosition;

        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // 左键＝平移配体；按住 Shift 时左键改成旋转配体（右键让给轨道相机）
        if (Input.GetMouseButtonDown(0) && !shift) { _dragging = true; _lastMouse = m; }
        if (Input.GetMouseButtonUp(0)) _dragging = false;

        if (Input.GetMouseButtonDown(0) && shift) { _rotating = true; _lastMouse = m; }
        if (Input.GetMouseButtonUp(0) || !shift) _rotating = false;

        if (_dragging)
        {
            var d = m - _lastMouse;
            // 平移速度随相机距离缩放，保证"拖动一个像素 = 屏幕上一个像素"
            float scale = WorldPerPixel();
            var right = _cam.transform.right;
            var up = _cam.transform.up;
            _ligOffset += (right * d.x + up * d.y) * scale;
            _lastMouse = m;
        }

        if (_rotating)
        {
            var d = m - _lastMouse;
            var axisY = _cam.transform.up;
            var axisX = _cam.transform.right;
            _ligRot = Quaternion.AngleAxis(-d.x * RotateDegPerPixel, axisY) * _ligRot;
            _ligRot = Quaternion.AngleAxis(d.y * RotateDegPerPixel, axisX) * _ligRot;
            _lastMouse = m;
        }

        float scroll = Input.mouseScrollDelta.y;
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if (Mathf.Abs(scroll) > 0.01f && !ctrl)
        {
            _ligOffset += _cam.transform.forward * (-scroll * WorldPerPixel() * 12f);
        }
    }

    /// <summary>屏幕一个像素对应配体所在深度的多少世界单位</summary>
    float WorldPerPixel()
    {
        float dist = Vector3.Distance(_cam.transform.position, _ligCenter + _ligOffset);
        float halfFov = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float worldHeight = 2f * dist * Mathf.Tan(halfFov);
        return worldHeight / Mathf.Max(1, Screen.height);
    }

    // ------------------------------------------------------------------
    //  对外小接口：给自动化测试 / 未来的手柄脚本用
    // ------------------------------------------------------------------
    public void MoveBy(Vector3 delta) { _ligOffset += delta; Recompute(); }

    public void RotateBy(Quaternion q) { _ligRot = q * _ligRot; Recompute(); }

    public void ResetToCrystal()
    {
        _ligOffset = Vector3.zero;
        _ligRot = Quaternion.identity;
        BestScore = float.MaxValue;
        RefineSteps = 0;
        Recompute();
    }

    // ------------------------------------------------------------------
    //  机器精修：完整刚体局部优化（Vina 的 refinement 也是刚体的）
    //
    //  每次迭代同时尝试两类扰动，取最优：
    //    · 6 个平移方向（±x ±y ±z）
    //    · 6 个旋转方向（绕 x/y/z 各正负一个角度步）
    //  步长/角步都随无改进减半，收到 <0.02 Å / <0.3° 停。
    //
    //  注意：这是**局部**优化。它的能力边界正是我们要展示的东西 ——
    //  在局部极小附近它很强，跳不出错误的口袋/朝向。
    // ------------------------------------------------------------------
    public int RefineEvaluations { get; private set; }

    public void Refine(int steps)
    {
        RefineEvaluations = 0;
        Vector3[] buf = new Vector3[_ligCurrent.Length];
        float step = 0.55f;
        float angStep = 8f;            // 度
        float best = _grid.Score(_ligCurrent, _ligTyp);

        // 以配体当前几何中心为旋转中心做刚体转动
        Func<Vector3[], Quaternion, Vector3, Vector3[]> xform =
            (src, q, pivot) =>
            {
                for (int i = 0; i < src.Length; i++)
                    buf[i] = pivot + q * (src[i] - pivot);
                return buf;
            };

        for (int s = 0; s < steps; s++)
        {
            bool improved = false;

            // --- 平移 ---
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var delta = Vector3.zero;
                    delta[axis] = step * sign;
                    for (int i = 0; i < _ligCurrent.Length; i++) buf[i] = _ligCurrent[i] + delta;
                    float e = _grid.Score(buf, _ligTyp);
                    RefineEvaluations++;
                    if (e < best - 1e-4f)
                    {
                        best = e;
                        _ligOffset += delta;
                        Array.Copy(buf, _ligCurrent, buf.Length);
                        improved = true;
                    }
                }
            }

            // --- 旋转（绕世界轴，以当前质心为支点）---
            Vector3 pivot = _ligCenter + _ligOffset;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var ax = Vector3.zero;
                    ax[axis] = 1f;
                    var q = Quaternion.AngleAxis(angStep * sign, ax);
                    var cand = xform(_ligCurrent, q, pivot);
                    float e = _grid.Score(cand, _ligTyp);
                    RefineEvaluations++;
                    if (e < best - 1e-4f)
                    {
                        best = e;
                        _ligRot = q * _ligRot;
                        Array.Copy(cand, _ligCurrent, cand.Length);
                        improved = true;
                    }
                }
            }

            RefineSteps++;
            if (!improved) { step *= 0.5f; angStep *= 0.5f; }
            if (step < 0.02f && angStep < 0.3f) break;
        }
        Recompute();
    }
}
