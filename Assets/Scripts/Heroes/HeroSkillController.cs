using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>主角专属技能（左 Shift）。数值与 HeroRoster 的说明文字一一对应。</summary>
    public class HeroSkillController : MonoBehaviour
    {
        public const KeyCode Key = KeyCode.LeftShift;

        private PlayerController _player;
        private int _kitClassId = -1;
        private float _overdriveTimer;
        private float _sureCritTimer;

        public HeroKit Kit { get; private set; }
        public float CooldownRemaining { get; private set; }
        public bool Overdriven => _overdriveTimer > 0f;
        public bool SureCrit => _sureCritTimer > 0f;
        public float FireRateMultiplier => Overdriven ? 1.6f : 1f;
        public float CooldownRatio => Kit == null ? 0f : Mathf.Clamp01(CooldownRemaining / Kit.SkillCooldown);

        private void Awake() => _player = GetComponent<PlayerController>();

        private void Update()
        {
            if (_player.ClassDef == null) return;
            if (_kitClassId != _player.ClassDef.Id)
            {
                _kitClassId = _player.ClassDef.Id;
                Kit = HeroRoster.Find(_kitClassId);
                CooldownRemaining = _overdriveTimer = _sureCritTimer = 0f;
            }
            if (Kit == null || !IsPlayable()) return;

            CooldownRemaining = Mathf.Max(0f, CooldownRemaining - Time.deltaTime);
            _overdriveTimer -= Time.deltaTime;
            _sureCritTimer -= Time.deltaTime;

            if (Keys.Down(Key)) TryCast();
        }

        private static bool IsPlayable()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.IsPaused) return false;
            if (!gm.IsInRun && gm.State != GameManager.AppScreenState.TitleSanctuary) return false;
            GameHUD hud = GameHUD.Instance;
            return hud == null || !(hud.IsDialogueOpen || hud.IsSceneTransitioning || hud.ShowCodexOverlay);
        }

        public bool TryCast()
        {
            if (Kit == null || CooldownRemaining > 0f) return false;
            CooldownRemaining = Kit.SkillCooldown;

            Vector3 pos = transform.position;
            float power = _player.GetGlobalDamageMultiplier();
            ProjectileManager pm = ProjectileManager.Instance;
            VfxManager vfx = VfxManager.Instance;

            switch (Kit.Skill)
            {
                case HeroSkillKind.FurnaceOverdrive:
                    _overdriveTimer = 5f;
                    break;

                case HeroSkillKind.TriStarEchoes:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (90f + i * 120f) * Mathf.Deg2Rad;
                        EchoHusk.Spawn(pos + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 2.1f, 3.5f, 2,
                            WeaponFamily.AstralLoom, PayloadEffect.EchoRefract);
                    }
                    break;

                case HeroSkillKind.BreakerCadenza:
                    _sureCritTimer = 4f;
                    // 先伤敌再清弹：有些敌人阵亡时会炸出一圈子弹，要一起震碎
                    pm?.DamageEnemiesInRadius(pos, 5f, 45f * power, PayloadEffect.WallSlam);
                    pm?.ClearEnemyProjectilesInRadius(pos, 5f);
                    vfx?.SpawnShockwave(pos, 0.4f, 3.4f, Color.white, 0.24f, 0.10f);
                    break;

                case HeroSkillKind.FrostSanctum:
                    pm?.ClearEnemyProjectilesInRadius(pos, 3.4f);
                    pm?.SpawnHazardZone(pos, 3.4f, 6f, 5f * power, PayloadEffect.FrostChill, new Color(0.45f, 0.85f, 1f), true);
                    _player.HealHalfHearts(1);
                    break;

                case HeroSkillKind.PolarityFlip:
                    pm?.ConvertEnemyProjectilesInRadius(pos, 6.5f, 16f * power);
                    for (int i = EnemyController.ActiveEnemies.Count - 1; i >= 0; i--)
                    {
                        EnemyController e = EnemyController.ActiveEnemies[i];
                        if (e != null && !e.IsDead && Vector2.Distance(e.transform.position, pos) <= 6.5f) e.ApplyStun(1.2f);
                    }
                    if (_player.ArmorPlates < 6) _player.AddArmor(1);
                    break;
            }

            vfx?.SpawnShockwave(pos, 0.3f, 5f, Kit.Theme, 0.42f, 0.2f);
            vfx?.SpawnFloatingText(pos + Vector3.up * 0.7f, Kit.SkillName, Color.Lerp(Kit.Theme, Color.white, 0.45f), 1.35f, 1.1f);
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.95f, 0.9f);
            CameraRig2D.Instance?.AddShake(0.2f);
            AtmosphereController.Flash(pos, Kit.Theme, 7f, 2.2f, 0.45f);
            return true;
        }
    }
}
