using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 配乐调度：按楼层选曲并交叉淡化，首领房各有专属曲目。地牢曲目由「平静层」和「战斗层」两条等长音轨组成，
    /// 同时起播、始终对齐，有敌人时只把战斗层推上来，所以进出战斗不会断拍。
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        private class Deck
        {
            public string Theme;
            public AudioSource Base;
            public AudioSource Fight;
            public float Level;
            public float FightLevel;
        }

        public float Volume = 0.55f;
        public string CurrentTheme => _current?.Theme;
        public float FightLevel => _current?.FightLevel ?? 0f;

        /// <summary>与 ChamberId 顺序一致。每层有 _calm、_fight、_boss 三条曲目。</summary>
        private static readonly string[] FloorThemes = { "ash", "slag", "ink", "abbey", "belfry", "rats", "frost", "mag", "void", "core" };

        private static readonly string[] LastThemes = { "chief_boss", "core_boss", "heart_boss" };

        private readonly List<Deck> _decks = new List<Deck>();
        private Deck _current;
        private float _calmHold;

        /// <summary>敌人清空后战斗层再保持片刻，避免一波与下一波之间忽强忽弱。</summary>
        private const float CalmDelay = 2.5f;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        private void Awake()
        {
            // 开场一次载入，避免换曲时卡顿
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Music")) _clips[clip.name] = clip;
        }

        private void Update()
        {
            string wanted = PickTheme();
            if (_current == null || _current.Theme != wanted) SwitchTo(wanted);

            float dt = Time.unscaledDeltaTime;
            bool fighting = EnemyController.ActiveEnemies.Count > 0;
            _calmHold = fighting ? CalmDelay : _calmHold - dt;

            GameHUD hud = GameHUD.Instance;
            bool talking = hud != null && (hud.IsDialogueOpen || hud.ShowCodexOverlay);
            float master = Volume * GameSettings.MusicGain * (talking && !TitleScreen.IsOpen ? 0.6f : 1f);

            for (int i = _decks.Count - 1; i >= 0; i--)
            {
                Deck d = _decks[i];
                bool active = d == _current;
                d.Level = Mathf.MoveTowards(d.Level, active ? 1f : 0f, dt / (_current.Theme.EndsWith("_boss") ? 0.5f : 1.4f));
                d.FightLevel = Mathf.MoveTowards(d.FightLevel, active && _calmHold > 0f ? 1f : 0f, dt / (_calmHold > 0f ? 0.8f : 2.5f));
                d.Base.volume = Mathf.MoveTowards(d.Base.volume, d.Level * master, dt * 2.5f);
                if (d.Fight != null) d.Fight.volume = Mathf.MoveTowards(d.Fight.volume, d.Level * d.FightLevel * master, dt * 2.5f);

                if (active || d.Level > 0f || d.Base.volume > 0.001f) continue;
                Destroy(d.Base);
                if (d.Fight != null) Destroy(d.Fight);
                _decks.RemoveAt(i);
            }
        }

        private static string PickTheme()
        {
            GameManager gm = GameManager.Instance;
            if (TitleScreen.IsOpen) return "title";
            if (Ending.IsOpen || Ending.Pending) return Ending.Picked == Ending.Way.Fire ? "hub" : "title";
            if (gm == null || !gm.IsInRun) return "hub";
            string floor = FloorThemes[Mathf.Clamp((int)gm.CurrentChamber, 0, FloorThemes.Length - 1)];
            if (LastBoss.Current != null) return LastThemes[LastBoss.Current.Stage]; // 最终首领三段各一首，同一个调，换段时接得上
            return BossController.ActiveBosses.Count > 0 ? floor + "_boss" : floor;
        }

        private void SwitchTo(string theme)
        {
            if (!_clips.TryGetValue(theme + "_calm", out AudioClip calm)) _clips.TryGetValue(theme, out calm);
            _clips.TryGetValue(theme + "_fight", out AudioClip fight);

            double start = AudioSettings.dspTime + 0.12;
            _current = new Deck { Theme = theme, Base = CreateSource(calm, start) };
            if (fight != null) _current.Fight = CreateSource(fight, start);
            _decks.Add(_current);
        }

        private AudioSource CreateSource(AudioClip clip, double startDsp)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = 0f;
            s.spatialBlend = 0f;
            s.priority = 0;
            s.PlayScheduled(startDsp);
            return s;
        }
    }
}
