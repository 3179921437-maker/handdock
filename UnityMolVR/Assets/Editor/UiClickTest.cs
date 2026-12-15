using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// 结果面板"真的能点"的功能自检：
//   Boot → 进第 1 关 → 打开结果面板 → 对「下一关」按钮派发一次真实的 pointerClick，
//   断言 CurrentIndex 变成 1（也就是按钮回调真的跑到了 NextLevel）。
// 用法：-executeMethod UiClickTest.Run
public static class UiClickTest
{
    public static void Run()
    {
        var root = new GameObject("UiClickRoot");
        var app = root.AddComponent<GameApp>();
        app.Boot();
        // 编辑模式下 OnEnable 可能还没跑到，用"场景里有没有 EventSystem 组件"判断更可靠
        bool esOk = Object.FindObjectOfType<EventSystem>() != null;
        bool raycaster = app.Ui.GetComponent<GraphicRaycaster>() != null;

        app.StartLevel(0);
        var demo = app.Demo;
        app.ShowResult(demo);

        var panel = app.Ui.transform.Find("ResultPanel");
        string detail = "panel=" + (panel != null);
        bool clicked = false;
        if (panel != null)
        {
            var next = panel.Find("BtnNext");
            detail += " next=" + (next != null);
            if (next != null)
            {
                var btn = next.GetComponent<Button>();
                detail += " btn=" + (btn != null) + " active=" + btn.gameObject.activeInHierarchy;
                var ped = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(btn.gameObject, ped, ExecuteEvents.pointerClickHandler);
                clicked = app.CurrentIndex == 1;
            }
        }

        bool pass = esOk && raycaster && clicked;
        Debug.Log($"RESULT uiclick={(pass ? "PASS" : "FAIL")} eventSystem={esOk} raycaster={raycaster} clicked={clicked} index={app.CurrentIndex} {detail}");
    }
}