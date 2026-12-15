using UnityEngine;

// 临时提示到期后要还原成常驻按键提示（K 之后提示卡住不回的问题）
//   用法：-executeMethod HintTest.Run
public static class HintTest
{
    public static void Run()
    {
        int fails = 0;
        var d = (DockingDemo)Object.FindObjectOfType(typeof(DockingDemo));
        if (d == null)
        {
            var data = System.IO.Path.GetFullPath("Assets/StreamingAssets");
            var go = new GameObject("HintDemo");
            d = go.AddComponent<DockingDemo>();
            d.Build(data);
        }

        string def = d.HintText();
        if (def.Contains("左键平移")) Debug.Log("提示·默认  ✓  " + def);
        else { Debug.Log("提示·默认  ✗  " + def); fails++; }

        d.SetHint("算法试摆中…", 5f);
        if (d.HintText() == "算法试摆中…") Debug.Log("提示·临时  ✓");
        else { Debug.Log("提示·临时  ✗  " + d.HintText()); fails++; }

        d.ExpireHintNow();
        if (d.HintText() == def) Debug.Log("提示·还原  ✓");
        else { Debug.Log("提示·还原  ✗  " + d.HintText()); fails++; }

        d.SetHint("会一直保留", 0f);
        d.ExpireHintNow();
        if (d.HintText() == "会一直保留") Debug.Log("提示·永久  ✓");
        else { Debug.Log("提示·永久  ✗  " + d.HintText()); fails++; }

        Debug.Log(fails == 0 ? "RESULT hint=PASS" : "RESULT hint=FAIL " + fails);
    }
}
