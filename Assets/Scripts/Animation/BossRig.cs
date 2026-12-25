using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 首领的分件骨架。每个部件自带动作类型（呼吸、摆臂、布料、转轮、环绕、开门……），由数据驱动；
    /// 每位首领再有自己的步态、节奏和落地方式。倒下时整个人散成零件。
    /// </summary>
    public class BossRig : MonoBehaviour
    {
        private static readonly Dictionary<int, PartRig.Art> Cache = new Dictionary<int, PartRig.Art>();
        private static readonly Dictionary<int, Sprite> Faces = new Dictionary<int, Sprite>();

        /// <summary>Hover 离地高度；Hop 每步抬多高；Lean 移动前倾；Weight 越大越推不动；Tempo 整体快慢；Fps 大于零时按格走，像钟表。</summary>
        private struct Trait
        {
            public float Hover, HoverFreq, Hop, Stride, Lean, Weight, Tempo, Fps, Sway;
            public bool Drops, Giant;     // Giant：占满半间房，正脸朝外，不挪窝
        }

        private static Trait TraitOf(int id)
        {
            switch (id)
            {
                case 0: return new Trait { Hop = 0.10f, Stride = 3.4f, Lean = 5f, Weight = 1.5f, Tempo = 1f, Drops = true };                   // 沉，每步踩实
                case 1: return new Trait { Hover = 0.22f, HoverFreq = 1.1f, Lean = 11f, Weight = 0.7f, Tempo = 0.9f, Sway = 2.5f };             // 贴地滑，裙摆拖在后面
                case 2: return new Trait { Hover = 0.18f, HoverFreq = 1.3f, Lean = 13f, Weight = 0.8f, Tempo = 1f, Sway = 2f };
                case 3: return new Trait { Hop = 0.07f, Stride = 4.2f, Lean = 3f, Weight = 1.1f, Tempo = 1f, Sway = 5f, Drops = true };          // 整个人像钟一样摆
                case 4: return new Trait { Hover = 0.38f, HoverFreq = 1.7f, Lean = 7f, Weight = 1f, Tempo = 1.1f };
                case 5: return new Trait { Hover = 0.34f, HoverFreq = 0.8f, Lean = 6f, Weight = 0.9f, Tempo = 0.8f, Sway = 1.5f };
                case 6: return new Trait { Hop = 0.03f, Stride = 2.2f, Lean = 6f, Weight = 1.4f, Tempo = 0.85f, Sway = 2.5f };                  // 菌丝拖着走，一缩一胀
                case 7: return new Trait { Hop = 0.17f, Stride = 4.4f, Lean = 6f, Weight = 1.3f, Tempo = 1.1f, Sway = 3f, Drops = true };        // 肚子一颠一颠
                case 8: return new Trait { Hop = 0.12f, Stride = 5.2f, Lean = 4f, Weight = 1.4f, Tempo = 1.2f, Drops = true };
                case 9: return new Trait { Hover = 0.14f, HoverFreq = 0.9f, Lean = 9f, Weight = 1.1f, Tempo = 0.9f, Sway = 1.2f };
                case 10: return new Trait { Hover = 0.10f, HoverFreq = 1f, Lean = 7f, Weight = 0.8f, Tempo = 1f, Fps = 7f };                     // 一格一格地动
                case 11: return new Trait { Hop = 0.05f, Stride = 3.2f, Lean = 7f, Weight = 1.2f, Tempo = 0.95f, Drops = true };               // 走得稳，披风拖在后面
                case 12: return new Trait { Weight = 6f, Tempo = 0.8f, Giant = true };
                default: return new Trait { Hover = 0.40f, HoverFreq = 0.7f, Lean = 3f, Weight = 1.8f, Tempo = 0.9f };
            }
        }

        private const float FootY = -1.52f;   // 脚底相对首领中心
        private const float BaseScale = 0.94f;

        public float Windup;
        public bool Talking, Rage;
        /// <summary>炉龙胸口的门开多大，0 到 1。</summary>
        public float OpenDoor;
        public Color Tint = Color.white;
        /// <summary>0 还没登场，1 站定。</summary>
        public float Entrance { get; private set; }
        public bool Landed => Entrance >= 1f;
        /// <summary>亮相演出还没轮到他：先不出现。</summary>
        public bool Waiting;

        private int _id;
        private Trait _t;
        private bool _canFlip;
        private PartRig _rig;
        private Transform _owner, _spin, _body, _shadow;
        private SpriteRenderer _shadowSr;
        private float _time, _seed, _walk, _white, _face = 1f, _want = 1f, _hop, _wasStep, _grow, _shatter = -1f, _ember;
        private Vector2 _prev, _vel, _look;
        private Spring _squash, _shoveX, _shoveY, _tilt, _size;
        private Color _spark;
        private SortingGroup _group;

        public static Sprite Face(int id)
        {
            if (Faces.TryGetValue(id, out Sprite s) && s != null) return s;
            var tex = Resources.Load<Texture2D>($"Rigs/boss_{id}_face");
            if (tex == null) return null;
            return Faces[id] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static PartRig.Art Load(int id)
        {
            if (Cache.TryGetValue(id, out PartRig.Art a) && a.Fill[0] != null) return a;
            var tex = Resources.Load<Texture2D>($"Rigs/rig_boss_{id}");
            var json = Resources.Load<TextAsset>($"Rigs/rig_boss_{id}");
            if (tex == null || json == null) return null;
            return Cache[id] = PartRig.Cut(tex, JsonUtility.FromJson<PartRig.RigData>(json.text));
        }

        public static BossRig Attach(Transform owner, BossDefinition def, int order)
        {
            PartRig.Art art = Load(def.Id);
            if (art == null) return null;
            var go = new GameObject("BossRig");
            go.transform.SetParent(owner, false);
            var rig = go.AddComponent<BossRig>();
            rig.Build(owner, def, art, order);
            return rig;
        }

        private void Build(Transform owner, BossDefinition def, PartRig.Art art, int order)
        {
            _owner = owner;
            _id = def.Id;
            _t = TraitOf(_id);
            _canFlip = art.D.flip;
            _spark = def.SecondaryColor;
            _seed = Random.value * 20f;
            _time = _seed;
            _prev = owner.position;
            _group = gameObject.AddComponent<SortingGroup>();
            _group.sortingOrder = order;

            _spin = PartRig.Node("Spin", transform, new Vector2(0f, FootY));
            _body = PartRig.Node("Body", _spin, Vector2.zero);

            _rig = new PartRig(_body, art);

            _shadow = PartRig.Node("Shadow", owner, new Vector2(0f, FootY + 0.06f));
            _shadowSr = _shadow.gameObject.AddComponent<SpriteRenderer>();
            _shadowSr.sprite = PixelArtFactory.GetShadowOvalSprite();
            _shadowSr.sortingOrder = SortingOrders.Shadow;
            _size.X = 1f;
            LateUpdate();
        }

        // ---------------------------------------------------------------- 外部事件
        public void Hit(Vector2 dir, float strength)
        {
            if (_white < -0.15f) _white = 0.05f; // 隔一会儿才闪一次，连射时也看得清造型
            strength = Mathf.Min(strength, 2.2f) / _t.Weight;
            _squash.V = Mathf.Clamp(_squash.V - 2.0f * strength, -6f, 6f);
            _shoveX.V += dir.x * 2.6f * strength;
            _shoveY.V += dir.y * 2.0f * strength;
            _tilt.V += -dir.x * 130f * strength;
            _rig.Jolt(strength);
        }

        /// <summary>出招：手臂甩出去，身体跟着送一下。</summary>
        public void Release(Vector2 dir)
        {
            _squash.V += 3.4f;
            _shoveX.V += dir.x * 2.2f;
            _shoveY.V += dir.y * 1.4f;
            _rig.Release();
        }

        /// <summary>炉龙出招：张一下嘴，身子一沉，门不动。</summary>
        public void Snarl()
        {
            _squash.V += 1.6f;
            _rig.Snarl();
        }

        public void GoRage()
        {
            Rage = true;
            _size.V += 5f;
            _white = 0.12f;
        }

        public void SkipEntrance() => Entrance = Mathf.Max(Entrance, 1f);

        // ---------------------------------------------------------------- 每帧
        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            TickWhite();
            if (_shatter >= 0f) { TickShatter(dt); return; }
            if (dt <= 0f) return;

            float tempo = _t.Tempo * (Rage ? 1.4f : 1f);
            _time += dt * tempo;
            Vector2 pos = _owner.position, v = (pos - _prev) / dt;
            _prev = pos;
            if (v.sqrMagnitude > 400f) v = Vector2.zero;
            _vel = Spring.Damp(_vel, v, 10f, dt);

            TickEntrance(dt);
            TickFacing(dt);
            SortByDepth();

            // 步态
            float move = Mathf.Clamp01(_vel.magnitude / 1.5f);
            _walk += dt * _t.Stride * tempo * move;
            float step = Mathf.Abs(Mathf.Sin(_walk));
            if (_t.Hop > 0.05f && move > 0.5f && Mathf.FloorToInt(_walk / Mathf.PI) != Mathf.FloorToInt(_wasStep / Mathf.PI))
            {
                _squash.V -= 1.1f;
                ParticleField.Dust((Vector2)_owner.position + new Vector2(0f, FootY), Vector2.up, 4, 90f, 1.4f, new Color(0.55f, 0.50f, 0.52f, 0.6f), 0.16f);
                if (_t.Weight > 1.2f) CameraRig2D.Instance?.Kick(Vector2.down, 0.010f);
            }
            _wasStep = _walk;

            float t = _t.Fps > 0f ? Mathf.Floor(_time * _t.Fps) / _t.Fps : _time; // 按格走的角色，动作停在每一格
            float hover = _t.Hover > 0f ? _t.Hover * (1f + 0.42f * Mathf.Sin(t * _t.HoverFreq * 2f)) : 0f;
            float lift = hover + step * _t.Hop * move + _hop;
            float q = _squash.Step(-0.13f * Windup * Windup, 300f, 15f, dt);
            q = Mathf.Clamp(q + (step - 0.5f) * _t.Hop * 0.5f * move, -0.34f, 0.30f);
            float jitter = Windup > 0.5f ? Mathf.Sin(Time.time * 58f) * 0.014f * Windup : 0f;
            float size = _size.Step(_t.Giant ? (Rage ? 1.15f : 1.12f) : Rage ? 1.14f : 1f, 120f, 11f, dt) * BaseScale;

            _spin.localPosition = new Vector3(_shoveX.Step(0f, 260f, 19f, dt) + jitter, FootY + _shoveY.Step(0f, 260f, 19f, dt), 0f);
            _spin.localScale = new Vector3(Mathf.Sign(_face) * Mathf.Max(0.34f, Mathf.Abs(_face)) * size * _grow, size * _grow, 1f);
            _body.localPosition = new Vector3(0f, lift, 0f);
            float lean = Mathf.Abs(_vel.x) * _t.Lean / 2.4f * Mathf.Sign(_vel.x * _face);
            _body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(_tilt.Step(-lean, 160f, 13f, dt), -24f, 24f) + _t.Sway * Mathf.Sin(t * 2.1f) + Mathf.Sin(_walk) * 2.4f * move);
            _body.localScale = new Vector3(1f - q * 0.7f, 1f + q, 1f);

            float sh = Mathf.Clamp(1f - lift * 0.22f, 0.25f, 1f) * _grow * size;
            _shadow.localScale = new Vector3((_t.Giant ? 9.5f : 3.3f) * sh, (_t.Giant ? 4.4f : 2.5f) * sh, 1f);
            _shadowSr.color = new Color(1f, 1f, 1f, 0.85f * sh);

            Vector2 look = PlayerController.Instance != null ? Vector2.ClampMagnitude(PlayerController.Instance.transform.position - _owner.position, 6f) / 6f : Vector2.zero;
            _look = Spring.Damp(_look, look, 5f, dt);
            _rig.Tick(new PartRig.Frame
            {
                T = t, Time = _time, Seed = _seed, Walk = _walk, Move = move, Vx = _vel.x * Mathf.Sign(_face), Vy = _vel.y,
                Windup = Windup, Talking = Talking, Rage = Rage, CanFlip = _canFlip, Look = _look, Giant = _t.Giant, Open = OpenDoor
            }, dt);
            if (Rage)
            {
                _ember -= dt;
                if (_ember <= 0f)
                {
                    _ember = 0.07f;
                    float wide = _t.Giant ? 3.2f : 1f;
                    ParticleField.Mote((Vector2)_owner.position + new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(-1.3f, 1.2f)) * wide, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.9f, 2.0f)), Random.value < 0.5f ? new Color(1f, 0.55f, 0.2f) : _spark, Random.Range(0.05f, 0.11f), 0.7f);
                }
            }
        }

        /// <summary>脚踩得靠下的站在前面。</summary>
        private void SortByDepth()
        {
            float foot = _owner.position.y + FootY;
            bool front = PlayerController.Instance != null && foot < PlayerController.Instance.transform.position.y - 0.42f;
            int rank = 0;
            foreach (BossController b in BossController.ActiveBosses) if (b != null && b.transform != _owner && b.transform.position.y > _owner.position.y) rank++;
            _group.sortingOrder = SortingOrders.ActorBase + (front ? 4 : -5) + rank;
        }

        private void TickFacing(float dt)
        {
            if (!_canFlip) return;
            float dx = PlayerController.Instance != null ? PlayerController.Instance.transform.position.x - _owner.position.x : 1f;
            if (Mathf.Abs(dx) > 0.6f) _want = Mathf.Sign(dx);
            _face = Mathf.MoveTowards(_face, _want, dt * 7f / _t.Weight);
        }

        /// <summary>重的从天上砸下来，轻的从一个光点里展开。</summary>
        private void TickEntrance(float dt)
        {
            if (Entrance >= 1f && _grow >= 1f) { _hop = 0f; return; }
            bool was = Entrance < 1f;
            if (Waiting) { _grow = 0f; _hop = 9f; return; }
            Entrance = Mathf.Min(1f, Entrance + dt * (_t.Giant ? 0.95f : _t.Drops ? 2.3f : 1.9f));
            float e = Entrance;
            if (_t.Drops)
            {
                _grow = 1f;
                _hop = (1f - e * e) * 9f;
                if (was && e >= 1f)
                {
                    Vector2 foot = (Vector2)_owner.position + new Vector2(0f, FootY);
                    _squash.V = -7.5f;
                    CameraRig2D.Instance?.AddShake(0.34f);
                    ParticleField.Dust(foot, Vector2.up, 26, 180f, 5.5f, new Color(0.62f, 0.56f, 0.56f, 0.8f), 0.24f);
                    ParticleField.Chunks(foot, Vector2.up, 14, 120f, 5f, new Color(0.46f, 0.42f, 0.46f), new Color(0.26f, 0.23f, 0.28f), 0.12f, 0.2f, 1.1f, 5f);
                    VfxManager.Instance?.SpawnShockwave(foot, 0.3f, 3.2f, _spark, 0.35f, 0.14f);
                    ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.5f, 0.7f);
                }
            }
            else
            {
                float g = e - 1f;
                _grow = Mathf.Max(0.02f, 1f + 2.7f * g * g * g + 1.7f * g * g);
                _hop = (1f - e) * 1.2f;
                if (e < 0.55f) _white = 0.05f;
                if (was && e >= 1f) VfxManager.Instance?.SpawnShockwave(_owner.position, 0.4f, 3.4f, _spark, 0.4f, 0.12f);
            }
        }

        private void TickWhite()
        {
            _white -= GameFeel.RealDt;
            _rig.Paint(_white > 0f, Tint);
        }

        // ---------------------------------------------------------------- 散架
        public void Shatter(string lastWords)
        {
            _shatter = 0f;
            _white = 0.09f;
            transform.SetParent(null, true);
            _rig.Break(transform, _owner.position, _owner.position.y + FootY, Vector2.zero, 1f);
            if (_shadow != null) Destroy(_shadow.gameObject);
            _group.sortingOrder = SortingOrders.ActorBase - 6;
            if (!string.IsNullOrEmpty(lastWords))
            {
                var words = new GameObject("LastWords"); // 单独挂着，不被碎片盖住
                words.transform.position = _owner.position;
                SpeechBubble.Create(words.transform, 1.5f, SortingOrders.Projectile - 5).Say(lastWords, 2.0f);
                Destroy(words, 4.6f);
            }
            Destroy(gameObject, 4.6f);
        }

        private void TickShatter(float dt)
        {
            if (dt <= 0f) return;
            _shatter += dt;
            _rig.TickBreak(_shatter, 3.6f, dt);
        }
    }
}
