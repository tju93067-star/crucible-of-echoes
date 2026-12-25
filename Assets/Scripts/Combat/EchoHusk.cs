using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 独创核心机制【相位残影信标 (Echo Husk)】：
    /// 取代传统被动消弹，闪避折跃时在原地留下残影信标：
    /// 1) 敌方弹幕进入残影力场会被减速并汲取转化为「余烬充能(Cinder Charge)」；
    /// 2) 玩家自身弹幕射穿残影时，会触发【折影裂变】，分化出强化子弹；
    /// 3) 玩家按 X / 中键（或残影吸满/结束时）触发【回响震爆】，把吸收的敌弹折射成追踪全屏怪物的元素飞刃！
    /// </summary>
    public class EchoHusk : MonoBehaviour
    {
        public static readonly List<EchoHusk> ActiveHusks = new List<EchoHusk>();

        public float Radius = 1.45f;
        public float RemainingLife = 2.0f;
        public int AbsorbedBullets;
        public int BonusShards;
        public bool TauntsEnemies;
        public bool Left;   // 主角已经离开过，再回来才算“踏影”
        public WeaponFamily CurrentAffinity = WeaponFamily.AstralLoom;
        public PayloadEffect CurrentPayload = PayloadEffect.EchoRefract;

        private SpriteRenderer _sr;
        private RigGhost _ghost;
        private Sprite[] _rune;
        private readonly List<Transform> _motes = new List<Transform>();
        private float _age, _pop;

        public static EchoHusk Spawn(Vector3 pos, float duration, int extraShards, WeaponFamily family, PayloadEffect payload, bool taunt = false)
        {
            GameObject go = new GameObject("EchoHusk");
            go.transform.position = pos;
            EchoHusk husk = go.AddComponent<EchoHusk>();
            husk.RemainingLife = duration;
            husk.BonusShards = extraShards;
            husk.CurrentAffinity = family;
            husk.CurrentPayload = payload;
            husk.TauntsEnemies = taunt;
            if (taunt) husk.Radius = 2.1f;
            PlayerController hero = PlayerController.Instance;
            Color ghost = taunt ? new Color(1f, 0.84f, 0.45f, 0.8f) : new Color(0.36f, 0.88f, 1f, 0.66f);
            if (hero != null && hero.Rig != null) husk._ghost = hero.Rig.LeaveGhost(ghost, duration, pos - hero.transform.position, true);
            return husk;
        }

        private void Awake()
        {
            _sr = gameObject.AddComponent<SpriteRenderer>();
            _rune = ShotArt.Get("z_rune");
            _sr.sprite = _rune[0];
            if (AtmosphereController.Instance != null) _sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            transform.localScale = Vector3.zero;
            _sr.sortingOrder = SortingOrders.Puddle + 1; // 法阵铺在地上，剪影站在上面
            ActiveHusks.Add(this);
        }

        private void OnDestroy()
        {
            ActiveHusks.Remove(this);
            if (_ghost != null) _ghost.Dismiss();
        }

        private void Update()
        {
            // 法阵展开、慢慢转；每吞一发敌弹鼓一下，多一颗绕着转的光点
            _age += Time.deltaTime;
            _pop = Mathf.MoveTowards(_pop, 0f, Time.deltaTime * 2.4f);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_age * 6f));
            float s = Radius * 0.88f * open * (1f + 0.03f * Mathf.Sin(_age * 7f) + _pop * 0.22f);
            transform.localScale = new Vector3(s, s, 1f);
            _sr.sprite = _rune[(int)(_age * 9f) % _rune.Length];
            Color c = Color.Lerp(Color.white, PixelArtFactory.GetFamilyColor(CurrentAffinity), 0.3f);
            c.a = 0.78f * Mathf.Clamp01(RemainingLife * 3f);
            _sr.color = c;
            for (int i = 0; i < _motes.Count; i++)
            {
                float a = _age * 3.2f + i * Mathf.PI * 2f / _motes.Count;
                _motes[i].localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.86f;
                _motes[i].localRotation = Quaternion.Euler(0f, 0f, -_age * 160f);
            }

            Marks.EchoTick(this, Time.deltaTime);
            RemainingLife -= Time.deltaTime;
            if (RemainingLife <= 0f)
            {
                if (AbsorbedBullets > 0)
                    Detonate(false);
                else
                {
                    Marks.EchoGone(transform.position);
                    Destroy(gameObject);
                }
            }
        }

        public void AbsorbEnemyBullet()
        {
            AbsorbedBullets++;
            Marks.Swallowed();
            _pop = 1f;
            var mote = new GameObject("Mote").AddComponent<SpriteRenderer>();
            mote.transform.SetParent(transform, false);
            mote.sprite = ShotArt.Get("mote")[0];
            mote.sharedMaterial = _sr.sharedMaterial;
            mote.sortingOrder = SortingOrders.ActorBase + 6;
            _motes.Add(mote.transform);
            if (PlayerController.Instance != null)
                PlayerController.Instance.AddCinderCharge(14f);
            if (VfxManager.Instance != null)
                VfxManager.Instance.SpawnShockwave(transform.position, 0.2f, Radius * 0.7f, new Color(0.4f, 0.98f, 1f), 0.15f, 0.06f);
            if (AbsorbedBullets >= 10)
                Detonate(true);
        }

        public void Detonate(bool empowered)
        {
            int shards = Mathf.Clamp(3 + AbsorbedBullets * 2 + BonusShards + (empowered ? 4 : 0), 3, 28);
            Color col = PixelArtFactory.GetFamilyColor(CurrentAffinity);

            if (VfxManager.Instance != null)
            {
                VfxManager.Instance.SpawnShockwave(transform.position, 0.25f, empowered ? 4.2f : 2.8f, col, 0.3f, 0.15f);
                VfxManager.Instance.SpawnFloatingText(transform.position, $"回响折射 x{shards}!", col, 1.05f);
            }
            if (ProceduralAudioManager.Instance != null)
                ProceduralAudioManager.Instance.PlaySfx("echo_pulse", 0.75f);

            // 清除爆炸半径内残余敌弹并发射友方追踪折射飞刃
            if (ProjectileManager.Instance != null)
            {
                int cleared = ProjectileManager.Instance.ClearEnemyProjectilesInRadius(transform.position, empowered ? 4.0f : 2.5f);
                shards += cleared;
                float dmg = PlayerController.Instance != null ? 14f * PlayerController.Instance.GetGlobalDamageMultiplier() : 14f;
                for (int i = 0; i < shards; i++)
                {
                    float ang = (360f / shards) * i;
                    Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                    ProjectileManager.Instance.SpawnPlayerProjectile(
                        transform.position,
                        dir,
                        19f,
                        dmg,
                        CurrentPayload != PayloadEffect.None ? CurrentPayload : PayloadEffect.VoltShock,
                        col,
                        1,
                        0,
                        true,
                        FirePattern.HomingSwarm,
                        2.5f,
                        0.12f,
                        true);
                }
            }

            Marks.EchoGone(transform.position);
            Destroy(gameObject);
        }
    }
}
