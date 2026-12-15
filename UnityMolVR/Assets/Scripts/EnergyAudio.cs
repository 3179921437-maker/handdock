using UnityEngine;

// ============================================================================
//  程序化音效：不依赖任何音频素材文件，全部用正弦/噪声在运行时合成。
//    · 底噪哼鸣：跟着撞击强度变调、变响（像机器被卡住的压力）
//    · 好接触"叮"：找到更好的构象时响一下，音高随改善幅度
//    · 撞墙"闷响"：节流播放，避免每帧刷屏
//  桌面版和 VR 版共用，不需要 Art 资源，构建包里也不占体积。
// ============================================================================
public class EnergyAudio : MonoBehaviour
{
    public float HumVolumeMax = 0.16f;
    public float HumPitchMin = 0.82f;
    public float HumPitchMax = 1.35f;
    public float FxVolume = 0.55f;

    AudioSource _hum;
    AudioSource _fx;
    AudioClip _humClip, _dingClip, _thudClip;

    float _clash;
    float _lastThud = -10f;

    public static string InitLog = "";
    public static bool Enabled = true;

    void Awake() { EnsureInit(); }

    public void EnsureInit()
    {
        if (_hum != null) return;
        try
        {
            _humClip = MakeHum(2f);
            _dingClip = MakeDing(0.9f);
            _thudClip = MakeThud(0.22f);

            _hum = gameObject.AddComponent<AudioSource>();
            _hum.clip = _humClip;
            _hum.loop = true;
            _hum.playOnAwake = false;
            _hum.spatialBlend = 0f;
            _hum.volume = 0f;
            _hum.pitch = 1f;

            _fx = gameObject.AddComponent<AudioSource>();
            _fx.playOnAwake = false;
            _fx.spatialBlend = 0f;
            _fx.volume = FxVolume;

            if (!Application.isBatchMode) _hum.Play();
            InitLog = "audio ok";
        }
        catch (System.Exception ex)
        {
            InitLog = "audio 失败: " + ex.Message;
        }
    }

    public void SetContact(int clashCount, float peak)
    {
        float target = Mathf.Clamp01(clashCount / 5f) * 0.65f + Mathf.Clamp01(peak / 8f) * 0.35f;
        _clash = Mathf.Lerp(_clash, target, 0.15f);

        if (_hum != null && _humClip != null)
        {
            _hum.pitch = Mathf.Lerp(HumPitchMin, HumPitchMax, _clash);
            _hum.volume = Mathf.Lerp(0.02f, HumVolumeMax, _clash);
        }

        if (clashCount > 0 && Time.time - _lastThud > 0.28f)
        {
            _lastThud = Time.time;
            if (_fx != null && _thudClip != null && !Application.isBatchMode)
                _fx.PlayOneShot(_thudClip, Mathf.Clamp01(0.35f + _clash * 0.6f));
        }
    }

    public void Ding(float gainKet)
    {
        if (_fx == null || _dingClip == null) return;
        _fx.pitch = Mathf.Clamp(0.95f + gainKet * 0.05f, 0.95f, 1.6f);
        if (!Application.isBatchMode) _fx.PlayOneShot(_dingClip, Mathf.Clamp01(0.4f + gainKet * 0.05f));
    }

    // ---- 合成 ----

    static AudioClip MakeHum(float seconds)
    {
        int sr = 44100;
        int n = Mathf.RoundToInt(sr * seconds);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            // 两个相近低频叠加出缓慢拍频，听起来像"嗡嗡作响的机器"
            float s = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.28f
                    + Mathf.Sin(2f * Mathf.PI * 110.7f * t) * 0.17f;
            float env = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
            buf[i] = s * env * 0.5f;
        }
        var clip = AudioClip.Create("handdock_hum", n, 1, sr, false);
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