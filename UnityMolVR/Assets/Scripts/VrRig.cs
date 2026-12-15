using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// 极简 XR 装配：头显跟手位姿、两只手的可见手柄、面朝用户的 world-space 面板。
/// 桌面端没有头显时 <see cref="XrPresent"/> 为 false，整套逻辑不介入，鼠标照旧。
/// 刻意不依赖 XRI 的 Interactor/UI 栈——我们的交互是"抓住配体拖"，自己算更可控。
/// </summary>
public class VrRig : MonoBehaviour
{
    public static VrRig Current { get; private set; }
    /// <summary>OpenXR 是否真的跑起来了（编辑器里没装 XR 就是 false）。</summary>
    public static bool XrPresent
    {
        // loadedDeviceName 为空说明 OpenXR 加载失败了：此时 isDeviceActive 仍可能为真，
        // 但任何 XR 调用都会卡死主线程（桌面播放器就曾卡在 Boot 里出不来）
        get { return XRSettings.isDeviceActive && !string.IsNullOrEmpty(XRSettings.loadedDeviceName); }
    }

    public Transform LeftHand { get; private set; }
    public Transform RightHand { get; private set; }
    public Transform UiAnchor { get; private set; }

    // 没有头显时也要能验证"世界面板摆得对不对"：--simxr 让 AttachCanvas 按 XR 方式工作，
    // 但*不*接管输入（Orbit 仍可用鼠标），这样编辑器/播放器里都能跑布局自检。
    public static bool SimXr;
    public static bool WorldUiEnabled { get { return XrPresent || SimXr; } }
    static Transform _simAnchor;
    static Camera _simCam;
    public Camera Cam { get; private set; }

    static Material _handMat;

    /// <summary>把 Demo 的相机改造成头显相机，并生成双手与世界面板锚点。</summary>
    public static VrRig Attach(Camera cam)
    {
        if (Current != null) { Current.Rebind(cam); return Current; }   // 换关重建了相机

        var go = new GameObject("VR Rig");
        var rig = go.AddComponent<VrRig>();
        Current = rig;
        rig.Cam = cam;

        cam.transform.SetParent(go.transform, false);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.stereoTargetEye = StereoTargetEyeMask.Both;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 300f;

        rig.LeftHand = MakeHand(go.transform, "Left Hand", XRNode.LeftHand, new Color(0.35f, 0.78f, 1f));
        rig.RightHand = MakeHand(go.transform, "Right Hand", XRNode.RightHand, new Color(1f, 0.66f, 0.32f));

        // 手柄射线点结果面板
        var ptr = go.AddComponent<VrUiPointer>();
        ptr.Hand = rig.RightHand;

        rig.UiAnchor = new GameObject("UI Anchor").transform;
        rig.UiAnchor.SetParent(go.transform, false);

        // Quest 系一律 Floor 级追踪：用户站着的高度直接就是世界高度
        var subs = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subs);
        foreach (var s in subs) { try { s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor); } catch { } }

        Debug.Log("VRRIG attached, device=" + (XRSettings.loadedDeviceName ?? "none"));
        return rig;
    }

    /// <summary>换关时 DockingDemo 会重建相机，把新相机接到同一个 rig 上，手和面板不动。</summary>
    void Rebind(Camera cam)
    {
        if (cam == null || cam == Cam) return;
        Cam = cam;
        cam.transform.SetParent(transform, false);
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.stereoTargetEye = StereoTargetEyeMask.Both;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 300f;
    }

    static Transform MakeHand(Transform parent, string name, XRNode node, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<HandTracker>();
        t.Node = node;

        var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(visual.GetComponent<Collider>());
        visual.name = name + " Visual";
        visual.transform.SetParent(go.transform, false);
        visual.transform.localScale = Vector3.one * 0.045f;
        if (_handMat == null)
        {
            var sh = Shader.Find("Unlit/Color");
            _handMat = new Material(sh);
            _handMat.color = color;
        }
        visual.GetComponent<MeshRenderer>().sharedMaterial = _handMat;

        // 一根指向射线，方便用户知道自己瞄哪儿
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.startWidth = 0.006f;
        lr.endWidth = 0.002f;
        lr.material = _handMat;
        lr.startColor = lr.endColor = new Color(color.r, color.g, color.b, 0.55f);
        t.Ray = lr;
        return go.transform;
    }

    void Update()
    {
        FollowHead();
    }

    /// <summary>头显位姿直接写进相机：不依赖 TrackedPoseDriver/InputAction，少一层可能的断点。</summary>
    void FollowHead()
    {
        if (Cam == null) return;
        Vector3 pos; Quaternion rot;
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (head.isValid &&
            head.TryGetFeatureValue(CommonUsages.devicePosition, out pos) &&
            head.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
        {
            Cam.transform.localPosition = pos;
            Cam.transform.localRotation = rot;
        }
    }

    /// <summary>把屏幕空间画布改成 world-space，挂在面朝用户的锚点上。返回是否改成功。</summary>
    public static bool AttachCanvas(Canvas canvas, float width = 1200f, float height = 675f, float metersPerPixel = 0.0016f, Vector3 localOffset = default(Vector3))
    {
        if (!WorldUiEnabled || canvas == null) return false;
        Camera cam = Current != null && Current.Cam != null ? Current.Cam : Camera.main;
        if (cam == null) return false;

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = null;

        Transform anchor = Current != null ? Current.UiAnchor : _simAnchor;
        if (anchor == null)
        {
            var g = new GameObject("UI Anchor (sim)");
            _simAnchor = g.transform;
            anchor = _simAnchor;
        }

        var rt = canvas.GetComponent<RectTransform>();
        rt.SetParent(anchor, false);
        rt.sizeDelta = new Vector2(width, height);
        rt.localScale = Vector3.one * metersPerPixel;
        rt.localRotation = Quaternion.identity;

        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = 1f; }

        PlaceInFront(anchor, cam);
        rt.localPosition = localOffset;
        return true;
    }

    /// <summary>把锚点放到"当前视线前方 1.55 m、略低于眼高"，并让面板正对用户。</summary>
    public static void PlaceInFront(Transform anchor, Camera cam)
    {
        if (anchor == null || cam == null) return;
        Vector3 fwd = cam.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; else fwd.Normalize();
        Vector3 eye = cam.transform.position;
        Vector3 pos = eye + fwd * 1.55f + Vector3.down * 0.22f;
        // +Z 朝向用户：world-space 画布（UI/Default 双面）从 +Z 侧看才是正的
        Quaternion face = Quaternion.LookRotation(eye - pos);
        anchor.SetPositionAndRotation(pos, face * Quaternion.Euler(-6f, 0f, 0f));
    }

    /// <summary>用户走动/转身后把面板重新摆到面前（VR 里由系统菜单或键盘 C 触发）。</summary>
    public static void Recenter()
    {
        if (!WorldUiEnabled) return;
        Camera cam = Current != null && Current.Cam != null ? Current.Cam : Camera.main;
        Transform anchor = Current != null ? Current.UiAnchor : _simAnchor;
        if (cam != null && anchor != null) PlaceInFront(anchor, cam);
    }
}

