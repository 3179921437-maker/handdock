using System;
using System.Diagnostics;
using UnityEngine;

// ============================================================================
//  自动对接：蒙特卡洛 + 局部下降（刚性配体）
//
//  为什么要有它：手动拖拽只能说明"能摆"，不能说明"打分函数真的能找回正确答案"。
//  标准做法是 re-docking —— 把配体随机投进口袋盒子，让算法自己搜，看能不能
//  在 2 Å 内回到晶体位姿。这一步做通了，"我们的 Vina 实现是对的"才有硬证据。
//
//  算法（比 Vina 简化，但同类）：多起点随机初始化 → Metropolis 接受（温度 3→0.05）
//  → 每轮做一次 6 自由度贪心下降。刚性配体，没有二面角搜索（运行时没有键图）。
// ============================================================================
public static class AutoDocker
{
    public class Result
    {
        public float Score;
        public float Rmsd;
        public Vector3 Offset;
        public Quaternion Rot = Quaternion.identity;
        public int Evals;
        public double Seconds;
        public Vector3[] Best;
    }

    /// <summary>高斯随机数（Box–Muller）</summary>
    static double Gauss(System.Random r)
    {
        double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    static Quaternion RandomRotation(System.Random r)
    {
        float x = (float)Gauss(r), y = (float)Gauss(r), z = (float)Gauss(r), w = (float)Gauss(r);
        float n = Mathf.Sqrt(x * x + y * y + z * z + w * w);
        if (n < 1e-6f) return Quaternion.identity;
        return new Quaternion(x / n, y / n, z / n, w / n);
    }

    /// <summary>
    /// 在口袋盒内搜索。rest = 晶体位姿（也就是配体的静止坐标），typ = 原子类型。
    /// halfBox：盒子半边长（Å），以晶体配体中心为中心。
    /// </summary>
    public static Result Dock(AtomGrid grid, Vector3[] rest, XsType[] typ,
                              int seed = 12345, int restarts = 4, int steps = 4000, float halfBox = 6f, float startBox = 6f)
    {
        var sw = Stopwatch.StartNew();
        var rng = new System.Random(seed);
        var center = Vector3.zero;
        for (int i = 0; i < rest.Length; i++) center += rest[i];
        center /= rest.Length;

        var pose = new Vector3[rest.Length];
        var best = new Result { Score = float.MaxValue, Best = new Vector3[rest.Length] };
        int evals = 0;

        // 刚性变换：绕 center 转再平移
        Action<Vector3[], Quaternion, Vector3> apply = (dst, q, off) =>
        {
            for (int i = 0; i < rest.Length; i++) dst[i] = center + q * (rest[i] - center) + off;
        };

        for (int rs = 0; rs < restarts; rs++)
        {
            Vector3 off = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1),
                                      (float)(rng.NextDouble() * 2 - 1)) * startBox;
            Quaternion rot = RandomRotation(rng);
            apply(pose, rot, off);
            float cur = grid.Score(pose, typ);
            evals++;

            float bestLocal = cur;
            Vector3 bestOff = off;
            Quaternion bestRot = rot;

            for (int s = 0; s < steps; s++)
            {
                float T = Mathf.Lerp(3.0f, 0.05f, (float)s / steps);

                // 提议：小扰动（前 1/4 步用大步长，之后收细）
                float tScale = s < steps / 4 ? 1.2f : 0.35f;
                Vector3 dOff = new Vector3((float)Gauss(rng), (float)Gauss(rng), (float)Gauss(rng)) * tScale;
                Quaternion dRot = Quaternion.AngleAxis((float)Gauss(rng) * 7f, new Vector3((float)Gauss(rng),
                                                             (float)Gauss(rng), (float)Gauss(rng)).normalized);

                Vector3 nOff = off + dOff;
                // 盒子约束
                for (int k = 0; k < 3; k++)
                    if (Mathf.Abs(nOff[k]) > halfBox) nOff[k] = Mathf.Sign(nOff[k]) * halfBox;
                Quaternion nRot = dRot * rot;

                apply(pose, nRot, nOff);
                float e = grid.Score(pose, typ);
                evals++;

                float delta = e - cur;
                if (delta < 0f || rng.NextDouble() < Math.Exp(-delta / T))
                {
                    off = nOff; rot = nRot; cur = e;
                    if (e < bestLocal)
                    {
                        bestLocal = e; bestOff = off; bestRot = rot;
                        if (e < best.Score)
                        {
                            best.Score = e;
                            best.Offset = off;
                            best.Rot = rot;
                            apply(best.Best, rot, off);
                        }
                    }
                }

                // 每 500 步做一次贪心下降，把当前解磨到局部极小
                if (s > 0 && s % 250 == 0)
                {
                    float step = 0.5f, ang = 6f;
                    for (int it = 0; it < 25; it++)
                    {
                        bool improved = false;
                        for (int axis = 0; axis < 3; axis++)
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            var d = Vector3.zero; d[axis] = step * sign;
                            Vector3 cOff = off + d;
                            apply(pose, rot, cOff);
                            float e2 = grid.Score(pose, typ); evals++;
                            if (e2 < cur - 1e-4f) { cur = e2; off = cOff; improved = true; }
                        }
                        for (int axis = 0; axis < 3; axis++)
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            var ax = Vector3.zero; ax[axis] = 1f;
                            Quaternion cRot = Quaternion.AngleAxis(ang * sign, ax) * rot;
                            apply(pose, cRot, off);
                            float e2 = grid.Score(pose, typ); evals++;
                            if (e2 < cur - 1e-4f) { cur = e2; rot = cRot; improved = true; }
                        }
                        if (!improved) { step *= 0.6f; ang *= 0.6f; }
                        if (cur < best.Score)
                        {
                            best.Score = cur; best.Offset = off; best.Rot = rot;
                            apply(best.Best, rot, off);
                        }
                    }
                    if (best.Score < bestLocal) bestLocal = best.Score;
                }
            }
        }

        // 收尾打磨：不管预算多少，最后都从最好的解做一轮坐标下降。
        // （之前打磨挂在每 500 步里，预算小的时候等于没打磨，结果会差很多。）
        if (best.Score < float.MaxValue)
        {
            Vector3 off = best.Offset;
            Quaternion rot = best.Rot;
            apply(pose, rot, off);
            float cur = grid.Score(pose, typ); evals++;
            float step = 0.45f, ang = 5f;
            for (int it = 0; it < 40; it++)
            {
                bool improved = false;
                for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var d = Vector3.zero; d[axis] = step * sign;
                    Vector3 cOff = off + d;
                    apply(pose, rot, cOff);
                    float e2 = grid.Score(pose, typ); evals++;
                    if (e2 < cur - 1e-4f) { cur = e2; off = cOff; improved = true; }
                }
                for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var ax = Vector3.zero; ax[axis] = 1f;
                    Quaternion cRot = Quaternion.AngleAxis(ang * sign, ax) * rot;
                    apply(pose, cRot, off);
                    float e2 = grid.Score(pose, typ); evals++;
                    if (e2 < cur - 1e-4f) { cur = e2; rot = cRot; improved = true; }
                }
                if (!improved) { step *= 0.6f; ang *= 0.6f; }
            }
            if (cur < best.Score)
            {
                best.Score = cur; best.Offset = off; best.Rot = rot;
                apply(best.Best, rot, off);
            }
        }

        // RMSD：与晶体位姿逐原子（顺序一致）
        float sum = 0f;
        for (int i = 0; i < rest.Length; i++) sum += (best.Best[i] - rest[i]).sqrMagnitude;
        best.Rmsd = Mathf.Sqrt(sum / rest.Length);
        best.Evals = evals;
        best.Seconds = sw.Elapsed.TotalSeconds;
        return best;
    }
}