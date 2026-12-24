using UnityEngine;

// ============================================================================
//  程序化音效：不依赖任何音频素材文件，全部用正弦/噪声在运行时合成。
//
//  设计原则（2026-12-16 重做）：**声音只报"离对还有多远"，不报"在接触"**。
//  旧版是常驻底噪 + 每 0.28 秒一次闷响，音量与位置无关，所以不管拖到哪都一个响度，
//  听起来就是持续的噪音。现在改成：
//    · 靠近音：只在按住配体拖动时发声，离晶体构象越近，音调越高（176 Hz → 1140 Hz）。
//      松手立刻静音——不操作时完全安静，这是"不吵"的关键。
//    · 锁定音：进入 1 Å 以内时音量轻微抬升并带一点脉动，给"快对上了"的正反馈。
//    · 撞击闷响：只在**新撞上**的原子数明显增加时响一次，音量压得很低。
//    · 好接触"叮"：找到更好的构象时响一下，音高随改善幅度。
//  桌面版和 VR 版共用，不需要 Art 资源，构建包里也不占体积。
// ============================================================================
public class EnergyAudio : MonoBehaviour
{
    // ---- 靠近音（核心）----
    /// <summary>离正确构象很远时的音调倍率（× 440 Hz = 176 Hz，低沉）</summary>
    public float TonePitchFar = 0.40f;
    /// <summary>几乎对上时的音调倍率（× 440 Hz = 1140 Hz，明亮）</summary>
    public float TonePitchNear = 2.60f;
    public float ToneVolumeFar = 0.05f;
    public float ToneVolumeNear = 0.13f;
    /// <summary>RMSD 超过这个值就算"完全没对上"（音调到最低）</summary>
    public float RmsdFar = 9f;
    /// <summary>RMSD 小于这个值就算"基本对上"（音调到最高）</summary>
    public float RmsdNear = 0.6f;
    /// <summary>进入这个 RMSD 以内开始"锁定脉动"</summary>
    public float LockRmsd = 1.2f;

    public float FxVolume = 0.45f;

    AudioSource _tone;
    AudioSource _fx;
    AudioClip _toneClip, _dingClip, _thudClip;

    float _tonePitch = 0.4f;
    float _toneVol;
    int _lastClash;
    float _lastThud = -10f;
    float _lockPhase;

    public static string InitLog = "";
    public static bool Enabled = true;

    void Awake() { EnsureInit(); }

    public void EnsureInit()
    {
        if (_tone != null) return;
        try
        {
            _toneClip = MakeTone(1f);
            _dingClip = MakeDing(0.9f);
            _thudClip = MakeThud(0.22f);

            _tone = gameObject.AddComponent<AudioSource>();
            _tone.clip = _toneClip;
            _tone.loop = true;
            _tone.playOnAwake = false;
            _tone.spatialBlend = 0f;
            _tone.volume = 0f;
            _tone.pitch = TonePitchFar;

            _fx = gameObject.AddComponent<AudioSource>();
            _fx.playOnAwake = false;
            _fx.spatialBlend = 0f;
            _fx.volume = FxVolume;

            if (!Application.isBatchMode) _tone.Play();
            InitLog = "audio ok";
        }
        catch (System.Exception ex)
        {
            InitLog = "audio 失败: " + ex.Message;
        }
    }

    /// <summary>
    /// 每帧喂一次"当前离正确答案有多远"。
    /// <paramref name="active"/> 为 false（没在拖）时静音——这是不吵的前提。
    /// </summary>
    public void SetProximity(float rmsd, bool active, int clashCount, float peak)
    {
        float t = Mathf.Clamp01(Mathf.InverseLerp(RmsdFar, RmsdNear, rmsd));   // 0=远 1=近

        float wantPitch = Mathf.Lerp(TonePitchFar, TonePitchNear, t);
        float wantVol = active ? Mathf.Lerp(ToneVolumeFar, ToneVolumeNear, t) : 0f;

        // 进入锁定区：加一点脉动，让"快对上了"有节奏感，而不是一条死线
        if (active && rmsd <= LockRmsd)
        {
            _lockPhase += Time.deltaTime * 9f;
            wantVol *= 0.82f + 0.18f * Mathf.Sin(_lockPhase);
        }
        else _lockPhase = 0f;

        // 音调平滑跟随（太跟手会抖，太慢又听不出接近）
        _tonePitch = Mathf.Lerp(_tonePitch, wantPitch, 0.22f);
        _toneVol = Mathf.Lerp(_toneVol, wantVol, active ? 0.22f : 0.10f);

        if (_tone != null)
        {
            _tone.pitch = _tonePitch;
            _tone.volume = _toneVol;
        }

        // 撞击闷响：只在"新撞上一批原子"时响，且压得很低。
        // 旧版是只要还撞着就每 0.28 秒响一次，等于持续噪音。
        if (clashCount > _lastClash + 2 && Time.time - _lastThud > 0.45f)
        {
            _lastThud = Time.time;
            if (_fx != null && _thudClip != null && !Application.isBatchMode)
                _fx.PlayOneShot(_thudClip, Mathf.Clamp01(0.12f + Mathf.Clamp01(peak / 12f) * 0.10f));
        }
        _lastClash = clashCount;
    }

    public void Ding(float gainKet)
    {
        if (_fx == null || _dingClip == null) return;
        _fx.pitch = Mathf.Clamp(0.95f + gainKet * 0.05f, 0.95f, 1.6f);
        if (!Application.isBatchMode) _fx.PlayOneShot(_dingClip, Mathf.Clamp01(0.30f + gainKet * 0.04f));
    }

    /// <summary>回到选关/换关时立刻收声，避免残留音拖着</summary>
    public void Silence()
    {
        _toneVol = 0f;
        _tonePitch = TonePitchFar;
        _lastClash = 0;
        if (_tone != null) { _tone.volume = 0f; _tone.pitch = TonePitchFar; }
    }

    // ---- 合成 ----

    /// <summary>基频 440 Hz 的柔和音色：正弦 + 少量二次谐波 + 轻微呼吸。</summary>
    static AudioClip MakeTone(float seconds)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * seconds);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float s = Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.72f
                    + Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.20f
                    + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.08f;
            float env = 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * 0.8f * t);
            buf[i] = s * env * 0.5f;
        }
        var clip = AudioClip.Create("handdock_tone", n, 1, sr, false);
        clip.SetData(buf, 0);
        return clip;
    }

    static AudioClip MakeDing(float seconds)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * seconds);
        var buf = new float[n];
        float[] freqs = { 880f, 1318.5f, 1760f, 2637f };
        float[] amps  = { 0.55f, 0.30f, 0.18f, 0.08f };
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 5.5f);
            float s = 0f;
            for (int k = 0; k < freqs.Length; k++)
                s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k] * Mathf.Exp(-t * (2.5f + k * 1.6f));
            buf[i] = s * env * 0.5f;
        }
        var clip = AudioClip.Create("handdock_ding", n, 1, sr, false);
        clip.SetData(buf, 0);
        return clip;
    }

    static AudioClip MakeThud(float seconds)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * seconds);
        var buf = new float[n];
        var rnd = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 22f);
            float low = Mathf.Sin(2f * Mathf.PI * 78f * t);
            float noise = (float)(rnd.NextDouble() * 2.0 - 1.0) * 0.35f;
            buf[i] = (low * 0.8f + noise) * env * 0.6f;
        }
        var clip = AudioClip.Create("handdock_thud", n, 1, sr, false);
        clip.SetData(buf, 0);
        return clip;
    }
}
