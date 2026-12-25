using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 重印：同一块木版，换一套墨。每位主角除了原色还有三套，背着誓约凯旋来解锁。
    /// 立绘、头像和小人都在运行时按明暗换色，不另外存图。
    /// </summary>
    public static class Inks
    {
        public class Ink { public string NameCn; public Color A, B, C, D; public Vector4 Keep; }

        /// <summary>第几套需要凯旋到几度；第 0 套是原色。</summary>
        public static readonly int[] Need = { -1, 0, 4, 8 };
        public const int Count = 4;

        private static Ink I(string name, string a, string b, string c, string d, float hue = 0f, float half = 0f, float hold = 0f) =>
            new Ink { NameCn = name, A = Hex(a), B = Hex(b), C = Hex(c), D = Hex(d), Keep = new Vector4(hue, half, hold, 0f) };
        private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        private static readonly Dictionary<int, Ink[]> Sets = new Dictionary<int, Ink[]>
        {
            [0] = new[] { I("初版", "200d14", "8a1f22", "ea6a2c", "f7dfae"), I("夜班", "140f2c", "2c3c84", "74a3d6", "f6efdc", 38, 16, .95f), I("余烬", "100e14", "4a444e", "b5aaa0", "f8f0e0", 13, 13, .95f), I("鎏金", "0c0a12", "2e2024", "d79c2c", "fff2c4") },
            [1] = new[] { I("初版", "12123c", "3a3c9a", "8f90de", "f3e2ac"), I("晚霞", "1a0d1e", "6a2350", "d06f8f", "f8e6d2", 48, 12, .9f), I("极光", "0d1512", "28504a", "8fb98a", "f6eed0", 185, 18, .9f), I("鎏金", "0c0a14", "2c2028", "d79c34", "fff2c8") },
            [2] = new[] { I("初版", "1c0c1c", "8a1c3c", "dba23a", "f6e6c4"), I("雨夜", "0d1326", "1f4a78", "63a6bc", "f3ead2", 40, 14, .9f), I("堇色", "140e22", "43307a", "a07fc4", "f5e9dc", 345, 16, .9f), I("鎏金", "0c0a12", "2e2022", "d5982c", "fff1c4") },
            [4] = new[] { I("初版", "0a1c28", "1d6474", "7cc0c4", "f4f6f2"), I("山茶", "1c0f1c", "7a2f45", "dd8d74", "f9ecd6", 150, 24, .9f), I("雪青", "100f26", "3a3b86", "9a96d2", "f4eedc", 42, 14, .9f), I("鎏金", "0c0a12", "2e2322", "d49c34", "fff3cc") },
            [5] = new[] { I("初版", "101c18", "41564c", "9cb83e", "eef2c8"), I("锈", "150f1c", "5b2f3c", "c4785a", "f4e6cc", 172, 18, .95f), I("月照", "0d1424", "2b466e", "86a9c4", "f2ecd8", 60, 16, .95f), I("鎏金", "0c0a10", "2e2220", "d69c30", "fff2c6", 172, 18, .9f) },
        };

        public static Ink Get(int hero, int ink) => Sets.TryGetValue(hero, out Ink[] s) ? s[Mathf.Clamp(ink, 0, s.Length - 1)] : null;
        public static bool Unlocked(int hero, int ink) => ink <= 0 || Vows.Best(hero) >= Need[ink];

        /// <summary>这位主角现在穿的是哪一套。</summary>
        public static int Worn(int hero)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return 0;
            List<int> w = gm.SaveData.WornInks;
            int k = hero >= 0 && hero < w.Count ? w[hero] : 0;
            return k > 0 && k < Count && Sets.ContainsKey(hero) && Unlocked(hero, k) ? k : 0;
        }

        /// <summary>“hero_4” 这样的键对应的那一套；不是主角就用原色。</summary>
        public static int Worn(string key) => Worn(HeroOf(key));
        public static int HeroOf(string key) => key != null && key.StartsWith("hero_") && int.TryParse(key.Substring(5), out int id) ? id : -1;

        public static void Wear(int hero, int ink)
        {
            if (!Unlocked(hero, ink)) return;
            List<int> w = GameManager.Instance.SaveData.WornInks;
            while (w.Count <= hero) w.Add(0);
            w[hero] = ink;
        }

        /// <summary>从这个成绩涨到那个成绩，新解锁了哪几套。</summary>
        public static List<int> Between(int before, int after)
        {
            var got = new List<int>();
            for (int i = 1; i < Count; i++) if (before < Need[i] && after >= Need[i]) got.Add(i);
            return got;
        }

        private static readonly Dictionary<(Texture2D, int, int), Texture2D> Printed = new Dictionary<(Texture2D, int, int), Texture2D>();
        private static readonly Dictionary<(Sprite, int, int), Sprite> Sprites = new Dictionary<(Sprite, int, int), Sprite>();
        private static Material _press;

        public static Texture2D Print(Texture2D src, int hero, int ink)
        {
            Ink k = ink > 0 ? Get(hero, ink) : null;
            return k == null || src == null ? src : Press(src, k, (src, hero, ink));
        }

        private static Texture2D Press(Texture2D src, Ink k, (Texture2D, int, int) key)
        {
            if (Printed.TryGetValue(key, out Texture2D done) && done != null) return done;
            if (_press == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/Reprint");
                if (sh == null || !sh.isSupported) return src;
                _press = new Material(sh);
            }
            // 按 sRGB 原值传，着色器里自己换算
            _press.SetVector("_Ink0", k.A); _press.SetVector("_Ink1", k.B); _press.SetVector("_Ink2", k.C); _press.SetVector("_Ink3", k.D);
            _press.SetVector("_Keep", k.Keep);
            RenderTexture was = RenderTexture.active, rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt, _press);
            RenderTexture.active = rt;
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, src.mipmapCount > 1) { name = src.name + "_ink", filterMode = src.filterMode, wrapMode = src.wrapMode };
            tex.ReadPixels(new Rect(0f, 0f, src.width, src.height), 0, 0, src.mipmapCount > 1);
            tex.Apply(src.mipmapCount > 1, true);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            Printed[key] = tex;
            return tex;
        }

        public static Sprite Print(Sprite src, int hero, int ink)
        {
            if (src == null || ink <= 0 || Get(hero, ink) == null) return src;
            if (Sprites.TryGetValue((src, hero, ink), out Sprite s) && s != null) return s;
            Texture2D tex = Print(src.texture, hero, ink);
            if (tex == src.texture) return src;
            Rect r = src.rect;
            s = Sprite.Create(tex, r, new Vector2(src.pivot.x / r.width, src.pivot.y / r.height), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, src.border);
            Sprites[(src, hero, ink)] = s;
            return s;
        }

        /// <summary>选色用的墨滴，拿那一套墨印出来。</summary>
        public static Sprite Drop(int hero, int ink)
        {
            Sprite b = Resources.Load<Sprite>("UI/ink_drop");
            Ink k = Get(hero, ink);
            if (b == null || k == null) return b;
            var key = (b, hero, 100 + ink);
            if (Sprites.TryGetValue(key, out Sprite s) && s != null) return s;
            Texture2D tex = Press(b.texture, new Ink { A = k.A, B = k.B, C = k.C, D = k.D }, (b.texture, hero, 100 + ink));
            s = Sprite.Create(tex, b.rect, new Vector2(0.5f, 0.5f), b.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            Sprites[key] = s;
            return s;
        }

        /// <summary>立绘的图层大，换了墨色就把不再用的那几张放掉。</summary>
        public static void Tidy(int hero, int keep)
        {
            var drop = new List<(Texture2D, int, int)>();
            foreach (var kv in Printed) if (kv.Key.Item2 == hero && kv.Key.Item3 < 100 && kv.Key.Item3 != keep && kv.Value != null && kv.Value.name.StartsWith("pt_")) drop.Add(kv.Key);
            foreach (var k in drop) { Object.Destroy(Printed[k]); Printed.Remove(k); }
        }
    }
}
