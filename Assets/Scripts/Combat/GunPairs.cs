using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>合璧之后多出来的绝招。</summary>
    public enum Finisher { None, Vortex, Ring, Frostfire, Reap, Drop, Volley, Storm, Swarm, Pool, Gold }

    /// <summary>
    /// 合璧：56 把名器两两成对，每把枪只有一个搭档。两把都背在身上、手里拿着其中一把，绝招就生效。
    /// </summary>
    public static class GunPairs
    {
        public class Pair { public int A, B; public string NameCn, Text; public Finisher Kind; public PayloadEffect Pay; public string Fall; }

        private static Pair P(int a, int b, string name, Finisher kind, PayloadEffect pay, string text, string fall = null) => new Pair { A = a, B = b, NameCn = name, Kind = kind, Pay = pay, Text = text, Fall = fall };

        public static readonly Pair[] All =
        {
            P(9, 18, "两只表对上了", Finisher.Vortex, PayloadEffect.TimeDilation, "打中敌人攒力，攒满后目标脚下塌出一个时间漩涡，把周围的敌人吸进去"),
            P(10, 22, "十面埋伏", Finisher.Ring, PayloadEffect.FrostChill, "每开五枪，琴音从你身边向四面散开"),
            P(11, 56, "解辣", Finisher.Frostfire, PayloadEffect.None, "子弹一发烫、一发冰，轮着来"),
            P(12, 52, "生死簿", Finisher.Reap, PayloadEffect.InkBlind, "名字被勾掉的敌人会炸开一团墨"),
            P(13, 57, "趁热打铁", Finisher.Drop, PayloadEffect.IgniteBurn, "打中敌人攒力，攒满后一块烧红的铁砧从天上砸下来", "s57"),
            P(14, 48, "旋转木马", Finisher.Volley, PayloadEffect.EchoRefract, "每开三枪，另一把枪也跟着开一枪"),
            P(15, 46, "雷公电母", Finisher.Storm, PayloadEffect.VoltShock, "打中敌人攒力，攒满就劈出一张电网"),
            P(16, 47, "四世同堂", Finisher.Swarm, PayloadEffect.SporeInfect, "打中敌人攒力，攒满后从伤口里飞出五只追人的孢子"),
            P(17, 53, "大雪封山", Finisher.Pool, PayloadEffect.FrostChill, "打中敌人攒力，攒满后地上冻出一片冰"),
            P(19, 33, "绞肉机", Finisher.Volley, PayloadEffect.ArmorSunder, "每开三枪，另一把枪也跟着开一枪"),
            P(20, 60, "洛阳纸贵", Finisher.Pool, PayloadEffect.InkBlind, "打中敌人攒力，攒满后地上洇开一滩墨"),
            P(21, 64, "辣到回头", Finisher.Reap, PayloadEffect.IgniteBurn, "被辣倒的敌人会喷出一口火"),
            P(23, 39, "漏电", Finisher.Storm, PayloadEffect.VoltShock, "打中敌人攒力，攒满就劈出一张电网"),
            P(24, 63, "满园春色", Finisher.Pool, PayloadEffect.SporeInfect, "打中敌人攒力，攒满后地上长出一片毒蘑菇"),
            P(25, 50, "镜厅", Finisher.Ring, PayloadEffect.EchoRefract, "每开五枪，光从你身边向四面折开"),
            P(26, 43, "安魂弥撒", Finisher.Swarm, PayloadEffect.IgniteBurn, "打中敌人攒力，攒满就唤来五枚追人的小火箭"),
            P(27, 40, "庙会", Finisher.Swarm, PayloadEffect.WallSlam, "打中敌人攒力，攒满后爆米花从伤口里蹦出来追人"),
            P(28, 42, "观星", Finisher.Volley, PayloadEffect.CritChain, "每开三枪，另一把枪也跟着开一枪"),
            P(29, 37, "盖印生效", Finisher.Drop, PayloadEffect.WallSlam, "打中敌人攒力，攒满后一方石印从天上盖下来", "s29"),
            P(30, 34, "熔金", Finisher.Gold, PayloadEffect.TransmuteGold, "敌人常会多掉一枚铸币；身上铸币越多，伤害越高"),
            P(31, 59, "晨钟暮鼓", Finisher.Ring, PayloadEffect.WallSlam, "每开五枪，钟声从你身边向四面荡开"),
            P(32, 49, "雷区", Finisher.Reap, PayloadEffect.IgniteBurn, "倒下的敌人会再炸一次"),
            P(35, 61, "六出飞花", Finisher.Volley, PayloadEffect.FrostChill, "每开三枪，另一把枪也跟着开一枪"),
            P(36, 51, "空谷回声", Finisher.Volley, PayloadEffect.EchoRefract, "每开三枪，另一把枪也跟着开一枪"),
            P(38, 58, "流星雨", Finisher.Drop, PayloadEffect.GravityPull, "打中敌人攒力，攒满后一颗星从天上掉下来", "s58"),
            P(41, 62, "短路", Finisher.Storm, PayloadEffect.VoltShock, "打中敌人攒力，攒满就劈出一张电网"),
            P(44, 45, "冰下有鱼", Finisher.Vortex, PayloadEffect.FrostChill, "打中敌人攒力，攒满后目标脚下破开一个冰窟窿，把周围的敌人吸进去"),
            P(54, 55, "毒云雷暴", Finisher.Vortex, PayloadEffect.InkBlind, "打中敌人攒力，攒满后目标脚下卷起一团毒云，把周围的敌人吸进去"),
        };

        private static Dictionary<int, Pair> _of;
        public static Pair Of(int gun)
        {
            if (_of == null)
            {
                _of = new Dictionary<int, Pair>();
                foreach (Pair p in All) { _of[p.A] = p; _of[p.B] = p; }
            }
            return _of.TryGetValue(gun, out Pair got) ? got : null;
        }

        public static int Mate(int gun)
        {
            Pair p = Of(gun);
            return p == null ? 0 : (p.A == gun ? p.B : p.A);
        }

        // ------------------------------------------------------------ 战斗里
        private class Falling { public SpriteRenderer Sr; public Vector2 At; public float T; public Pair Of; public float Damage; }
        private class Swirl { public Vector2 At; public float Left; }

        private static readonly List<Falling> Drops = new List<Falling>();
        private static readonly List<Swirl> Swirls = new List<Swirl>();
        private static int _shots;
        private static float _force; // 攒的力，按“这把枪全中的话该打多久”算，慢枪一发顶快枪好几发
        private const float FallTime = 0.42f;

        public static Pair Active { get; private set; }

        public static void Use(Pair p)
        {
            if (Active == p) return;
            Active = p;
            _shots = 0;
            _force = 0f;
        }

        public static void Clear()
        {
            foreach (Falling f in Drops) if (f.Sr != null) Object.Destroy(f.Sr.gameObject);
            Drops.Clear();
            Swirls.Clear();
            Use(null);
        }

        private static float Power => PlayerController.Instance != null ? PlayerController.Instance.GetGlobalDamageMultiplier() : 1f;

        /// <summary>熔金：每一百枚铸币多两成伤害，最多六成。</summary>
        public static float DamageMult => Active != null && Active.Kind == Finisher.Gold && GameManager.Instance != null ? 1f + Mathf.Min(0.6f, GameManager.Instance.CrucibleShards * 0.002f) : 1f;

        public static void Tick(float dt)
        {
            for (int i = Swirls.Count - 1; i >= 0; i--)
            {
                Swirl s = Swirls[i];
                s.Left -= dt;
                ProjectileManager.PullEnemiesToward(s.At, 4.2f, 5.2f * dt);
                if (s.Left <= 0f) Swirls.RemoveAt(i);
            }
            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                Falling f = Drops[i];
                f.T += dt;
                float k = Mathf.Clamp01(f.T / FallTime), high = (1f - k * k) * 7f;
                if (f.Sr != null) { f.Sr.transform.position = f.At + Vector2.up * high; f.Sr.transform.localScale = Vector3.one * (1.9f + 0.4f * (1f - k)); }
                ShotTrails.Shadow(f.At - Vector2.up * 0.2f, 0.35f + 0.55f * k);
                if (k < 1f) continue;
                Drops.RemoveAt(i);
                if (f.Sr != null) Object.Destroy(f.Sr.gameObject);
                WeaponStyle look = WeaponStyle.For(WeaponCatalog.Get(f.Of.Fall == "s57" ? 57 : f.Of.Fall == "s29" ? 29 : 58));
                ShotBursts.Pop(look.Hit, f.At, 1.9f, 0.055f);
                VfxManager.Instance?.SpawnShockwave(f.At, 0.3f, 2.8f, look.A, 0.28f, 0.14f);
                ParticleField.Chunks(f.At, Vector2.up, 12, 120f, 5f, new Color(0.46f, 0.42f, 0.46f), new Color(0.26f, 0.23f, 0.28f), 0.12f, 0.5f, 1.2f, 3f);
                CameraRig2D.Instance?.AddShake(0.24f);
                GameFeel.HitStop(0.03f);
                ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.6f, 0.8f);
                ProjectileManager.Instance?.DamageEnemiesInRadius(f.At, 2.3f, f.Damage, f.Of.Pay);
            }
        }

        /// <summary>开了一枪。</summary>
        public static void Fired(PlayerController p, WeaponDefinition def, Vector2 muzzle, Vector2 aim, float volley)
        {
            if (Active == null || ProjectileManager.Instance == null) return;
            _shots++;
            if (Active.Kind == Finisher.Volley && _shots % 3 == 0)
            {
                WeaponDefinition other = WeaponCatalog.Get(Mate(def.Id));
                WeaponStyle look = WeaponStyle.For(other);
                Vector2 side = new Vector2(-aim.y, aim.x);
                int n = Mathf.Min(3, other.ProjectilesPerShot);
                for (int i = 0; i < n; i++)
                {
                    float a = n > 1 ? Mathf.Lerp(-other.SpreadAngle, other.SpreadAngle, i / (n - 1f)) * 0.5f : 0f;
                    Mark(ProjectileManager.Instance.SpawnPlayerProjectile(muzzle + side * 0.18f, Quaternion.Euler(0f, 0f, a) * aim, other.ProjectileSpeed, other.BaseDamage * Power, other.Payload, other.PrimaryColor,
                        other.PierceCount, 0, false, other.Pattern, other.Knockback, other.CritChance, false, i % 2 == 0 ? 1f : -1f, PayloadEffect.None, 1f, look, i));
                }
                ProceduralAudioManager.Instance?.PlayWeaponShot(other, false);
            }
            else if (Active.Kind == Finisher.Ring && _shots % 5 == 0)
            {
                WeaponStyle look = Straight(WeaponStyle.For(def));
                Vector2 at = p.transform.position;
                float off = Random.value * 36f;
                for (int i = 0; i < 10; i++)
                {
                    float a = (off + i * 36f) * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Mark(ProjectileManager.Instance.SpawnPlayerProjectile(at + d * 0.5f, d, 13f, Mathf.Max(8f * Power, volley * 0.4f), Active.Pay, def.PrimaryColor, 0, 0, false, FirePattern.SinglePrecision, 3f, 0.08f, true, 1f, PayloadEffect.None, 0.9f, look, i));
                }
                VfxManager.Instance?.SpawnShockwave(at, 0.3f, 2.6f, look.A, 0.26f, 0.1f);
                ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.4f, 1.3f);
            }
        }

        private static WeaponStyle Straight(WeaponStyle s) => s.Fly == Flight.Lob || s.Fly == Flight.Fall || s.Child != null ? s.Shard : s;
        private static void Mark(ProjectileManager.ActiveBullet b) { if (b != null) b.Side = true; }

        /// <summary>自己枪里打出的子弹命中了；绝招带出来的子弹不算，免得自己喂自己。</summary>
        public static void Hit(ProjectileManager.ActiveBullet b, Vector2 at)
        {
            if (Active == null || b.Side) return;
            WeaponDefinition gun = PlayerController.Instance?.CurrentWeapon?.Def;
            float need = Active.Kind switch { Finisher.Storm => 1.3f, Finisher.Swarm => 1.4f, Finisher.Pool => 1.2f, Finisher.Vortex => 1.6f, Finisher.Drop => 1.9f, _ => 0f };
            if (gun == null || need <= 0f) return;
            _force += 1f / Mathf.Max(0.8f, gun.FireRate * gun.ProjectilesPerShot);
            if (_force < need) return;
            _force = 0f;
            ProjectileManager pm = ProjectileManager.Instance;
            switch (Active.Kind)
            {
                case Finisher.Storm:
                    pm.TriggerChainLightning(at, 16f * Power + b.Damage * 0.5f, 6, new Color(0.6f, 1f, 0.85f));
                    ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.35f, 1.7f);
                    break;
                case Finisher.Swarm:
                {
                    WeaponStyle look = WeaponStyle.For(WeaponCatalog.Get(Active.A)).Shard;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i * 72f + Random.Range(-20f, 20f)) * Mathf.Deg2Rad;
                        Mark(pm.SpawnPlayerProjectile(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 13f, 9f * Power, Active.Pay, WeaponCatalog.Get(Active.A).PrimaryColor, 0, 0, true, FirePattern.HomingSwarm, 1f, 0.08f, true, 1f, PayloadEffect.None, 1.2f, look, i));
                    }
                    break;
                }
                case Finisher.Pool:
                    pm.SpawnHazardZone(at, 1.5f, 3.4f, 8f * Power, Active.Pay, Color.white, true);
                    break;
                case Finisher.Vortex:
                    pm.SpawnHazardZone(at, 1.9f, 1.8f, 8f * Power, Active.Pay, Color.white, true);
                    Swirls.Add(new Swirl { At = at, Left = 1.5f });
                    VfxManager.Instance?.SpawnShockwave(at, 3.6f, 0.4f, new Color(0.72f, 0.62f, 1f), 0.4f, 0.12f);
                    ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.5f, 0.6f);
                    break;
                case Finisher.Drop:
                {
                    var sr = new GameObject("PairDrop").AddComponent<SpriteRenderer>();
                    sr.sprite = ShotArt.Get(Active.Fall)[0];
                    if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
                    sr.sortingOrder = SortingOrders.Projectile + 1;
                    sr.transform.position = at + Vector2.up * 7f;
                    Drops.Add(new Falling { Sr = sr, At = at, Of = Active, Damage = 46f * Power + b.Damage });
                    break;
                }
            }
        }

        public static void FoeDied(EnemyController e, bool fell)
        {
            if (Active == null || fell || ProjectileManager.Instance == null) return;
            Vector2 at = e.transform.position;
            if (Active.Kind == Finisher.Reap)
            {
                Color c = Active.Pay == PayloadEffect.InkBlind ? new Color(0.45f, 0.42f, 0.7f) : new Color(1f, 0.55f, 0.18f);
                VfxManager.Instance?.SpawnShockwave(at, 0.2f, 2.6f, c, 0.26f, 0.12f);
                ShotBursts.Pop(Active.Pay == PayloadEffect.InkBlind ? "ink" : "ember", at, 1.7f, 0.05f);
                ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.35f, 1.3f);
                ProjectileManager.Instance.DamageEnemiesInRadius(at, 2.4f, 26f * Power, Active.Pay);
            }
            else if (Active.Kind == Finisher.Gold && Random.value < 0.4f) GameManager.Instance?.AddCrucibleShards(1, at);
        }
    }
}
