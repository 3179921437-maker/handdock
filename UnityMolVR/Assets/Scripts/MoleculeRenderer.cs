using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  GPU Instancing 分子渲染器
//  一次性提交成千上万个原子球（分块 DrawMeshInstanced，每块 1023 个）
//  球体网格程序化生成（20 面体细分一次 = 80 三角），不依赖任何外部资源
//
//  每个原子有自己的位置、半径和颜色（_Color 走 instancing buffer），
//  所以「按能量给单个原子上色」不需要拆 draw call。
// ============================================================================

public class MoleculeRenderer : MonoBehaviour
{
    [Header("外观")]
    public float AtomScale = 0.30f;        // 球半径 = vdW 半径 × 该系数（视觉用）
    public bool ShowHydrogens = false;

    Mesh _sphereMesh;
    Mesh _cylMesh;
    Material _mat;
    MaterialPropertyBlock _mpb;

    // 逐原子数据
    Vector3[] _pos;        // 世界坐标
    float[] _radius;       // 世界半径
    Color[] _colors;       // 逐原子颜色
    Color[] _baseColors;   // 元素本来的颜色（能量上色后可还原）
    Matrix4x4[] _mats;

    // 复用的上传缓冲，避免每帧 new
    Vector4[] _colorChunk = new Vector4[1023];
    Vector4[] _glowChunk = new Vector4[1023];
    Vector4[] _revealChunk = new Vector4[1023];
    Matrix4x4[] _matChunk = new Matrix4x4[1023];
    float[] _revealDelay;   // 每原子入场延迟（秒），给 shader 的 _Reveal.x

    /// <summary>配体"抓取脉冲 / 判分弹跳"用的纯视觉缩放（不改真实坐标）</summary>
    public float VisualScale = 1f;

    public int AtomCount { get { return _pos == null ? 0 : _pos.Length; } }
    /// <summary>绘制用相机（由 DockingDemo.Build 指定；为空时退回 Camera.main）</summary>
    public Camera Cam;

    public int DrawCallsThisFrame;

    static readonly Dictionary<char, Color32> ElementColor = new Dictionary<char, Color32>
    {
        { 'C', new Color32(0x9E,0x9E,0x9E,0xFF) },   // 碳 灰
        { 'N', new Color32(0x30,0x5A,0xE0,0xFF) },   // 氮 蓝
        { 'O', new Color32(0xE8,0x3A,0x3A,0xFF) },   // 氧 红
        { 'S', new Color32(0xE8,0xC0,0x30,0xFF) },   // 硫 黄
        { 'P', new Color32(0xE8,0x82,0x28,0xFF) },   // 磷 橙
        { 'F', new Color32(0x38,0xC8,0x38,0xFF) },
        { 'H', new Color32(0xE8,0xE8,0xE8,0xFF) },
    };

    public static Color32 ColorOf(char e)
    {
        Color32 c;
        return ElementColor.TryGetValue(char.ToUpperInvariant(e), out c) ? c : new Color32(0xB0,0x60,0xD0,0xFF);
    }

    void Awake() { EnsureInit(); }

    public static string InitLog = "";

    /// <summary>幂等初始化。AddComponent 在 batchmode 下不保证走 Awake，所以外部也调。</summary>
    public void EnsureInit()
    {
        if (_mat != null && _sphereMesh != null) return;
        DebugFlags.Parse();
        _sphereMesh = MakeIcosphere(1f, 1);
        _cylMesh = MakeCylinder(1f, 1f, 8);

        string[] candidates = {
            "MolViz/AtomInstanced",
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Standard",
            "Diffuse",
            "Hidden/Internal-Colored",
            "Sprites/Default",
            "Unlit/Color"
        };
        // 优先用 Resources 里的材质资产：它的 shader 一定被打进包，
        // 而 Shader.Find("MolViz/...") 在没有资产引用时会被构建剔除（编辑器里却找得到）。
        var resMat = Resources.Load<Material>("MolVizAtom");
        // 必须 clone：蛋白和配体是两个 MoleculeRenderer，共用同一个 Material 资产时，
        // 蛋白 SetClip/SetFocus 写的 _ClipOn/_FocusOn 会一起作用到配体身上——
        // 结果配体正面被剖面切掉，只剩球内壁的暗面，看上去就是几个"大黑球"。
        if (!DebugFlags.PlainMat && resMat != null && resMat.shader != null && resMat.shader.isSupported)
            _mat = new Material(resMat) { enableInstancing = true };

        Shader sh = null;
        var found = new List<string>();
        if (DebugFlags.PlainMat) { candidates = new[] { "Unlit/Color" }; }
        foreach (var c in candidates)
        {
            var s2 = Shader.Find(c);
            if (s2 != null) { found.Add(c); if (sh == null) sh = s2; }
        }
        InitLog = "shaders found: [" + string.Join(", ", found.ToArray()) + "]  chosen: " + (sh != null ? sh.name : "NONE");
        if (_mat == null && sh != null) _mat = new Material(sh) { enableInstancing = true };
        if (_mat == null)
        {
            // 最后兜底：无论用什么 shader，也必须能画
            sh = Shader.Find("Hidden/Internal-Colored");
            if (sh != null) _mat = new Material(sh) { enableInstancing = true };
        }
        _mpb = new MaterialPropertyBlock();
    }

