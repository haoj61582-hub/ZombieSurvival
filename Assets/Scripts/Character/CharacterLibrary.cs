using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// 人物美术资源库（放在 Resources 里，运行时加载）：模型、发型、贴图、动作。
    /// 由编辑器菜单 Tools/Character/Build Character Library 自动生成。
    /// </summary>
    public class CharacterLibrary : ScriptableObject
    {
        public GameObject maleModel;
        public GameObject femaleModel;
        public Texture2D maleSkinLight, maleSkinDark, femaleSkinLight, femaleSkinDark;
        public Texture2D eyeTexture, hairTexture1, hairTexture2;
        public GameObject[] hairPrefabs;
        public AnimationClip[] clips;

        static CharacterLibrary _instance;
        static bool _searched;

        public static CharacterLibrary Instance
        {
            get
            {
                if (_instance == null && !_searched)
                {
                    _instance = Resources.Load<CharacterLibrary>("CharacterLibrary");
                    _searched = _instance == null;
                }
                return _instance;
            }
        }

        Dictionary<string, AnimationClip> _clipMap;

        public AnimationClip Clip(string name)
        {
            if (_clipMap == null)
            {
                _clipMap = new Dictionary<string, AnimationClip>();
                if (clips != null)
                    foreach (var c in clips)
                    {
                        if (c == null) continue;
                        // FBX takes are named like "Armature|Walk_Loop": index by the part after '|'
                        string n = c.name;
                        int bar = n.LastIndexOf('|');
                        if (bar >= 0) n = n.Substring(bar + 1);
                        _clipMap[n] = c;
                        _clipMap[c.name] = c;
                    }
            }
            _clipMap.TryGetValue(name, out var clip);
            return clip;
        }

        public GameObject Hair(string name)
        {
            if (hairPrefabs == null) return null;
            foreach (var h in hairPrefabs) if (h != null && h.name == name) return h;
            return null;
        }
    }
}
