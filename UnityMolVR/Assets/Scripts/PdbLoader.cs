using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// ============================================================================
//  PDB 解析 + AutoDock XS 原子类型分类（Unity 运行时）
//  数据源：RCSB PDB（CC0）
//  原子类型体系对齐 forlilab/AutoDock-Vina src/lib/atom_constants.h
// ============================================================================

public class Atom
{
    public Vector3 Pos;
    public XsType Type;
    public char Element;
    public string ResName;
    public char Chain;
    public int ResSeq;
    public string AtomName;
    public bool IsHetero;
}

public class Molecule
{
    public List<Atom> Atoms = new List<Atom>();
    public string Source;

    public Vector3[] Positions()
    {
        var a = new Vector3[Atoms.Count];
        for (int i = 0; i < a.Length; i++) a[i] = Atoms[i].Pos;
        return a;
    }

    public XsType[] Types()
    {
        var t = new XsType[Atoms.Count];
        for (int i = 0; i < t.Length; i++) t[i] = Atoms[i].Type;
        return t;
    }

    public Vector3 Centroid()
    {
        return CentroidOf(Positions());
    }

    /// <summary>任意坐标数组的质心（配体在游戏过程中会动，不能回读 Atoms）</summary>
    public static Vector3 CentroidOf(Vector3[] pts)
    {
        if (pts == null || pts.Length == 0) return Vector3.zero;
        Vector3 s = Vector3.zero;
        for (int i = 0; i < pts.Length; i++) s += pts[i];
        return s / pts.Length;
    }

    public Bounds Bounds()
    {
        if (Atoms.Count == 0) return new Bounds();
        Vector3 min = Atoms[0].Pos, max = Atoms[0].Pos;
        for (int i = 1; i < Atoms.Count; i++)
        {
            var p = Atoms[i].Pos;
            min = Vector3.Min(min, p); max = Vector3.Max(max, p);
        }
        var b = new Bounds(); b.SetMinMax(min, max); return b;
    }
}

public static class PdbLoader
{
    static readonly HashSet<string> HydrophobicRes = new HashSet<string> {
        "ALA","VAL","LEU","ILE","MET","PHE","TRP","PRO","CYS","GLY"
    };

    /// <param name="ligandRes">
    ///   null  → 只要蛋白（ATOM 记录），剔除全部 HETATM
    ///   非 null → 只要该残基名的配体（HETATM 记录），剔除蛋白
    /// </param>
    public static Molecule Parse(string path, string ligandRes = null, bool includeHydrogen = false,
                                 int ligandSeq = -1, char ligandChain = '\0')
    {
        var mol = new Molecule { Source = path };
        var lines = System.IO.File.ReadAllLines(path);
        Build(mol, lines, ligandRes, includeHydrogen, ligandSeq, ligandChain);
        return mol;
    }

    public static Molecule ParseText(string text, string ligandRes = null, bool includeHydrogen = false,
                                     int ligandSeq = -1, char ligandChain = '\0')
    {
        var mol = new Molecule { Source = "<text>" };
        Build(mol, text.Split('\n'), ligandRes, includeHydrogen, ligandSeq, ligandChain);
        return mol;
    }

