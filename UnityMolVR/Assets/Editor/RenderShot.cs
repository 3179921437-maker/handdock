using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// ============================================================================
//  离屏渲染截图：证明 Instancing 真的把上万个原子画出来了
//    Unity -batchmode -quit -projectPath <p> -executeMethod RenderShot.Run
//  输出 /tmp/shot_*.png + 控制台打印 draw call 数
// ============================================================================

public static class RenderShot
{
    const string DATA = "Assets/StreamingAssets/";

    public static void Run()
    {
        var sb = new StringBuilder();
        try
        {
            Shoot(sb, "1HVR.pdb", "XK2", "/tmp/shot_1hvr.png", 500);
            Shoot(sb, "6LU7.pdb", "02J", "/tmp/shot_6lu7.png", 260);
        }
        catch (Exception e)
        {
            sb.AppendLine("EXCEPTION: " + e);
        }
        Debug.Log(sb.ToString());
        Console.WriteLine(sb.ToString());
    }

    static void Shoot(StringBuilder sb, string file, string ligRes, string outPath, int maxAtoms)
    {
        var prot = PdbLoader.Parse(DATA + file, null, false);
        var lig  = PdbLoader.Parse(DATA + file, ligRes, false);

        // 大蛋白只截取口袋附近 12A 内的原子，避免整蛋白缩成一个点
        var pp = prot.Positions(); var pt = prot.Types();
        var lp = lig.Positions();  var lt = lig.Types();
        Vector3 center = Vector3.zero;
        for (int i = 0; i < lp.Length; i++) center += lp[i];
        center /= Mathf.Max(1, lp.Length);

        var selPos = new System.Collections.Generic.List<Vector3>();
        var selType = new System.Collections.Generic.List<XsType>();
        float r2 = 12f * 12f;
        for (int i = 0; i < pp.Length; i++)
            if ((pp[i] - center).sqrMagnitude < r2) { selPos.Add(pp[i]); selType.Add(pt[i]); }

        sb.AppendLine(string.Format("--- {0} ---", file));
        sb.AppendLine(string.Format("  protein total {0}, pocket-subset {1}, ligand {2}",
            pp.Length, selPos.Count, lp.Length));

        // 场景
        var root = new GameObject("ShotRoot");
        var camGo = new GameObject("Cam");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f, 1f);
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 4000f;

        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(40, 35, 0);
        light.intensity = 1.5f;
        light.color = Color.white;

        // 包一个只含口袋子集的 Molecule
        var subset = new Molecule { Source = "subset" };
        for (int i = 0; i < selPos.Count; i++)
            subset.Atoms.Add(new Atom { Pos = selPos[i], Type = selType[i], IsHetero = false });

        var protGo = new GameObject("Protein");
        var pr = protGo.AddComponent<MoleculeRenderer>();
        pr.AtomScale = 0.30f;
        pr.SetMolecule(subset);

        var ligGo = new GameObject("Ligand");
        var lr = ligGo.AddComponent<MoleculeRenderer>();
        lr.AtomScale = 0.45f;
        lr.SetMolecule(lig);

        // 相机架在口袋外侧
        var bounds = new Bounds(center, Vector3.one);
        for (int i = 0; i < selPos.Count; i++) bounds.Encapsulate(selPos[i]);
        float radius = Mathf.Max(bounds.extents.magnitude, 5f);
        Vector3 dir = new Vector3(0.55f, 0.45f, -1f).normalized;
        cam.transform.position = center + dir * (radius * 2.4f);
        cam.transform.LookAt(center);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.55f);

        // 必须至少渲染一次让 LateUpdate 里的 DrawMeshInstanced 提交
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        var cb = new UnityEngine.Rendering.CommandBuffer();
        pr.AppendTo(cb);
        lr.AppendTo(cb);
        cam.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque, cb);
        cam.Render();
        cam.RemoveAllCommandBuffers();
        sb.AppendLine("  " + MoleculeRenderer.InitLog);
        sb.AppendLine("  atoms drawn: " + pr.AtomCount + " (protein) + " + lr.AtomCount + " (ligand)");

        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        sb.AppendLine(string.Format("  draw calls submitted: {0} (protein) + {1} (ligand)", pr.DrawCallsThisFrame, lr.DrawCallsThisFrame));
        sb.AppendLine(string.Format("  wrote {0} ({1} bytes)", outPath, new FileInfo(outPath).Length));

        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(protGo);
        UnityEngine.Object.DestroyImmediate(ligGo);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(lightGo);
        UnityEngine.Object.DestroyImmediate(rt);
    }
}
