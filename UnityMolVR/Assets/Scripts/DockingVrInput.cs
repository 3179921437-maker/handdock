using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// VR 手柄操作：扳机抓住配体推动、摇杆转姿态、侧握把精修、A 键归位。
/// 只在头显真的跑起来时生效；桌面端继续用 DockingController 自己的鼠标路径。
/// </summary>
[RequireComponent(typeof(DockingController))]
public class DockingVrInput : MonoBehaviour
{
    DockingController _ctl;
    bool _grabbing;
    Vector3 _lastHand;
    bool _gripLatch, _primaryLatch;

    void Start() { _ctl = GetComponent<DockingController>(); }

    void Update()
    {
        var rig = VrRig.Current;
        if (!VrRig.XrPresent || rig == null || _ctl == null) return;

        var hand = rig.RightHand;
        var tracker = hand != null ? hand.GetComponent<HandTracker>() : null;
        if (tracker == null) return;

        // —— 抓住：从手柄沿朝向打一条射线，命中配体球才算抓住
        if (tracker.Trigger > 0.7f)
        {
            if (!_grabbing)
            {
                Vector3 hit;
                if (TryPick(tracker.transform.position, tracker.transform.forward, out hit))
                {
                    _grabbing = true;
                    _lastHand = tracker.transform.position;
                }
            }
            else
            {
                var delta = tracker.transform.position - _lastHand;
                if (delta.sqrMagnitude > 1e-8f) _ctl.MoveBy(delta);
                _lastHand = tracker.transform.position;
            }
        }
        else _grabbing = false;
        _ctl.VrGrabbing = _grabbing;

        // —— 摇杆：左右转 Y、上下转 X，0.9 rad/s 左右比较跟手
        var axis = tracker.Axis;
        if (axis.sqrMagnitude > 0.02f)
            _ctl.RotateBy(Quaternion.Euler(-axis.y * 50f * Time.deltaTime, axis.x * 50f * Time.deltaTime, 0f));

        // —— 侧握把：机器精修（按下沿触发一次）
        if (tracker.Grip > 0.7f && !_gripLatch) { _ctl.Refine(40); _gripLatch = true; }
        if (tracker.Grip < 0.4f) _gripLatch = false;

        // —— A 键：回到晶体构象
        if (tracker.PrimaryPressed && !_primaryLatch) { _ctl.ResetToCrystal(); _primaryLatch = true; }
        if (!tracker.PrimaryPressed) _primaryLatch = false;
    }

    /// <summary>射线 vs 配体原子球：取沿射线最近的一个。</summary>
    bool TryPick(Vector3 origin, Vector3 dir, out Vector3 hit)
    {
        hit = Vector3.zero;
        var pos = _ctl.CurrentPositions;
        if (pos == null) return false;

        const float radius = 0.62f;
        float best = float.MaxValue;
        for (int i = 0; i < pos.Length; i++)
        {
            // 球心投影到射线上，投影点距离球心 < r 就算命中（不用求解二次方程，够用）
            var toCenter = pos[i] - origin;
            float proj = Vector3.Dot(toCenter, dir);
            if (proj <= 0f) continue;
            var closest = origin + dir * proj;
            if ((closest - pos[i]).sqrMagnitude > radius * radius) continue;
            if (proj < best) { best = proj; hit = closest; }
        }
        return best < float.MaxValue;
    }
}