    static void Build(Molecule mol, string[] lines, string ligandRes, bool includeHydrogen,
                      int ligandSeq, char ligandChain)
    {
        foreach (var raw in lines)
        {
            var r = raw.Length >= 80 ? raw : raw.PadRight(80);
            string rec = r.Substring(0, 6).Trim();
            if (rec != "ATOM" && rec != "HETATM") continue;

            string resName = r.Substring(17, 3).Trim();
            string atomName = r.Substring(12, 4).Trim();
            char altLoc = r[16];
            if (altLoc != ' ' && altLoc != 'A') continue;      // 只取 A 构象

            string el = r.Substring(76, 2).Trim();
            if (el.Length == 0)
            {
                // 退化路径：从原子名推断
                foreach (char c in atomName)
                    if (char.IsLetter(c)) { el = c.ToString(); break; }
            }
            if (el.Length == 0) continue;
            char e = char.ToUpperInvariant(el[0]);
            if (e == 'H' && !includeHydrogen) continue;         // 默认去氢（Vina 的做法）

            if (!float.TryParse(r.Substring(30, 8), NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
            if (!float.TryParse(r.Substring(38, 8), NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) continue;
            if (!float.TryParse(r.Substring(46, 8), NumberStyles.Float, CultureInfo.InvariantCulture, out float z)) continue;

            char chain = r[21];
            int resSeq = 0;
            int.TryParse(r.Substring(22, 4).Trim(), out resSeq);

            bool hetero = rec == "HETATM";
            if (hetero)
            {
                if (resName == "HOH" || resName == "WAT" || resName == "DOD") continue;   // 去水
                // 指定配体：只留该残基；未指定配体：蛋白视图里一律剔除全部杂原子
                if (!string.IsNullOrEmpty(ligandRes))
                {
                    if (resName != ligandRes) continue;
                    // 同一残基名会重复出现在大量对称链上（6VXX 有 63 条链、每链 2 个 NAG），
                    // 只取指定的那一份，否则"配体"会变成散落全分子的几十个糖基
                    if (ligandSeq >= 0 && resSeq != ligandSeq) continue;
                    if (ligandChain != '\0' && chain != ligandChain) continue;
                }
                else continue;
            }
            else
            {
                // ATOM 记录：请求配体时剔除蛋白
                if (!string.IsNullOrEmpty(ligandRes)) continue;
            }

            mol.Atoms.Add(new Atom
            {
                Pos = new Vector3(x, y, z),
                Element = e,
                Type = Classify(e, atomName, resName, hetero),
                ResName = resName,
                Chain = chain,
                ResSeq = resSeq,
                AtomName = atomName,
                IsHetero = hetero
            });
        }
    }

    static readonly HashSet<string> Additives = new HashSet<string> {
        "SO4","PO4","GOL","EDO","PEG","MPD","DMS","ACT","FMT","CIT","TRS","MES","HEP",
        "NA","CL","K","MG","CA","ZN","MN","FE","CU","NI","CD","HG","IOD","BR","F"
    };
    static bool IsAdditive(string r) { return Additives.Contains(r); }

    /// <summary>简化版 XS 类型分类。Vina 用 AutoDock 全套原子类型，此处按元素+基团近似。</summary>
    static XsType Classify(char e, string atomName, string resName, bool hetero)
    {
        switch (e)
        {
            case 'C':
                // 羰基碳/羧基碳 = C_P；其余视为疏水碳 C_H
                if (atomName == "C" || atomName == "CG" && resName == "ASP") return XsType.C_P;
                if (hydrophobicCarbon(atomName)) return XsType.C_H;
                return XsType.C_H;
            case 'N':
                if (atomName == "N") return XsType.N_D;              // 主链酰胺 N：供体
                if (resName == "HIS") return XsType.N_DA;
                if (resName == "GLN" || resName == "ASN") return XsType.N_DA;
                if (resName == "ARG" || resName == "LYS") return XsType.N_D;
                if (resName == "TRP") return XsType.N_DA;
                if (resName == "PRO") return XsType.N_P;
                return XsType.N_DA;
            case 'O':
                if (atomName == "O" || atomName == "OXT") return XsType.O_A;   // 羰基氧：受体
                if (atomName == "OG" || atomName == "OG1" || atomName == "OH") return XsType.O_DA;
                return XsType.O_A;
            case 'S':
                if (resName == "MET" && atomName == "SD") return XsType.S_P;
                return XsType.S_P;
            case 'P': return XsType.P_P;
            case 'F': return XsType.F_H;
            default:
                if (e == 'C') return XsType.C_H;
                // Cl/Br/I 走元素名
                return XsType.C_H;
        }
    }

    static bool hydrophobicCarbon(string n)
    {
        // 带极性基团的碳不算纯疏水，但为了简化统一按 C_H
        return true;
    }

    /// <summary>从 PDB 里提取指定配体的一个实例</summary>
    public static Molecule ExtractLigand(string path, string resName)
    {
        var all = Parse(path, resName, false);
        return all;
    }
}
