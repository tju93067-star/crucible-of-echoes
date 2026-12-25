using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 2D视觉打击感特效管理器：跳字伤害、暴击提示、扩散像素冲击波环、电弧/激光连线与元素地面陷阱。
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        private class FloatingLabel
        {
            public GameObject Go;
            public TextMesh Tm;
            public Vector3 Velocity;
            public float Life;
            public float MaxLife;
            public float BaseScale;
        }

        private class ShockRing
        {
            public GameObject Go;
            public LineRenderer Lr;
            public float StartRadius;
            public float EndRadius;
            public float Width;
            public Color BaseColor;
            public float Life;
            public float MaxLife;
        }

        private class TransientBeam
        {
            public GameObject Go;
            public LineRenderer Lr;
            public Color BaseColor;
            public float Life;
            public float MaxLife;
        }

        private readonly List<FloatingLabel> _labels = new List<FloatingLabel>();
        private readonly List<ShockRing> _rings = new List<ShockRing>();
        private readonly List<TransientBeam> _beams = new List<TransientBeam>();
        private Material _lineMat;
        // 伤害跳字和冲击环每秒生成几十个，用完回收，避免反复创建造成的卡顿
        private readonly Stack<FloatingLabel> _labelPool = new Stack<FloatingLabel>();
        private readonly Stack<ShockRing> _ringPool = new Stack<ShockRing>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Shader sh = Shader.Find("Sprites/Default");
            _lineMat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            ParticleField.Create(transform, _lineMat);
            FloorScars.Create(transform, _lineMat);
            ShotTrails.Create(transform, _lineMat);
            ShotBursts.Create(transform);
            FoeCompass.Create(transform);
        }

        public Material GetLineMaterial() => _lineMat;

        /// <summary>画面文字关着时，飘字换成图标；名字后面带 ! 表示“不够、不行”，会打叉摇头。</summary>
        public void SpawnFloatingText(Vector3 worldPos, string text, Color color, float scale = 1f, float duration = 0.7f, string icon = null)
        {
            if (!ScreenText.On)
            {
                if (icon != null) SpawnIconPop(worldPos, icon);
                return;
            }
            FloatingLabel l = _labelPool.Count > 0 ? _labelPool.Pop() : CreateLabel();
            l.Go.SetActive(true);
            l.Go.transform.position = worldPos + new Vector3(Random.Range(-0.2f, 0.2f), 0.35f, 0f);
            l.Go.transform.localScale = Vector3.one;
            l.Tm.text = text;
            l.Tm.color = color;
            WorldText.Fit(l.Tm, 0.34f * scale);
            l.BaseScale = l.Go.transform.localScale.x;
            l.Velocity = new Vector3(Random.Range(-0.9f, 0.9f), 3.4f, 0f);
            l.Life = l.MaxLife = duration;
            _labels.Add(l);
        }

        private class IconPop { public Transform T; public SpriteRenderer Icon, Cross; public Vector3 At; public float Life, X; public bool Deny; }
        private readonly List<IconPop> _icons = new List<IconPop>();
        private readonly Stack<IconPop> _iconPool = new Stack<IconPop>();

        public void SpawnIconPop(Vector3 pos, string icon, float offsetX = 0f)
        {
            IconPop p = _iconPool.Count > 0 ? _iconPool.Pop() : null;
            if (p == null)
            {
                p = new IconPop { T = new GameObject("IconPop").transform };
                p.T.SetParent(transform);
                p.Icon = p.T.gameObject.AddComponent<SpriteRenderer>();
                var c = new GameObject("Cross");
                c.transform.SetParent(p.T, false);
                p.Cross = c.AddComponent<SpriteRenderer>();
                p.Cross.sprite = ScreenText.Icon("no");
                p.Icon.sortingOrder = SortingOrders.FloatingText;
                p.Cross.sortingOrder = SortingOrders.FloatingText + 1;
                if (AtmosphereController.Instance != null) p.Icon.sharedMaterial = p.Cross.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            }
            p.Deny = icon.EndsWith("!");
            if (p.Deny) ProceduralAudioManager.Instance?.PlaySfx("deny", 0.6f);
            p.Icon.sprite = ScreenText.Icon(icon.TrimEnd('!'));
            float k = 0.56f / Mathf.Max(0.01f, p.Icon.sprite.bounds.size.y);
            p.X = k;
            p.Cross.transform.localScale = Vector3.one * (0.36f / 0.5f / k);
            p.Cross.transform.localPosition = new Vector3(0.14f / k, -0.12f / k, 0f);
            p.Cross.enabled = p.Deny;
            p.At = pos + new Vector3(offsetX, 0.85f, 0f);
            p.Life = 0.95f;
            p.T.position = p.At;
            p.T.localScale = Vector3.zero;
            p.T.gameObject.SetActive(true);
            _icons.Add(p);
        }

        private void UpdateIconPops(float dt)
        {
            for (int i = _icons.Count - 1; i >= 0; i--)
            {
                IconPop p = _icons[i];
                p.Life -= dt;
                if (p.Life <= 0f) { p.T.gameObject.SetActive(false); _iconPool.Push(p); _icons.RemoveAt(i); continue; }
                float age = 0.95f - p.Life, g = Mathf.Min(1f, age * 6f) - 1f;
                float s = (1f + 2.7f * g * g * g + 1.7f * g * g) * Mathf.Clamp01(p.Life * 7f);
                p.T.localScale = Vector3.one * (p.X * Mathf.Max(0f, s));
                p.T.position = p.At + (p.Deny ? new Vector3(Mathf.Sin(age * 46f) * 0.10f * Mathf.Clamp01(1f - age * 2.2f), 0f, 0f) : new Vector3(0f, age * 0.7f, 0f));
            }
        }

        private FloatingLabel CreateLabel()
        {
            GameObject go = new GameObject("FloatTxt");
            go.transform.SetParent(transform);
            TextMesh tm = go.AddComponent<TextMesh>();
            Font fnt = CrucibleUIBuilder.GetFont();
            tm.font = fnt;
            tm.fontSize = 38;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.25f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (fnt != null) mr.sharedMaterial = fnt.material;
            mr.sortingOrder = SortingOrders.FloatingText;
            return new FloatingLabel { Go = go, Tm = tm };
        }

        public void SpawnShockwave(Vector3 center, float startR, float endR, Color color, float duration = 0.28f, float width = 0.12f)
        {
            ShockRing ring = _ringPool.Count > 0 ? _ringPool.Pop() : CreateRing();
            ring.Go.SetActive(true);
            ring.Go.transform.position = center;
            ring.Lr.startWidth = ring.Lr.endWidth = width;
            ring.Lr.startColor = ring.Lr.endColor = color;
            ring.StartRadius = startR;
            ring.EndRadius = endR;
            ring.Width = width;
            ring.BaseColor = color;
            ring.Life = ring.MaxLife = duration;
            _rings.Add(ring);
            UpdateRingPoints(ring, startR);
        }

        private ShockRing CreateRing()
        {
            GameObject go = new GameObject("ShockRing");
            go.transform.SetParent(transform);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 36;
            lr.sharedMaterial = _lineMat;
            lr.sortingOrder = SortingOrders.BeamAndVfx;
            return new ShockRing { Go = go, Lr = lr };
        }

        public void SpawnBeam(Vector3 from, Vector3 to, Color color, float width = 0.14f, float duration = 0.12f)
        {
            GameObject go = new GameObject("BeamLine");
            go.transform.SetParent(transform);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width;
            lr.endWidth = width * 0.5f;
            lr.sharedMaterial = _lineMat;
            lr.sortingOrder = SortingOrders.BeamAndVfx;
            lr.startColor = color;
            lr.endColor = Color.white;

            _beams.Add(new TransientBeam
            {
                Go = go,
                Lr = lr,
                BaseColor = color,
                Life = duration,
                MaxLife = duration
            });
        }

        public void SpawnLightningArc(Vector3 from, Vector3 to, Color color, float duration = 0.14f)
        {
            GameObject go = new GameObject("LightningArc");
            go.transform.SetParent(transform);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            const int segs = 6;
            lr.positionCount = segs + 1;
            Vector3 dir = to - from;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f).normalized;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < segs) p += perp * Random.Range(-0.28f, 0.28f);
                lr.SetPosition(i, p);
            }
            lr.startWidth = 0.11f;
            lr.endWidth = 0.06f;
            lr.sharedMaterial = _lineMat;
            lr.sortingOrder = SortingOrders.BeamAndVfx;
            lr.startColor = Color.white;
            lr.endColor = color;

            _beams.Add(new TransientBeam
            {
                Go = go,
                Lr = lr,
                BaseColor = color,
                Life = duration,
                MaxLife = duration
            });
        }

        // ---- 剪影：怪物阵亡时闪白、胀大、消散 ----
        private class Pop { public SpriteRenderer Sr; public float Life, MaxLife; public Vector3 Scale; public Color Col; public Vector2 Vel; }
        private readonly List<Pop> _pops = new List<Pop>();
        private readonly Stack<Pop> _popPool = new Stack<Pop>();

        public void SpawnSilhouette(SpriteRenderer src, Color color, Vector2 vel, float duration = 0.16f)
        {
            if (src == null || src.sprite == null) return;
            Pop p = null;
            if (_popPool.Count > 0) p = _popPool.Pop();
            else
            {
                p = new Pop { Sr = new GameObject("Silhouette").AddComponent<SpriteRenderer>() };
                p.Sr.transform.SetParent(transform);
                p.Sr.sharedMaterial = GameFeel.Solid;
                p.Sr.sortingOrder = SortingOrders.BeamAndVfx - 1;
            }
            p.Sr.gameObject.SetActive(true);
            p.Sr.sprite = src.sprite;
            p.Sr.flipX = src.flipX;
            p.Sr.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            p.Scale = src.transform.lossyScale;
            p.Vel = vel;
            p.Col = color;
            p.Life = p.MaxLife = duration;
            _pops.Add(p);
        }

        private void UpdatePops(float dt)
        {
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                Pop p = _pops[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    p.Sr.gameObject.SetActive(false);
                    _popPool.Push(p);
                    _pops.RemoveAt(i);
                    continue;
                }
                float t = 1f - p.Life / p.MaxLife;
                p.Sr.transform.position += (Vector3)(p.Vel * dt);
                p.Sr.transform.localScale = new Vector3(p.Scale.x * (1f + t * 0.55f), p.Scale.y * (1f - t * 0.75f), 1f);
                Color c = t < 0.35f ? Color.white : p.Col;
                c.a = 1f - t * t;
                p.Sr.color = c;
            }
        }

        private static void UpdateRingPoints(ShockRing ring, float radius)
        {
            int n = ring.Lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float ang = (i / (float)n) * Mathf.PI * 2f;
                ring.Lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, 0f));
            }
        }

        private void Update()
        {
            float dt = GameFeel.RealDt;
            UpdateIconPops(Time.deltaTime);
            UpdatePops(dt);

            for (int i = _labels.Count - 1; i >= 0; i--)
            {
                var l = _labels[i];
                l.Life -= dt;
                if (l.Life <= 0f || l.Go == null)
                {
                    if (l.Go != null) { l.Go.SetActive(false); _labelPool.Push(l); }
                    _labels.RemoveAt(i);
                    continue;
                }
                l.Go.transform.position += l.Velocity * dt;
                l.Velocity *= Mathf.Exp(-5.5f * dt);
                // 跳出来时先放大再回弹，读得清也更有分量
                float born = l.MaxLife - l.Life;
                float pop = born < 0.14f ? 1f + Mathf.Sin(born / 0.14f * Mathf.PI) * 0.42f : 1f;
                l.Go.transform.localScale = Vector3.one * (l.BaseScale * pop);
                Color c = l.Tm.color;
                c.a = Mathf.Clamp01(l.Life / (l.MaxLife * 0.45f));
                l.Tm.color = c;
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var r = _rings[i];
                r.Life -= dt;
                if (r.Life <= 0f || r.Go == null)
                {
                    if (r.Go != null) { r.Go.SetActive(false); _ringPool.Push(r); }
                    _rings.RemoveAt(i);
                    continue;
                }
                float p = 1f - (r.Life / r.MaxLife);
                float ease = 1f - (1f - p) * (1f - p) * (1f - p); // 先快后慢，像一下炸开
                UpdateRingPoints(r, Mathf.Lerp(r.StartRadius, r.EndRadius, ease));
                r.Lr.startWidth = r.Lr.endWidth = r.Width * (1f - p * 0.75f);
                Color c = r.BaseColor;
                c.a *= 1f - p;
                r.Lr.startColor = c;
                r.Lr.endColor = c;
            }

            for (int i = _beams.Count - 1; i >= 0; i--)
            {
                var b = _beams[i];
                b.Life -= dt;
                if (b.Life <= 0f || b.Go == null)
                {
                    if (b.Go != null) Destroy(b.Go);
                    _beams.RemoveAt(i);
                    continue;
                }
                Color c = b.BaseColor;
                c.a = Mathf.Clamp01(b.Life / b.MaxLife);
                b.Lr.startColor = c;
                b.Lr.endColor = c;
            }
        }
    }
}
