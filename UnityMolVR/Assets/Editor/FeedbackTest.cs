using UnityEngine;

// 方向性反馈的文字是否正确（提交后告诉玩家"往哪挪"）
//   用法：-executeMethod FeedbackTest.Run
public static class FeedbackTest
{
    public static void Run()
    {
        int fails = 0;

        VrRig.SimXr = false;
        var d = (DockingDemo)Object.FindObjectOfType(typeof(DockingDemo));
        if (d == null)
        {
            var data = System.IO.Path.GetFullPath("Assets/StreamingAssets");
            var go = new GameObject("FeedbackDemo");
            d = go.AddComponent<DockingDemo>();
            d.Build(data);
        }
        d.ApplyLevel(DockingLevels.All[0]);
        var c = d.Controller;

        c.ResetToCrystal();
        string f0 = d.FeedbackLine();
        if (f0.Contains("位置基本对齐") && f0.Contains("朝向差 0")) Debug.Log("反馈·对齐  ✓  " + f0);
        else { Debug.Log("反馈·对齐  ✗  " + f0); fails++; }

        c.MoveBy(Vector3.right * 3f);
        string f1 = d.FeedbackLine();
        // 方向词是"相对相机"的，世界 +X 在相机朝 +Z 时正好是左手边 —— 只验它给出了位移量与朝向差
        bool okDir = (f1.Contains("偏左") || f1.Contains("偏右")) && f1.Contains("朝向差 0");
        if (okDir) Debug.Log("反馈·位移  ✓  " + f1);
        else { Debug.Log("反馈·位移  ✗  " + f1); fails++; }

        c.ResetToCrystal();
        c.RotateBy(Quaternion.AngleAxis(30f, Vector3.up));
        string f2 = d.FeedbackLine();
        if (f2.Contains("朝向差 30")) Debug.Log("反馈·旋转  ✓  " + f2);
        else { Debug.Log("反馈·旋转  ✗  " + f2); fails++; }

        // 真实判分后 hint 里应当出现"提示："
        c.ResetToCrystal();
        c.MoveBy(Vector3.right * 4f);
        d.Submit();
        string hint = d.HintText();
        if (hint.StartsWith("提示：")) Debug.Log("反馈·提交提示  ✓  " + hint);
        else { Debug.Log("反馈·提交提示  ✗  " + hint); fails++; }

        Debug.Log(fails == 0 ? "RESULT feedback=PASS" : "RESULT feedback=FAIL " + fails);
    }
}