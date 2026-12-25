using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum Crest { Ember, Frost, Storm, Shade, Ward }

    /// <summary>
    /// 精英怪的纹章：头顶悬一枚铁牌，描边是同一个颜色，看一眼就知道该怎么打。
    /// 焰纹走过的地方留火；霜纹有冰壳，打碎时冰片四溅；雷纹隔几秒放一圈电；影纹挨打会闪开；护纹替身边的同伴挡伤害。
    /// </summary>
    public class EliteCrest
    {
        public const float WardReach = 4.2f;
        private const float WardShare = 0.55f, StormEvery = 4.2f, StormWarn = 0.75f;
        private static readonly string[] Keys = { "ember", "frost", "storm", "shade", "ward" };
        private static readonly Color[] Tones =
        {
            new Color(1f, 0.52f, 0.18f), new Color(0.52f, 0.88f, 1f), new Color(1f, 0.88f, 0.36f), new Color(0.72f, 0.48f, 1f), new Color(0.98f, 0.76f, 0.40f)
        };

        /// <summary>图鉴里的五张牌：名字、看什么、怎么打。</summary>
        public static readonly (string Name, string Look, string Text)[] Book =
        {
            ("焰纹", "橙色描边，火苗牌", "走到哪儿烧到哪儿。别追在它身后，绕到侧面打。"),
            ("霜纹", "冰蓝描边，雪花牌", "裹着一层冰壳，壳在时只吃四分之一的伤。壳一碎，冰片往八面飞，退半步再收尾。"),
            ("雷纹", "黄色描边，闪电牌", "每隔几秒放一圈电。看见红圈往里收，就准备翻滚。"),
            ("影纹", "紫色描边，月牙牌", "挨了打就往旁边闪，歇两秒多才能再闪。先轻轻碰它一下，再下重手。"),
            ("护纹", "金色描边，盾牌，脚下有圈", "圈里的同伴少挨近一半的伤，它自己不受保护。先打它。"),
        };
        public static Sprite Face(int i) => ShotArt.Get("crest_" + Keys[i])[0];
        public static Color ToneOf(int i) => Tones[i];

        /// <summary>测试用：指定下一只精英是什么纹。</summary>
        public static Crest? Force;

        public readonly Crest Kind;
        public Color Tone => Tones[(int)Kind];
        public float Shell { get; private set; }

        private readonly EnemyController _mob;
        private readonly SpriteRenderer _icon, _ring;
        private readonly float _seed = Random.value * 9f;
        private float _t, _clock, _cool, _pop;
        private Vector2 _lastFire;

        public EliteCrest(EnemyController mob, bool rooted)
        {
            _mob = mob;
            Kind = Force ?? Roll(mob.Definition.Archetype, rooted);
            _icon = Make("crest_" + Keys[(int)Kind], SortingOrders.Projectile - 4);
            if (Kind == Crest.Ward)
            {
                _ring = Make("enso", SortingOrders.Shadow - 2);
                Sprite[] art = ShotArt.Get("enso");
                _ring.sprite = art[art.Length - 1];
            }
            Shell = Kind == Crest.Frost ? mob.MaxHp * 0.25f : 0f;
            _clock = StormEvery * 0.6f;
            _lastFire = mob.transform.position;
            Tick(0f, false);
        }

        private static Crest Roll(MonsterArchetype a, bool rooted)
        {
            // 场上已有的纹章各有几枚：护纹只许一枚，其余最多两枚，免得一屋子都是同一招
            var held = new int[5];
            foreach (EnemyController e in EnemyController.ActiveEnemies)
                if (e != null && !e.IsDead && e.Badge != null) held[(int)e.Badge.Kind]++;
            Crest c = Crest.Ember;
            for (int tries = 0; tries < 40; tries++)
            {
                c = (Crest)Random.Range(0, 5);
                if (rooted && (c == Crest.Shade || c == Crest.Ember)) continue;
                if ((a == MonsterArchetype.ShieldPhalanx && c == Crest.Frost) || (a == MonsterArchetype.BlinkAssassin && c == Crest.Shade)) continue;
                if (held[(int)c] < (c == Crest.Ward ? 1 : 2) || tries > 30) break;
            }
            return c;
        }

        private SpriteRenderer Make(string key, int order)
        {
            var sr = new GameObject(key).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_mob.transform, false);
            sr.sprite = ShotArt.Get(key)[0];
            sr.sortingOrder = order;
            return sr;
        }

        public void Tick(float dt, bool seen)
        {
            _t += dt;
            if (_cool > 0f) _cool -= dt;
            _pop = Mathf.MoveTowards(_pop, 0f, dt * 4f);
            float body = Mathf.Max(0.3f, _mob.transform.lossyScale.x);
            _icon.enabled = !_mob.Hidden;
            _icon.transform.localPosition = new Vector3(0f, 0.98f + 0.05f * Mathf.Sin(_t * 2.6f + _seed), 0f);
            _icon.transform.localScale = Vector3.one * (0.92f / body * (1f + 0.35f * _pop));
            if (_ring != null)
            {
                _ring.enabled = !_mob.Hidden;
                _ring.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                _ring.transform.localScale = Vector3.one * (WardReach * 2f / _ring.sprite.bounds.size.x / body * Mathf.Min(1f, _t * 2.5f));
                _ring.transform.localRotation = Quaternion.identity;
                _ring.color = new Color(Tone.r, Tone.g, Tone.b, 0.42f + 0.08f * Mathf.Sin(_t * 2f));
            }
            if (dt <= 0f || _mob.Hidden) return;
            Vector2 at = _mob.transform.position;
            if (Kind == Crest.Ember)
            {
                if ((at - _lastFire).sqrMagnitude < 1.1f * 1.1f) return;
                _lastFire = at;
                ProjectileManager.Instance?.SpawnHazardZone(at + Vector2.down * 0.35f, 0.55f, 2.2f, 0f, PayloadEffect.IgniteBurn, Tone, false);
            }
            else if (Kind == Crest.Storm)
            {
                if (!seen && _clock > StormWarn) return;
                float was = _clock;
                _clock -= dt;
                if (was > StormWarn && _clock <= StormWarn)
                {
                    _pop = 1f;
                    VfxManager.Instance?.SpawnShockwave(at, 1.9f, 0.25f, new Color(1f, 0.36f, 0.44f), StormWarn, 0.09f);
                    ProceduralAudioManager.Instance?.PlaySfx("hit_volt", 0.7f, 0.6f);
                }
                if (_clock > 0f) { if (_clock < StormWarn && Random.value < dt * 30f) ParticleField.Sparks(at + Random.insideUnitCircle * 0.5f, Random.insideUnitCircle, 2, 180f, 4f, Tone, 0.05f, 0.16f); return; }
                _clock = StormEvery;
                _mob.Ring(8, 0.95f, Random.Range(0f, 45f));
                ProceduralAudioManager.Instance?.PlaySfx("hit_volt", 1f, 0.85f);
                ParticleField.Sparks(at, Vector2.up, 16, 180f, 9f, Tone, 0.07f, 0.25f);
            }
        }

        /// <summary>身边有护纹精英时，受的伤打折。护纹自己不受自己保护。</summary>
        public static float Shelter(EnemyController e)
        {
            for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
            {
                EnemyController o = EnemyController.ActiveEnemies[i];
                if (o == null || o == e || o.IsDead || o.Hidden || o.Badge == null || o.Badge.Kind != Crest.Ward) continue;
                if (((Vector2)(o.transform.position - e.transform.position)).sqrMagnitude > WardReach * WardReach) continue;
                o.Badge._pop = Mathf.Max(o.Badge._pop, 0.5f);
                ParticleField.Sparks((Vector2)e.transform.position + Vector2.up * 0.2f, (Vector2)(o.transform.position - e.transform.position), 2, 30f, 5f, o.Badge.Tone, 0.05f, 0.2f);
                return WardShare;
            }
            return 1f;
        }

        /// <summary>冰壳先替它挨着，碎了往八面溅。</summary>
        public float Absorb(float damage)
        {
            if (Shell <= 0f) return damage;
            Shell -= damage;
            if (Shell > 0f) { _pop = Mathf.Max(_pop, 0.4f); return damage * 0.25f; }
            Shell = 0f;
            Vector2 at = _mob.transform.position;
            _pop = 1f;
            ParticleField.Chunks(at, Vector2.up, 16, 180f, 5.5f, new Color(0.72f, 0.94f, 1f), Color.white, 0.12f, 0.5f, 1.4f, 3.8f);
            FloorScars.Stain("shard", at + Vector2.down * 0.35f, 2.3f, new Color(0.62f, 0.80f, 0.90f, 0.40f));
            VfxManager.Instance?.SpawnShockwave(at, 0.2f, 1.8f, Tone, 0.26f, 0.09f);
            ProceduralAudioManager.Instance?.PlaySfx("die_I", 0.7f, 1.1f);
            GameFeel.HitStop(0.04f);
            _mob.Ring(8, 0.72f, 22.5f);
            return damage * 0.25f;
        }

        /// <summary>影纹：挨了打就往旁边闪，留一道影子。</summary>
        public void Struck(Vector2 dir)
        {
            if (Kind != Crest.Shade || _cool > 0f || _mob.OwnerRoom == null) return;
            Vector2 at = _mob.transform.position, side = dir.sqrMagnitude > 0.01f ? new Vector2(-dir.y, dir.x).normalized : Random.insideUnitCircle.normalized;
            if (Random.value < 0.5f) side = -side;
            for (int i = 0; i < 2; i++, side = -side)
                for (float d = 2.6f; d >= 1.4f; d -= 0.6f)
                {
                    Vector2 to = at + side * d;
                    if (_mob.OwnerRoom.IsMonsterBlockedAtWorld(to)) continue;
                    _cool = 2.4f;
                    _pop = 1f;
                    for (int k = 0; k < 4; k++) ParticleField.Dust(Vector2.Lerp(at, to, k / 4f), side, 3, 50f, 1.6f, new Color(0.45f, 0.30f, 0.66f, 0.8f), 0.17f);
                    ParticleField.Sparks(at, side, 9, 26f, 9f, Tone, 0.07f, 0.24f);
                    _mob.transform.position = to;
                    ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.6f, 1.25f);
                    return;
                }
        }
    }
}