/// <summary>读一只 XR 手柄的位姿/扳机/摇杆，并把 LineRenderer 指向前方。</summary>
public class HandTracker : MonoBehaviour
{
    public XRNode Node = XRNode.RightHand;
    public LineRenderer Ray;

    public Vector3 Position { get; private set; }
    public Quaternion Rotation { get; private set; } = Quaternion.identity;
    public float Trigger { get; private set; }
    public Vector2 Axis { get; private set; }
    public float Grip { get; private set; }
    public bool PrimaryPressed { get; private set; }
    public bool Valid { get; private set; }

    readonly List<InputDevice> _devices = new List<InputDevice>();
    InputDevice _dev;

    void Update()
    {
        if (!_dev.isValid)
        {
            _devices.Clear();
            InputDevices.GetDevicesAtXRNode(Node, _devices);
            if (_devices.Count > 0) _dev = _devices[0];
        }

        Valid = _dev.isValid;
        if (Valid)
        {
            Vector3 p; Quaternion r;
            if (_dev.TryGetFeatureValue(CommonUsages.devicePosition, out p)) Position = p;
            if (_dev.TryGetFeatureValue(CommonUsages.deviceRotation, out r)) Rotation = r;
            transform.localPosition = Position;
            transform.localRotation = Rotation;

            float t = 0f; _dev.TryGetFeatureValue(CommonUsages.trigger, out t); Trigger = t;
            float g = 0f; _dev.TryGetFeatureValue(CommonUsages.grip, out g); Grip = g;
            Vector2 a; _dev.TryGetFeatureValue(CommonUsages.primary2DAxis, out a); Axis = a;
            bool b; _dev.TryGetFeatureValue(CommonUsages.primaryButton, out b); PrimaryPressed = b;
        }

        if (Ray != null)
        {
            Ray.SetPosition(0, transform.position);
            Ray.SetPosition(1, transform.position + transform.forward * 3f);
        }
    }
}
