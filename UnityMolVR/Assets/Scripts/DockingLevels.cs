using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================================
//  关卡数据：每个靶点一条，全部来自 PDB 实测结构。
//  设计原则是"四关四种难点"，而不是把同一个动作重复四遍：
//    1 教学  —— 口袋深而窄，先学会把东西推进去
//    2 进阶  —— 口袋浅而宽，光是推进去不够，得转对朝向
//    3 挑战  —— 大口袋多亚腔，分数好看不等于放对了
//    4 压力  —— 两万多原子的完整病毒颗粒，验证渲染扛不扛得住
// ============================================================================

[Serializable]
public class DockingLevel
{
    public string Id;            // 关卡短名
    public string Title;         // 靶点名
    public string Pdb;           // 文件名
    public string Ligand;        // 配体残基名
    public int LigandSeq = -1;   // 只取这一号残基（对称多聚体必须指定）
    public char LigandChain = '\0';
    public string Difficulty;    // 教学 / 进阶 / 挑战 / 压力测试
    public string Briefing;      // 任务说明（HUD 常驻一行）
    public string Coaching;      // 这一关的"诀窍"，判分后给
    public float Par;            // 优秀线（RMSD Å）
    public Color Accent;         // 关卡主色
    public int AtomHint;         // 原子数量级提示（用于关卡卡片文案）
}

public static class DockingLevels
{
    public static readonly DockingLevel[] All =
    {
        new DockingLevel
        {
            Id = "HIV-PR", Title = "HIV-1 蛋白酶", Pdb = "1HVR.pdb", Ligand = "XK2",
            Difficulty = "教学", Par = 2.0f,
            Briefing = "把 XK2 推进这条深裂槽，让苯环朝向槽底",
            Coaching = "这关只有平移能过：先把配体推到口袋正上方，再一点点压进槽里。",
            Accent = new Color(0.42f, 0.92f, 0.62f),
            AtomHint = 1500,
        },
        new DockingLevel
        {
            Id = "EGFR", Title = "EGFR 酪氨酸激酶", Pdb = "1M17.pdb", Ligand = "AQ4",
            Difficulty = "进阶", Par = 2.0f,
            Briefing = "把 AQ4 的喹唑啉环摆到铰链区，形成那两个氢键",
            Coaching = "光平移会卡在口袋口：先右键把分子转到环朝向正确，再推进去。",
            Accent = new Color(0.55f, 0.78f, 1.00f),
            AtomHint = 2900,
        },
        new DockingLevel
        {
            Id = "Mpro", Title = "SARS-CoV-2 主蛋白酶", Pdb = "6LU7.pdb", Ligand = "PJE",
            Difficulty = "挑战", Par = 2.5f,
            Briefing = "PJE 很小，主蛋白酶的口袋很大 —— 别被好看的分数骗了",
            Coaching = "分数会骗人：口袋深处随便一放也能算得不错，要看 RMSD 和能量云的分布。",
            Accent = new Color(1.00f, 0.78f, 0.40f),
            AtomHint = 2400,
        },
        new DockingLevel
        {
            Id = "Spike", Title = "新冠病毒刺突蛋白", Pdb = "6VXX.pdb", Ligand = "NAG",
            LigandSeq = 1, LigandChain = 'D',
            Difficulty = "压力测试", Par = 3.0f,
            Briefing = "22812 个原子的完整三聚体 —— 看它转起来还稳不稳",
            Coaching = "这一关不比对接，比的是渲染：两万多原子仍然要 60 帧。",
            Accent = new Color(0.86f, 0.62f, 1.00f),
            AtomHint = 22812,
        },
    };

    public static DockingLevel Get(int i)
    {
        if (All.Length == 0) return null;
        return All[Mathf.Clamp(i, 0, All.Length - 1)];
    }

    public static int IndexOf(string id)
    {
        for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return i;
        return -1;
    }
}