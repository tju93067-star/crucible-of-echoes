using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrucibleOfEchoes
{
    /// <summary>破洞和异形房间的收边：洞口的碎砖、断面，以及整间房悬在深渊上的崖壁和投影。</summary>
    public static class Pit
    {
        private static Sprite _cell;

        public static void Dress(RoomController room, Transform root)
        {
            int w = room.WidthTiles, h = room.HeightTiles, k = (int)room.Chamber;
            Vector2 o = room.OriginBottomLeft;
            for (int y = 0; y < h; y++)
            {
                int run = 0; // 连着的上沿合成一条断面
                for (int x = 0; x <= w; x++)
                {
                    bool hole = room.CellAt(x, y) == 'o', top = hole && room.CellAt(x, y + 1) != 'o';
                    if (top) run++;
                    else if (run > 0) { Abyss.AddDrop(root, o.x + x - run, o.y + y + 1f, run, room.Chamber); run = 0; }
                    if (!hole) continue;

                    Mask(root, o + new Vector2(x + 0.5f, y + 0.5f));
                    int v = Random.Range(0, 2);
                    if (Floor(room, x, y + 1)) Rim(root, $"x{k}_n{v}", o + new Vector2(x + 0.5f, y + 1f), Vector2.down);
                    if (Floor(room, x - 1, y)) Rim(root, $"x{k}_w{v}", o + new Vector2(x, y + 0.5f), Vector2.right);
                    if (Floor(room, x + 1, y)) Rim(root, $"x{k}_e{v}", o + new Vector2(x + 1f, y + 0.5f), Vector2.left);
                    if (Floor(room, x, y - 1)) Rim(root, $"x{k}_s{v}", o + new Vector2(x + 0.5f, y), Vector2.up);
                }
            }

            // 外形相同的几行合成一块石台，各自挂崖壁和投影
            int from = 0;
            string last = null;
            for (int y = 0; y <= h; y++)
            {
                string row = null;
                if (y < h)
                {
                    var c = new char[w];
                    for (int x = 0; x < w; x++) c[x] = room.IsOpen(x, y) || room.IsWallCell(x, y) ? '1' : '0';
                    row = new string(c);
                }
                if (row == last) continue;
                if (last != null) Slabs(root, room, last, from, y);
                last = row;
                from = y;
            }
        }

        private static void Slabs(Transform root, RoomController room, string row, int y0, int y1)
        {
            for (int x = 0; x < row.Length; x++)
            {
                if (row[x] != '1') { Mask(root, room.OriginBottomLeft + new Vector2(x + 0.5f, (y0 + y1) * 0.5f), y1 - y0); continue; }
                int end = x;
                while (end < row.Length && row[end] == '1') end++;
                Abyss.AddLedge(root, new Rect(room.OriginBottomLeft + new Vector2(x, y0), new Vector2(end - x, y1 - y0)), room.Chamber);
                x = end - 1;
            }
        }

        private static bool Floor(RoomController room, int x, int y)
        {
            char c = room.CellAt(x, y);
            return c == '.' || c == '#';
        }

        private static void Rim(Transform root, string key, Vector2 edge, Vector2 into)
        {
            var go = new GameObject(key);
            go.transform.SetParent(root);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShotArt.Get(key)[0];
            Vector2 half = sr.sprite.bounds.extents;
            go.transform.position = edge + new Vector2(into.x * half.x, into.y * half.y);
            sr.sortingOrder = SortingOrders.Floor + (into.y < 0f ? 2 : 3);
        }

        private static void Mask(Transform root, Vector2 at, float tall = 1f)
        {
            if (_cell == null) _cell = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
            var go = new GameObject("NoLight");
            go.transform.SetParent(root);
            go.transform.position = at;
            go.transform.localScale = new Vector3(1f, tall, 1f);
            go.AddComponent<SpriteMask>().sprite = _cell;
        }
    }

    /// <summary>掉进深渊：沉到地板下面，越来越小、越来越暗。</summary>
    public class Plunge : MonoBehaviour
    {
        private float _t, _spin, _size;
        private Vector3 _from;
        private System.Action<Color> _tint;

        /// <summary>接管一具骨架，让它自己掉下去。</summary>
        public static void Take(Transform rig, Vector2 push, System.Action<Color> tint)
        {
            var go = new GameObject("Plunge");
            go.transform.position = rig.position;
            var group = go.AddComponent<SortingGroup>();
            group.sortingOrder = SortingOrders.VoidBg + 9; // 在断面前面、地板后面
            rig.SetParent(go.transform, true);
            foreach (SortingGroup g in rig.GetComponentsInChildren<SortingGroup>()) g.enabled = false;
            var p = go.AddComponent<Plunge>();
            p._from = go.transform.position + (Vector3)(push.normalized * 0.35f);
            p._spin = push.x < 0f ? 150f : -150f;
            p._size = 1f;
            p._tint = tint;
        }

        private void Update()
        {
            _t += Time.deltaTime / 0.75f;
            if (_t >= 1f) { Destroy(gameObject); return; }
            float s = Mathf.Lerp(_size, 0.24f, _t * (2f - _t));
            transform.localScale = new Vector3(s, s, 1f);
            transform.position = Vector3.Lerp(transform.position, _from + Vector3.down * (2.2f * _t * _t), 1f - Mathf.Exp(-18f * Time.deltaTime));
            transform.rotation = Quaternion.Euler(0f, 0f, _spin * _t * _t);
            float b = 1f - 0.92f * _t;
            _tint?.Invoke(new Color(b, b, b * 1.1f, 1f - Mathf.Clamp01((_t - 0.75f) * 4f)));
        }
    }
}
