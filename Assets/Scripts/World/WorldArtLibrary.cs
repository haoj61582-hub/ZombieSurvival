using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>
    /// 世界物件贴图库（放在 GameAssets/Resources 里，运行时加载）：地面、地板、墙、楼梯、屋顶……
    /// 贴图文件在 Assets/GameAssets/Objects/ 下，直接替换 PNG 就能换美术；
    /// 库里没有的贴图，WorldArt 会退回用代码生成。
    /// 由编辑器菜单 Tools/Assets/Organize（整理素材）自动生成。
    /// </summary>
    public class WorldArtLibrary : ScriptableObject
    {
        public Texture2D[] textures;

        static WorldArtLibrary _instance;
        static bool _searched;
        Dictionary<string, Texture2D> _map;

        public static WorldArtLibrary Instance
        {
            get
            {
                if (_instance == null && !_searched)
                {
                    _instance = Resources.Load<WorldArtLibrary>("WorldArtLibrary");
                    _searched = _instance == null;
                }
                return _instance;
            }
        }

        public Texture2D Get(string key)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, Texture2D>();
                if (textures != null)
                    foreach (var t in textures)
                        if (t != null) _map[t.name] = t;
            }
            _map.TryGetValue(key, out var tex);
            return tex;
        }
    }
}
