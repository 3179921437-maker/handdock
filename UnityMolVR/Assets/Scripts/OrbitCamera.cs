using UnityEngine;

// ============================================================================
//  环绕相机：让"整个场景"能转起来
//
//  之前只有配体能转，视角是钉死的——看不到口袋的背面，也没法从侧面判断配体
//  有没有真的插进去。这里补上标准的三维查看器手势：
//
//    右键拖动   —— 绕目标点旋转视角（整个场景跟着转）
//    中键拖动   —— 平移目标点（重新取景）
//    Ctrl+滚轮  —— 拉近/拉远相机
//
//  注意：滚轮本身留给配体的推拉（对接的核心动作），所以缩放要按 Ctrl。
//  VR 模式下不要接管相机——头显自己就在转，由 DockingDemo 把 AllowInput 关掉。
// ============================================================================
public class OrbitCamera : MonoBehaviour
{
    public float OrbitDegPerPixel = 0.35f;
    public float PanPerPixel = 1f;
    public float ZoomStep = 0.12f;
    public float MinDistance = 1.5f;
    public float MaxDistance = 400f;

    public bool AllowInput = true;

    Vector3 _point;          // 环绕中心（世界坐标）
    float _yaw, _pitch;      // 度
    float _dist;

    Vector3 _lastMouse;
    bool _orbiting, _panning;

    /// <summary>累计水平转角（度）——教学关用来判断"有没有转一圈"</summary>
    public float AccumulatedYaw { get { return _yaw; } }

    /// <summary>环绕中心（口袋中心 / 蛋白中心）</summary>
    public Vector3 Point { get { return _point; } }

    /// <summary>绕目标点、距离 distance 摆放相机；姿态由当前相机朝向反推，保证接入瞬间画面不跳</summary>
    public void Init(Vector3 target, float distance)
    {
        _point = target;
        _dist = Mathf.Clamp(distance, MinDistance, MaxDistance);
        ApplyFromCurrentOrientation();
    }

    /// <summary>调试/自检用：直接给角度</summary>
    public void YawBy(float deg) { _yaw += deg; ApplyPose(); }
    public void PitchBy(float deg) { _pitch = Mathf.Clamp(_pitch + deg, -87f, 87f); ApplyPose(); }

    public float Yaw { get { return _yaw; } }
    public float Pitch { get { return _pitch; } }
    public float Distance { get { return _dist; } }

    // ---- 入场镜头：从稍远、稍偏的角度滑到取景位 ----
    bool _intro;
    float _introT, _introDur;
    float _yaw0, _pitch0, _dist0, _yaw1, _pitch1, _dist1;

    public bool InIntro { get { return _intro; } }

    /// <summary>只在桌面模式且动画开启时播放；从 (yawOffset, pitchOffset, distMul) 处回到当前位姿。</summary>
    public void PlayIntro(float yawOffset, float pitchOffset, float distMul, float dur)
    {
        if (!AllowInput || VrRig.XrPresent || !AnimEnv.On) return;
        _yaw1 = _yaw; _pitch1 = _pitch; _dist1 = _dist;
        _yaw0 = _yaw + yawOffset;
        _pitch0 = Mathf.Clamp(_pitch + pitchOffset, -87f, 87f);
        _dist0 = Mathf.Clamp(_dist * distMul, MinDistance, MaxDistance);
        _introT = 0f;
        _introDur = Mathf.Max(0.05f, dur);
        _intro = true;
        _yaw = _yaw0; _pitch = _pitch0; _dist = _dist0;
        ApplyPose();
    }

    public void StepIntro(float dt)
    {
        if (!_intro) return;
        _introT += dt;
        float k = AnimEase.OutCubic(_introT / _introDur);
        _yaw = Mathf.Lerp(_yaw0, _yaw1, k);
        _pitch = Mathf.Lerp(_pitch0, _pitch1, k);
        _dist = Mathf.Lerp(_dist0, _dist1, k);
        if (_introT >= _introDur)
        {
            _yaw = _yaw1; _pitch = _pitch1; _dist = _dist1;
            _intro = false;
        }
        ApplyPose();
    }

    /// <summary>换关后重新取景</summary>
    public void Retarget(Vector3 target, float distance)
    {
        _point = target;
        _dist = Mathf.Clamp(distance, MinDistance, MaxDistance);
        ApplyPose();
    }

    /// <summary>从相机现在的朝向反解 yaw/pitch</summary>
    void ApplyFromCurrentOrientation()
    {
        Vector3 dir = (transform.position - _point);
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.back;
        _dist = Mathf.Clamp(dir.magnitude, MinDistance, MaxDistance);
        dir = dir.normalized;

        _pitch = Mathf.Asin(Mathf.Clamp(-dir.y, -1f, 1f)) * Mathf.Rad2Deg;
        _yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        ApplyPose();
    }

    void ApplyPose()
    {
        Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
        transform.rotation = rot;
        transform.position = _point - rot * Vector3.forward * _dist;
    }

    void LateUpdate()
    {
        if (!AllowInput) return;
        if (VrRig.XrPresent) return;        // 头显接管时不要抢相机
        if (_intro) return;                 // 入场镜头播放期间不接受鼠标

        Vector3 m = Input.mousePosition;

        if (Input.GetMouseButtonDown(1))
        {
            _orbiting = true; _lastMouse = m;
        }
        if (Input.GetMouseButtonUp(1)) _orbiting = false;

        if (Input.GetMouseButtonDown(2))
        {
            _panning = true; _lastMouse = m;
        }
        if (Input.GetMouseButtonUp(2)) _panning = false;

        if (_orbiting)
        {
            Vector3 d = m - _lastMouse;
            _yaw += d.x * OrbitDegPerPixel;
            _pitch -= d.y * OrbitDegPerPixel;
            _pitch = Mathf.Clamp(_pitch, -87f, 87f);   // 别翻过头
            ApplyPose();
            _lastMouse = m;
        }

        if (_panning)
        {
            Vector3 d = m - _lastMouse;
            // 屏幕像素 → 世界单位；和 DockingController 的"拖一个像素走一个像素"同一套换算
            float worldPerPixel = 2f * _dist * Mathf.Tan(GetComponent<Camera>().fieldOfView * 0.5f * Mathf.Deg2Rad)
                                  / Mathf.Max(1, Screen.height);
            _point += (-transform.right * d.x - transform.up * d.y) * worldPerPixel * PanPerPixel;
            ApplyPose();
            _lastMouse = m;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
        {
            _dist = Mathf.Clamp(_dist * (1f - scroll * ZoomStep), MinDistance, MaxDistance);
            ApplyPose();
        }
    }
}