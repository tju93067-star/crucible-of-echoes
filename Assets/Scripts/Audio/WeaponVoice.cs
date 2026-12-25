using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>每把枪自己的开火声。64 把名器逐把写配方；其余由器系的嗓子、弹道的身形、词缀的尾音拼成。</summary>
    public class WeaponVoice
    {
        public AudioClip Shot, Finale;
        public float Volume = 0.5f;
        public int[] Tune;          // 连续开火时依次唱的音高（半音）
        private int _note;

        public float NextPitch()
        {
            float p = Random.Range(0.975f, 1.03f);
            if (Tune != null) p = Mathf.Pow(2f, Tune[_note++ % Tune.Length] / 12f) * Random.Range(0.996f, 1.004f);
            return p;
        }

        private static readonly Dictionary<int, WeaponVoice> Cache = new Dictionary<int, WeaponVoice>();
        private static readonly int[] Rise = { 0, 2, 4, 7, 9, 12, 9, 7 }, Weave = { 0, 7, 4, 9, 2, 7, 12, 4 }, Star = { 0, 5, 7, 12, 10, 7, 5, 3 }, Dirge = { 0, -2, -5, -3, 0, 3, 2, -2 }, Box = { 0, 4, 7, 11, 12, 11, 7, 4 };

        public static WeaponVoice For(WeaponDefinition d)
        {
            if (Cache.TryGetValue(d.Id, out WeaponVoice v) && v.Shot != null) return v;
            v = new WeaponVoice();
            string end = null;
            string body = Named(d.Id, ref v.Tune, ref end) ?? Forged(d, ref v.Tune, ref end);
            // 连射越快单发越轻，重炮更响
            float loud = Mathf.Clamp(0.150f + d.BaseDamage * d.ProjectilesPerShot / 700f - Mathf.Max(0f, d.FireRate - 5f) * 0.006f, 0.095f, 0.235f);
            v.Shot = SoundLab.Clip("wpn_" + d.Id, body, d.Id * 31 + 7, loud);
            if (end != null) v.Finale = SoundLab.Clip("wpn_end_" + d.Id, end, d.Id * 31 + 11, Mathf.Min(0.26f, loud * 1.5f));
            v.Volume = Mathf.Lerp(0.62f, 0.42f, Mathf.InverseLerp(3f, 12f, d.FireRate));
            return Cache[d.Id] = v;
        }

        private static string Named(int id, ref int[] tune, ref string end)
        {
            switch (id)
            {
                case 1: return "click 3100 0 .02 .5; thump 210 62 .13 .9; blast 3600 500 .15 .8; crackle 1800 4200 .14 .18 70 @.03; room .12";
                case 2: tune = Weave; return "air 900 2600 .10 .35; pluck 587 0 .28 .7 .6; tine 1175 0 .30 .4 @.02; room .20";
                case 3: tune = Rise; return "flute 587 0 .17 .9; click 2200 0 .012 .2; thump 180 90 .05 .3; room .22";
                case 4: return "air 700 2400 .12 .8 .4; wood 420 0 .05 .5; chirp 520 240 .07 .35 @.02; room .10";
                case 5: return "chirp 620 1750 .055 .8; chirp 900 2300 .04 .45 @.045; bell 2093 0 .20 .22 @.01; hiss 5000 0 .05 .2; room .18";
                case 6: return "hiss 3200 0 .05 .5; metal 540 0 .07 .55; thump 260 80 .06 .7; zap 1500 420 .10 .4 2.4 @.012; room .10";
                case 7: return "air 1500 700 .09 .8 .6; chirp 320 620 .05 .5; squelch 700 1100 .08 .3 34 @.02; room .10";
                case 8: return "wood 330 0 .04 .5; gear 2600 1500 .07 .4 85; blast 4200 900 .11 .7; crackle 2400 5200 .12 .28 140 @.02; room .08";
                case 9: return "gear 2900 0 .20 .35 11; thump 150 34 .55 1; chirp 420 70 .45 .55; choir 98 55 .50 .45; bell 523 0 .5 .22 @.03; room .30";
                case 10: tune = new[] { 0, 3, 7, 10, 7, 3 }; end = "pluck 147 0 .9 .8 .8; pluck 220 0 .9 .7 .8 @.012; pluck 294 0 .9 .7 .85 @.024; pluck 440 0 .8 .6 .9 @.036; crackle 3000 7000 .35 .3 150; bell 1175 0 .7 .4; thump 130 48 .3 .7; room .34"; return "pluck 440 0 .26 .9 .9; click 4200 0 .01 .35; bell 2349 0 .16 .2; room .16";
                case 11: return "hiss 2600 1400 .13 .6; crackle 1500 3800 .16 .4 170; thump 170 75 .08 .6; chirp 260 520 .07 .35 @.03; room .08";
                case 12: tune = new[] { 0, -2, 2, -4 }; return "caw 430 330 .19 .9; paper 1700 1100 .14 .6; air 800 1900 .10 .3; room .16";
                case 13: return "blast 1900 1100 .10 .9; hiss 3400 2200 .09 .4; thump 120 70 .06 .4; crackle 1300 3000 .08 .25 160; room .04";
                case 14: tune = Box; return "tine 1047 0 .45 .8; tine 1568 0 .40 .4 @.05; gear 3600 0 .07 .16 60; room .28";
                case 15: return "zap 3400 180 .34 .8 5; thump 160 38 .28 1; metal 320 0 .22 .3 1600; hum 110 70 .36 .4; crackle 2600 6000 .32 .3 190 @.05; room .24";
                case 16: return "thump 190 52 .22 1; squelch 420 900 .20 .55 19; chirp 180 420 .10 .5 @.03; paper 900 500 .22 .3 @.06; room .16";
                case 17: return "hiss 4200 2600 .13 .8; air 2600 3600 .11 .4; bell 3136 0 .08 .10; room .05";
                case 18: tune = new[] { 0, 0, -1, 0, 1, 0 }; return "click 2700 0 .015 .6; gear 3300 0 .09 .4 28 @.02; thump 230 70 .10 .8; tine 880 440 .25 .4; chirp 300 1300 .15 .3 @.05; room .22; echo .085 .42";
                case 19: return "metal 780 0 .16 .7 3100; flutter 2100 2900 .22 .55 46; thump 170 70 .07 .6; crackle 2800 5600 .14 .22 130; room .10";
                case 20: return "air 420 2300 .22 1 .5; paper 1500 700 .18 .4; thump 140 55 .16 .8; wood 260 0 .07 .4; chirp 380 150 .12 .35 @.05; room .16";
                case 21: return "flutter 1300 2100 .20 .8 19; crackle 1900 4600 .15 .36 150; chirp 300 640 .06 .4; room .08";
                case 22: tune = Dirge; return "flute 440 415 .24 .7; choir 220 207 .26 .55; air 1200 800 .16 .25; room .34";
                case 23: return "zap 1900 700 .15 .8 4.4; hum 120 100 .14 .5; crackle 2600 6500 .13 .4 260; room .10";
                case 24: return "air 1900 5200 .07 .6 1; click 3600 0 .02 .7 @.055; squelch 520 980 .10 .4 30; pluck 196 0 .14 .4 .3; room .10";
                case 25: tune = new[] { 0, 2, 5, 7, 9 }; return "bell 1568 0 .22 .5; bell 2093 0 .20 .4 @.018; bell 2637 0 .18 .32 @.036; crackle 3600 7600 .12 .35 170; thump 240 110 .05 .4; room .24";
                case 26: return "brass 523 587 .16 .5; brass 784 880 .15 .35; hiss 3000 1800 .22 .6 @.02; thump 180 70 .09 .7; room .16";
                case 27: return "thump 240 68 .14 1; chirp 420 980 .035 .8 @.05; chirp 520 1150 .03 .6 @.095; chirp 380 900 .03 .5 @.13; crackle 1500 3400 .12 .25 110; room .10";
                case 28: tune = Star; return "tine 1319 0 .30 .5; zap 2400 1500 .13 .3 1.2; chirp 2600 1300 .14 .35; room .24";
                case 29: return "thump 120 36 .32 1; blast 900 200 .24 .9; wood 170 0 .11 .7; crackle 700 1700 .22 .4 80 @.04; room .24";
                case 30: tune = new[] { 0, 4, 7, 4, 9, 7 }; return "bell 2637 0 .13 .5; bell 3520 0 .10 .3 @.02; chirp 900 1500 .04 .3; thump 210 120 .04 .35; room .12";
                case 31: tune = new[] { 0, 0, -5, 0 }; return "bell 131 0 .95 1; bell 196 0 .8 .45; thump 110 58 .25 .8; air 300 160 .40 .3; room .40";
                case 32: return "chirp 260 130 .09 .7; squelch 360 220 .17 .7 15; thump 150 60 .09 .6; room .10";
                case 33: return "hum 190 420 .20 .5; flutter 2600 3600 .20 .5 60; metal 980 0 .10 .35 4200; zap 900 1800 .08 .3; room .12";
                case 34: return "thump 150 34 .32 1; blast 2600 240 .32 1; click 1700 0 .03 .5; crackle 1100 2800 .28 .3 90 @.06; room .22";
                case 35: tune = new[] { 0, 4, 7 }; return "air 3000 5400 .07 .55 1; air 3300 5800 .06 .45 1 @.03; air 3600 6200 .06 .4 1 @.06; bell 2794 0 .12 .28; room .12";
                case 36: return "thump 190 48 .18 1; blast 3200 420 .18 .9; click 2300 0 .02 .5; thump 180 50 .15 .6 @.028; room .14; echo .135 .55";
                case 37: return "paper 2600 1700 .10 .8; air 1500 3300 .08 .5; wood 700 0 .035 .45; crackle 2000 4600 .10 .3 160 @.03; room .08";
                case 38: tune = new[] { 0, 7, 5, 12 }; return "pluck 294 0 .20 .9 .4; air 1400 3400 .12 .45; tine 1760 0 .26 .3 @.03; tine 2349 0 .22 .2 @.055; room .22";
                case 39: return "squelch 600 1300 .12 .6 42; zap 1100 300 .15 .5 2.6; chirp 240 520 .06 .4; room .12";
                case 40: return "air 1700 3000 .08 .5 1; wood 520 0 .04 .5; crackle 3200 6800 .09 .45 230; chirp 700 1100 .05 .3; bell 2349 0 .10 .15; room .08";
                case 41: return "click 2500 0 .014 .6; gear 3000 0 .05 .35 90; thump 230 92 .055 .9; blast 3300 900 .06 .6; room .06";
                case 42: tune = new[] { 0, 0, 2, 0, 5, 0, 2, 7 }; return "chirp 3100 1750 .075 .6; tine 1760 0 .10 .3; zap 2600 1900 .06 .16 .8; room .10";
                case 43: tune = new[] { 0, -4, -7, -2 }; return "organ 147 0 .55 .7; organ 220 0 .52 .5; organ 294 0 .50 .45; organ 349 0 .48 .4; thump 120 44 .24 .8; air 500 900 .18 .3; room .42";
                case 44: tune = new[] { 0, 5, 3, 7 }; return "chirp 320 900 .08 .6; squelch 700 1700 .13 .45 24; pluck 392 0 .26 .45 .35; air 900 1800 .10 .3; room .24";
                case 45: return "choir 110 52 .60 .5; bell 1047 0 .8 .5; bell 1480 0 .7 .3; crackle 3000 7500 .45 .4 120; thump 120 30 .45 .9; air 3600 900 .40 .3; room .40";
                case 46: return "thump 170 40 .24 1; metal 260 0 .30 .6 1300; blast 2400 400 .18 .6; crackle 2600 6200 .24 .42 240 @.02; zap 1400 260 .20 .5 4; room .22";
                case 47: tune = new[] { 0, 1, -1, 2, -2 }; return "buzz 212 260 .17 .9; buzz 287 240 .14 .5 @.03; squelch 500 800 .08 .3; chirp 240 380 .05 .4; room .08";
                case 48: tune = new[] { 0, 4, 7, 9 }; return "bell 880 0 .32 .5; metal 1200 0 .10 .25 4200; crackle 1700 3900 .18 .35 170; flutter 1400 2200 .18 .4 14; room .14";
                case 49: return "wood 210 0 .06 .7; metal 420 0 .07 .4; gear 2400 0 .13 .3 34 @.03; hiss 2600 0 .14 .35 @.05; thump 140 62 .09 .6; room .10";
                case 50: tune = new[] { 0, 5, 9 }; return "tine 1175 0 .30 .5; tine 1480 0 .28 .4 @.008; tine 1760 0 .26 .35 @.016; air 2200 4200 .09 .35; room .24";
                case 51: tune = new[] { 0, 0, 0, 0 }; end = "wood 1320 0 .07 .8; thump 190 44 .26 1; blast 3000 500 .20 .8; bell 1047 0 .45 .4; room .22"; return "wood 990 0 .05 .8; click 2800 0 .012 .4; thump 220 95 .06 .6; room .10";
                case 52: return "air 380 3600 .17 1 .8; paper 2200 900 .13 .35; thump 130 40 .24 .8 @.05; choir 130 98 .32 .4 @.05; wood 300 0 .08 .4 @.05; room .24";
                case 53: return "click 3400 0 .012 .5; crackle 3400 7200 .05 .5 300; thump 250 120 .045 .7; bell 3136 0 .05 .14; room .05";
                case 54: return "hum 165 330 .24 .6; zap 700 1500 .16 .4 1.8; metal 660 0 .12 .3 2600; room .16";
                case 55: return "thump 150 48 .20 .9; squelch 300 720 .26 .9 13; chirp 220 110 .12 .5 @.04; crackle 500 1300 .20 .3 60 @.08; room .12";
                case 56: tune = new[] { 0, 3, 5, 7, 3 }; return "chirp 520 1400 .045 .7; chirp 760 1900 .035 .4 @.03; hiss 5600 0 .09 .5; crackle 4200 8000 .08 .2 280; room .10";
                case 57: return "thump 110 30 .42 1; metal 210 0 .55 .8 900; bell 311 0 .60 .4; blast 1800 200 .28 .9; crackle 1200 3000 .30 .25 80 @.06; room .28";
                case 58: tune = Star; return "tine 1568 784 .42 .45; chirp 2100 330 .40 .45; air 4200 700 .42 .4; thump 130 50 .16 .6; room .32";
                case 59: return "metal 1900 0 .16 .6 6200; metal 2300 0 .12 .4 7200 @.045; thump 200 120 .09 .7; flutter 1700 2500 .15 .3 26; room .12";
                case 60: return "gear 1900 1200 .10 .6 110; thump 180 55 .14 .9; blast 2600 500 .13 .7; metal 480 0 .07 .4; paper 1500 900 .12 .25; room .10";
                case 61: return "flutter 2700 3900 .22 .6 40; bell 1760 0 .20 .35; crackle 3400 7000 .13 .3 140; metal 900 0 .08 .2 3600; room .16";
                case 62: tune = new[] { 0, 7, 12, 5, 9 }; return "bell 1319 0 .14 .5; chirp 700 1700 .06 .5; zap 1500 900 .10 .35 2; click 2400 0 .012 .4; room .14";
                case 63: return "squelch 420 680 .18 .6 20; paper 800 1300 .20 .5; wood 240 0 .06 .5; pluck 147 0 .20 .35 .2; room .12";
                case 64: tune = new[] { 0, 2, 4 }; end = "blast 2800 500 .30 .9; crackle 1500 4600 .34 .5 240; thump 160 40 .28 1; bell 1175 0 .40 .4; brass 392 440 .18 .3; room .18"; return "wood 620 0 .05 .7; air 1500 2700 .07 .4; crackle 1800 4200 .09 .32 190; thump 200 90 .05 .5; room .08";
            }
            return null;
        }

        private static string F(float v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

        private static string Forged(WeaponDefinition d, ref int[] tune, ref string end)
        {
            int f = (int)d.Family, p = (int)d.Pattern, y = (int)d.Payload, k = (d.Id - 65) % 32;
            float[] steps = { 1f, 1.122f, 1.26f, 1.335f, 1.498f, 1.682f, 1.888f, 0.891f };
            float u = steps[k % 8] * (k >= 16 ? 0.84f : 1f);                       // 前缀定音高，同弹道的第二把低一截
            float s = p == 1 || p == 2 ? 0.5f : (p == 10 || p == 11 ? 1.6f : 1f);   // 身形定长短
            int q = k + (k >= 16 ? 1 : 0);                                         // 第二把换一副嗓子
            string kin;
            switch (f)
            {
                case 0: kin = q % 2 == 0 ? $"click {F(2400 * u)} 0 .016 .5; blast {F(3000 * u)} 500 {F(.13f * s)} .8" : $"metal {F(420 * u)} 0 {F(.10f * s)} .5; hiss {F(2600 * u)} 1800 {F(.11f * s)} .5"; break;
                case 1: tune = q % 2 == 0 ? Weave : Star; kin = $"tine {F(988 * u)} 0 {F(.30f * s)} .6; " + (q % 3 == 0 ? $"air 1800 3600 {F(.08f * s)} .3" : $"tine {F(1482 * u)} 0 {F(.24f * s)} .3 @.02"); break;
                case 2: tune = q % 3 == 0 ? Rise : (q % 3 == 1 ? Box : Dirge); kin = (q % 4) switch { 0 => $"pluck {F(330 * u)} 0 {F(.34f * s)} .9 .7", 1 => $"flute {F(494 * u)} 0 {F(.18f * s)} .7", 2 => $"organ {F(247 * u)} 0 {F(.24f * s)} .7; organ {F(370 * u)} 0 {F(.22f * s)} .4", _ => $"bell {F(523 * u)} 0 {F(.36f * s)} .7" }; break;
                case 3: kin = q % 2 == 0 ? $"air {F(600 * u)} {F(2300 * u)} {F(.13f * s)} .8 .4; wood {F(360 * u)} 0 .05 .5" : $"paper {F(1800 * u)} 1100 {F(.13f * s)} .8; wood {F(520 * u)} 0 .045 .6"; break;
                case 4: tune = new[] { 0, 2, 7, 5 }; kin = $"bell {F(1568 * u)} 0 {F(.17f * s)} .45; " + (q % 2 == 0 ? $"crackle 3200 7200 {F(.10f * s)} .4 200" : $"hiss {F(4200 * u)} 2800 {F(.10f * s)} .5"); break;
                case 5: kin = q % 2 == 0 ? $"zap {F(1700 * u)} {F(480 * u)} {F(.14f * s)} .7 3" : $"hum {F(150 * u)} {F(260 * u)} {F(.15f * s)} .6; zap {F(1100 * u)} {F(700 * u)} {F(.09f * s)} .4 2"; break;
                case 6: kin = q % 2 == 0 ? $"squelch {F(480 * u)} {F(900 * u)} {F(.14f * s)} .8 {18 + q}; chirp {F(230 * u)} {F(480 * u)} .06 .4" : $"chirp {F(300 * u)} {F(150 * u)} {F(.08f * s)} .6; paper 900 1500 {F(.12f * s)} .4"; break;
                default: kin = (q % 3) switch { 0 => $"crackle 1600 4200 {F(.15f * s)} .5 190; wood {F(480 * u)} 0 .045 .5", 1 => $"chirp {F(380 * u)} {F(940 * u)} .05 .7; hiss 3000 0 {F(.10f * s)} .35", _ => $"metal {F(860 * u)} 0 {F(.12f * s)} .4 3400; crackle 1900 4400 {F(.10f * s)} .3 150" }; break;
            }
            string frame = p switch
            {
                0 => "thump 200 58 .13 .9; click 2600 0 .014 .3", 1 => "thump 235 100 .05 .7", 2 => "thump 255 120 .04 .7; click 3000 0 .01 .3", 3 => "thump 185 52 .15 .9; blast 3000 600 .13 .6",
                4 => "thump 210 80 .08 .6; thump 240 90 .07 .5 @.045", 5 => "flutter 900 1900 .18 .4 15; thump 190 90 .07 .5", 6 => $"flutter 1500 2400 .20 .6 {18 + k % 7 * 3}", 7 => "flutter 1200 2600 .24 .4 12; chirp 400 900 .10 .3",
                8 => $"bell {F(1175 * u)} 0 .12 .3; chirp 640 1300 .05 .4; thump 220 100 .05 .5", 9 => "crackle 2600 6200 .12 .4 260; thump 200 90 .05 .4", 10 => "thump 140 34 .42 1; chirp 460 70 .40 .5; choir 104 58 .40 .3", 11 => "thump 185 50 .20 1; air 300 600 .14 .4",
                12 => $"chirp {F(2700 * u)} {F(620 * u)} .17 .5; zap 2200 900 .12 .2 1.4", 13 => "chirp 520 820 .04 .4; chirp 600 940 .04 .35 @.04; chirp 680 1080 .04 .3 @.08; paper 1600 2200 .10 .3", 14 => "wood 200 0 .06 .6; chirp 880 0 .035 .3 @.09; thump 140 70 .08 .5", _ => "wood 880 0 .045 .5; thump 210 90 .07 .6"
            };
            string charm = y switch
            {
                1 => "crackle 1400 3600 .14 .28 120 @.03", 2 => "bell 2637 0 .12 .18 @.015", 3 => "zap 2200 900 .08 .25 3 @.02", 4 => "chirp 420 190 .08 .3 @.03", 5 => "squelch 700 1200 .09 .3 30 @.03", 6 => "echo .10 .40",
                7 => "metal 620 0 .10 .3 2600", 8 => "air 2400 700 .10 .3 @.03", 9 => "chirp 340 90 .18 .35 @.02", 10 => "gear 3200 0 .12 .25 26 @.03", 11 => "thump 130 40 .18 .7; wood 190 0 .06 .3", 12 => "tine 2349 0 .16 .25 @.03", 13 => "chirp 700 1300 .03 .3 @.05; chirp 820 1500 .03 .25 @.085",
                14 => "choir 175 147 .22 .35 @.02", 15 => "bell 3136 0 .14 .22 @.03", _ => ""
            };
            if (p == 15) end = $"{kin}; thump 170 42 .26 1; blast 2600 400 .20 .7; bell {F(784 * u)} 0 .42 .4; {charm}; room .22";
            return $"{kin}; {frame}; {charm}; room {F(0.08f + 0.02f * (k % 6) + (f == 1 || f == 2 ? 0.08f : 0f))}";
        }
    }
}
