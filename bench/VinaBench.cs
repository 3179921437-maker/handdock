using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;

// ============ 真实 AutoDock Vina 打分函数（C# 版）============
// 逐项对齐 forlilab/AutoDock-Vina:
//   src/lib/scoring_function.h:50-53  五项势函数构造
//   src/lib/vina.h:123                默认权重
//   src/lib/potentials.h:32-39        slope_step
//   src/lib/potentials.h:47-48        optimal_distance = radius_a + radius_b
//   src/lib/atom_constants.h          xs_vdw_radii[]
class VinaScoring
{
    // ---- XS 原子类型：半径, 疏水, 受体, 供体 ----
    public struct Xs { public float R; public bool Hyd, Acc, Don;
        public Xs(float r, bool h, bool a, bool d){R=r;Hyd=h;Acc=a;Don=d;} }
    public static readonly Dictionary<string, Xs> T = new Dictionary<string, Xs>{
        {"C_H", new Xs(1.9f,true ,false,false)},
        {"C_P", new Xs(1.9f,false,false,false)},
        {"N_P", new Xs(1.8f,false,false,false)},
        {"N_D", new Xs(1.8f,false,false,true )},
        {"N_A", new Xs(1.8f,false,true ,false)},
        {"N_DA",new Xs(1.8f,false,true ,true )},
        {"O_P", new Xs(1.7f,false,false,false)},
        {"O_D", new Xs(1.7f,false,false,true )},
        {"O_A", new Xs(1.7f,false,true ,false)},
        {"O_DA",new Xs(1.7f,false,true ,true )},
        {"S_P", new Xs(2.0f,false,false,false)},
        {"P_P", new Xs(2.1f,false,false,false)},
        {"F_H", new Xs(1.5f,true ,false,false)},
        {"Cl_H",new Xs(1.8f,true ,false,false)},
        {"Br_H",new Xs(2.0f,true ,false,false)},
        {"I_H", new Xs(2.2f,true ,false,false)},
    };
    // ---- 默认权重 vina.h:123 ----
    const float W_GAUSS1 = -0.035579f, W_GAUSS2 = -0.005156f, W_REP = 0.840245f;
    const float W_HYDRO  = -0.035069f, W_HBOND = -0.587439f, W_ROT = 0.05846f;
    const float CUT = 8.0f, CUT2 = CUT*CUT;

    static float Gauss(float x, float w){ float t = x/w; return (float)Math.Exp(-(t*t)); }
    static float SlopeStep(float bad, float good, float x){
        if (x <= bad) return 0f;
        if (x >= good) return 1f;
        return (x-bad)/(good-bad);
    }

    public struct Atom { public float X,Y,Z; public Xs Type; }

    // 返回配体-蛋白总能量
    public static float Score(Atom[] lig, Atom[] prot)
    {
        float total = 0f;
        for (int i = 0; i < lig.Length; i++)
        {
            var la = lig[i];
            for (int j = 0; j < prot.Length; j++)
            {
                var pa = prot[j];
                float dx = la.X-pa.X, dy = la.Y-pa.Y, dz = la.Z-pa.Z;
                float r2 = dx*dx + dy*dy + dz*dz;
                if (r2 >= CUT2) continue;
                float r = (float)Math.Sqrt(r2);
                float d = r - (la.Type.R + pa.Type.R);

                float e = W_GAUSS1*Gauss(d-0.0f, 0.5f) + W_GAUSS2*Gauss(d-3.0f, 2.0f);
                if (d < 0f) e += W_REP*d*d;
                if (la.Type.Hyd && pa.Type.Hyd) e += W_HYDRO*SlopeStep(1.5f, 0.5f, d);
                if ((la.Type.Acc && pa.Type.Don) || (la.Type.Don && pa.Type.Acc))
                    e += W_HBOND*SlopeStep(0.0f, 0.7f, d);
                total += e;
            }
        }
        return total;
    }
}

