using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 换层过场：两片黑幕沿一道斜刀口合拢，再裂开一条缝，露出下一层的木刻版画。
    /// 主角背对着我们站在台地上，下面一排徽章是这一趟走过的路。点一下或按空格可以跳过。
    /// </summary>
    public class ChapterCard : MonoBehaviour
    {
        public static ChapterCard Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private const float Band = 304f, Center = 46f, Far = 780f;
        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

        /// <summary>每层版画的主色：刀口两道边用它。</summary>
        private static readonly Color[] Accents =
        {
            Hex(0xF0A23C), Hex(0xA8D23C), Hex(0xE8A24A), Hex(0xF07A5A), Hex(0xFBC04A), Hex(0xFBD86A), Hex(0x8FE0E8), Hex(0x58E0F0), Hex(0xB89AF0), Hex(0xFF8A3A), Hex(0xF0A23C)
        };

        private LivingPortrait _vista, _hero;
        private RectTransform _vistaRt, _heroRt, _route, _words;
        private SlashShutter _shutter;
        private CanvasGroup _routeGroup;
        private Text _title, _sub;
        private float _age;
        private bool _skip;

        private static Color Hex(int v) => new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);

        public static ChapterCard Create(Transform root)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("ChapterCard", root);
            var c = rt.gameObject.AddComponent<ChapterCard>();
            c.Build(rt);
            Instance = c;
            rt.gameObject.SetActive(false);
            return c;
        }

        private void Build(RectTransform rt)
        {
            _vistaRt = CrucibleUIBuilder.CreateRect("Vista", rt, Mid, Mid, Mid, new Vector2(0f, Center), new Vector2(2600f, 1100f));
            _vista = LivingPortrait.Create(_vistaRt);
            _heroRt = CrucibleUIBuilder.CreateRect("Hero", rt, Mid, Mid, Mid, Vector2.zero, new Vector2(1000f, 1000f));
            _hero = LivingPortrait.Create(_heroRt);
            _hero.Focus = new Vector2(200f, 400f);

            RectTransform cover = CrucibleUIBuilder.StretchRect("Cover", rt);
            cover.gameObject.AddComponent<Canvas>(); // 立绘自带画布，盖在上面的东西也得有自己的
            var sh = new GameObject("Shutter", typeof(RectTransform), typeof(CanvasRenderer));
            var srt = (RectTransform)sh.transform;
            srt.SetParent(cover, false);
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            _shutter = sh.AddComponent<SlashShutter>();
            _shutter.raycastTarget = false;
            _shutter.Center = Center;

            _route = CrucibleUIBuilder.CreateRect("Route", cover, Mid, Mid, Mid, new Vector2(0f, -440f), new Vector2(1200f, 180f));
            _routeGroup = _route.gameObject.AddComponent<CanvasGroup>();
            _words = CrucibleUIBuilder.CreateRect("Words", cover, Mid, Mid, new Vector2(0f, 0.5f), new Vector2(-880f, 446f), new Vector2(1400f, 110f));
            _title = CrucibleUIBuilder.CreateText("Title", _words, "", 50, new Color(0.98f, 0.92f, 0.76f), TextAnchor.MiddleLeft, FontStyle.Bold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1400f, 66f));
            _title.font = CrucibleUIBuilder.GetTitleFont();
            _sub = CrucibleUIBuilder.CreateText("Sub", _words, "", 22, new Color(0.80f, 0.74f, 0.70f), TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 4f), new Vector2(1400f, 32f));
        }

        /// <summary>vista：0–9 是楼层，10 是圣所。mid 在黑幕完全合拢时执行，卡顿藏在黑幕后面。</summary>
        public void Play(int vista, string title, string sub, Action mid)
        {
            if (IsOpen) { StopAllCoroutines(); }
            gameObject.SetActive(true);
            _title.text = title;
            _sub.text = sub;
            StartCoroutine(Run(vista, mid));
        }

        private void Update()
        {
            _age += Mathf.Min(GameFeel.RealDt, 0.05f);
            if (_age > 1.1f && !ScriptedInput.On && (Input.GetMouseButtonDown(0) || Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Escape))) _skip = true;
        }

        private IEnumerator Run(int vista, Action mid)
        {
            _age = 0f;
            _skip = false;
            _vistaRt.gameObject.SetActive(false);
            _heroRt.gameObject.SetActive(false);
            _words.gameObject.SetActive(false);
            _routeGroup.alpha = 0f;
            _shutter.Accent = Accents[Mathf.Clamp(vista, 0, Accents.Length - 1)];

            // 合拢：越来越快，撞上时一声闷响
            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.55f, 0.7f);
            yield return Tween(0.30f, x => _shutter.Set(Mathf.Lerp(Far, 0f, x * x * x), 0f));
            ProceduralAudioManager.Instance?.PlaySfx("hit_enemy", 0.9f, 0.55f);
            yield return Tween(0.09f, x => _shutter.Set(0f, 1f - x));

            try { mid?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            Resources.UnloadUnusedAssets();
            yield return null;

            PlayerController p = PlayerController.Instance;
            _vistaRt.gameObject.SetActive(true);
            bool art = _vista.Show("v" + vista);
            if (art)
            {
                _vista.Replay();
                _heroRt.gameObject.SetActive(true);
                if (p == null || p.ClassDef == null || !_hero.Show("back_" + p.ClassDef.Id)) _heroRt.gameObject.SetActive(false);
                else _hero.Replay();
                _words.gameObject.SetActive(ScreenText.On);
                List<RunSummary.Step> steps = null;
                RunSummary.Clear(_route);
                GameManager gm = GameManager.Instance;
                if (vista < 10 && gm != null)
                {
                    steps = RunSummary.Route(_route, gm, false);
                    RunSummary.ShowAll(steps);
                    steps = steps.FindAll(s => s.Rt.name == "Node");
                }
                RectTransform here = steps != null && steps.Count > 0 ? steps[steps.Count - 1].Rt : null;
                if (here != null) here.localScale = Vector3.zero;
                yield return null;

                float shown = 0f, stay = vista < 10 ? 2.35f : 1.7f;
                bool popped = false;
                while (shown < stay && !_skip)
                {
                    shown += Mathf.Min(GameFeel.RealDt, 0.05f);
                    float o = Mathf.Clamp01(shown / 0.38f), open = 1f - Mathf.Pow(1f - o, 4f);
                    _shutter.Set(Band * (open + 0.05f * Mathf.Sin(o * Mathf.PI)), 0f);
                    Frame(shown / 3f, shown);
                    _routeGroup.alpha = Mathf.Clamp01((shown - 0.25f) * 5f);
                    if (here != null && shown > 0.75f)
                    {
                        if (!popped) { popped = true; ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.8f, 0.8f); }
                        float k = Mathf.Clamp01((shown - 0.75f) / 0.22f), q = k - 1f;
                        here.localScale = Vector3.one * (1f + 2.7f * q * q * q + 1.7f * q * q);
                    }
                    yield return null;
                }
                float from = _shutter.Gap, fade = _routeGroup.alpha;
                yield return Tween(0.15f, x => { _shutter.Set(Mathf.Lerp(from, 0f, x * x), 0f); _routeGroup.alpha = fade * (1f - x); Frame(shown / 3f, shown); });
                ProceduralAudioManager.Instance?.PlaySfx("hit_enemy", 0.5f, 0.8f);
            }

            _words.gameObject.SetActive(false);
            _routeGroup.alpha = 0f;
            _vistaRt.gameObject.SetActive(false);
            _heroRt.gameObject.SetActive(false);
            yield return Tween(0.34f, x => _shutter.Set(Mathf.Lerp(0f, Far, 1f - Mathf.Pow(1f - x, 2.2f)), Mathf.Clamp01(1f - x * 5f)));
            gameObject.SetActive(false);
        }

        /// <summary>镜头缓缓推向地标，主角几步走到台地上站定。</summary>
        private void Frame(float slow, float t)
        {
            float wide = Mathf.Max(1f, ((RectTransform)transform).rect.width / 1920f);
            _vista.Zoom = wide * (1.02f + slow * 0.045f);
            _vista.Focus = new Vector2(948f + slow * 34f, 384f);
            float walk = Mathf.Clamp01(t / 0.85f), ease = 1f - (1f - walk) * (1f - walk);
            Vector2 foot = _vista.ToLocal(430f - 190f * (1f - ease), 641f);
            foot.y += Mathf.Abs(Mathf.Sin(walk * Mathf.PI * 3f)) * 9f * (1f - walk * 0.4f);
            _heroRt.anchoredPosition = foot + new Vector2(0f, Center);
            _hero.Zoom = 0.72f * _vista.Zoom;
        }

        private IEnumerator Tween(float seconds, Action<float> f)
        {
            for (float t = 0f; t < seconds; t += Mathf.Min(GameFeel.RealDt, 0.05f)) { f(t / seconds); yield return null; }
            f(1f);
        }
    }

    /// <summary>两片黑幕和它们的刀口：Gap 是缝隙的一半高，0 是合拢，很大就是全开。</summary>
    public class SlashShutter : MaskableGraphic
    {
        public float Gap { get; private set; }
        public float Center, Slope = 0.07f;
        public Color Accent = Color.white;
        private float _flash;

        private static readonly Color Ink = new Color(0.050f, 0.036f, 0.075f), Plum = new Color(0.20f, 0.135f, 0.25f), Cream = new Color(0.97f, 0.89f, 0.72f);

        public void Set(float gap, float flash) { Gap = gap; _flash = flash; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float w = r.width * 0.5f + 30f, h = r.height * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                if (Gap > h + Mathf.Abs(Center) + w * Slope + 40f) continue;
                Strip(vh, s, w, 0f, h * 3f, 0f, h * 3f, Ink);
                for (int k = 0; k < 9; k++) // 刀口旁的排线，越远越细
                {
                    float at = 34f + k * 12f, th = 6.5f * (1f - k / 9f);
                    bool left = (k * 7 + (s > 0 ? 0 : 3)) % 2 == 0;
                    Strip(vh, s, w, at, at + (left ? th : 0.4f), at, at + (left ? 0.4f : th), Plum);
                }
                Strip(vh, s, w, 0f, 9f, 0f, 13f, Color.Lerp(Accent, Color.white, _flash));
                Strip(vh, s, w, 18f, 20.5f, 20f, 22.5f, Color.Lerp(new Color(Cream.r, Cream.g, Cream.b, 0.85f), Color.white, _flash));
            }
            if (_flash > 0f)
            {
                Color glow = Color.Lerp(Accent, Color.white, 0.6f);
                for (int s = -1; s <= 1; s += 2) Fade(vh, s, w, 170f, new Color(glow.r, glow.g, glow.b, _flash * 0.75f));
            }
        }

        /// <summary>沿刀口的一条：左端从 a0 到 a1，右端从 b0 到 b1（离刀口的距离）。</summary>
        private void Strip(VertexHelper vh, int s, float w, float a0, float a1, float b0, float b1, Color c)
        {
            float l = Center - Slope * w + s * Gap, r = Center + Slope * w + s * Gap;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(-w, l + s * a0), c, Vector2.zero);
            vh.AddVert(new Vector3(-w, l + s * a1), c, Vector2.zero);
            vh.AddVert(new Vector3(w, r + s * b1), c, Vector2.zero);
            vh.AddVert(new Vector3(w, r + s * b0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        private void Fade(VertexHelper vh, int s, float w, float reach, Color c)
        {
            float l = Center - Slope * w + s * Gap, r = Center + Slope * w + s * Gap;
            Color none = new Color(c.r, c.g, c.b, 0f);
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(-w, l), c, Vector2.zero);
            vh.AddVert(new Vector3(-w, l + s * reach), none, Vector2.zero);
            vh.AddVert(new Vector3(w, r + s * reach), none, Vector2.zero);
            vh.AddVert(new Vector3(w, r), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
