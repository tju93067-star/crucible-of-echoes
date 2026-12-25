using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CrucibleOfEchoes
{
    public enum MarkSuit { Echo, Gun, Element, Risk }

    /// <summary>炉印：一趟远征里三选一的强化，每一枚都改变一种打法。</summary>
    public enum Mark
    {
        Twin, Aftershock, Lure, EchoGun, GhostStep, Devour,
        QuickDraw, Holster, LastRound, Perfect, PointBlank, Marksman,
        Wildfire, Shatter, Conductor, Inkfall, Harmony, FireStep,
        LastStand, Glass, Gambler, Shell, Graze, Furnace
    }

    public class MarkDefinition
    {
        public Mark Id;
        public string Art, NameCn, Text;
        public MarkSuit Suit;
        public MarkDefinition(Mark id, MarkSuit suit, string art, string name, string text) { Id = id; Suit = suit; Art = art; NameCn = name; Text = text; }
    }

    /// <summary>身上有哪些炉印，以及它们各自在什么时候起作用。战斗代码只在固定的几个时刻来问一声。</summary>
    public static class Marks
    {
        public static readonly MarkDefinition[] All =
        {
            new MarkDefinition(Mark.Twin, MarkSuit.Echo, "twin", "双生影", "翻滚落地时，再留下一个残影"),
            new MarkDefinition(Mark.Aftershock, MarkSuit.Echo, "aftershock", "余震", "残影消失时会爆炸"),
            new MarkDefinition(Mark.Lure, MarkSuit.Echo, "lure", "引魂灯", "残影把附近的小怪吸过去"),
            new MarkDefinition(Mark.EchoGun, MarkSuit.Echo, "echogun", "影枪", "残影跟着你一起开枪，伤害是三成"),
            new MarkDefinition(Mark.GhostStep, MarkSuit.Echo, "ghoststep", "踏影", "穿过自己的残影，射速加五成，持续三秒"),
            new MarkDefinition(Mark.Devour, MarkSuit.Echo, "devour", "吞弹葫芦", "残影每吞八发敌弹回半颗心，每间房一次"),

            new MarkDefinition(Mark.QuickDraw, MarkSuit.Gun, "quickdraw", "换手快枪", "换枪后的第一发伤害三倍，两秒一次"),
            new MarkDefinition(Mark.Holster, MarkSuit.Gun, "holster", "暗袋", "收起来的枪会自己装满子弹"),
            new MarkDefinition(Mark.LastRound, MarkSuit.Gun, "lastround", "末弹", "弹匣里最后一发打中会爆炸"),
            new MarkDefinition(Mark.Perfect, MarkSuit.Gun, "perfect", "连珠", "完美装填后，这一匣每次多打一发"),
            new MarkDefinition(Mark.PointBlank, MarkSuit.Gun, "pointblank", "贴脸", "离敌人越近伤害越高，最多加六成"),
            new MarkDefinition(Mark.Marksman, MarkSuit.Gun, "marksman", "鹰眼", "子弹飞得越远伤害越高，最多加六成"),

            new MarkDefinition(Mark.Wildfire, MarkSuit.Element, "wildfire", "燎原", "子弹有机会点燃敌人；烧死的把火传给旁边"),
            new MarkDefinition(Mark.Shatter, MarkSuit.Element, "shatter", "碎冰", "子弹有机会冻慢敌人；冻住的残血敌人直接碎裂"),
            new MarkDefinition(Mark.Conductor, MarkSuit.Element, "conductor", "引雷", "每打中五次，劈一道连锁闪电"),
            new MarkDefinition(Mark.Inkfall, MarkSuit.Element, "inkfall", "泼墨", "敌人倒下时泼出一滩墨，踩进去的会受伤"),
            new MarkDefinition(Mark.Harmony, MarkSuit.Element, "harmony", "阴阳鱼", "子弹轮流带上冰和火；元素反应伤害翻倍"),
            new MarkDefinition(Mark.FireStep, MarkSuit.Element, "firestep", "火步", "翻滚时，脚下留一路火"),

            new MarkDefinition(Mark.LastStand, MarkSuit.Risk, "laststand", "残烛", "只剩一颗心、护甲也没了时，伤害翻倍"),
            new MarkDefinition(Mark.Glass, MarkSuit.Risk, "glass", "玻璃心", "伤害加四成，但少一颗心的上限"),
            new MarkDefinition(Mark.Gambler, MarkSuit.Risk, "gambler", "骰子", "暴击率加两成；不暴击时伤害少一成半"),
            new MarkDefinition(Mark.Shell, MarkSuit.Risk, "shell", "龟甲", "立刻得到两片护甲；以后每下一层再得两片"),
            new MarkDefinition(Mark.Graze, MarkSuit.Risk, "graze", "穿燕", "敌弹擦身而过时充能，两秒内伤害加两成五"),
            new MarkDefinition(Mark.Furnace, MarkSuit.Risk, "furnace", "饿炉", "每打倒八个敌人，下一枪又大又狠，伤害四倍"),
        };

        public static readonly List<MarkDefinition> Owned = new List<MarkDefinition>();
        private static readonly bool[] On = new bool[System.Enum.GetValues(typeof(Mark)).Length];
        private static readonly Color Gold = new Color(1f, 0.84f, 0.36f), Cyan = new Color(0.45f, 0.95f, 1f), Ember = new Color(1f, 0.55f, 0.18f);

        private static float _ghostUntil, _grazeUntil, _quickAt, _sparkAt, _stepAt;
        private static int _swallowed, _hits, _kills, _tag, _perfectLeft;
        private static bool _quick, _echoFiring;
        private static RoomController _healedIn;
        private static WeaponRuntimeInstance _perfectGun;
        private static readonly Dictionary<WeaponRuntimeInstance, float> Stowed = new Dictionary<WeaponRuntimeInstance, float>();

        public static bool Has(Mark m) => On[(int)m];
        public static MarkDefinition Find(Mark m) => All[(int)m];

        public static void Clear()
        {
            Owned.Clear();
            System.Array.Clear(On, 0, On.Length);
            _ghostUntil = _grazeUntil = _quickAt = _sparkAt = _stepAt = 0f;
            _swallowed = _hits = _kills = _tag = _perfectLeft = 0;
            _quick = false;
            _healedIn = null;
            _perfectGun = null;
            Stowed.Clear();
        }

        public static void Take(MarkDefinition d)
        {
            if (d == null || On[(int)d.Id]) return;
            On[(int)d.Id] = true;
            Owned.Add(d);
            Codex.Light(Shelf.Mark, (int)d.Id);
            PlayerController p = PlayerController.Instance;
            if (p == null) return;
            if (d.Id == Mark.Glass) p.AddMaxHeartContainer(-2, false);
            if (d.Id == Mark.Shell) p.AddArmor(2);
        }

        /// <summary>接着打上一趟：炉印照原样回来，拿到时的一次性效果已经算在主角身上了。</summary>
        public static void Recall(List<int> ids)
        {
            Clear();
            foreach (int id in ids)
            {
                if (id < 0 || id >= All.Length || On[id]) continue;
                On[id] = true;
                Owned.Add(All[id]);
            }
        }

        /// <summary>抽几枚没拿过的，至少来自两种花色；已经有的花色稍微容易再出现，好凑成一套。</summary>
        public static List<MarkDefinition> Roll(int count)
        {
            PlayerController p = PlayerController.Instance;
            var pool = All.Where(d => !On[(int)d.Id] && !(d.Id == Mark.Glass && (p == null || p.MaxHalfHearts <= 4))).ToList();
            var got = new List<MarkDefinition>();
            while (got.Count < count && pool.Count > 0)
            {
                bool sameSuit = got.Count == count - 1 && got.Count > 1 && got.All(g => g.Suit == got[0].Suit);
                List<MarkDefinition> from = sameSuit && pool.Any(d => d.Suit != got[0].Suit) ? pool.Where(d => d.Suit != got[0].Suit).ToList() : pool;
                float Weight(MarkDefinition d) => 1f + 0.25f * Mathf.Min(3, Owned.Count(o => o.Suit == d.Suit));
                float roll = Random.value * from.Sum(Weight);
                MarkDefinition pick = from[from.Count - 1];
                foreach (MarkDefinition d in from) if ((roll -= Weight(d)) <= 0f) { pick = d; break; }
                got.Add(pick);
                pool.Remove(pick);
            }
            return got;
        }

        /// <summary>踏进新的一层。</summary>
        public static void NewFloor()
        {
            if (Owned.Count > 0 && Has(Mark.Shell)) PlayerController.Instance?.AddArmor(2);
        }

        // ------------------------------------------------------------ 主角每帧
        public static void Tick(PlayerController p, float dt)
        {
            if (Owned.Count == 0) return;
            Vector2 at = p.transform.position;
            float now = Time.time;

            if (Has(Mark.GhostStep))
                foreach (EchoHusk h in EchoHusk.ActiveHusks)
                {
                    if (h == null) continue;
                    float d = ((Vector2)h.transform.position - at).sqrMagnitude;
                    if (!h.Left) { if (d > h.Radius * h.Radius) h.Left = true; }
                    else if (d < 0.8f * 0.8f && now > _ghostUntil - 2.5f)
                    {
                        if (now > _ghostUntil) { ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.5f, 1.5f); p.Rig?.White(0.05f); }
                        _ghostUntil = now + 3f;
                    }
                }

            if (Has(Mark.Holster))
                foreach (WeaponRuntimeInstance w in p.Arsenal)
                {
                    if (w == p.CurrentWeapon) { Stowed[w] = 0f; continue; }
                    Stowed.TryGetValue(w, out float t);
                    Stowed[w] = t += dt;
                    if (t < 1.6f || w.CurrentMag >= w.Def.MagazineSize || w.ReserveAmmo == 0) continue;
                    int need = w.Def.MagazineSize - w.CurrentMag;
                    if (w.ReserveAmmo > 0) { need = Mathf.Min(need, w.ReserveAmmo); w.ReserveAmmo -= need; }
                    w.CurrentMag += need;
                }

            // 翻滚留火
            if (Has(Mark.FireStep) && p.IsDashing && now >= _stepAt)
            {
                _stepAt = now + 0.055f;
                ProjectileManager.Instance?.SpawnHazardZone(at + Vector2.down * 0.3f, 0.62f, 2.4f, 5f * p.GetGlobalDamageMultiplier(), PayloadEffect.IgniteBurn, Ember, true);
            }

            // 身上正在起作用的炉印，用几点火星告诉你
            if (now < _sparkAt || p.Rig == null) return;
            _sparkAt = now + 0.09f;
            Vector2 foot = at + new Vector2(Random.Range(-0.28f, 0.28f), -0.25f);
            if (Burning(p)) ParticleField.Sparks(foot, Vector2.up, 1, 16f, 3.2f, Ember, 0.07f, 0.34f);
            if (now < _ghostUntil) ParticleField.Sparks(foot, Vector2.up, 1, 30f, 2.6f, Cyan, 0.055f, 0.28f);
            if (now < _grazeUntil) ParticleField.Sparks(foot, Vector2.up, 1, 40f, 2.6f, new Color(0.8f, 0.65f, 1f), 0.05f, 0.24f);
            if (_kills >= 8 || (_quick && now >= _quickAt)) ParticleField.Sparks(p.Rig.MuzzleWorld, Vector2.up, 1, 70f, 2.2f, Gold, 0.065f, 0.24f);
        }

        // 要护甲也碎光才算，不然零号天生一颗心，等于永远翻倍
        private static bool Burning(PlayerController p) => Has(Mark.LastStand) && p.CurrentHalfHearts > 0 && p.CurrentHalfHearts <= 2 && p.ArmorPlates <= 0;

        public static float DamageMult(PlayerController p)
        {
            if (Owned.Count == 0) return 1f;
            float m = 1f;
            if (Has(Mark.Glass)) m *= 1.4f;
            if (Burning(p)) m *= 2f;
            if (Time.time < _grazeUntil) m *= 1.25f;
            return m;
        }

        public static float FireRateMult => Time.time < _ghostUntil ? 1.5f : 1f;
        public static float CritBonus => Has(Mark.Gambler) ? 0.2f : 0f;

        // ------------------------------------------------------------ 开枪
        public struct Volley { public float Damage, Size; public int Extra; public bool Boom; }

        /// <summary>扣下扳机：这一枪要不要更狠、更大、更多。</summary>
        public static Volley Fire(PlayerController p, WeaponRuntimeInstance w, bool spentLast)
        {
            var v = new Volley { Damage = 1f, Size = 1f };
            if (Owned.Count == 0) return v;
            if (_quick && Time.time >= _quickAt)
            {
                _quick = false;
                _quickAt = Time.time + 2f;
                v.Damage *= 3f;
                v.Size *= 1.35f;
                CameraRig2D.Instance?.AddShake(0.08f);
            }
            if (_kills >= 8)
            {
                _kills = 0;
                v.Damage *= 4f;
                v.Size *= 2f;
                CameraRig2D.Instance?.AddShake(0.2f);
                ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.4f, 1.3f);
            }
            if (Has(Mark.LastRound) && spentLast) v.Boom = true;
            if (_perfectLeft > 0 && w == _perfectGun) { _perfectLeft--; v.Extra = 1; }
            return v;
        }

        /// <summary>残影跟着打一枪。</summary>
        public static void EchoFire(PlayerController p, WeaponDefinition def, Vector2 aim, float volleyDamage, WeaponStyle style)
        {
            if (!Has(Mark.EchoGun) || _echoFiring || ProjectileManager.Instance == null) return;
            _echoFiring = true;
            Vector2 mark = (Vector2)p.transform.position + aim * 7f;
            foreach (EchoHusk h in EchoHusk.ActiveHusks)
            {
                if (h == null || h.RemainingLife <= 0f) continue;
                Vector2 from = h.transform.position;
                Transform foe = ProjectileManager.FindNearestTarget(from, 9f);
                Vector2 dir = ((foe != null ? (Vector2)foe.position : mark) - from).normalized;
                WeaponStyle look = style.Fly == Flight.Lob || style.Fly == Flight.Fall || style.Child != null ? style.Shard : style;
                ProjectileManager.Instance.SpawnPlayerProjectile(from + dir * 0.4f, dir, Mathf.Max(12f, def.ProjectileSpeed), volleyDamage * 0.3f, def.Payload, def.PrimaryColor,
                    0, 0, false, FirePattern.SinglePrecision, 1f, def.CritChance, true, 1f, PayloadEffect.None, 0.85f, look, 0);
            }
            _echoFiring = false;
        }

        public static void Switched(bool other)
        {
            if (other && Has(Mark.QuickDraw)) _quick = true;
        }

        public static void Reloaded(WeaponRuntimeInstance w, bool perfect)
        {
            _perfectGun = w;
            _perfectLeft = perfect && Has(Mark.Perfect) ? w.CurrentMag : 0;
        }

        // ------------------------------------------------------------ 打中
        /// <summary>子弹碰到敌人，结算伤害之前。</summary>
        public static float Hitting(ProjectileManager.ActiveBullet b, Vector2 foe, float dmg, bool crit)
        {
            if (Owned.Count == 0) return dmg;
            if (Has(Mark.PointBlank) && PlayerController.Instance != null)
                dmg *= 1f + 0.6f * Mathf.InverseLerp(5.5f, 2f, Vector2.Distance(PlayerController.Instance.transform.position, foe));
            if (Has(Mark.Marksman)) dmg *= 1f + 0.6f * Mathf.InverseLerp(3f, 9f, Vector2.Distance(b.OriginPos, b.Pos));
            if (Has(Mark.Gambler) && !crit) dmg *= 0.85f;
            return dmg;
        }

        /// <summary>这一发要不要顺带点火或冰冻。子弹自己带了元素就不改。</summary>
        public static PayloadEffect Tag(PayloadEffect own)
        {
            if (own != PayloadEffect.None || Owned.Count == 0) return own;
            if (Has(Mark.Harmony) && ++_tag % 3 == 0) return _tag % 2 == 0 ? PayloadEffect.IgniteBurn : PayloadEffect.FrostChill;
            if (Has(Mark.Wildfire) && Random.value < 0.25f) return PayloadEffect.IgniteBurn;
            if (Has(Mark.Shatter) && Random.value < 0.25f) return PayloadEffect.FrostChill;
            return own;
        }

        /// <summary>子弹打中之后。</summary>
        public static void Connected(ProjectileManager.ActiveBullet b, Vector2 at)
        {
            if (Owned.Count == 0) return;
            ProjectileManager pm = ProjectileManager.Instance;
            if (b.Boom)
            {
                b.Boom = false;
                VfxManager.Instance?.SpawnShockwave(at, 0.2f, 2.3f, Gold, 0.24f, 0.12f);
                ParticleField.Sparks(at, Vector2.up, 18, 180f, 9f, Ember, 0.08f, 0.32f);
                CameraRig2D.Instance?.AddShake(0.14f);
                ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.5f, 1.1f);
                pm.DamageEnemiesInRadius(at, 2.2f, b.Damage * 1.2f + 24f * PlayerController.Instance.GetGlobalDamageMultiplier(), PayloadEffect.None);
            }
            if (Has(Mark.Conductor) && ++_hits >= 5)
            {
                _hits = 0;
                pm.TriggerChainLightning(at, b.Damage * 0.6f + 9f * PlayerController.Instance.GetGlobalDamageMultiplier(), 4, Cyan);
            }
        }

        /// <summary>冻住的敌人还剩多少血会直接碎掉。</summary>
        public static bool Shatters(bool chilled, float hp, float max, bool elite) => chilled && hp > 0f && Has(Mark.Shatter) && hp < max * (elite ? 0.12f : 0.25f);
        public static float ChilledBoss => Has(Mark.Shatter) ? 1.2f : 1f;
        public static float ReactionPower => Has(Mark.Harmony) ? 2f : 1f;
        public static float ReactionReach => Has(Mark.Harmony) ? 1.35f : 1f;

        public static void FoeDied(EnemyController e, bool burning, bool fell)
        {
            if (Owned.Count == 0) return;
            if (Has(Mark.Furnace) && _kills < 8) _kills++;
            ProjectileManager pm = ProjectileManager.Instance;
            if (fell || pm == null || PlayerController.Instance == null) return;
            Vector2 at = e.transform.position;
            float power = PlayerController.Instance.GetGlobalDamageMultiplier();
            if (burning && Has(Mark.Wildfire))
            {
                VfxManager.Instance?.SpawnShockwave(at, 0.2f, 2.6f, Ember, 0.26f, 0.12f);
                ParticleField.Sparks(at, Vector2.up, 14, 180f, 8f, Ember, 0.08f, 0.34f);
                pm.DamageEnemiesInRadius(at, 2.8f, 12f * power, PayloadEffect.IgniteBurn);
            }
            if (Has(Mark.Inkfall) && !e.IsMiniSplit)
                pm.SpawnHazardZone(at, 1.35f, 3.2f, 6f * power, PayloadEffect.InkBlind, new Color(0.3f, 0.26f, 0.42f), true);
        }

        // ------------------------------------------------------------ 残影
        public static void Landed(PlayerController p, float seconds, int shards, WeaponDefinition w)
        {
            if (!Has(Mark.Twin)) return;
            EchoHusk.Spawn(p.transform.position, seconds, shards, w != null ? w.Family : WeaponFamily.AstralLoom, w != null ? w.Payload : PayloadEffect.EchoRefract);
        }

        public static void EchoTick(EchoHusk h, float dt)
        {
            if (Has(Mark.Lure)) ProjectileManager.PullEnemiesToward(h.transform.position, 4.6f, 1.9f * dt);
        }

        public static void EchoGone(Vector2 at)
        {
            if (!Has(Mark.Aftershock) || ProjectileManager.Instance == null || PlayerController.Instance == null) return;
            VfxManager.Instance?.SpawnShockwave(at, 0.3f, 2.9f, Cyan, 0.3f, 0.14f);
            ParticleField.Sparks(at, Vector2.up, 20, 180f, 9f, Cyan, 0.08f, 0.32f);
            CameraRig2D.Instance?.AddShake(0.1f);
            ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.4f, 1.25f);
            ProjectileManager.Instance.DamageEnemiesInRadius(at, 2.6f, 30f * PlayerController.Instance.GetGlobalDamageMultiplier(), PayloadEffect.None);
        }

        public static void Swallowed()
        {
            if (!Has(Mark.Devour) || PlayerController.Instance == null) return;
            RoomController room = DungeonGenerator.Instance?.CurrentRoom;
            if (++_swallowed < 8 || room == _healedIn || PlayerController.Instance.CurrentHalfHearts >= PlayerController.Instance.MaxHalfHearts) return;
            _swallowed = 0;
            _healedIn = room;
            PlayerController.Instance.HealHalfHearts(1);
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.7f, 0.9f);
            ParticleField.Sparks(PlayerController.Instance.transform.position, Vector2.up, 12, 60f, 4f, new Color(1f, 0.4f, 0.5f), 0.07f, 0.4f);
        }

        /// <summary>敌弹贴着身子飞过去，没打中。</summary>
        public static void Grazed(PlayerController p, Vector2 at)
        {
            _grazeUntil = Time.time + 2f;
            p.AddCinderCharge(8f);
            if (p.ActiveRelic != null) p.ActiveRelicCharge = Mathf.Min(p.ActiveRelic.ActiveChargeNeeded, p.ActiveRelicCharge + p.ActiveRelic.ActiveChargeNeeded * 0.02f);
            ParticleField.Sparks(at, (at - (Vector2)p.transform.position).normalized, 4, 50f, 4.5f, new Color(0.85f, 0.75f, 1f), 0.05f, 0.18f);
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.16f, 1.9f);
        }
    }
}
