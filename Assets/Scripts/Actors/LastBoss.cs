using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 最终首领，三段，每段一条血：司炉长端着长枪；他把自己添进炉膛，长成占满半间房的炉龙；炉龙散架，只剩炉心。
    /// 炉龙出两三招就要开一次炉门换气，露出里面的心，那几秒伤害最高。
    /// </summary>
    public class LastBoss : BossAct
    {
        public const int BossId = 11, Stages = 3;
        public static LastBoss Current { get; private set; }

        /// <summary>第几段，从 0 数。</summary>
        public int Stage { get; private set; }

        private static readonly float[] Share = { 0.30f, 0.42f, 0.28f };
        private static readonly float[] Fury = { 0.45f, 0.45f, 0.40f };
        private const float Tough = 1.6f; // 三段加起来将近两位首领的血，打得顺也要两三分钟

        private static readonly BossDefinition Dragon = new BossDefinition
        {
            Id = 12, Code = "BOSS_12", NameCn = "炉龙", TitleCn = "把自己添进炉膛的人", NameEn = "The Furnace Wyrm", AffinityFamily = WeaponFamily.PyroClockwork,
            NativeChamber = ChamberId.MyriadCrucibleCore, MoveSpeed = 0f, PrimaryColor = new Color(0.94f, 0.46f, 0.16f), SecondaryColor = new Color(1f, 0.80f, 0.30f)
        };
        private static readonly BossDefinition Heart = new BossDefinition
        {
            Id = 13, Code = "BOSS_13", NameCn = "炉心", TitleCn = "门里的人", NameEn = "The Ones Inside", AffinityFamily = WeaponFamily.AstralLoom,
            NativeChamber = ChamberId.MyriadCrucibleCore, MoveSpeed = 1.1f, PrimaryColor = new Color(0.98f, 0.45f, 0.22f), SecondaryColor = new Color(0.75f, 0.38f, 1f)
        };

        /// <summary>换段后的首领也算同一位：记仇、图鉴、战绩都落在 11 号名下。</summary>
        public static int Root(int id) => id > BossId ? BossId : id;

        private float _total, _open, _openWant, _wind, _roamClock, _haste = 1f;
        private bool _guard, _roam;
        private Vector2 _goal;
        private Rect _low;                  // 炉龙那一段主角能站的地方
        private readonly List<int> _bag = new List<int>();
        private int _lastMove = -1;

        // ---------------------------------------------------------------- 开场
        public void Begin(BossController boss, float total)
        {
            Current = this;
            _total = total * Tough;
            Open(boss);
            _low = new Rect(_in.xMin, _in.yMin, _in.width, Mid.y + 1.5f - _in.yMin);
            _goal = transform.position;
            _roam = true;
            Refill();
            StartCoroutine(Fight());
        }

        private void Refill()
        {
            _b.MaxHp = _b.CurrentHp = Mathf.Round(_total * Share[Stage]);
            _b.IsEnragedFusion = _rage = false;
            _bag.Clear();
            _lastMove = -1;
        }

        private void OnDestroy()
        {
            if (_box != null) Destroy(_box.gameObject);
            CameraRig2D.Wide = false;
            if (Current == this) Current = null;
        }

        private static bool Over => GameManager.Instance != null && GameManager.Instance.State == GameManager.AppScreenState.RunDefeat;

        /// <summary>每段的主循环：歇一口气，从袋子里摸一招，摸完一轮才会重复。</summary>
        private IEnumerator Fight()
        {
            while (BossIntro.IsOpen || !_b.Rig.Landed) yield return null;
            yield return Wait(Stage == 1 ? 0.9f : 0.6f);
            int since = 0;
            while (!Over)
            {
                int move = Draw();
                _wind = 0.75f;
                yield return Wait((_rage ? 0.22f : 0.34f) * _haste);
                _wind = 0f;
                yield return Act(move);
                while (_live > 0) yield return null;
                if (Stage == 1)
                {
                    since++;
                    if (move == Inhale) since = 0;
                    else if (since >= 2) { since = 0; yield return Breathe(_rage ? 2.9f : 3.4f); }
                }
                yield return Wait((_rage ? 0.45f : 0.75f) * _haste);
            }
        }

        private const int Inhale = 4;

        private int Draw()
        {
            int kinds = Stage == 2 ? (_rage ? 5 : 4) : 5;
            if (_bag.Count == 0) for (int i = 0; i < kinds; i++) _bag.Add(i);
            int k = Random.Range(0, _bag.Count);
            if (_bag[k] == _lastMove && _bag.Count > 1) k = (k + 1) % _bag.Count;
            int m = _bag[k];
            _bag.RemoveAt(k);
            return _lastMove = m;
        }

        private IEnumerator Act(int m)
        {
            switch (Stage * 10 + m)
            {
                case 0: return Volley();
                case 1: return Fans();
                case 2: return Padlocks();
                case 3: return RollCall();
                case 4: return Blink();
                case 10: return FireRain();
                case 11: return Claws();
                case 12: return Breath();
                case 13: return Curtain();
                case 14: return Bellows();
                case 20: return Doors();
                case 21: return Spokes();
                case 22: return Hands();
                case 23: return Knock();
                default: return Bloom();
            }
        }

        /// <summary>测试用：只放这一招。</summary>
        public void Force(int move) { StopAllCoroutines(); _live = 0; Sweep(); if (Stage == 1) MakeArms(); StartCoroutine(Once(move)); }
        private IEnumerator Once(int move) { yield return Act(move); }

        // ---------------------------------------------------------------- 每帧
        /// <summary>由 BossController 每帧叫一次；亮相和暂停时不会叫。</summary>
        public void Tick(float dt, bool chilled)
        {
            _haste = chilled ? 1.35f : 1f;
            _b.Rig.Windup = Mathf.MoveTowards(_b.Rig.Windup, _wind, dt * 4f);
            _open = Mathf.MoveTowards(_open, _openWant, dt * (_openWant > _open ? 3.2f : 5f));
            _b.Rig.OpenDoor = _open;
            if (!_rage && _b.CurrentHp < _b.MaxHp * Fury[Stage]) { _rage = true; _b.Enrage(); UltCutIn.Show(_b.Definition); }

            if (Stage != 1)
            {
                _roamClock -= dt;
                if (Stage == 2) _goal = Vector2.Lerp(Mid, Inside(Hero, 3f), 0.6f); // 炉心慢慢朝主角飘
                else if (_roamClock <= 0f)
                {
                    _roamClock = Random.Range(1.6f, 2.6f);
                    _goal = Mid + new Vector2(Random.Range(-7f, 7f), Random.Range(-3f, 4.5f));
                }
                Vector2 to = _goal - (Vector2)transform.position;
                if (_roam && to.sqrMagnitude > 0.3f) transform.position += (Vector3)(to.normalized * (_b.Definition.MoveSpeed * (_rage ? 1.25f : 1f) / _haste * dt));
            }
            TickLocks(dt);
        }

        private void LateUpdate()
        {
            if (Stage != 1 || _guard) return;
            TickArms(Mathf.Min(Time.deltaTime, 0.05f));
            PlayerController p = PlayerController.Instance; // 龙脚下那道槛，走不上去
            if (p == null) return;
            Vector3 at = p.transform.position;
            if (at.y > _low.yMax) p.transform.position = new Vector3(at.x, Mathf.Max(_low.yMax, at.y - 14f * Time.deltaTime), at.z);
        }

        // ---------------------------------------------------------------- 挨打
        private const float Chest = 2.15f, Skull = 1.65f;
        private Vector2 HeadAt => (Vector2)transform.position + new Vector2(0f, 3.6f);
        public Vector2 Mouth => (Vector2)transform.position + new Vector2(0f, 2.95f);

        public bool Touched(Vector2 p, float r)
        {
            float a = r + (Stage == 1 ? Chest : 1.05f);
            if ((p - (Vector2)transform.position).sqrMagnitude <= a * a) return true;
            return Stage == 1 && (p - HeadAt).sqrMagnitude <= (r + Skull) * (r + Skull);
        }

        /// <summary>炉门开着，打的是心。</summary>
        public bool Exposed => Stage == 1 && _open > 0.55f && !_guard;
        public float Taken => _guard ? 0f : Exposed ? 1.6f : 1f;

        // ---------------------------------------------------------------- 换段
        /// <summary>这一段的血打空了。还有下一段就返回 true。</summary>
        public bool Next()
        {
            if (_guard) return true;
            if (Stage >= Stages - 1) return false;
            _guard = true;
            _b.CurrentHp = 0f;
            StopAllCoroutines();
            StartCoroutine(Change());
            return true;
        }

        private void Sweep()
        {
            foreach (Transform t in _box) Destroy(t.gameObject);
            _locks.Clear();
            _arms.Clear();
            _live = 0;
            _openWant = _wind = 0f;
            _roam = true;
        }

        private IEnumerator Change()
        {
            Sweep();
            ProjectileManager.Instance?.FizzleFoeShots();
            GameFeel.HeavyStop(0.14f, 0.3f, 0.6f);
            Boomlet(transform.position, 0);
            for (int i = 1; i < 5; i++)
            {
                for (float t = 0f; t < 0.17f; t += GameFeel.RealDt) yield return null;
                Boomlet((Vector2)transform.position + Random.insideUnitCircle * (Stage == 1 ? 2.4f : 0.9f), i);
            }
            string last = BossStories.Find(_b.Definition.Id)?.Death;
            _b.ArenaRoom.DropBreather((Vector3)new Vector2(Mid.x, _low.yMin + 4f));
            string line = BossStories.Find(Stage == 0 ? 12 : 13)?.Intro;
            if (!BossIntro.Turn(_b, last, Swap, line)) Swap();
            while (BossIntro.IsOpen) yield return null;
            _guard = false;
            StartCoroutine(Fight());
        }

        private void Boomlet(Vector2 at, int i)
        {
            ParticleField.Sparks(at, Vector2.up, 18, 180f, 9f, _b.Definition.SecondaryColor, 0.09f, 0.4f);
            ParticleField.Chunks(at, Vector2.up, 9, 180f, 5f, _b.Definition.PrimaryColor, Color.Lerp(_b.Definition.PrimaryColor, Color.black, 0.6f), 0.16f, 0.5f, 1.7f, 5f);
            AtmosphereController.Flash(at, new Color(1f, 0.8f, 0.5f), 5f, 1.4f, 0.22f);
            CameraRig2D.Instance?.AddShake(0.14f);
            Sfx("explosion", 0.4f, 1.2f - i * 0.1f);
        }

        /// <summary>旧身子散成零件，新身子从里面长出来。</summary>
        private void Swap()
        {
            Stage++;
            Vector2 at = Stage == 1 ? Mid + new Vector2(0f, 3.45f) : Mid + new Vector2(0f, 1.2f);
            if (Stage == 1) // 司炉长不倒下：化成一把火星，自己走进炉膛
            {
                Vector2 from = transform.position;
                for (int i = 0; i < 46; i++) ParticleField.Mote(from + Random.insideUnitCircle * 0.9f, (at - from) * Random.Range(1.0f, 1.9f) + Random.insideUnitCircle * 2.4f, i % 3 == 0 ? Color.white : _b.Definition.SecondaryColor, Random.Range(0.07f, 0.15f), 0.7f);
                Sfx("dash_phase", 0.9f, 0.6f);
                Destroy(_b.Rig.gameObject);
            }
            else _b.Rig.Shatter(null);
            transform.position = at;
            _goal = at;
            _b.Definition = Stage == 1 ? Dragon : Heart;
            _b.Embody();
            Refill();
            CameraRig2D.Wide = Stage == 1;
            if (Stage == 1) { MakeArms(); _b.ArenaRoom.TuckTopGate(); }
            VfxManager.Instance?.SpawnShockwave(at, 0.5f, Stage == 1 ? 11f : 7f, new Color(1f, 0.72f, 0.36f), 0.6f, 0.2f);
            ParticleField.Dust(at + Vector2.down * 1.4f, Vector2.up, 40, 180f, 7f, new Color(0.62f, 0.50f, 0.46f, 0.8f), 0.3f);
            CameraRig2D.Instance?.AddShake(0.5f);
            Sfx("boss_roar", 1f, Stage == 1 ? 0.62f : 1.3f);
            Sfx("boss_fall", 0.5f, 0.8f);
            // 主角若站在龙要落脚的地方，先挪到槛下
            PlayerController p = PlayerController.Instance;
            if (Stage == 1 && p != null && p.transform.position.y > _low.yMax) p.transform.position = new Vector3(p.transform.position.x, _low.yMax, p.transform.position.z);
        }

        // ---------------------------------------------------------------- 第一段：司炉长
        private Vector2 Muzzle { get { Vector2 d = (Hero - (Vector2)transform.position).normalized; return (Vector2)transform.position + d * 1.3f; } }
        private float Aim { get { Vector2 d = Hero - (Vector2)transform.position; return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; } }

        /// <summary>连珠火：一条弹流从一侧扫到另一侧，发怒后再扫回来。</summary>
        private IEnumerator Volley()
        {
            float side = Random.value < 0.5f ? -1f : 1f, aim = Aim;
            for (int pass = 0; pass < (_rage ? 2 : 1); pass++)
            {
                const int n = 26;
                for (int i = 0; i < n; i++)
                {
                    Shoot(Muzzle, Dir(aim + side * Mathf.Lerp(-46f, 46f, i / (n - 1f)) + Random.Range(-2.5f, 2.5f)), 8.6f);
                    if (i % 3 == 0) { Sfx("hit_ember", 0.35f, 0.8f + 0.01f * i); _b.Rig.Release((Hero - (Vector2)transform.position).normalized * 0.4f); }
                    yield return Wait(0.058f);
                }
                side = -side;
                aim = Mathf.LerpAngle(aim, Aim, 0.6f);
                yield return Wait(0.25f);
            }
        }

        /// <summary>两把错开的扇子，前一把的缝正好是后一把的弹。</summary>
        private IEnumerator Fans()
        {
            for (int k = 0; k < (_rage ? 5 : 4); k++)
            {
                float aim = Aim;
                int n = k % 2 == 0 ? 7 : 8;
                for (int i = 0; i < n; i++) Shoot(Muzzle, Dir(aim + (i - (n - 1) * 0.5f) * 13f), 7.8f, 1.1f);
                _b.Rig.Release(Dir(aim));
                Sfx("hit_ember", 0.6f, 0.65f);
                yield return Wait(0.48f);
            }
        }

        private class Padlock { public SpriteRenderer Sr; public Vector2 At; public float Hp, Full, Clock, Age, Flash, Grow; }
        private readonly List<Padlock> _locks = new List<Padlock>();

        /// <summary>铁锁阵：四把锁悬在四角，一直开火，打碎为止；打碎时把旁边的弹一起带走。</summary>
        private IEnumerator Padlocks()
        {
            if (_locks.Count > 0) { yield return Fans(); yield break; }
            float turn = Random.Range(-14f, 14f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Dir(45f + i * 90f + turn), at = Inside(Mid + new Vector2(d.x * 10.5f, d.y * 6.6f), 1.2f);
                if ((at - Hero).sqrMagnitude < 6f) at = Inside(at + (at - Hero).normalized * 2.5f, 1.2f);
                float hp = _total * 0.011f;
                _locks.Add(new Padlock { Sr = Put("f_lock", at, SortingOrders.ActorBase + 5, 0.01f), At = at, Hp = hp, Full = hp, Clock = 1.1f + i * 0.35f });
                VfxManager.Instance?.SpawnShockwave(at, 0.2f, 1.6f, _b.Definition.SecondaryColor, 0.3f, 0.12f);
                Sfx("hit_gold", 0.7f, 0.7f + i * 0.08f);
                yield return Wait(0.16f);
            }
            yield return Wait(0.5f);
        }

        private void TickLocks(float dt)
        {
            for (int i = _locks.Count - 1; i >= 0; i--)
            {
                Padlock l = _locks[i];
                l.Age += dt;
                l.Clock -= dt;
                l.Flash -= dt;
                l.Grow = Mathf.MoveTowards(l.Grow, l.Age > 13f ? 0f : 1f, dt * 4f);
                if (l.Age > 13f && l.Grow <= 0f) { Kill(l.Sr); _locks.RemoveAt(i); continue; }
                bool hot = l.Clock < 0.45f;
                Sprite[] f = ShotArt.Get("f_lock");
                l.Sr.sprite = l.Flash > 0f || hot ? f[1] : l.Hp < l.Full * 0.5f ? f[2] : f[0];
                l.Sr.transform.position = l.At + new Vector2(l.Flash > 0f ? Mathf.Sin(l.Age * 90f) * 0.06f : 0f, 0.12f * Mathf.Sin(l.Age * 2.4f));
                l.Sr.transform.localScale = Vector3.one * (l.Grow * (hot ? 1.12f + 0.06f * Mathf.Sin(l.Age * 40f) : 1f));
                if (l.Clock > 0f || l.Age > 12.6f) continue;
                l.Clock = _rage ? 1.35f : 1.7f;
                Vector2 d = Hero - l.At;
                float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                for (int k = -1; k <= 1; k++) if (_rage || k != 0) Shoot(l.At, Dir(a + k * (_rage ? 17f : 9f)), 5.6f, 0.95f);
                Sfx("hit_gold", 0.35f, 1.3f);
            }
        }

        /// <summary>主角的子弹碰到锁：扣锁的血。</summary>
        public bool HitLock(Vector2 p, float r, float damage)
        {
            for (int i = 0; i < _locks.Count; i++)
            {
                Padlock l = _locks[i];
                if (l.Grow < 0.5f || (l.At - p).sqrMagnitude > (r + 0.55f) * (r + 0.55f)) continue;
                l.Hp -= damage;
                l.Flash = 0.08f;
                Sfx("hit_gold", 0.4f, 1.1f);
                ParticleField.Sparks(p, (p - l.At).normalized, 5, 60f, 6f, _b.Definition.SecondaryColor, 0.06f, 0.22f);
                if (l.Hp > 0f) return true;
                ParticleField.Chunks(l.At, Vector2.up, 12, 180f, 5f, new Color(0.85f, 0.65f, 0.28f), new Color(0.40f, 0.35f, 0.45f), 0.14f, 0.4f, 1.4f, 5f);
                VfxManager.Instance?.SpawnShockwave(l.At, 0.3f, 3.6f, new Color(1f, 0.86f, 0.5f), 0.35f, 0.14f);
                ProjectileManager.Instance?.ClearEnemyProjectilesInRadius(l.At, 3.6f);
                Sfx("hit_gold", 0.9f, 0.55f);
                CameraRig2D.Instance?.AddShake(0.12f);
                Kill(l.Sr);
                _locks.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>点名：念到哪里，火柱就从哪里落下；一根接一根追着人。</summary>
        private IEnumerator RollCall()
        {
            _roam = false;
            _b.Say("点到的，进去。", 1.4f);
            int n = _rage ? 9 : 7;
            for (int i = 0; i < n; i++)
            {
                bool flat = _rage && i % 3 == 2;
                Piece(Column(Inside(Hero, 0.8f), flat ? Vector2.right : Vector2.up, 1.5f, 0.78f));
                Sfx("reload_ok", 0.5f, 0.6f + i * 0.03f);
                yield return Wait(0.36f);
            }
            yield return AllDone();
            _roam = true;
        }

        private IEnumerator Column(Vector2 p, Vector2 dir, float width, float warn)
        {
            (Vector2 a, Vector2 b) = Across(p, dir);
            yield return OmenLine(a, b, width, warn);
            Ray r = new Ray(_box);
            Sfx("hit_ember", 0.7f, 0.5f);
            CameraRig2D.Instance?.AddShake(0.08f);
            for (float t = 0f; t < 0.36f; t += Dt)
            {
                r.Set(a, b, width * (t < 0.05f ? 1.2f : 1f - Mathf.Clamp01((t - 0.18f) / 0.18f)));
                if (t < 0.24f) Strike(OnLine(a, b, width * 0.42f));
                yield return null;
            }
            r.Kill();
        }

        /// <summary>闪现：化成一把火星，在别处落下，落地一圈弹。</summary>
        private IEnumerator Blink()
        {
            _roam = false;
            for (int k = 0; k < (_rage ? 4 : 3); k++)
            {
                Vector2 from = transform.position, to = from;
                for (int tries = 0; tries < 20; tries++)
                {
                    to = Mid + new Vector2(Random.Range(-8.5f, 8.5f), Random.Range(-4.5f, 5f));
                    if ((to - Hero).magnitude > 4.2f && (to - from).magnitude > 4f) break;
                }
                StartCoroutine(Omen(to, 1.1f, 0.42f));
                ParticleField.Sparks(from, Vector2.up, 18, 180f, 7f, _b.Definition.SecondaryColor, 0.08f, 0.35f);
                Sfx("dash_phase", 0.8f, 0.7f);
                _b.Rig.gameObject.SetActive(false);
                yield return Wait(0.42f);
                transform.position = to;
                _goal = to;
                _b.Rig.gameObject.SetActive(true);
                _b.Rig.Release(Vector2.down);
                Ring(to, _rage ? 24 : 20, 6.2f, 44f);
                VfxManager.Instance?.SpawnShockwave(to, 0.3f, 2.6f, _b.Definition.SecondaryColor, 0.3f, 0.14f);
                Sfx("explosion", 0.4f, 1.2f);
                yield return Wait(0.5f);
            }
            _roam = true;
        }

        // ---------------------------------------------------------------- 第二段：炉龙
        private class Arm
        {
            public float Side;
            public Vector2 At, Want;
            public float Fly;              // 0 贴着地，1 举在半空
            public bool Busy, Fist;
            public SpriteRenderer Claw, Shade;
            public readonly SpriteRenderer[] Links = new SpriteRenderer[6];
        }
        private readonly List<Arm> _arms = new List<Arm>();
        private static Material _lit;

        /// <summary>跟身子一样受场景光照的图，不是预警。</summary>
        private SpriteRenderer Lit(string key, Vector2 at, int order)
        {
            SpriteRenderer sr = Put(key, at, order);
            if (_lit == null) { var g = new GameObject("lit"); _lit = g.AddComponent<SpriteRenderer>().sharedMaterial; Destroy(g); }
            sr.sharedMaterial = _lit;
            return sr;
        }

        private void MakeArms()
        {
            _arms.Clear();
            for (int s = -1; s <= 1; s += 2)
            {
                var a = new Arm { Side = s, At = Shoulder(s) + new Vector2(s, -1f), Claw = Lit("f_claw", Vector2.zero, SortingOrders.ActorBase - 2) };
                a.Claw.transform.localScale = new Vector3(-s, 1f, 1f);
                a.Shade = Put(PixelArtFactory.GetShadowOvalSprite(), Vector2.zero, SortingOrders.Shadow, 3f);
                for (int i = 0; i < a.Links.Length; i++) a.Links[i] = Lit(i % 2 == 0 ? "f_seg" : "f_rod", Vector2.zero, SortingOrders.ActorBase - 4 + i % 2);
                _arms.Add(a);
            }
        }

        private Vector2 Shoulder(float side) => (Vector2)transform.position + new Vector2(side * 2.35f, 0.9f);
        private Vector2 Idle(Arm a) => (Vector2)transform.position + new Vector2(a.Side * 5.8f + Mathf.Clamp((Hero.x - Mid.x) * 0.06f, -0.7f, 0.7f), -1.7f + 0.22f * Mathf.Sin(Time.time * 1.7f + a.Side));

        private void TickArms(float dt)
        {
            foreach (Arm a in _arms)
            {
                if (a.Claw == null) continue;
                if (!a.Busy) { a.Want = Idle(a); a.Fly = Mathf.MoveTowards(a.Fly, 0.12f, dt * 2f); a.At = Spring.Damp(a.At, a.Want, 5f, dt); }
                Sprite s = ShotArt.Get(a.Fist ? "f_fist" : "f_claw")[0];
                if (a.Claw.sprite != s) a.Claw.sprite = s;
                Vector2 hand = a.At + Vector2.up * (a.Fly * 4.6f + 0.6f), sh = Shoulder(a.Side), elbow = (sh + hand) * 0.5f + new Vector2(a.Side * 1.3f, 0.9f);
                a.Claw.transform.position = hand;
                a.Claw.sortingOrder = SortingOrders.ActorBase + (a.At.y < Hero.y - 0.6f || a.Fly > 0.3f ? 7 : -2);
                a.Shade.transform.position = a.At + Vector2.down * 1.1f;
                a.Shade.transform.localScale = new Vector3(3.6f, 2.4f, 1f) * (1f - 0.5f * a.Fly);
                Vector2 prev = sh;
                for (int i = 0; i < a.Links.Length; i++)
                {
                    float t = (i + 0.5f) / a.Links.Length, u = 1f - t;
                    Vector2 p = sh * (u * u) + elbow * (2f * u * t) + (hand + Vector2.up * 0.7f) * (t * t), d = p - prev;
                    a.Links[i].transform.position = p;
                    a.Links[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    if (i % 2 == 1) a.Links[i].transform.localScale = new Vector3(Mathf.Clamp((hand - sh).magnitude / 4.6f, 0.8f, 1.9f), 1f, 1f);
                    prev = p;
                }
            }
        }

        private Vector2 Low(Vector2 p, float pad) => new Vector2(Mathf.Clamp(p.x, _low.xMin + pad, _low.xMax - pad), Mathf.Clamp(p.y, _low.yMin + pad, _low.yMax - pad * 0.5f));

        /// <summary>换气：炉门大开，心露在外面，只有稀稀拉拉两条旋臂护着。这是打它的时候。</summary>
        private IEnumerator Breathe(float time)
        {
            _openWant = 1f;
            Sfx("chest_open", 0.9f, 0.6f);
            Sfx("heart", 0.9f, 0.8f);
            float ang = Random.Range(0f, 360f), clock = 0.4f, beat = 0.8f;
            for (float t = 0f; t < time; t += Dt)
            {
                clock -= Dt;
                beat -= Dt;
                if (beat <= 0f) { beat = 0.8f; Sfx("heart", 0.7f, 0.9f); VfxManager.Instance?.SpawnShockwave(transform.position, 1f, 2.6f, new Color(1f, 0.82f, 0.4f), 0.3f, 0.08f); }
                if (clock <= 0f)
                {
                    clock = _rage ? 0.17f : 0.24f;
                    ang += 23f;
                    for (int k = 0; k < 2; k++) Shoot((Vector2)transform.position + Dir(ang + k * 180f) * 1.2f, Dir(ang + k * 180f), 3.9f);
                }
                yield return null;
            }
            _openWant = 0f;
            Sfx("hit_gold", 0.8f, 0.45f);
        }

        /// <summary>火雨：煤块带着火从顶上砸下来，三分之一追着人落。</summary>
        private IEnumerator FireRain()
        {
            _b.Rig.Snarl();
            Sfx("boss_roar", 0.7f, 0.7f);
            float time = _rage ? 5.4f : 4.6f, clock = 0f, fan = 1.2f;
            for (float t = 0f; t < time; t += Dt)
            {
                clock -= Dt;
                fan -= Dt;
                if (clock <= 0f)
                {
                    clock = _rage ? 0.14f : 0.18f;
                    Vector2 at = Random.value < 0.34f ? Low(Hero + Random.insideUnitCircle * 1.4f, 0.6f) : new Vector2(Random.Range(_low.xMin + 0.6f, _low.xMax - 0.6f), Random.Range(_low.yMin + 0.6f, _low.yMax - 0.4f));
                    Piece(Coal(at));
                }
                if (_rage && fan <= 0f) { fan = 1.3f; Spit(5, 14f, 6.4f); }
                yield return null;
            }
            yield return AllDone();
        }

        private void Spit(int n, float step, float speed)
        {
            Vector2 m = Mouth, d = Hero - m;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++) Shoot(m, Dir(a + (i - (n - 1) * 0.5f) * step), speed, 1.1f);
            _b.Rig.Snarl();
            Sfx("hit_ember", 0.6f, 0.6f);
        }

        private IEnumerator Coal(Vector2 at)
        {
            StartCoroutine(Omen(at, 0.85f, 0.85f));
            yield return Wait(0.45f);
            Sprite[] f = ShotArt.Get("f_coal");
            SpriteRenderer c = Put(f[Random.Range(0, f.Length)], at + Vector2.up * 11f, SortingOrders.ActorBase + 30, 1.1f, Random.Range(0f, 360f));
            for (float t = 0f; t < 1f; t += Dt / 0.40f)
            {
                c.transform.position = at + Vector2.up * (11f * (1f - t));
                c.transform.Rotate(0f, 0f, 260f * Dt);
                yield return null;
            }
            Kill(c);
            Strike(InCircle(at, 0.8f));
            Sfx("hit_stone", 0.22f, Random.Range(0.7f, 1f));
            CameraRig2D.Instance?.AddShake(0.02f);
            ParticleField.Sparks(at, Vector2.up, 7, 80f, 5f, _b.Definition.SecondaryColor, 0.07f, 0.3f);
            ParticleField.Chunks(at, Vector2.up, 5, 120f, 3.5f, new Color(0.24f, 0.19f, 0.28f), new Color(0.10f, 0.07f, 0.13f), 0.11f, 0.3f, 0.9f, 4f);
            FloorScars.Stain("soot", at, 1.5f, new Color(0.10f, 0.06f, 0.12f, 0.45f));
        }

        /// <summary>铁爪：左右开弓往下砸，每一下震出一圈弹；最后一把横扫过去。</summary>
        private IEnumerator Claws()
        {
            int n = _rage ? 5 : 4;
            for (int i = 0; i < n; i++)
            {
                Arm a = _arms[Hero.x < Mid.x - 2f ? (i % 3 == 2 ? 1 : 0) : Hero.x > Mid.x + 2f ? (i % 3 == 2 ? 0 : 1) : i % 2];
                if (a.Busy) a = _arms[a == _arms[0] ? 1 : 0];
                Piece(Slam(a, Low(Hero + Random.insideUnitCircle * 0.6f, 1.2f)));
                yield return Wait(_rage ? 0.62f : 0.78f);
            }
            yield return AllDone();
            yield return Rake(_arms[Random.Range(0, 2)]);
        }

        private IEnumerator Slam(Arm a, Vector2 at)
        {
            while (a.Busy) yield return null;
            a.Busy = a.Fist = true;
            StartCoroutine(Omen(at, 2.1f, 0.86f));
            Vector2 from = a.At;
            for (float t = 0f; t < 1f; t += Dt / 0.72f)
            {
                float e = t * t * (3f - 2f * t);
                a.At = Vector2.Lerp(from, at, e);
                a.Fly = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(t * 1.6f));
                yield return null;
            }
            a.At = at;
            for (float t = 0f; t < 1f; t += Dt / 0.14f) { a.Fly = 1f - t * t; yield return null; }
            a.Fly = 0f;
            Boom(at, 2.1f, 0.26f, "explosion", 0.62f);
            FloorScars.Stain("crack", at, 3.6f, new Color(0.08f, 0.05f, 0.10f, 0.55f));
            Ring(at, 14, 5.4f, 46f);
            yield return Wait(0.34f);
            a.Busy = a.Fist = false;
        }

        /// <summary>横扫：爪子贴着地从一头犁到另一头，躲开那一条就没事。</summary>
        private IEnumerator Rake(Arm a)
        {
            a.Busy = true;
            a.Fist = false;
            float y = Low(Hero, 1.6f).y, x0 = a.Side < 0f ? _low.xMin + 0.6f : _low.xMax - 0.6f, x1 = a.Side < 0f ? _low.xMax - 0.6f : _low.xMin + 0.6f;
            Vector2 from = a.At, start = new Vector2(x0, y);
            StartCoroutine(OmenLine(new Vector2(_low.xMin, y), new Vector2(_low.xMax, y), 3f, 1.0f));
            for (float t = 0f; t < 1f; t += Dt / 1.0f) { a.At = Vector2.Lerp(from, start, Mathf.SmoothStep(0f, 1f, t * 1.4f)); a.Fly = 0.25f * (1f - t); yield return null; }
            Sfx("dash_phase", 1f, 0.45f);
            float drop = 0f;
            for (float t = 0f; t < 1f; t += Dt / 0.62f)
            {
                a.At = new Vector2(Mathf.Lerp(x0, x1, t), y);
                Strike(Mathf.Abs(Hero.y - y) < 1.5f && Mathf.Abs(Hero.x - a.At.x) < 1.6f);
                drop -= Dt;
                if (drop <= 0f)
                {
                    drop = 0.07f;
                    ParticleField.Sparks(a.At + Vector2.down * 0.8f, new Vector2(-a.Side, 0.4f), 6, 40f, 7f, _b.Definition.SecondaryColor, 0.08f, 0.3f);
                    FloorScars.Stain("crack", a.At + Vector2.down * 0.8f, 1.6f, new Color(0.08f, 0.05f, 0.10f, 0.5f));
                    if (_rage) Shoot(a.At, Vector2.up, 3.6f);
                    CameraRig2D.Instance?.AddShake(0.05f);
                }
                yield return null;
            }
            yield return Wait(0.2f);
            a.Busy = false;
        }

        /// <summary>吐息：两道火从两边往中间合，留一条缝，缝里再吐弹；外面落煤，躲不出去。</summary>
        private IEnumerator Breath()
        {
            Vector2 m = Mouth;
            float half = 64f;
            Vector2 End(float deg) => Across(m, Dir(-90f + deg)).b;
            StartCoroutine(OmenLine(m, End(-half), 1f, 0.85f));
            _wind = 1f;
            yield return OmenLine(m, End(half), 1f, 0.85f);
            _wind = 0.3f;
            Ray l = new Ray(_box), r = new Ray(_box);
            Sfx("boss_roar", 0.9f, 0.6f);
            Sfx("hit_ember", 0.9f, 0.4f);
            CameraRig2D.Instance?.AddShake(0.25f);
            float shut = _rage ? 13f : 16f, clock = 0f, fan = 0f, hum = 0f, sway = 0f, swayTo = Random.value < 0.5f ? -1f : 1f, total = 1.5f + (_rage ? 3.0f : 2.4f) + 0.6f;
            for (float t = 0f; t < total; t += Dt)
            {
                float close = Mathf.SmoothStep(0f, 1f, t / 1.5f), open = Mathf.Clamp01((t - (total - 0.6f)) / 0.6f);
                if (close >= 1f) sway = Mathf.MoveTowards(sway, swayTo * 11f, Dt * 10f); // 合拢后整条缝慢慢往一边挪
                if (Mathf.Abs(sway) >= 10.9f) swayTo = -swayTo;
                float h = Mathf.Lerp(half, shut, close), w = 0.85f * (1f - open) * (1f + 0.12f * Mathf.Sin(t * 46f));
                Vector2 a = End(sway - h), b = End(sway + h);
                l.Set(m, a, w);
                r.Set(m, b, w);
                if (open < 0.4f) Strike(OnLine(m, a, 0.32f) || OnLine(m, b, 0.32f));
                clock -= Dt;
                fan -= Dt;
                hum -= Dt;
                if (hum <= 0f) { hum = 0.3f; Sfx("hit_ember", 0.3f, 0.45f); CameraRig2D.Instance?.AddShake(0.04f); }
                if (clock <= 0f && close > 0.5f && open <= 0f)
                {
                    clock = 0.2f;
                    float x = Random.value < 0.5f ? Random.Range(_low.xMin + 0.8f, m.x - 6f) : Random.Range(m.x + 6f, _low.xMax - 0.8f);
                    Piece(Coal(new Vector2(x, Random.Range(_low.yMin + 0.8f, _low.yMax - 0.8f))));
                }
                if (fan <= 0f && close >= 1f && open <= 0f)
                {
                    fan = _rage ? 0.62f : 0.8f;
                    float off = Random.Range(-shut * 0.6f, shut * 0.6f);
                    Shoot(m, Dir(-90f + sway + off), 6f, 1.15f);
                    Shoot(m, Dir(-90f + sway + off + (off > 0f ? -shut * 0.7f : shut * 0.7f)), 6f, 1.15f);
                }
                yield return null;
            }
            l.Kill();
            r.Kill();
            _wind = 0f;
            yield return AllDone();
        }

        /// <summary>火帘：一排排弹从龙脚下压过来，每排留一扇门，门的位置一排一排地挪。</summary>
        private IEnumerator Curtain()
        {
            _b.Rig.Snarl();
            int rows = _rage ? 8 : 6;
            float gap = Mathf.Clamp(Hero.x, _low.xMin + 3f, _low.xMax - 3f), y = _low.yMax + 0.6f;
            for (int k = 0; k < rows; k++)
            {
                for (float x = _low.xMin + 0.4f; x < _low.xMax; x += 1.02f)
                    if (Mathf.Abs(x - gap) > 1.9f) Shoot(new Vector2(x, y), Vector2.down, 4.6f, 1.05f, 4f);
                Sfx("wave", 0.5f, 0.8f + 0.04f * k);
                foreach (Arm a in _arms) if (!a.Busy) a.At += Vector2.down * 0.7f;
                float move = Random.Range(2.4f, 4.8f) * (Random.value < 0.5f ? -1f : 1f);
                if (gap + move < _low.xMin + 2.4f || gap + move > _low.xMax - 2.4f) move = -move;
                gap += move;
                yield return Wait(_rage ? 0.86f : 1.02f);
            }
            yield return Wait(0.6f);
        }

        /// <summary>鼓风：炉门大开往里吸，煤从背后飞来；被吸到槛边就烫伤。门开着，也是打它的时候。最后全吐出来。</summary>
        private IEnumerator Bellows()
        {
            _openWant = 1f;
            Sfx("chest_open", 0.9f, 0.5f);
            Sfx("echo_pulse", 0.9f, 0.4f);
            float edge = _low.yMax - 0.2f, clock = 0.35f, hum = 0f, time = _rage ? 4.2f : 3.6f;
            SpriteRenderer rim = Tiled("t_strip", new Vector2(Mid.x, edge), new Vector2(_low.width, 0.7f), 0f, OmenOrder);
            Vector2 c = transform.position;
            for (float t = 0f; t < time; t += Dt)
            {
                rim.color = A(Color.white, 0.75f + 0.25f * Mathf.Sin(t * 14f));
                float pull = Mathf.Clamp01(t / 0.6f) * 26f;
                Vector2 d = c - Hero;
                PlayerController.Instance?.ApplyExternalPush(d.normalized * (pull * Dt));
                Strike(t > 0.7f && Hero.y > edge - 0.35f);
                clock -= Dt;
                hum -= Dt;
                if (hum <= 0f)
                {
                    hum = 0.05f;
                    Vector2 from = new Vector2(Random.Range(_low.xMin, _low.xMax), Random.Range(_low.yMin, _low.yMax));
                    ParticleField.Mote(from, (c - from).normalized * 9f, new Color(1f, 0.75f, 0.45f, 0.8f), Random.Range(0.05f, 0.1f), 0.6f);
                }
                if (clock <= 0f)
                {
                    clock = _rage ? 0.13f : 0.17f;
                    Vector2 from = new Vector2(Random.Range(_low.xMin + 0.4f, _low.xMax - 0.4f), _low.yMin + 0.1f), way = c - from;
                    Shoot(from, way, 5.4f, 1f, Mathf.Max(0.5f, (way.magnitude - 1.4f) / 5.4f));
                }
                yield return null;
            }
            Kill(rim);
            _openWant = 0f;
            _b.Rig.Snarl();
            Sfx("boss_roar", 0.9f, 0.75f);
            CameraRig2D.Instance?.AddShake(0.3f);
            for (int k = 0; k < (_rage ? 4 : 3); k++)
            {
                Ring(c, 32, 6.4f, 26f, 1.1f);
                PlayerController.Instance?.ApplyExternalPush((Hero - c).normalized * 3.2f);
                yield return Wait(0.42f);
            }
        }

        // ---------------------------------------------------------------- 第三段：炉心
        /// <summary>一圈圈弹，每圈留一扇门；门一圈一圈地转，跟着门走。</summary>
        private IEnumerator Doors()
        {
            float gate = Aim + Random.Range(-60f, 60f), turn = Random.value < 0.5f ? -1f : 1f;
            int rings = _rage ? 6 : 5;
            _roam = false;
            for (int k = 0; k < rings; k++)
            {
                for (int i = 0; i < 40; i++)
                {
                    float a = i * 9f + k * 4f;
                    if (Mathf.Abs(Mathf.DeltaAngle(a, gate)) < 17f) continue;
                    Shoot(transform.position, Dir(a), 4.3f, 1.05f);
                }
                Sfx("echo_pulse", 0.55f, 0.7f + 0.05f * k);
                _b.Rig.Release(Vector2.down);
                gate += turn * Random.Range(26f, 44f);
                if (Random.value < 0.25f) turn = -turn;
                yield return Wait(_rage ? 0.72f : 0.85f);
            }
            _roam = true;
        }

        /// <summary>十二把锁的钥匙杆：六条光辐绕着炉心转，跟着转就没事。</summary>
        private IEnumerator Spokes()
        {
            _roam = false;
            yield return Glide(Mid, 0.6f);
            Vector2 c = transform.position;
            int n = 3;
            float ang = Aim + 30f, spin = (Random.value < 0.5f ? -1f : 1f) * (_rage ? 30f : 24f), clock = 1.4f;
            for (int i = 0; i < n; i++)
            {
                (Vector2 a, Vector2 b) = Across(c, Dir(ang + i * 60f));
                if (i < n - 1) StartCoroutine(OmenLine(a, b, 0.6f, 0.95f)); else yield return OmenLine(a, b, 0.6f, 0.95f);
            }
            var rays = new List<Ray>();
            for (int i = 0; i < n; i++) rays.Add(new Ray(_box));
            Sfx("echo_pulse", 0.9f, 0.5f);
            CameraRig2D.Instance?.AddShake(0.2f);
            float time = _rage ? 6.2f : 5.2f;
            for (float t = 0f; t < time; t += Dt)
            {
                ang += spin * Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((time - t) / 0.4f) * Dt;
                float w = 0.5f * Mathf.Clamp01((time - t) / 0.35f) * (1f + 0.1f * Mathf.Sin(t * 40f));
                for (int i = 0; i < n; i++)
                {
                    (Vector2 a, Vector2 b) = Across(c, Dir(ang + i * 60f));
                    rays[i].Set(a, b, w);
                    if (time - t > 0.25f) Strike(OnLine(a, b, 0.18f));
                }
                clock -= Dt;
                if (clock <= 0f) { clock = _rage ? 0.95f : 1.25f; Ring(c, 14, 4.2f, 50f); }
                yield return null;
            }
            foreach (Ray r in rays) r.Kill();
            _roam = true;
        }

        /// <summary>伸手：一只只手从墙里伸出来，朝你站的地方抓。</summary>
        private IEnumerator Hands()
        {
            int n = _rage ? 11 : 8;
            for (int i = 0; i < n; i++)
            {
                Piece(Grab(Inside(Hero + Random.insideUnitCircle * 0.8f, 0.6f), Random.Range(0f, 360f)));
                yield return Wait(_rage ? 0.34f : 0.44f);
            }
            yield return AllDone();
        }

        private IEnumerator Grab(Vector2 p, float deg)
        {
            Vector2 d = Dir(deg);
            (Vector2 a, Vector2 b) = Across(p, d);
            yield return OmenLine(a, b, 0.95f, 0.82f);
            float len = (b - a).magnitude;
            var chain = new SpriteRenderer[5];
            for (int i = 0; i < chain.Length; i++) chain[i] = Put("f_ghand", a, SortingOrders.Projectile - 2, 1.5f - i * 0.12f, deg);
            Ray arm = new Ray(_box);
            Sfx("hit_void", 0.6f, 0.7f);
            for (float t = 0f; t < 1f; t += Dt / 0.34f)
            {
                float e = 1f - (1f - t) * (1f - t);
                Vector2 tip = a + d * (len * e);
                arm.Set(a, tip, 0.34f * (1f - t * 0.4f));
                for (int i = 0; i < chain.Length; i++) { chain[i].transform.position = a + d * Mathf.Max(0f, len * e - i * 1.7f); chain[i].color = A(Color.white, 1f - i * 0.17f); }
                Strike(OnLine(a, tip, 0.36f));
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Dt / 0.22f)
            {
                arm.Set(a, b, 0.2f * (1f - t));
                foreach (SpriteRenderer s in chain) s.color = A(s.color, s.color.a * (1f - t));
                yield return null;
            }
            arm.Kill();
            foreach (SpriteRenderer s in chain) Kill(s);
        }

        /// <summary>三轻一重：封炉那夜敲门的节奏。三圈小的，停一拍，一圈大的。</summary>
        private IEnumerator Knock()
        {
            for (int round = 0; round < (_rage ? 3 : 2); round++)
            {
                for (int k = 0; k < 3; k++)
                {
                    Vector2 c = transform.position;
                    for (int i = 0; i < 16; i++) Shoot(c, Dir(i * 22.5f + k * 11.25f), 6.6f, 0.85f);
                    Sfx("hit_stone", 0.9f, 0.95f);
                    CameraRig2D.Instance?.Kick(Vector2.down, 0.03f);
                    _b.Rig.Release(Vector2.down * 0.5f);
                    yield return Wait(0.34f);
                }
                _wind = 1f;
                yield return Wait(0.52f);
                _wind = 0f;
                Vector2 at = transform.position;
                Ring(at, 22, 5.2f, 48f, 1.75f);
                VfxManager.Instance?.SpawnShockwave(at, 0.5f, 6f, Crimson, 0.5f, 0.24f);
                Sfx("hit_stone", 1f, 0.45f);
                Sfx("explosion", 0.5f, 0.6f);
                CameraRig2D.Instance?.AddShake(0.34f);
                yield return Wait(0.95f);
            }
        }

        /// <summary>发怒后才有：炉里剩下的火一口气全放出来，五条旋臂正转再倒转。</summary>
        private IEnumerator Bloom()
        {
            _roam = false;
            yield return Glide(Mid + Vector2.up * 0.4f, 0.5f);
            float ang = Random.Range(0f, 360f), drop = 0f;
            for (float t = 0f; t < 3.6f; t += Dt)
            {
                ang += (t < 1.8f ? 74f : -74f) * Dt;
                drop -= Dt;
                if (drop <= 0f)
                {
                    drop = 0.12f;
                    for (int k = 0; k < 5; k++) Shoot((Vector2)transform.position + Dir(ang + k * 72f) * 0.8f, Dir(ang + k * 72f), 5.2f);
                    Sfx("wave", 0.2f, 1.2f);
                }
                yield return null;
            }
            _roam = true;
        }
    }
}
