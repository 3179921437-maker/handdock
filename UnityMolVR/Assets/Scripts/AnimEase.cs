using UnityEngine;

// ============================================================================
//  动画公共小工具：缓动曲线 + 播放开关。
//
//  editmode 批处理测试里没有玩家循环（Application.isPlaying=false），
//  所有入场动画都必须直接落到"最终态"：东西已经在正确位置 / 尺寸 / 不透明。
//  需要验证动画本身的测试（AnimTest）把 Force 置 true，再手动 Step(dt)。
// ============================================================================
public static class AnimEase
{
    public static float OutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float u = t - 1f;
        return 1f + u * u * u;
    }

    public static float InCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    public static float OutQuint(float t)
    {
        t = 1f - Mathf.Clamp01(t);
        float t2 = t * t, t3 = t2 * t, t4 = t3 * t, t5 = t4 * t;
        return 1f - t5;
    }

    public static float OutBack(float t, float c1 = 1.70158f)
    {
        t = Mathf.Clamp01(t);
        float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    public static float Smooth(float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}

/// <summary>动画是否应当播放。editmode 测试默认关闭，AnimTest 手动打开并逐步驱动。</summary>
public static class AnimEnv
{
    /// <summary>测试用：即使不在 Play 模式也按"要播放动画"处理。</summary>
    public static bool Force;

    public static bool On { get { return Application.isPlaying || Force; } }

    public static void Reset()
    {
        Force = false;
        Shader.SetGlobalFloat("_RevealOn", 0f);
        Shader.SetGlobalFloat("_RevealTime", 99f);
    }
}
