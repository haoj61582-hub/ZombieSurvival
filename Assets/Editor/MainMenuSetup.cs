using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieSurvival.UI;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 创建主界面场景，并把背景各个阶段截图到 Captures 文件夹。
    /// 项目根目录存在 MainMenu.request 时自动执行一次。
    /// </summary>
    [InitializeOnLoad]
    public static class MainMenuSetup
    {
        const string RequestFile = "MainMenu.request";
        const string ScenePath = "Assets/Scenes/MainMenu.unity";

        static MainMenuSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(RequestFile)) return;
                File.Delete(RequestFile);
                CreateScene();
                CaptureBackground();
            };
        }

        [MenuItem("Tools/MainMenu/Create Main Menu Scene (创建主界面场景)")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            new GameObject("MainMenu").AddComponent<MainMenuController>();

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.Refresh();
            Debug.Log("[MainMenu] 主界面场景已创建: " + ScenePath + "，点 Play 查看。");
        }

        [MenuItem("Tools/MainMenu/Capture Background (截图主界面背景)")]
        public static void CaptureBackground()
        {
            var r = new MenuBackgroundRenderer();
            float seg = r.HoldTime + r.TransitionTime;
            var shots = new (float t, string name)[]
            {
                (3f, "1_chaos_night"),
                (r.HoldTime + r.TransitionTime * 0.25f, "t1_sunset"),
                (r.HoldTime + r.TransitionTime * 0.5f, "t2_dark"),
                (r.HoldTime + r.TransitionTime * 0.75f, "t3_sunrise"),
                (seg + 3f, "2_ruined"),
                (seg * 2f + 3f, "3_snow"),
                (seg * 3f + 3f, "4_scorched"),
                (seg * 3f + 3.5f, "4_scorched_b"),
            };
            Directory.CreateDirectory("Captures");
            foreach (var s in shots)
            {
                r.Render(s.t);
                Save(r.Texture, Path.Combine("Captures", "menu_" + s.name + ".png"), 3);
            }
            Debug.Log("[MainMenu] 背景截图完成: " + Path.GetFullPath("Captures"));
        }

        static void Save(Texture2D src, string path, int scale)
        {
            var px = src.GetPixels32();
            int w = src.width, h = src.height;
            var big = new Texture2D(w * scale, h * scale, TextureFormat.RGBA32, false);
            var o = new Color32[w * scale * h * scale];
            for (int y = 0; y < h * scale; y++)
                for (int x = 0; x < w * scale; x++)
                    o[y * w * scale + x] = px[(y / scale) * w + (x / scale)];
            big.SetPixels32(o);
            big.Apply();
            File.WriteAllBytes(path, big.EncodeToPNG());
            Object.DestroyImmediate(big);
        }
    }
}