    public void SetMolecule(Molecule m)
    {
        EnsureInit();
        int n = 0;
        for (int i = 0; i < m.Atoms.Count; i++)
            if (ShowHydrogens || m.Atoms[i].Element != 'H') n++;

        _pos = new Vector3[n];
        _radius = new float[n];
        _colors = new Color[n];
        _baseColors = new Color[n];
        _glow = new Color[n];
        _revealDelay = new float[n];
        _mats = new Matrix4x4[n];

        int k = 0;
        for (int i = 0; i < m.Atoms.Count; i++)
        {
            var a = m.Atoms[i];
            if (!ShowHydrogens && a.Element == 'H') continue;
            _pos[k] = a.Pos;
            // 杂原子（配体/辅因子）略大一点，方便在灰堆里认出来
            _radius[k] = AtomScale * (a.IsHetero ? 1.15f : 1.0f);
            _baseColors[k] = ColorOf(a.Element);
            _colors[k] = _baseColors[k];
            k++;
        }
        RebuildMatrices();
    }

    /// <summary>整批位置更新（配体每帧跟着位姿走）。长度必须与原子数一致。</summary>
    public void SetPositions(Vector3[] positions)
    {
        if (_pos == null || positions == null) return;
        if (positions.Length != _pos.Length)
        {
            Debug.LogWarning("[MoleculeRenderer] SetPositions 长度不符: " + positions.Length + " vs " + _pos.Length);
            return;
        }
        Array.Copy(positions, _pos, _pos.Length);
        RebuildMatrices();
    }

    /// <summary>逐个原子设色（能量上色用）。传 null 还原元素本色。</summary>
    public void SetColors(Color[] colors)
    {
        if (_colors == null) return;
        if (colors == null) { Array.Copy(_baseColors, _colors, _colors.Length); return; }
        int n = Mathf.Min(colors.Length, _colors.Length);
        Array.Copy(colors, _colors, n);
    }

    public void SetAtomColor(int i, Color c)
    {
        if (_colors == null || i < 0 || i >= _colors.Length) return;
        _colors[i] = c;
    }

    Color[] _glow;
    /// <summary>元素本色（能量上色的参照系）</summary>
    public Color[] BaseColors { get { return _baseColors; } }

    /// <summary>当前逐原子颜色（自检用）</summary>
    public Color[] CurrentColors { get { return _colors; } }

    /// <summary>逐原子自发光（能量上色用）。黑 = 不发光。</summary>
    public void SetGlowColors(Color[] glow)
    {
        if (_glow == null) return;
        if (glow == null) { System.Array.Clear(_glow, 0, _glow.Length); return; }
        int n = Mathf.Min(glow.Length, _glow.Length);
        System.Array.Copy(glow, _glow, n);
    }

    public void ResetColors()
    {
        if (_glow != null) System.Array.Clear(_glow, 0, _glow.Length);
        if (_colors != null && _baseColors != null) Array.Copy(_baseColors, _colors, _colors.Length);
    }

    void RebuildMatrices()
    {
        for (int i = 0; i < _pos.Length; i++)
            _mats[i] = Matrix4x4.TRS(_pos[i], Quaternion.identity, Vector3.one * _radius[i] * 2f * VisualScale);
    }

