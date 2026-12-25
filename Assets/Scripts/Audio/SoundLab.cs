using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 小型合成器。配方是一行文字：“音色 起始频率 结束频率 时长 音量 [参数] [@延迟]”，用分号隔开叠加，例如
    /// "click 2400 0 .01 .5; thump 190 55 .10 .9; room .12"。
    /// </summary>
    public static class SoundLab
    {
        public const int Rate = 44100;
        private const float Tau = Mathf.PI * 2f;

        private struct Layer { public string Kind; public float F0, F1, Dur, Gain, X, At; }

        /// <summary>状态变量滤波器，同时给出低通、带通、高通。</summary>
        private struct Svf
        {
            private float _ic1, _ic2;
            public float Low, Band, High;
            public void Run(float v, float cut, float q)
            {
                float g = Mathf.Tan(Mathf.PI * Mathf.Clamp(cut, 20f, 16000f) / Rate), k = 1f / Mathf.Max(0.3f, q), a1 = 1f / (1f + g * (g + k)), a2 = g * a1, a3 = g * a2;
                float v3 = v - _ic2, v1 = a1 * _ic1 + a2 * v3, v2 = _ic2 + a2 * _ic1 + a3 * v3;
                _ic1 = 2f * v1 - _ic1; _ic2 = 2f * v2 - _ic2;
                Low = v2; Band = v1 * k; High = v - k * v1 - v2;
            }
        }

        private static uint _seed;
        private static float Rnd() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed / 4294967295f; }
        private static float White() => Rnd() * 2f - 1f;

        public static AudioClip Clip(string name, string recipe, int seed, float loud)
        {
            float[] d = Render(recipe, seed, loud);
            AudioClip c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        public static float[] Render(string recipe, int seed, float loud)
        {
            _seed = (uint)(seed * 2654435761u) | 1u;
            float wet = 0.08f, echoT = 0f, echoG = 0f, end = 0.03f;
            var layers = new List<Layer>();
            foreach (string part in recipe.Split(';'))
            {
                string[] w = part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 0) continue;
                float N(int i) => i < w.Length && w[i][0] != '@' ? float.Parse(w[i], CultureInfo.InvariantCulture) : 0f;
                if (w[0] == "room") { wet = N(1); continue; }
                if (w[0] == "echo") { echoT = N(1); echoG = N(2); continue; }
                var l = new Layer { Kind = w[0], F0 = N(1), F1 = N(2), Dur = N(3), Gain = N(4), X = N(5) };
                string last = w[w.Length - 1];
                if (last[0] == '@') l.At = float.Parse(last.Substring(1), CultureInfo.InvariantCulture);
                if (l.F1 <= 0f) l.F1 = l.F0;
                layers.Add(l);
                end = Mathf.Max(end, l.At + l.Dur);
            }
            int n = (int)((end + 0.05f + wet * 0.9f + (echoT > 0f ? echoT * 3.2f : 0f)) * Rate);
            var buf = new float[n];
            foreach (Layer l in layers) Voice(l, buf);
            if (echoT > 0f) { int d = (int)(echoT * Rate); float lp = 0f; for (int i = d; i < n; i++) { lp += (buf[i - d] - lp) * 0.35f; buf[i] += lp * echoG; } }
            if (wet > 0f) Room(buf, wet);
            Finish(buf, loud);
            return buf;
        }

        // ------------------------------------------------------------------ 音色
        private static void Voice(Layer l, float[] o)
        {
            int s0 = (int)(l.At * Rate), n = Mathf.Min((int)(l.Dur * Rate), o.Length - s0);
            float ph = 0f, ph2 = 0f, f0 = l.F0, f1 = l.F1, dur = l.Dur, g = l.Gain;
            var a = new Svf(); var b = new Svf(); var c = new Svf();
            float Sweep(float t) => f0 * Mathf.Pow(f1 / Mathf.Max(1f, f0), t / dur);
            float Decay(float t) => Mathf.Exp(-t * 5.2f / dur) * Mathf.Min(1f, t * 900f) * Mathf.Clamp01((dur - t) * 200f);
            float Hump(float t) => Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / dur)), 0.8f) * (1f - 0.5f * t / dur);
            float Hold(float t) => Mathf.Min(1f, t * 90f) * Mathf.Clamp01((dur - t) / (dur * 0.6f));

            switch (l.Kind)
            {
                case "thump": // 鼓皮、炮膛：音高急速下坠
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, f = f1 + (f0 - f1) * Mathf.Exp(-t * 16f / dur); ph += f / Rate; o[s0 + i] += (float)Math.Tanh(Mathf.Sin(ph * Tau) * 1.7f) * Decay(t) * g; }
                    break;
                case "blast": // 火药、气浪：低通噪声
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; a.Run(White(), Sweep(t), 0.8f); o[s0 + i] += a.Low * 1.5f * Decay(t) * g; }
                    break;
                case "air": // 挥动、笔锋、飞镖
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; a.Run(White(), Sweep(t), 1.2f + l.X); o[s0 + i] += a.Band * 2f * Hump(t) * g; }
                    break;
                case "flutter": // 旋转物：风声一明一暗
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; a.Run(White(), Sweep(t), 1.6f); o[s0 + i] += a.Band * 2.2f * Hump(t) * (0.5f + 0.5f * Mathf.Sin(Tau * (l.X > 0f ? l.X : 22f) * t)) * g; }
                    break;
                case "hiss": // 蒸汽、喷雾
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; a.Run(White(), Sweep(t), 0.7f); o[s0 + i] += a.High * 0.55f * Hold(t) * Mathf.Exp(-t * 2.4f / dur) * g; }
                    break;
                case "crackle": // 火星、冰裂、油锅
                {
                    float e = 0f, rate = l.X > 0f ? l.X : 90f, fr = f0;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate;
                        if (Rnd() < rate / Rate * (1.4f - t / dur)) { e = 0.5f + Rnd() * 0.5f; fr = Mathf.Lerp(f0, f1, Rnd()); }
                        a.Run(White() * e, fr, 5f); e *= 0.9962f;
                        o[s0 + i] += a.Band * 3.6f * Mathf.Clamp01((dur - t) * 30f) * g;
                    }
                    break;
                }
                case "pluck": // 琵琶、弓弦
                {
                    int p = Mathf.Max(8, (int)(Rate / f0)); var line = new float[p]; float lp = 0f, bright = l.X > 0f ? l.X : 0.5f;
                    for (int i = 0; i < p; i++) { lp += (White() - lp) * (0.25f + bright * 0.6f); line[i] = lp; }
                    float damp = Mathf.Pow(0.001f, 1f / (f0 * dur));
                    for (int i = 0, k = 0; i < n; i++) { int k2 = (k + 1) % p; float v = line[k]; line[k] = (v * (0.5f + bright * 0.12f) + line[k2] * (0.5f - bright * 0.12f)) * damp; o[s0 + i] += v * 1.7f * Mathf.Min(1f, i * 0.02f) * Mathf.Clamp01((n - i) * 0.002f) * g; k = k2; }
                    break;
                }
                case "bell": // 钟、玻璃、冰
                {
                    float[] r = { 1f, 2.02f, 2.76f, 4.1f, 5.43f }, m = { 1f, 0.6f, 0.45f, 0.26f, 0.2f };
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, v = 0f; for (int k = 0; k < 5; k++) if (f0 * r[k] < 15000f) v += Mathf.Sin(Tau * f0 * r[k] * t) * m[k] * Mathf.Exp(-t * (4.5f + k * 3.2f) / dur); o[s0 + i] += v * 0.5f * Mathf.Min(1f, t * 700f) * Mathf.Clamp01((dur - t) * 80f) * g; }
                    break;
                }
                case "tine": // 八音盒
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; o[s0 + i] += (Mathf.Sin(Tau * f0 * t) * Mathf.Exp(-t * 5f / dur) + 0.32f * Mathf.Sin(Tau * f0 * 2.99f * t) * Mathf.Exp(-t * 14f / dur) + 0.16f * Mathf.Sin(Tau * f0 * 6.2f * t) * Mathf.Exp(-t * 34f / dur)) * Mathf.Min(1f, t * 800f) * Mathf.Clamp01((dur - t) * 80f) * 0.75f * g; }
                    break;
                case "flute": // 笛、埙、骨笛
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, vib = 1f + 0.006f * Mathf.Sin(Tau * 5.5f * t) + 0.03f * Mathf.Exp(-t * 60f); ph += Sweep(t) * vib / Rate; a.Run(White(), f0 * 2f, 1.5f); o[s0 + i] += (Mathf.Sin(ph * Tau) + 0.28f * Mathf.Sin(ph * Tau * 2f) + 0.10f * Mathf.Sin(ph * Tau * 3f) + a.Band * (0.22f + 1.2f * Mathf.Exp(-t * 70f))) * Hold(t) * 0.62f * g; }
                    break;
                case "organ": // 管风琴
                {
                    float[] m = { 1f, 0.62f, 0.34f, 0.3f, 0f, 0.16f, 0f, 0.12f };
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, v = 0f; for (int k = 0; k < 8; k++) if (m[k] > 0f) v += Mathf.Sin(Tau * f0 * (k + 1) * (1f + 0.0007f * k) * t) * m[k]; o[s0 + i] += v * 0.34f * Mathf.Min(1f, t * 120f) * Mathf.Clamp01((dur - t) / (dur * 0.7f)) * g; }
                    break;
                }
                case "brass": // 汽笛、号角
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, f = Sweep(t); ph += f / Rate; ph2 += f * 1.006f / Rate; float v = 2f * (ph - Mathf.Floor(ph + 0.5f)) + 2f * (ph2 - Mathf.Floor(ph2 + 0.5f)); a.Run(v * 0.5f, f * (2f + 4f * Mathf.Min(1f, t * 30f)), 0.9f); o[s0 + i] += a.Low * Hold(t) * 0.8f * g; }
                    break;
                case "zap": // 电弧
                {
                    float hold = 1f, idx = l.X > 0f ? l.X : 3.2f;
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; if (i % 390 == 0) hold = 0.75f + Rnd() * 0.5f; float f = Sweep(t) * hold; ph += f / Rate; ph2 += f * 1.414f / Rate; a.Run(Mathf.Sin(ph * Tau + Mathf.Sin(ph2 * Tau) * idx * Mathf.Exp(-t * 3f / dur)), 5200f, 0.7f); o[s0 + i] += a.Low * Decay(t) * 0.8f * g; }
                    break;
                }
                case "hum": // 线圈、磁浮
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; ph += Sweep(t) / Rate; a.Run((float)Math.Tanh(Mathf.Sin(ph * Tau) * 3f + 0.8f * Mathf.Sin(ph * Tau * 2.01f)), f0 * 6f, 0.8f); o[s0 + i] += a.Low * Hold(t) * 0.6f * g; }
                    break;
                case "chirp": // 水滴、气泡、弹跳
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; ph += Sweep(t) / Rate; o[s0 + i] += Mathf.Sin(ph * Tau) * Mathf.Exp(-t * 3.2f / dur) * Mathf.Min(1f, t * 500f) * Mathf.Clamp01((dur - t) * 220f) * g; }
                    break;
                case "click": // 扳机、齿牙
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; a.Run(i < 70 ? White() : 0f, f0, 3f + l.X); o[s0 + i] += a.Band * 5f * Mathf.Exp(-t * 6f / dur) * g; }
                    break;
                case "gear": // 一串齿牙：X 是每秒几下
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; int step = (int)(Rate / Mathf.Max(4f, l.X)); a.Run(i % step < 50 ? White() : 0f, Mathf.Lerp(f0, f1, t / dur), 5f); o[s0 + i] += a.Band * 5f * Mathf.Clamp01((dur - t) / dur * 1.6f) * g; }
                    break;
                case "wood": // 木鱼、梆子
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; o[s0 + i] += (Mathf.Sin(Tau * f0 * t) + 0.5f * Mathf.Sin(Tau * f0 * 2.42f * t) * Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 6.5f / dur) * Mathf.Min(1f, t * 1500f) * 0.8f * g; }
                    break;
                case "metal": // 铁砧、锯片、镲
                {
                    float[] r = { 1f, 1.34f, 1.79f, 2.41f, 3.17f, 4.03f };
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, v = 0f; for (int k = 0; k < 6; k++) { float x = f0 * r[k] * t; v += (x - Mathf.Floor(x) < 0.5f ? 1f : -1f) * (1f - k * 0.1f); } a.Run(v / 6f, l.X > 0f ? l.X : f0 * 3f, 0.9f); o[s0 + i] += a.Band * 1.9f * Decay(t) * g; }
                    break;
                }
                case "squelch": // 菌泡、黏液
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, cut = Sweep(t) * (1f + 0.55f * Mathf.Sin(Tau * (l.X > 0f ? l.X : 26f) * t)); a.Run(White() * 0.7f, cut, 7f); b.Run(a.Band, 2600f, 0.7f); o[s0 + i] += b.Low * 3.4f * Hump(t) * g; }
                    break;
                case "paper": // 纸页、羽毛
                {
                    float am = 0f, to = 1f;
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate; if (i % 520 == 0) to = Rnd(); am += (to - am) * 0.01f; a.Run(White(), Sweep(t), 0.9f); o[s0 + i] += a.Band * 2.4f * am * Hump(t) * g; }
                    break;
                }
                case "caw": // 鸦鸣、兽吼：锯齿波过三个共振峰
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate, f = Sweep(t) * (1f + 0.05f * Mathf.Sin(Tau * 31f * t)); ph += f / Rate;
                        float v = 2f * (ph - Mathf.Floor(ph + 0.5f)) + White() * 0.25f, x = l.X > 0f ? l.X : 1f;
                        a.Run(v, 720f * x, 5f); b.Run(v, 1240f * x, 6f); c.Run(v, 2500f * x, 6f);
                        o[s0 + i] += (a.Band * 1.4f + b.Band + c.Band * 0.4f) * (0.72f + 0.28f * Mathf.Sin(Tau * 44f * t)) * Hump(t) * g;
                    }
                    break;
                case "buzz": // 蜂翅
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, f = Sweep(t) * (1f + 0.04f * Mathf.Sin(Tau * 11f * t)); ph += f / Rate; ph2 += f * 1.013f / Rate; a.Run(ph - Mathf.Floor(ph) + ph2 - Mathf.Floor(ph2) - 1f, 1500f, 1.4f); o[s0 + i] += a.Band * 1.7f * Hump(t) * g; }
                    break;
                case "choir": // 幽魂
                    for (int i = 0; i < n; i++) { float t = i / (float)Rate, f = Sweep(t) * (1f + 0.012f * Mathf.Sin(Tau * 6f * t)); ph += f / Rate; ph2 += f * 0.993f / Rate; float v = ph - Mathf.Floor(ph) + ph2 - Mathf.Floor(ph2) - 1f; a.Run(v, 420f, 6f); b.Run(v, 860f, 7f); o[s0 + i] += (a.Band * 1.7f + b.Band * 1.1f) * Hump(t) * g; }
                    break;
            }
        }

        /// <summary>小房间混响：四条梳状加一条全通，让干巴巴的合成声落在地牢里。</summary>
        private static void Room(float[] d, float wet)
        {
            int n = d.Length;
            var sum = new float[n];
            int[] len = { 1237, 1559, 1867, 2203 };
            for (int k = 0; k < 4; k++)
            {
                var line = new float[len[k]]; float lp = 0f; int p = 0;
                for (int i = 0; i < n; i++) { float y = line[p]; lp += (y - lp) * 0.38f; line[p] = d[i] + lp * 0.74f; sum[i] += y * 0.25f; if (++p == len[k]) p = 0; }
            }
            var ap = new float[389]; int q = 0;
            for (int i = 0; i < n; i++) { float y = ap[q], v = sum[i] + y * 0.5f; ap[q] = v; if (++q == 389) q = 0; d[i] += (y - v * 0.5f) * wet * 2.2f; }
        }

        /// <summary>去直流、削掉刺耳高频、按响度对齐，最后软削顶。</summary>
        private static void Finish(float[] d, float loud)
        {
            int n = d.Length;
            float hx = 0f, hy = 0f, lp = 0f;
            for (int i = 0; i < n; i++) { float x = d[i]; hy = 0.9945f * (hy + x - hx); hx = x; lp += (hy - lp) * 0.62f; d[i] = lp; }
            // 响度按 1kHz 以上权重更高的能量估算，低音炮不会把整体压小
            int win = (int)(0.05f * Rate); float best = 1e-6f, acc = 0f, pre = 0f;
            var e = new float[n];
            for (int i = 0; i < n; i++) { float w = d[i] - 0.72f * pre; pre = d[i]; e[i] = w * w * 2.2f + d[i] * d[i] * 0.35f; acc += e[i]; if (i >= win) acc -= e[i - win]; if (acc > best) best = acc; }
            float gain = loud / Mathf.Sqrt(best / win);
            for (int i = 0; i < n; i++) d[i] = (float)Math.Tanh(d[i] * gain * 1.15f) * 0.86f;
            int fade = Mathf.Min(n, 700);
            for (int i = 0; i < fade; i++) d[n - 1 - i] *= i / (float)fade;
        }
    }
}
