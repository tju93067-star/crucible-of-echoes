using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 动态准星：开火时四道刀口张开再收拢，打中时亮一个叉（击杀更大），装填时外圈走一圈进度。
    /// 金色那段是完美装填的时机，眼睛不用离开目标。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class Reticle : MaskableGraphic
    {
        public const float PerfectFrom = 0.34f, PerfectTo = 0.64f;
        private static readonly Color Cream = new Color(1f, 0.94f, 0.80f), Gold = new Color(1f, 0.80f, 0.30f), Ink = new Color(0.07f, 0.05f, 0.10f), Dim = new Color(0.62f, 0.58f, 0.62f);

        private static Reticle _i;
        private float _open, _hit, _hitSize, _ring, _burst, _progress, _spin;
        private bool _crit, _missed, _dry, _shown;

        public static Reticle Create(Transform root)
        {
            var holder = CrucibleUIBuilder.StretchRect("ReticleLayer", root);
            var c = holder.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = 260;
            RectTransform rt = CrucibleUIBuilder.CreateRect("Reticle", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            _i = rt.gameObject.AddComponent<Reticle>();
            _i.raycastTarget = false;
            rt.localScale = Vector3.one * 1.32f;
            _i.enabled = false;
            return _i;
        }

        /// <summary>准星亮着的时候 Keys 会把系统鼠标藏起来。</summary>
        public static bool Shown => _i != null && _i._shown;

        public static void Show(bool on)
        {
            if (_i == null || _i._shown == on) return;
            _i._shown = on;
            _i.enabled = on;
        }

        public static void Shot(float power) { if (_i != null) _i._open = Mathf.Min(26f, _i._open + 5f + 9f * power); }

        public static void Hit(bool crit, bool kill)
        {
            if (_i == null) return;
            if (_i._hit > 0.5f && _i._hitSize > 1f && !kill) return; // 击杀的大叉不被后面的小叉盖掉
            _i._hit = 1f;
            _i._crit = crit || kill;
            _i._hitSize = kill ? 1.5f : (crit ? 1.2f : 0.85f);
        }

        public static void Reloaded(bool perfect) { if (_i != null) _i._burst = perfect ? 1f : 0f; }

        private void Update()
        {
            float dt = GameFeel.RealDt;
            PlayerController p = PlayerController.Instance;
            _open = Mathf.Lerp(0f, _open, Mathf.Exp(-13f * dt));
            _hit = Mathf.Max(0f, _hit - dt * 5.5f);
            _burst = Mathf.Max(0f, _burst - dt * 3.2f);
            bool re = p != null && p.IsReloading;
            _ring = Mathf.MoveTowards(_ring, re ? 1f : 0f, dt * (re ? 9f : 6f));
            if (re) { _progress = Mathf.Clamp01(p.ReloadProgress); _missed = p.ReloadAttemptedThisCycle; }
            _spin = Mathf.Lerp(0f, _spin, Mathf.Exp(-9f * dt));
            WeaponRuntimeInstance w = p != null ? p.CurrentWeapon : null;
            _dry = w != null && w.CurrentMag <= 0 && w.ReserveAmmo == 0;

            // 按画面比例放，窗口多大都准
            Vector2 at = new Vector2(Input.mousePosition.x / Mathf.Max(1, Screen.width), Input.mousePosition.y / Mathf.Max(1, Screen.height));
            if ((ScriptedInput.On || Keys.UsingPad) && p != null && Camera.main != null)
                at = Camera.main.WorldToViewportPoint(p.transform.position + (Vector3)(ScriptedInput.On ? ScriptedInput.Aim.normalized * 4.5f : Keys.Aim(p.transform.position) * Keys.AimReach));
            rectTransform.anchorMin = rectTransform.anchorMax = at;
            rectTransform.anchoredPosition = Vector2.zero;
            SetVerticesDirty();
        }

        // ------------------------------------------------------------------ 画
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Color main = _dry ? Dim : Cream;
            float gap = 8f + _open;

            if (_ring > 0.01f)
            {
                float a = _ring, r = 33f + (1f - _ring) * 8f;
                Arc(vh, r, 9f, 0f, 1f, With(Ink, 0.78f * a));
                Arc(vh, r, 4f, 0f, _progress, With(Cream, 0.42f * a));
                Arc(vh, r, 5f, PerfectFrom, PerfectTo, With(_missed ? Dim : Gold, (_missed ? 0.45f : 0.95f) * a));
                bool now = !_missed && _progress >= PerfectFrom && _progress <= PerfectTo;
                Spoke(vh, _progress, r - 9f, r + 9f, 7.5f, With(Ink, a));
                Spoke(vh, _progress, r - 7f, r + 7f, 4f, With(now ? Color.white : Cream, a));
            }
            if (_burst > 0.01f)
            {
                float k = 1f - _burst, e = 1f - (1f - k) * (1f - k);
                Arc(vh, 30f + 26f * e, 7f * _burst, 0f, 1f, With(Gold, _burst));
            }

            // 四道刀口：外宽内尖
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Dir(i * 90f), n = new Vector2(-d.y, d.x);
                Blade(vh, d * (gap - 1.6f), d * (gap + 14.6f), n, 1.6f, 4.4f, Ink);
                Blade(vh, d * gap, d * (gap + 12.6f), n, 0.6f, 2.5f, main);
            }
            Diamond(vh, Vector2.zero, 4.4f, Ink);
            Diamond(vh, Vector2.zero, 2.5f, main);

            if (_hit > 0.01f)
            {
                float k = _hit * _hit, near = (10f + (1f - _hit) * 7f) * _hitSize, len = 11f * _hitSize;
                Color c = _crit ? Gold : Color.white;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 d = Dir(45f + i * 90f), n = new Vector2(-d.y, d.x);
                    Blade(vh, d * (near - 2f), d * (near + len + 2f), n, 3.2f * _hitSize, 1.8f, With(Ink, 0.85f * k));
                    Blade(vh, d * near, d * (near + len), n, 1.9f * _hitSize, 0.4f, With(c, k));
                }
            }
        }

        private static Color With(Color c, float a) { c.a = a; return c; }
        private static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
        private static Vector2 Clock(float t) => new Vector2(Mathf.Sin(t * 2f * Mathf.PI), Mathf.Cos(t * 2f * Mathf.PI));

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int n = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddVert(d, col, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }

        private static void Blade(VertexHelper vh, Vector2 a, Vector2 b, Vector2 n, float wa, float wb, Color c) => Quad(vh, a - n * wa, a + n * wa, b + n * wb, b - n * wb, c);
        private static void Diamond(VertexHelper vh, Vector2 at, float r, Color c) => Quad(vh, at + Vector2.up * r, at + Vector2.right * r, at + Vector2.down * r, at + Vector2.left * r, c);
        private static void Spoke(VertexHelper vh, float t, float r0, float r1, float w, Color c) { Vector2 d = Clock(t); Blade(vh, d * r0, d * r1, new Vector2(-d.y, d.x), w * 0.5f, w * 0.5f, c); }

        private static void Arc(VertexHelper vh, float r, float w, float from, float to, Color c)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((to - from) * 56f));
            if (to - from < 0.001f) return;
            Vector2 p = Clock(from);
            for (int i = 1; i <= n; i++)
            {
                Vector2 q = Clock(Mathf.Lerp(from, to, i / (float)n));
                Quad(vh, p * (r - w * 0.5f), p * (r + w * 0.5f), q * (r + w * 0.5f), q * (r - w * 0.5f), c);
                p = q;
            }
        }
    }
}