    /// <summary>设置逐原子入场延迟：离 origin 越远越晚出现，maxDist 处的原子延迟 = startDelay + span。</summary>
    public void SetRevealDelays(Vector3 origin, float maxDist, float startDelay = 0f, float span = 0.55f)
    {
        if (_pos == null) return;
        if (_revealDelay == null || _revealDelay.Length != _pos.Length) _revealDelay = new float[_pos.Length];
        float inv = maxDist > 1e-4f ? 1f / maxDist : 0f;
        for (int i = 0; i < _pos.Length; i++)
        {
            float d = Vector3.Distance(_pos[i], origin) * inv;
            _revealDelay[i] = startDelay + Mathf.Clamp01(d) * span;
        }
    }

    public void SetVisualScale(float s)
    {
        VisualScale = s;
        if (_pos != null) RebuildMatrices();
    }

    /// <summary>
    /// 把本帧所有原子的 Instancing 提交记录进一个 CommandBuffer。
    /// 离屏渲染（batchmode）必须用它：Graphics.DrawMeshInstanced 在
    /// 没有玩家循环时不会被执行，而 CommandBuffer 在 cam.Render() 里确定执行。
    /// </summary>
    public bool SkipDraw;

    public void AppendTo(UnityEngine.Rendering.CommandBuffer cb)
    {
        DrawCallsThisFrame = 0;
        if (SkipDraw) return;
        EnsureInit();
        if (_mat == null || _sphereMesh == null || _mats == null || _mats.Length == 0) return;

        for (int off = 0; off < _mats.Length; off += 1023)
        {
            int n = Mathf.Min(1023, _mats.Length - off);
            UploadChunk(off, n);
            _mpb.SetVectorArray("_Color", _colorChunk);
            _mpb.SetVectorArray("_Glow", _glowChunk);
            _mpb.SetVectorArray("_Reveal", _revealChunk);
            cb.DrawMeshInstanced(_sphereMesh, 0, _mat, 0, _matChunk, n, _mpb);
            DrawCallsThisFrame++;
        }
    }

    void UploadChunk(int off, int n)
    {
        for (int i = 0; i < n; i++)
        {
            _matChunk[i] = _mats[off + i];
            var c = _colors[off + i];
            _colorChunk[i] = new Vector4(c.r, c.g, c.b, c.a);
            var g = _glow != null ? _glow[off + i] : Color.black;
            _glowChunk[i] = new Vector4(g.r, g.g, g.b, 1f);
            _revealChunk[i] = new Vector4(_revealDelay != null ? _revealDelay[off + i] : 0f, 0f, 0f, 0f);
        }
    }

    /// <summary>蛋白剖面：法线正侧的原子被丢弃（世界空间平面 dot(p,n)+d &gt; 0）</summary>
    public void SetClip(bool on, Vector4 plane)
    {
        EnsureInit();
        if (_mat == null) return;
        _mat.SetFloat("_ClipOn", on ? 1f : 0f);
        _mat.SetVector("_ClipPlane", plane);
    }

    /// <summary>口袋聚焦：只显示距 center 半径 radius 内的原子</summary>
    public void SetFocus(bool on, Vector3 center, float radius)
    {
        EnsureInit();
        if (_mat == null) return;
        _mat.SetFloat("_FocusOn", on ? 1f : 0f);
        _mat.SetVector("_FocusCenter", new Vector4(center.x, center.y, center.z, 0f));
        _mat.SetFloat("_FocusRadius", radius);
    }

    /// <summary>距离雾：near/far 是世界单位，颜色一般取相机背景色，远了才融得进去</summary>
    public void SetFog(float near, float far, Color color)
    {
        EnsureInit();
        if (_mat == null) return;
        _mat.SetFloat("_FogNear", near);
        _mat.SetFloat("_FogFar", far);
        _mat.SetColor("_FogColor", color);
    }

    /// <summary>兼容旧接口：用现成的矩阵批直接铺（不再按颜色分组）</summary>
    public void SetBatches(Dictionary<Color32, List<Matrix4x4>> batches)
    {
        EnsureInit();
        int total = 0;
        foreach (var kv in batches) total += kv.Value.Count;
        _pos = new Vector3[total];
        _radius = new float[total];
        _colors = new Color[total];
        _baseColors = new Color[total];
        _mats = new Matrix4x4[total];

        int k = 0;
        foreach (var kv in batches)
        {
            var c = (Color)kv.Key;
            for (int i = 0; i < kv.Value.Count; i++)
            {
                var m = kv.Value[i];
                _pos[k] = m.GetColumn(3);
                _radius[k] = m.GetColumn(0).magnitude * 0.5f;
                _colors[k] = c;
                _baseColors[k] = c;
                _mats[k++] = m;
            }
        }
    }

