using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>主角在地牢里开口说话：进层、受伤、遇到精英和首领、完美装填。有冷却，不会话痨。</summary>
    public class HeroVoice : MonoBehaviour
    {
        public enum Cue { Enter, Hurt, Elite, Boss, Perfect }

        private static HeroVoice _instance;
        private SpeechBubble _bubble;
        private float _nextAt;
        private string _last;

        private void Awake()
        {
            _instance = this;
            _bubble = SpeechBubble.Create(transform, 0.95f, SortingOrders.Projectile - 5); // 压在子弹下面，说话不挡弹幕
        }

        private void Update()
        {
            ActorRig rig = PlayerController.Instance != null ? PlayerController.Instance.Rig : null;
            if (rig != null) rig.Talking = _bubble.Typing || BossIntro.HeroTalking;
        }

        public static void Cry(Cue cue)
        {
            if (_instance == null || PlayerController.Instance == null) return;
            CharacterStory s = CharacterStories.Find($"hero_{PlayerController.Instance.ClassDef.Id}");
            if (s == null) return;
            bool big = cue == Cue.Boss || cue == Cue.Enter;
            if (!big && (Time.time < _instance._nextAt || Random.value > (cue == Cue.Elite ? 0.9f : 0.4f))) return;
            string[] pool = cue switch { Cue.Enter => s.OnEnter, Cue.Hurt => s.OnHurt, Cue.Elite => s.OnElite, Cue.Boss => s.OnBoss, _ => s.OnPerfect };
            if (pool == null || pool.Length == 0) return;
            string line = pool[Random.Range(0, pool.Length)];
            if (line == _instance._last && pool.Length > 1) line = pool[(System.Array.IndexOf(pool, line) + 1) % pool.Length];
            _instance._last = line;
            _instance._nextAt = Time.time + 11f;
            _instance._bubble.Say(line, 1.1f);
        }
    }
}
