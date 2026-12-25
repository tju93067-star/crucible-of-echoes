using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>十层各自的地面、墙面和侧墙顶。每层地面是一张 4×4 格的连续大图，按世界坐标取格，房间和走廊接得上。</summary>
    public static class TileArt
    {
        private const int T = 102, Pad = 3, Block = T * 5 + Pad * 4;
        private static Texture2D _tex;
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();

        /// <summary>每层灯火的颜色。</summary>
        private static readonly Color[] Glow =
        {
            new Color(1f, 0.66f, 0.32f), new Color(0.66f, 1f, 0.42f), new Color(0.66f, 0.88f, 1f), new Color(1f, 0.74f, 0.46f), new Color(1f, 0.86f, 0.48f),
            new Color(1f, 0.78f, 0.42f), new Color(0.56f, 0.88f, 1f), new Color(0.74f, 0.66f, 1f), new Color(0.84f, 0.56f, 1f), new Color(1f, 0.56f, 0.26f)
        };

        public static Color LampColor(ChamberId c) => Glow[(int)c % 10];

        private static int Cell(float v) => ((Mathf.FloorToInt(v + 0.01f) % 4) + 4) % 4;

        public static Sprite Floor(ChamberId c, Vector2 at) => Cut(c, 0, Cell(at.x), Cell(at.y));
        public static Sprite Wall(ChamberId c, Vector2 at) => Cut(c, 1, Cell(at.x), 0);
        public static Sprite Side(ChamberId c, Vector2 at) => Cut(c, 2, 0, Cell(at.y));

        private static Sprite Cut(ChamberId chamber, int kind, int cx, int cy)
        {
            int k = (int)chamber % 10, id = k * 100 + kind * 16 + cx * 4 + cy;
            if (Cache.TryGetValue(id, out Sprite s) && s != null) return s;
            if (_tex == null) _tex = Resources.Load<Texture2D>("Rigs/tiles");
            int left = k % 5 * Block + Pad, top = _tex.height - (k / 5 * Block + Pad);
            int x = kind == 2 ? left + T * 4 + Pad * 2 : left + cx * T;
            int y = kind == 1 ? top - T * 4 - Pad * 2 - T : top - T * 4 + cy * T;
            s = Sprite.Create(_tex, new Rect(x, y, T, T), new Vector2(0.5f, 0.5f), T, 0, SpriteMeshType.FullRect);
            s.name = $"tile_{k}_{kind}_{cx}{cy}";
            return Cache[id] = s;
        }
    }
}
