using UnityEditor;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.EditorTools
{
    public static class CharacterPreviewMenu
    {
        static readonly string[] Sets = { "male_front34", "male_back34", "female_front34", "female_back34" };

        [MenuItem("Tools/Character/Reimport Parts (重新导入部件)")]
        static void Reimport()
        {
            AssetDatabase.ImportAsset(CharacterPartImporter.PartsFolder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        [MenuItem("Tools/Character/Create Preview Characters (创建预览角色)")]
        static void Create()
        {
            var db = CharacterPartImporter.LoadDatabase();
            if (db == null) { Debug.LogError("找不到 parts_pivots.json"); return; }

            for (int i = 0; i < Sets.Length; i++)
            {
                string set = Sets[i];
                var go = new GameObject("Preview_" + set);
                go.transform.position = new Vector3(-2.4f + i * 1.6f, 0.8f, 0f);
                var rig = go.AddComponent<CharacterRig>();
                Configure(rig, db, set, null);
                rig.walk = i % 2 == 0;
                rig.Rebuild();
                Undo.RegisterCreatedObjectUndo(go, "Create Preview Character");
            }

            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 2.2f;
                cam.transform.position = new Vector3(0f, 0f, -10f);
                cam.transform.rotation = Quaternion.identity;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.69f, 0.63f);
            }
            Debug.Log("已创建 4 个预览角色。点 Play 可以看到走路动画（正侧面在走，背侧面静止，可在 Inspector 里切换 walk / faceLeft）。");
        }

        /// <summary>按部件套装配置拼装角色。backSet 不为空时，同时设置背侧面的躯干和脚。</summary>
        public static void Configure(CharacterRig rig, PartDatabase db, string set, string backSet)
        {
            rig.torso = Load(set, "torso");
            rig.upperArm = Load(set, "upperarm");
            rig.foreArm = Load(set, "forearm");
            rig.thigh = Load(set, "thigh");
            rig.shin = Load(set, "shin");
            rig.foot = Load(set, "foot");
            if (backSet != null)
            {
                rig.torsoBack = Load(backSet, "torso");
                rig.footBack = Load(backSet, "foot");
            }
            var t = Find(db, set + "_torso");
            rig.shoulderNear = J(t, "shoulder_near");
            rig.shoulderFar = J(t, "shoulder_far");
            rig.hipNear = J(t, "hip_near");
            rig.hipFar = J(t, "hip_far");
            rig.upperArmEnd = J(Find(db, set + "_upperarm"), "end");
            rig.foreArmEnd = J(Find(db, set + "_forearm"), "end");
            rig.thighEnd = J(Find(db, set + "_thigh"), "end");
            rig.shinEnd = J(Find(db, set + "_shin"), "end");
        }

        static Sprite Load(string set, string part)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(CharacterPartImporter.PartsFolder + set + "_" + part + ".png");
            if (s == null) Debug.LogWarning("缺少部件: " + set + "_" + part);
            return s;
        }

        static PartEntry Find(PartDatabase db, string name)
        {
            foreach (var e in db.parts) if (e.name == name) return e;
            return null;
        }

        static Vector2 J(PartEntry e, string joint)
        {
            if (e == null || e.joints == null) return Vector2.zero;
            foreach (var j in e.joints)
                if (j.name == joint)
                    return new Vector2(j.x - e.pivotX, -(j.y - e.pivotY)) / CharacterPartImporter.PixelsPerUnit;
            return Vector2.zero;
        }
    }
}
