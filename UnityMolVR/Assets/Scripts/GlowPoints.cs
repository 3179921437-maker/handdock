using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// ============================================================================
//  一批"发光点"的实例化绘制器。
//  口袋能量云（几千个点）和撞击火花（十几个点）共用这一套，
//  免得为两种东西各写一遍 instancing 分块代码。
// ============================================================================
[ExecuteAlways]
public class GlowPoints : MonoBehaviour
{
    public static string InitLog = "";

    public float SizeScale = 1f;
    /// <summary>整批淡入淡出（0..1），只乘颜色不删数据 —— 幽灵构象的显隐动画用</summary>
    public float Fade = 1f;

    Mesh _mesh;
    Material _mat;

    Vector3[] _pos = new Vector3[0];
    float[] _size = new float[0];
    Color[] _col = new Color[0];
    int _count;

    MaterialPropertyBlock _mpb;
    Matrix4x4[] _mats;
    Vector4[] _cols;
    const int CHUNK = 1023;

    public int Count { get { return _count; } }
    public bool Ready { get { return _mat != null; } }

    void EnsureInit()
    {
        if (_mat != null) return;
        DebugFlags.Parse();
        if (DebugFlags.NoGlow) { InitLog = "-noglow 关闭"; return; }

        var resMat = Resources.Load<Material>("MolVizGlow");
        if (resMat != null && resMat.shader != null) { _mat = resMat; }
        var sh = resMat != null ? resMat.shader : Shader.Find("MolViz/Glow");
        if (resMat == null && (sh == null || !sh.isSupported))
        {
            InitLog = "MolViz/Glow 不可用，发光点关闭";
            return;
        }
        if (_mat == null) _mat = new Material(sh);
        // 运行时 new 出来的材质 enableInstancing 默认是 false，
        // DrawMeshInstanced 会直接拒绝它（只在 log 里说一句，画面上什么都不缺）。
        _mat.enableInstancing = true;
        _mat.hideFlags = HideFlags.DontSave;
        _mesh = BuildSphere(8, 6);
        _mesh.hideFlags = HideFlags.DontSave;
        _mpb = new MaterialPropertyBlock();
        _mats = new Matrix4x4[CHUNK];
        _cols = new Vector4[CHUNK];
        InitLog = "glow ok";
    }

    public void SetData(List<Vector3> pos, List<float> size, List<Color> col)
    {
        EnsureInit();
        _count = pos == null ? 0 : pos.Count;
        if (_count > _pos.Length)
        {
            _pos = new Vector3[_count];
            _size = new float[_count];
            _col = new Color[_count];
        }
        for (int i = 0; i < _count; i++)
        {
            _pos[i] = pos[i];
            _size[i] = size != null && i < size.Count ? size[i] : 0.06f;
            _col[i] = col != null && i < col.Count ? col[i] : Color.white;
        }
    }

    public void Clear() { _count = 0; }

    public string Diag()
    {
        var m = _mats != null && _mats.Length > 0 ? _mats[0] : Matrix4x4.identity;
        return "count=" + _count + " mat=" + (_mat != null) + " mesh=" + (_mesh != null)
             + " mats=" + (_mats != null) + " mpb=" + (_mpb != null)
             + " init=" + InitLog + " pos0=" + (_count > 0 ? _pos[0].ToString("F2") : "-")
             + " size0=" + (_count > 0 ? _size[0].ToString("F3") : "-")
             + " m0=" + m.m00.ToString("F3") + " scale=" + m.GetColumn(0).magnitude.ToString("F3")
             + " sizeScale=" + SizeScale
             + " meshV=" + (_mesh != null ? _mesh.vertexCount : -1)
             + " meshIdx=" + (_mesh != null && _mesh.subMeshCount > 0 ? _mesh.GetIndexCount(0) : -1)
             + " bounds=" + (_mesh != null ? _mesh.bounds.size.ToString("F2") : "-")
             + " matShader=" + (_mat != null && _mat.shader != null ? _mat.shader.name : "-")
             + " pass=" + (_mat != null ? _mat.passCount : -1);
    }

    /// <summary>立即提交（不走 CommandBuffer），batchmode 截图用。</summary>
    public void DrawNow(Camera cam)
    {
        EnsureInit();
        if (_mat == null || _count == 0 || cam == null) return;
        for (int start = 0; start < _count; start += CHUNK)
        {
            int n = Mathf.Min(CHUNK, _count - start);
            for (int i = 0; i < n; i++)
            {
                int s = start + i;
                _mats[i] = Matrix4x4.TRS(_pos[s], Quaternion.identity, Vector3.one * (_size[s] * SizeScale));
                var c = _col[s];
                _cols[i] = new Vector4(c.r * Fade, c.g * Fade, c.b * Fade, 1f);
            }
            _mpb.SetVectorArray("_Color", _cols);
            Graphics.DrawMeshInstanced(_mesh, 0, _mat, _mats, n, _mpb,
                UnityEngine.Rendering.ShadowCastingMode.Off, false, 0, cam,
                UnityEngine.Rendering.LightProbeUsage.Off);
        }
    }

    public void AppendTo(CommandBuffer cb)
    {
        EnsureInit();
        if (_mat == null || _count == 0) return;

        for (int start = 0; start < _count; start += CHUNK)
        {
            int n = Mathf.Min(CHUNK, _count - start);
            for (int i = 0; i < n; i++)
            {
                int s = start + i;
                _mats[i] = Matrix4x4.TRS(_pos[s], Quaternion.identity, Vector3.one * (_size[s] * SizeScale));
                var c = _col[s];
                _cols[i] = new Vector4(c.r * Fade, c.g * Fade, c.b * Fade, 1f);
            }
            _mpb.SetVectorArray("_Color", _cols);
            cb.DrawMeshInstanced(_mesh, 0, _mat, 0, _mats, n, _mpb);
        }
    }

    // 低模 UV 球（8 段 × 6 环 ≈ 96 三角面）。
    // 点云里每个点只有几像素，没必要上更高模；但拓扑必须简单到不会算错。
    static Mesh BuildSphere(int seg, int rings)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float theta = Mathf.PI * r / rings;
            float y = Mathf.Cos(theta);
            float sinT = Mathf.Sin(theta);
            for (int s = 0; s <= seg; s++)
            {
                float phi = 2f * Mathf.PI * s / seg;
                verts.Add(new Vector3(sinT * Mathf.Cos(phi), y, sinT * Mathf.Sin(phi)));
            }
        }

        int stride = seg + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < seg; s++)
            {
                int a = r * stride + s;
                int b = a + stride;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        }

        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.normals = verts.ToArray();   // 单位球上 法线 = 位置
        m.RecalculateBounds();
        return m;
    }
}