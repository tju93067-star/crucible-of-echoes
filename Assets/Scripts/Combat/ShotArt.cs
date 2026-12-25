using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>弹丸、命中爆花、枪口焰（shots），圣物、灵宠、敌弹、危险区（items），场景道具和 HUD 图标（props），地毯、地贴、大徽（decor），首领绝招（ult）的图集。每个名字对应几帧，用到时才切成 Sprite。</summary>
    public static class ShotArt
    {
        [Serializable] private class Frame { public float x, y, w, h, px, py; }
        [Serializable] private class Shot { public string key; public Frame[] frames; [NonSerialized] public Texture2D Tex; [NonSerialized] public float Ppu; }
        [Serializable] private class Sheet { public float ppu; public Shot[] shots; }

        private static readonly string[] Atlases = { "shots", "items", "props", "decor", "ult", "air", "cue", "rule", "pit", "kiln", "hearth", "scars", "crests", "camp", "finale" };
        private static Texture2D _tex;
        private static Dictionary<string, Shot> _shots;
        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();

        private static void Open()
        {
            if (_shots != null && _tex != null) return;
            Cache.Clear();
            _shots = new Dictionary<string, Shot>();
            foreach (string name in Atlases)
            {
                _tex = Resources.Load<Texture2D>("Rigs/" + name);
                var sheet = JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Rigs/" + name).text);
                foreach (Shot s in sheet.shots) { s.Tex = _tex; s.Ppu = sheet.ppu; _shots[s.key] = s; }
            }
        }

        public static bool Has(string key) { Open(); return key != null && _shots.ContainsKey(key); }

        public static Sprite[] Get(string key)
        {
            Open();
            if (Cache.TryGetValue(key, out Sprite[] got) && got[0] != null) return got;
            if (!_shots.TryGetValue(key, out Shot s)) { Debug.LogError("图集里没有 " + key); s = _shots["mote"]; }
            var list = new Sprite[s.frames.Length];
            for (int i = 0; i < list.Length; i++)
            {
                Frame f = s.frames[i];
                list[i] = Sprite.Create(s.Tex, new Rect(f.x, f.y, f.w, f.h), new Vector2(f.px, f.py), s.Ppu, 0, SpriteMeshType.FullRect);
                list[i].name = key + "_" + i;
            }
            return Cache[key] = list;
        }
    }

    /// <summary>命中时炸开的小图：火花、冰碴、墨花、音环……播完回收。</summary>
    public class ShotBursts : MonoBehaviour
    {
        private class B { public GameObject Go; public SpriteRenderer Sr; public Sprite[] F; public float Age, Step; }
        private static ShotBursts _i;
        private readonly List<B> _live = new List<B>();
        private readonly Stack<B> _pool = new Stack<B>();

        public static int LiveCount => _i != null ? _i._live.Count : 0;

        public static void Create(Transform parent)
        {
            var go = new GameObject("ShotBursts");
            go.transform.SetParent(parent, false);
            _i = go.AddComponent<ShotBursts>();
        }

        public static void Pop(string kind, Vector2 pos, float scale, float step = 0.042f)
        {
            if (_i == null || kind == null || _i._live.Count > 40) return;
            B b = _i._pool.Count > 0 ? _i._pool.Pop() : null;
            if (b == null)
            {
                b = new B { Go = new GameObject("Burst") };
                b.Go.transform.SetParent(_i.transform, false);
                b.Sr = b.Go.AddComponent<SpriteRenderer>();
                b.Sr.sortingOrder = SortingOrders.Projectile + 1;
                if (AtmosphereController.Instance != null) b.Sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            }
            b.F = ShotArt.Get("hit_" + kind);
            b.Age = 0f;
            b.Step = step;
            b.Sr.sprite = b.F[0];
            b.Sr.flipX = UnityEngine.Random.value < 0.5f;
            b.Go.transform.position = pos;
            b.Go.transform.rotation = Quaternion.Euler(0f, 0f, kind == "ink" || kind == "crumb" || kind == "stone" ? UnityEngine.Random.Range(0, 4) * 90f : UnityEngine.Random.Range(-25f, 25f));
            b.Go.transform.localScale = Vector3.one * scale * Balance.ShotSize;
            b.Go.SetActive(true);
            _i._live.Add(b);
        }

        private void Update()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                B b = _live[i];
                b.Age += Time.deltaTime;
                int f = (int)(b.Age / b.Step);
                if (f < b.F.Length) { b.Sr.sprite = b.F[f]; continue; }
                b.Go.SetActive(false);
                _pool.Push(b);
                _live[i] = _live[_live.Count - 1];
                _live.RemoveAt(_live.Count - 1);
            }
        }
    }
}