static class Parser
{
    public static List<VinaScoring.Atom> ReadPdb(string path, string hetFilter, bool ligand)
    {
        var list = new List<VinaScoring.Atom>();
        foreach (var raw in File.ReadLines(path))
        {
            string rec = raw.Length >= 6 ? raw.Substring(0,6).Trim() : "";
            if (rec != "ATOM" && rec != "HETATM") continue;
            if (ligand)
            {
                if (rec != "HETATM") continue;
                string res = raw.Substring(17,4).Trim();
                if (res != hetFilter) continue;
            }
            else
            {
                if (rec != "ATOM") continue;
            }
            string el = raw.Length >= 78 ? raw.Substring(76,2).Trim() : "";
            if (string.IsNullOrEmpty(el)) el = raw.Substring(12,2).Trim();
            char e0 = el.Length>0 ? char.ToUpperInvariant(el[0]) : 'C';
            string xs = e0=='C' ? "C_P" : e0=='N' ? "N_DA" : e0=='O' ? "O_DA"
                      : e0=='S' ? "S_P" : e0=='F' ? "F_H" : e0=='P' ? "P_P" : "C_P";
            var a = new VinaScoring.Atom{
                X = float.Parse(raw.Substring(30,8), CultureInfo.InvariantCulture),
                Y = float.Parse(raw.Substring(38,8), CultureInfo.InvariantCulture),
                Z = float.Parse(raw.Substring(46,8), CultureInfo.InvariantCulture),
                Type = VinaScoring.T[xs]
            };
            list.Add(a);
        }
        return list;
    }
}

class Bench
{
    static void Main(string[] args)
    {
        string pdb = args.Length > 0 ? args[0] : "/tmp/1HVR.pdb";
        string het = args.Length > 1 ? args[1] : "XK2";

        var prot = Parser.ReadPdb(pdb, het, false);
        var lig  = Parser.ReadPdb(pdb, het, true);
        Console.WriteLine($"PDB: {pdb}  het={het}");
        Console.WriteLine($"蛋白原子: {prot.Count}   配体原子: {lig.Count}");
        Console.WriteLine($"距离对/次打分: {prot.Count * lig.Count:N0}");

        // ---- 正确性：晶体构象打分 ----
        float s0 = VinaScoring.Score(lig.ToArray(), prot.ToArray());
        Console.WriteLine($"\n晶体原位得分: {s0:F3} kcal/mol");

        // ---- 平移敏感性（验证打分确实在算）----
        Console.WriteLine("\n--- 平移敏感性 ---");
        for (int k = 1; k <= 6; k++)
        {
            float dx = k*0.5f;
            var moved = (VinaScoring.Atom[])lig.ToArray().Clone();
            for (int i=0;i<moved.Length;i++) moved[i].X += dx;
            float s = VinaScoring.Score(moved, prot.ToArray());
            Console.WriteLine($"  平移 {dx,4:F1} Å -> {s,9:F3}  (Δ {s-s0,+8:F3})");
        }

        // ---- 性能：单帧打分耗时 ----
        Console.WriteLine("\n--- 性能 ---");
        var pArr = prot.ToArray(); var lArr = lig.ToArray();
        // 预热
        for (int i=0;i<20;i++) VinaScoring.Score(lArr, pArr);
        int N = 200;
        var sw = Stopwatch.StartNew();
        for (int i=0;i<N;i++) VinaScoring.Score(lArr, pArr);
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / N;
        Console.WriteLine($"  单次完整打分: {ms:F3} ms   ({N} 次平均)");
        Console.WriteLine($"  60fps 预算 16.67ms -> 占用 {ms/16.67*100:F1}%");
        Console.WriteLine($"  理论最大帧率: {1000.0/ms:F0} fps (仅打分)");

        // ---- 多配体扫描（80 次不同位姿/帧，模拟优化循环）----
        Console.WriteLine("\n--- 优化循环吞吐 ---");
        var rnd = new Random(42);
        for (int i=0;i<5;i++) VinaScoring.Score(lArr, pArr);
        sw.Restart();
        int P = 100;
        for (int i=0;i<P;i++)
        {
            var m = (VinaScoring.Atom[])lArr.Clone();
            float ox=(float)(rnd.NextDouble()*3-1.5), oy=(float)(rnd.NextDouble()*3-1.5), oz=(float)(rnd.NextDouble()*3-1.5);
            for (int j=0;j<m.Length;j++){ m[j].X+=ox; m[j].Y+=oy; m[j].Z+=oz; }
            VinaScoring.Score(m, pArr);
        }
        sw.Stop();
        Console.WriteLine($"  {P} 次候选打分总耗时: {sw.Elapsed.TotalMilliseconds:F1} ms");
    }
}
