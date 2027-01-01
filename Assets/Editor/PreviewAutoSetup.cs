using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 一次性自动搭建预览场景并截图：项目根目录存在 AutoPreview.request 文件时执行，执行后删除该文件。
    /// 也可以手动点菜单 Tools/Character/Capture Preview (截图预览)。
    /// </summary>
    [InitializeOnLoad]
    public static class PreviewAutoSetup
    {
        const string RequestFile = "AutoPreview.request";
        const string ScenePath = "Assets/Scenes/CharacterPreview.unity";
        const string CaptureDir = "Captures";

        static PreviewAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(RequestFile)) return;
                File.Delete(RequestFile);
                SetupAndCapture();
            };
        }

        [MenuItem("Tools/Character/Capture Preview (截图预览)")]
        public static void SetupAndCapture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorApplication.ExecuteMenuItem("Tools/Character/Create Preview Characters (创建预览角色)");
                Directory.CreateDirectory("Assets/Scenes");
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }

            var cam = Camera.main;
            if (cam == null) { Debug.LogError("[Preview] 没有找到 Main Camera"); return; }
            var rigs = Object.FindObjectsByType<CharacterRig>(FindObjectsSortMode.None);
            foreach (var r in rigs) r.Rebuild();

            Directory.CreateDirectory(CaptureDir);
            for (int f = 0; f < 4; f++)
            {
                foreach (var r in rigs) r.SampleWalk(f * Mathf.PI / 2f);
                Capture(cam, Path.Combine(CaptureDir, "walk_" + f + ".png"));
            }
            foreach (var r in rigs) r.SampleWalk(Mathf.PI / 2f);
            Debug.Log("[Preview] 截图完成: " + Path.GetFullPath(CaptureDir));
        }

        static void Capture(Camera cam, string path)
        {
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
    }
}
