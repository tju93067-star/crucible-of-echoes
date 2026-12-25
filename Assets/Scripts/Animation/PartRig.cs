using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 分件骨架的公用部分：读部件数据，按每个部件的动作类型摆姿势，闪白，散架。首领和怪物都用它。
    /// </summary>
    public class PartRig
    {
        [Serializable] public class RectI { public int x, y, w, h; }
        [Serializable] public class PartData { public string name, parent, kind, show; public int order; public float x, y, px, py, amp, freq, phase, wind, rel; public RectI fill, line; }
        [Serializable] public class RigData { public string key; public float ppu; public bool flip; public PartData[] parts; }
        public class Art { public RigData D; public Sprite[] Fill, Line; }

        public enum K { Still, Body, Head, Arm, Aim, Spin, Cloth, Orbit, Float, Glow, Ring, Jaw, Lidup, Tick, Swing, Door, Heave, Reach, Leg }
        public enum Show { On, Rage, Calm, Lid }

        public class Part
        {
            public PartData D;
            public K Kind;
            public Show When;
            public Transform T;
            public SpriteRenderer Fill, Line;
            public Material Mat;
            public Vector2 Rest, Out;
            public float Droop;     // 垂下来的部件 -1，朝上长的 +1，横着的 0
            public Spring S;
            public float Kick;
            public Vector2 Vel;     // 散架用
            public float Rot, Height, Fall;
        }

        /// <summary>这一帧的整体状态。T 是动作时间（按格走的角色会跳着变），Time 是连续时间；速度已换算到自身朝向。</summary>
        public struct Frame
        {
            public float T, Time, Seed, Walk, Move, Vx, Vy, Windup;
            public bool Talking, Rage, CanFlip, Giant;
            public float Open;
            public Vector2 Look;
        }

        private const float Px = 1f / 43f;
        public readonly Part[] Parts;
        private bool _isWhite;
        private float _blink = 2f, _ticks;

        public static Art Cut(Texture2D tex, RigData data)
        {
            int n = data.parts.Length;
            var a = new Art { D = data, Fill = new Sprite[n], Line = new Sprite[n] };
            for (int i = 0; i < n; i++)
            {
                PartData d = data.parts[i];
                Sprite One(RectI r) => Sprite.Create(tex, new Rect(r.x, r.y, r.w, r.h), new Vector2(d.px, d.py), data.ppu, 0, SpriteMeshType.FullRect);
                a.Fill[i] = One(d.fill);
                a.Line[i] = One(d.line);
            }
            return a;
        }

        public static Transform Node(string n, Transform p, Vector2 at)
        {
            var t = new GameObject(n).transform;
            t.SetParent(p, false);
            t.localPosition = at;
            return t;
        }

        public PartRig(Transform body, Art art)
        {
            Material unlit = AtmosphereController.Instance != null ? AtmosphereController.Instance.UnlitSprite : null;
            int n = art.D.parts.Length;
            Parts = new Part[n];
            var byName = new Dictionary<string, Part>();
            for (int i = 0; i < n; i++)
            {
                PartData d = art.D.parts[i];
                var p = new Part { D = d, Kind = (K)Enum.Parse(typeof(K), d.kind, true), When = (Show)Enum.Parse(typeof(Show), d.show, true) };
                p.T = Node(d.name, body, Vector2.zero);
                p.Fill = Layer(p.T, "Fill", art.Fill[i], d.order * 4);
                p.Line = Layer(p.T, "Line", art.Line[i], d.order >= 20 ? d.order / 2 * 8 - 1 : d.order * 4 - 400);
                if (p.Kind == K.Glow && unlit != null) p.Fill.sharedMaterial = unlit;
                p.Mat = p.Fill.sharedMaterial;
                p.Droop = d.py > 0.62f ? -1f : (d.py < 0.38f ? 1f : 0f);
                p.Out = new Vector2((0.5f - d.px) * d.fill.w, (0.5f - d.py) * d.fill.h).normalized;
                Parts[i] = p;
                byName[d.name] = p;
            }
            foreach (Part p in Parts)
            {
                Vector2 at = new Vector2(p.D.x, p.D.y);
                if (p.D.parent != "root" && byName.TryGetValue(p.D.parent, out Part up))
                {
                    p.T.SetParent(up.T, false);
                    at -= new Vector2(up.D.x, up.D.y);
                }
                p.Rest = at;
                p.T.localPosition = at;
                p.T.gameObject.SetActive(p.When == Show.On || p.When == Show.Calm);
            }
        }

        private static SpriteRenderer Layer(Transform t, string name, Sprite s, int order)
        {
            var sr = Node(name, t, Vector2.zero).gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>挨打：布料和下巴乱甩一下。</summary>
        public void Jolt(float strength)
        {
            foreach (Part p in Parts) if (p.Kind == K.Cloth || p.Kind == K.Jaw || p.Kind == K.Lidup) p.S.V += Random.Range(-60f, 60f) * strength;
        }

        /// <summary>出招：手臂甩出去，转轮猛转，箱盖和下巴弹开。</summary>
        public void Release()
        {
            foreach (Part p in Parts)
            {
                if (p.Kind == K.Arm || p.Kind == K.Aim) p.S.V += p.D.rel * 15f;
                else if (p.Kind == K.Door) p.S.V += 16f;
                else if (p.Kind == K.Jaw) p.S.V += 40f;
                else if (p.Kind == K.Lidup) p.S.V += 420f;
                else if (p.Kind == K.Spin || p.Kind == K.Ring) p.Kick = 1f;
                else if (p.Kind == K.Tick) p.S.V += p.D.amp * 20f;
            }
        }

        public void Snarl() { foreach (Part p in Parts) if (p.Kind == K.Jaw) p.S.V += 46f; else if (p.Kind == K.Cloth) p.S.V += 90f * Mathf.Sign(p.D.x); }

        public void Paint(bool white, Color tint)
        {
            Color c = white ? Color.white : tint;
            foreach (Part p in Parts)
            {
                if (white != _isWhite) p.Fill.sharedMaterial = white ? GameFeel.Solid : p.Mat;
                if (p.Fill.color != c) p.Fill.color = c;
            }
            _isWhite = white;
        }

        /// <summary>精英怪：外轮廓换成会变色的亮边。</summary>
        public void GlowOutline() { foreach (Part p in Parts) p.Line.sharedMaterial = GameFeel.Solid; }
        public void OutlineColor(Color c) { foreach (Part p in Parts) p.Line.color = c; }

        public void Tick(in Frame f, float dt)
        {
            _blink -= dt;
            if (_blink < -0.13f) _blink = Random.value < 0.2f ? 0.22f : Random.Range(1.6f, 4.2f);
            _ticks += dt * (f.Rage ? 1.6f : 1f);

            foreach (Part p in Parts)
            {
                if (p.When != Show.On)
                {
                    bool on = p.When == Show.Rage ? f.Rage : (p.When == Show.Calm ? !f.Rage : _blink < 0f);
                    if (p.T.gameObject.activeSelf != on) p.T.gameObject.SetActive(on);
                    if (!on) continue;
                }
                PartData d = p.D;
                float s = Mathf.Sin(f.T * d.freq * 2f + d.phase * 2f), ang = 0f;
                Vector2 at = p.Rest;
                Vector3 sc = Vector3.one;
                switch (p.Kind)
                {
                    case K.Body:
                        at.y += s * d.amp * Px * 0.7f;
                        sc = new Vector3(1f - s * d.amp * 0.008f, 1f + s * d.amp * 0.011f, 1f);
                        break;
                    case K.Head:
                        ang = s * d.amp + (f.Giant ? f.Look.x * 4f : f.Look.y * 9f - Mathf.Abs(f.Look.x) * 2f) + (f.Talking ? Mathf.Sin(Time.time * 17f) * 2.6f : 0f) - f.Windup * 5f;
                        at += new Vector2(f.CanFlip ? Mathf.Abs(f.Look.x) : f.Look.x, f.Look.y) * (2.2f * Px) + new Vector2(0f, Mathf.Sin(f.T * d.freq * 2f - 0.7f) * d.amp * 0.35f * Px);
                        break;
                    case K.Arm:
                        ang = s * d.amp + p.S.Step(d.wind * f.Windup * f.Windup, 210f, 15f, dt) + (f.Talking ? Mathf.Sin(Time.time * 7f + d.phase * 3f) * 6f : 0f) + Mathf.Sin(f.Walk + d.phase * 6f) * 5f * f.Move;
                        break;
                    case K.Aim: // 端枪瞄着主角
                        ang = Mathf.Clamp(Mathf.Atan2(f.Look.y, Mathf.Max(0.12f, Mathf.Abs(f.Look.x))) * Mathf.Rad2Deg, -62f, 62f) + s * d.amp + p.S.Step(d.wind * f.Windup, 260f, 17f, dt);
                        break;
                    case K.Lidup: // 箱盖一张一合
                        ang = Mathf.Max(0f, s) * d.amp * 0.35f * (0.3f + f.Move) + p.S.Step(d.amp * f.Windup, 260f, 13f, dt);
                        break;
                    case K.Cloth:
                    {
                        float drag = p.Droop < 0f ? -f.Vx * 7f : (p.Droop > 0f ? f.Vx * 5f : -f.Vy * 7f);
                        float flutter = s * d.amp + Mathf.Sin(f.T * d.freq * 5.3f + d.phase) * d.amp * 0.3f * (0.4f + f.Move);
                        ang = p.S.Step(Mathf.Clamp(drag, -26f, 26f) + flutter, 90f, 8f, dt);
                        break;
                    }
                    case K.Spin:
                        p.Kick = Mathf.Max(0f, p.Kick - dt * 1.3f);
                        p.S.X += d.amp * dt * (1f + f.Windup * 2.5f + p.Kick * 7f) * (f.Rage ? 1.6f : 1f);
                        ang = p.S.X;
                        break;
                    case K.Ring:
                    {
                        p.Kick = Mathf.Max(0f, p.Kick - dt * 1.1f);
                        p.S.X += dt * d.freq * 1.9f * (1f + f.Windup * 1.5f + p.Kick * 6f);
                        float c = Mathf.Cos(p.S.X);
                        sc.x = d.amp >= 1f ? Mathf.Sign(c) * Mathf.Max(0.07f, Mathf.Abs(c)) : 1f - d.amp * (0.5f - 0.5f * c);
                        break;
                    }
                    case K.Orbit:
                    {
                        float a = f.T * d.freq * 2f + d.phase, r = d.amp * Px, depth = Mathf.Sin(a);
                        at += new Vector2(Mathf.Cos(a) * r, depth * r * (d.amp > 20f ? -0.30f : 1f));
                        if (d.amp > 20f)
                        {
                            sc = Vector3.one * (1f + depth * 0.20f);
                            p.Fill.sortingOrder = depth > 0f ? 112 : -300;
                            p.Line.sortingOrder = depth > 0f ? 111 : -401;
                            ang = Mathf.Cos(a) * 9f;
                        }
                        break;
                    }
                    case K.Float:
                        at.y += s * d.amp * Px;
                        ang = Mathf.Cos(f.T * d.freq * 1.4f + d.phase) * d.amp * 0.7f;
                        break;
                    case K.Glow:
                        sc = Vector3.one * (1f + d.amp * 0.28f * s + f.Windup * 0.12f);
                        break;
                    case K.Jaw:
                        at.y -= Mathf.Max(0f, p.S.Step(0f, 300f, 16f, dt) * 0.4f + (f.Talking ? Mathf.Abs(Mathf.Sin(Time.time * 15f)) * d.amp : Mathf.Max(0f, s) * d.amp * 0.22f) + f.Windup * d.amp * 0.6f) * Px;
                        break;
                    case K.Tick:
                    {
                        float beat = Mathf.Floor(_ticks * d.freq);
                        ang = p.S.Step(beat * d.amp, 620f, 17f, dt); // 走一格，回弹一下
                        break;
                    }
                    case K.Swing:
                        ang = d.amp * Mathf.Sin(f.Time * d.freq * 2.1f) - f.Vx * 3f;
                        break;
                    case K.Door:
                    {
                        if (f.Giant) { sc.x = 1f - Mathf.Abs(d.amp) * Mathf.Clamp01(f.Open + (f.Open > 0.05f && f.Open < 0.95f ? Mathf.Sin(Time.time * 41f) * 0.03f : 0f)); break; }
                        float push = Mathf.Max(0f, Mathf.PerlinNoise(f.Time * 1.7f, f.Seed) - 0.52f) * 0.9f + f.Windup * 0.75f + (f.Rage ? 0.18f : 0f);
                        float open = Mathf.Clamp01(p.S.Step(push, 260f, 14f, dt) + Mathf.Sin(Time.time * 41f + d.order) * 0.02f * (push > 0.1f ? 1f : 0f));
                        sc.x = 1f - Mathf.Abs(d.amp) * open;
                        break;
                    }
                    case K.Heave:
                        at.y += (s * d.amp + f.Windup * 4f) * Px;
                        sc.y = 1f + s * 0.04f;
                        break;
                    case K.Reach:
                    {
                        float grab = Mathf.Max(0f, s) + f.Windup * 1.6f + (f.Rage ? 0.5f : 0f);
                        at += p.Out * (grab * d.amp * Px);
                        ang = Mathf.Sin(f.T * d.freq * 3.1f + d.phase * 2f) * 9f;
                        break;
                    }
                    case K.Leg:
                    {
                        float w = f.Walk + d.phase * Mathf.PI;
                        ang = Mathf.Cos(w) * 15f * f.Move;
                        at.y += Mathf.Max(0f, Mathf.Sin(w)) * 7f * Px * f.Move;
                        break;
                    }
                }
                p.T.localPosition = at;
                p.T.localRotation = Quaternion.Euler(0f, 0f, ang);
                p.T.localScale = sc;
            }
        }

        // ---------------------------------------------------------------- 散架
        public void Break(Transform holder, Vector2 center, float ground, Vector2 push, float power)
        {
            foreach (Part p in Parts)
            {
                if (!p.T.gameObject.activeInHierarchy) continue;
                p.T.SetParent(holder, true);
                Vector2 away = (Vector2)p.T.position - center;
                p.Vel = away.normalized * Random.Range(1.2f, 3.4f) * power + push * Random.Range(0.6f, 1.2f) + new Vector2(Random.Range(-1f, 1f), 0f);
                p.Fall = Random.Range(3.0f, 6.5f) * Mathf.Sqrt(power);
                p.Height = Mathf.Max(0f, p.T.position.y - ground) * 0.75f;
                p.Rot = Random.Range(-260f, 260f);
                p.Rest = p.T.localScale;
            }
        }

        public void TickBreak(float age, float life, float dt)
        {
            foreach (Part p in Parts)
            {
                if (p.T == null || !p.T.gameObject.activeInHierarchy) continue;
                p.Fall -= 19f * dt;
                float h = p.Height + p.Fall * dt;
                if (h <= 0f)
                {
                    h = 0f;
                    p.Fall = p.Fall < -2.2f ? -p.Fall * 0.36f : 0f;
                    p.Vel *= 0.55f;
                    p.Rot *= 0.4f;
                }
                p.T.position += (Vector3)(p.Vel * dt + new Vector2(0f, h - p.Height));
                p.Height = h;
                p.T.Rotate(0f, 0f, p.Rot * dt);
                float left = Mathf.Clamp01((life - age) / 0.5f);
                if (left < 1f) p.T.localScale = new Vector3(p.Rest.x * left, p.Rest.y * left, 1f);
            }
        }
    }
}