    /// <summary>
    /// 立即提交本帧绘制（不经过 CommandBuffer）。
    /// batchmode/编辑器脚本里 CommandBuffer 挂到相机上经常一个像素都不画，
    /// 而 Graphics.DrawMeshInstanced 是立即模式，配合 Cam.Render() 一定生效。
    /// </summary>
    public void DrawNow(Camera cam)
    {
        DrawCallsThisFrame = 0;
        if (_mat == null || _mats == null || _mats.Length == 0 || cam == null) return;
        for (int off = 0; off < _mats.Length; off += 1023)
        {
            int n = Mathf.Min(1023, _mats.Length - off);
            UploadChunk(off, n);
            _mpb.SetVectorArray("_Color", _colorChunk);
            _mpb.SetVectorArray("_Glow", _glowChunk);
            _mpb.SetVectorArray("_Reveal", _revealChunk);
            Graphics.DrawMeshInstanced(_sphereMesh, 0, _mat, _matChunk, n, _mpb,
                UnityEngine.Rendering.ShadowCastingMode.Off, false, 0, cam,
                UnityEngine.Rendering.LightProbeUsage.Off);
            DrawCallsThisFrame++;
        }
    }

    void LateUpdate()
    {
        DrawCallsThisFrame = 0;
        if (_mat == null || _mats == null || _mats.Length == 0) return;
        // 优先用装配时显式指定的相机：Camera.main 靠 tag 查找，换关时旧相机还没销毁
        // 就会一直返回旧的那台，新分子被画进旧视锥（表现为"只剩 UI"）。
        var cam = Cam != null ? Cam : Camera.main;
        if (cam == null) return;

        for (int off = 0; off < _mats.Length; off += 1023)
        {
            int n = Mathf.Min(1023, _mats.Length - off);
            UploadChunk(off, n);
            _mpb.SetVectorArray("_Color", _colorChunk);
            _mpb.SetVectorArray("_Glow", _glowChunk);
            _mpb.SetVectorArray("_Reveal", _revealChunk);
            Graphics.DrawMeshInstanced(_sphereMesh, 0, _mat, _matChunk, n, _mpb,
                UnityEngine.Rendering.ShadowCastingMode.Off, false, 0, cam,
                UnityEngine.Rendering.LightProbeUsage.Off);
            DrawCallsThisFrame++;
        }
    }

    // ---------------- 程序化网格 ----------------

    static Mesh MakeIcosphere(float radius, int subdiv)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
            new Vector3(0,-1,t), new Vector3(0,1,t), new Vector3(0,-1,-t), new Vector3(0,1,-t),
            new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;

        var f = new List<int>
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        for (int s = 0; s < subdiv; s++)
        {
            var cache = new Dictionary<long, int>();
            var nf = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(v, cache, a, b), bc = Mid(v, cache, b, c), ca = Mid(v, cache, c, a);
                nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            f = nf;
        }

        var verts = v.ToArray();
        var norms = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++) norms[i] = verts[i].normalized;
        for (int i = 0; i < verts.Length; i++) verts[i] *= radius;

        var mesh = new Mesh();
        mesh.name = "Icosphere";
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.triangles = f.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    static int Mid(List<Vector3> v, Dictionary<long, int> cache, int a, int b)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        int idx;
        if (cache.TryGetValue(key, out idx)) return idx;
        var m = ((v[a] + v[b]) * 0.5f).normalized;
        v.Add(m);
        idx = v.Count - 1;
        cache[key] = idx;
        return idx;
    }

    static Mesh MakeCylinder(float radius, float height, int seg)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            float x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
            verts.Add(new Vector3(x, -height * 0.5f, z));
            verts.Add(new Vector3(x, height * 0.5f, z));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tris.AddRange(new[] { a, c, b, b, c, d });
        }
        var mesh = new Mesh();
        mesh.name = "Cyl";
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
