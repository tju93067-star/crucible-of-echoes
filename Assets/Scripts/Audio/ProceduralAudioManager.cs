using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 程序化 2D 音效合成器。配乐由 MusicDirector 播放 Resources/Music 下的原创曲目。
    /// 使整个项目无需数GB的WAV音频即可拥有清脆扎实的射击、受击、开箱、共鸣、Boss战音效。
    /// </summary>
    public class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }

        private AudioSource _sfxSource;
        private readonly AudioSource[] _voices = new AudioSource[14];
        private int _voice;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        public float SfxVolume = 0.65f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            SynthesizeAllClips();
        }

        private void SynthesizeAllClips()
        {
            int seed = 100;
            void Make(string key, float loud, string recipe) => _clips[key] = SoundLab.Clip(key, recipe, seed++, loud);
            // 战斗反馈
            Make("hit_enemy", 0.15f, "thump 210 90 .07 .8; blast 2600 800 .06 .8; wood 340 0 .045 .55; room .06");
            Make("crit_hit", 0.19f, "thump 190 60 .11 .9; metal 900 0 .10 .3 3600; tine 1760 0 .16 .4; blast 3600 900 .06 .5; room .12");
            Make("enemy_die", 0.18f, "thump 170 48 .18 .9; blast 1900 300 .20 .7; crackle 900 2600 .20 .35 90; chirp 420 140 .14 .3; room .14");
            Make("player_hurt", 0.21f, "thump 150 46 .22 1; blast 1300 260 .16 .7; brass 220 165 .18 .25; room .12");
            Make("dash_phase", 0.14f, "air 500 2600 .17 .9 .4; paper 1400 2200 .13 .3; chirp 260 520 .09 .2; room .10");
            Make("echo_pulse", 0.17f, "chirp 330 990 .30 .5; tine 880 0 .45 .4; choir 220 330 .34 .4; air 700 2400 .28 .3; room .34");
            Make("reload_ok", 0.14f, "click 2300 0 .02 .7; metal 700 0 .05 .3 2600; click 3000 0 .02 .7 @.07; tine 1175 0 .16 .35 @.07; room .10");
            Make("chest_open", 0.16f, "wood 230 0 .07 .6; tine 587 0 .5 .5 @.06; tine 740 0 .5 .45 @.14; tine 880 0 .5 .45 @.22; tine 1175 0 .7 .5 @.30; bell 2349 0 .5 .15 @.32; room .30");
            Make("pickup", 0.12f, "tine 880 0 .16 .5; tine 1319 0 .24 .5 @.055; room .18");
            Make("coin", 0.10f, "bell 2093 0 .12 .5; bell 2794 0 .18 .5 @.04; room .12");
            Make("deny", 0.13f, "wood 220 0 .07 .8; wood 175 0 .09 .8 @.095; room .08");
            Make("boss_roar", 0.24f, "caw 92 58 .85 1 .55; caw 138 84 .80 .5 .8; thump 90 34 .60 .8; blast 700 180 .70 .5; room .42");
            Make("explosion", 0.24f, "thump 130 32 .42 1; blast 2400 160 .42 1; crackle 700 2200 .36 .35 80 @.05; room .26");
            // 楼层机关
            Make("mob_fall", 0.16f, "chirp 820 130 .46 .7; air 2600 500 .5 .4; thump 90 38 .20 .5 @.46; room .34");
            Make("hero_fall", 0.20f, "chirp 560 90 .52 .8; air 2200 380 .55 .6; thump 80 34 .24 .7 @.5; room .36");
            Make("rule_steam", 0.13f, "hiss 1500 4200 .55 .9; blast 1800 500 .16 .5; metal 520 0 .10 .25 2400; room .10");
            Make("rule_toll", 0.24f, "bell 131 0 2.2 .9; bell 262 0 1.7 .45; bell 392 0 1.2 .25; thump 96 48 .20 .7; room .40");
            Make("rule_stele", 0.20f, "thump 150 44 .26 .8; choir 294 440 .42 .5; bell 880 0 .60 .3; room .30");
            Make("rule_pod", 0.17f, "squelch 380 900 .16 .9 24; blast 1500 400 .16 .6; chirp 260 620 .09 .4; room .12");
            Make("rule_rift", 0.15f, "chirp 300 1300 .22 .5; air 700 3200 .24 .5; tine 1319 0 .34 .3 @.10; room .28");
            // 命中：每种材质一声，很轻，叠在打击声上
            Make("hit_ember", 0.11f, "crackle 1500 3800 .11 .6 200; blast 2200 700 .06 .5; room .05");
            Make("hit_frost", 0.10f, "bell 2637 0 .13 .5; crackle 3600 7600 .10 .6 260; room .14");
            Make("hit_volt", 0.10f, "zap 1700 500 .09 .7 3.6; crackle 3000 6600 .08 .4 260; room .06");
            Make("hit_ink", 0.11f, "chirp 460 170 .08 .7; squelch 700 400 .09 .5 30; room .06");
            Make("hit_spore", 0.11f, "squelch 420 900 .12 .8 24; chirp 240 460 .05 .5; room .06");
            Make("hit_star", 0.10f, "tine 1976 0 .18 .5; tine 2637 0 .16 .35 @.02; room .22");
            Make("hit_sound", 0.11f, "bell 784 0 .26 .6; thump 200 110 .05 .4; room .22");
            Make("hit_stone", 0.15f, "thump 140 48 .15 .9; wood 190 0 .06 .5; crackle 600 1700 .16 .5 90; room .12");
            Make("hit_splash", 0.10f, "chirp 520 1500 .05 .6; squelch 900 1900 .10 .5 28; chirp 700 1800 .04 .4 @.04; room .12");
            Make("hit_crumb", 0.10f, "wood 600 0 .03 .5; crackle 2400 5200 .09 .6 220; room .05");
            Make("hit_gold", 0.10f, "bell 2349 0 .16 .5; bell 3136 0 .14 .4 @.025; room .12");
            Make("hit_ghost", 0.10f, "choir 262 196 .20 .8; air 1200 500 .14 .3; room .26");
            Make("hit_leaf", 0.10f, "paper 1900 1100 .10 .8; air 2600 1400 .06 .4; room .05");
            Make("hit_saw", 0.10f, "metal 1100 0 .09 .7 3800; crackle 3000 6200 .07 .4 240; room .06");
            Make("hit_void", 0.14f, "chirp 340 60 .28 .7; thump 120 36 .24 .8; choir 98 62 .26 .4; room .24");
            Make("hit_steam", 0.09f, "hiss 3200 2000 .10 .8; room .05");
        }

        private readonly AudioSource[] _guns = new AudioSource[10];
        private int _gun;
        private float _lastHit;
        private string _lastHitKey;

        /// <summary>这把枪自己的声音。每发用单独的声道，音高互不影响，长音也不会被下一发切断。</summary>
        public void PlayWeaponShot(WeaponDefinition def, bool finale = false)
        {
            WeaponVoice v = WeaponVoice.For(def);
            AudioSource src = _guns[_gun];
            if (src == null)
            {
                src = _guns[_gun] = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            _gun = (_gun + 1) % _guns.Length;
            src.Stop();
            src.clip = finale && v.Finale != null ? v.Finale : v.Shot;
            src.pitch = finale ? 1f : v.NextPitch();
            src.panStereo = Random.Range(-0.06f, 0.06f);
            src.volume = Mathf.Clamp01(SfxVolume * GameSettings.SfxGain * v.Volume * (finale ? 1.25f : 1f));
            src.Play();
        }

        /// <summary>提前合成好，第一枪不会卡一下。</summary>
        public static void Warm(WeaponDefinition def) { if (def != null) WeaponVoice.For(def); }

        /// <summary>命中材质声，同一种声音至少隔 45 毫秒。</summary>
        public void PlayImpact(string kind, float volume)
        {
            if (kind == null || (Time.unscaledTime - _lastHit < 0.045f && _lastHitKey == kind) || Time.unscaledTime - _lastHit < 0.018f) return;
            _lastHit = Time.unscaledTime;
            _lastHitKey = kind;
            PlaySfx("hit_" + kind, volume, Random.Range(0.92f, 1.1f));
        }

        public void PlaySfx(string key, float volumeMult = 0.8f, float pitch = 1f)
        {
            if (_sfxSource == null || !_clips.TryGetValue(key, out AudioClip clip)) return;
            // PlayOneShot 会让正在响的声音一起变调，所以轮流用几条声道
            AudioSource src = _voices[_voice];
            if (src == null)
            {
                src = _voices[_voice] = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            _voice = (_voice + 1) % _voices.Length;
            src.Stop();
            src.clip = clip;
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(SfxVolume * GameSettings.SfxGain * volumeMult);
            src.Play();
        }
    }
}
