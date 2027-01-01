using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieSurvival.Gameplay;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// 创建原型场景（测试街区 + 玩家 + 摄像机 + 丧尸生成器 + HUD）和丧尸预制体。
    /// 人物的 3D 模型在运行时由 Character3D 自动挂上。
    /// 项目根目录存在 Prototype.request 时自动执行一次。
    /// </summary>
    [InitializeOnLoad]
    public static class PrototypeSetup
    {
        const string RequestFile = "Prototype.request";
        public const string ScenePath = "Assets/Scenes/Prototype.unity";
        const string PrefabFolder = "Assets/GameAssets/Prefabs/Characters";

        static PrototypeSetup()
        {
            EditorApplication.delayCall += TryRun;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryRun; };
        }

        static void TryRun()
        {
            if (!File.Exists(RequestFile) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += TryRun; return; }
            File.Delete(RequestFile);
            CreateScene();
        }

        [MenuItem("Tools/Prototype/Create Prototype Scene (创建原型场景)")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var block = new GameObject("TestBlock").AddComponent<ZombieSurvival.World.TestBlock>();

            var player = new GameObject("Player");
            player.transform.position = new Vector3(15.5f, 3.5f, 0f);
            player.AddComponent<ZombieSurvival.World.FloorAgent>();
            var rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var col = player.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Horizontal;
            col.size = new Vector2(0.5f, 0.24f);
            col.offset = new Vector2(0f, 0.08f);
            player.AddComponent<UnityEngine.Rendering.SortingGroup>();
            block.player = player.transform;
            var pc = player.AddComponent<PlayerController>();
            player.AddComponent<Health>().max = 100f;

            var spawner = new GameObject("ZombieSpawner").AddComponent<ZombieSpawner>();
            spawner.zombiePrefabs = new[] { CreateZombiePrefab(false), CreateZombiePrefab(true) };

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
            var follow = camGo.AddComponent<CameraFollow>();
            follow.target = player.transform;

            new GameObject("PrototypeHUD").AddComponent<PrototypeHUD>().player = pc;

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath || !File.Exists(s.path));
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.Refresh();
            Debug.Log("[Prototype] 原型场景已创建: " + ScenePath);
        }

        static GameObject CreateZombiePrefab(bool female)
        {
            string sex = female ? "female" : "male";
            string path = PrefabFolder + "/Zombie_" + sex + ".prefab";
            Directory.CreateDirectory(PrefabFolder);
            var z = new GameObject("Zombie_" + sex);
            var rb = z.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var col = z.AddComponent<CircleCollider2D>();
            col.radius = 0.22f;
            col.offset = new Vector2(0f, 0.1f);
            z.AddComponent<ZombieSurvival.World.FloorAgent>();
            z.AddComponent<Health>().max = 60f;
            z.AddComponent<UnityEngine.Rendering.SortingGroup>();
            z.AddComponent<Zombie>().female = female;
            var prefab = PrefabUtility.SaveAsPrefabAsset(z, path);
            Object.DestroyImmediate(z);
            return prefab;
        }
    }
}
