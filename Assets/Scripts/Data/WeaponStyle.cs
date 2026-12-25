using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>弹丸怎么飞。叠加在 16 种弹道之上，决定每把枪自己的脾气。</summary>
    public enum Flight
    {
        Straight,
        Flutter,  // 纸片：左右飘摆
        Zigzag,   // 电：走折线
        Rocket,   // 先慢后快
        Puff,     // 气团：越飞越慢越大
        Swell,    // 音波：匀速变大
        Stutter,  // 一顿一顿
        Bob,      // 气泡：上下浮
        Flap,     // 扑翅乱飞
        Lob,      // 抛物线，落地
        Fall,     // 从天上砸下来
        Skip      // 贴地蹦跳
    }

    /// <summary>飞行途中掉落的碎屑。</summary>
    public enum Dropping { None, Ember, Smoke, Frost, Ink, Spore, Star, Bubble, Gold, Crumb, Leaf, Spark, Volt, Void, Ghost, Steam }

    /// <summary>一把枪的弹丸长相、飞法、拖尾、碎屑、命中爆花。64 把名器逐把写定，其余 256 把由弹道、器系、词缀和序号拼出，互不重样。</summary>
    public class WeaponStyle
    {
        public string[] Shots;          // 轮流打出的弹丸图
        public string Finale;           // 第四拍的弹丸
        public string Child;            // 炸开后的小弹
        public int Children = 6;
        public float Scale = 0.8f, Fps = 10f;
        public float Spin;              // 每秒转多少度；0 表示朝着飞行方向
        public bool Upright;            // 始终正着摆（盘子、铁砧）
        public Flight Fly;
        public float Amp, Freq = 8f;
        public Rib Tail;
        public Color A = Color.white, B = Color.white;
        public float Width = 0.09f, Life = 0.16f;
        public Dropping Drop;
        public float Rate = 16f;        // 每秒掉几粒
        public string Hit = "ember";
        public float HitScale = 0.9f;
        public float Lane;              // 多发时并排的间距
        public float Ragged;            // 多发时速度参差
        public bool Linked;             // 同一轮的弹丸之间牵电
        public float Thud;              // 命中时的震动
        public PayloadEffect[] Alt;     // 与 Shots 对应的元素（鸳鸯锅左辣右冰）
        public float HelixAmp, HelixFreq;

        private static readonly Dictionary<int, WeaponStyle> Cache = new Dictionary<int, WeaponStyle>();

        private static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        private static readonly Color Fire = C(0xff8a2a), Hot = C(0xffe9a0), Coal = C(0xc83c18), Ice = C(0x7fdcf4), Deep = C(0x2f7ab8), Snow = C(0xf0ffff), Gold = C(0xf0b944), Bronze = C(0x9c5a22),
            Pale = C(0xfff0b4), Violet = C(0x9a74f0), Dusk = C(0x4a3294), Lilac = C(0xefe2ff), Cyan = C(0x4fe0e8), Teal = C(0x1c7890), Volt = C(0xb8f04a), Moss = C(0x2f6a3a), Leaf = C(0x7cc850), Sprout = C(0xe2ffa0),
            Sumi = C(0x262a48), Wash = C(0x5668a8), Paper = C(0xdfe8ff), Cream = C(0xf4ead2), Tan = C(0xb09c7c), Steel = C(0xa9b0c4), Iron = C(0x565b74), Sugar = C(0xffc45a);

        private static WeaponStyle S(string shots, float scale, Rib tail, Color a, Color b, float width, float life, Dropping drop, float rate, string hit) => new WeaponStyle
        {
            Shots = shots.Split(' '), Scale = scale, Tail = tail, A = a, B = b, Width = width, Life = life, Drop = drop, Rate = rate, Hit = hit
        };

        private WeaponStyle Move(Flight f, float amp = 0f, float freq = 8f) { Fly = f; Amp = amp; Freq = freq; return this; }
        private WeaponStyle Turn(float spin) { Spin = spin; return this; }
        private WeaponStyle Stand() { Upright = true; return this; }
        private WeaponStyle Helix(float amp, float freq) { HelixAmp = amp; HelixFreq = freq; return this; }
        private WeaponStyle Burst(string child, int n) { Child = child; Children = n; return this; }

        /// <summary>64 把名器：照着名字和铭文逐把定。</summary>
        private static WeaponStyle Named(int id)
        {
            switch (id)
            {
                case 1: return S("s1", 0.74f, Rib.Taper, Hot, Coal, 0.075f, 0.13f, Dropping.Ember, 26f, "ember");                                                     // 燧石火弹，掉火星
                case 2: return S("s2", 0.72f, Rib.Silk, Lilac, Violet, 0.13f, 0.30f, Dropping.Star, 12f, "star");                                                     // 织梭拉着三股丝
                case 3: return S("s3", 0.70f, Rib.Staff, Pale, C(0xe8a868), 0.085f, 0.28f, Dropping.None, 0f, "sound").Stand().Move(Flight.Bob, 0.10f, 11f);          // 音符踩着五线谱
                case 4: return S("s4", 0.74f, Rib.Brush, Sumi, Paper, 0.11f, 0.22f, Dropping.Ink, 9f, "ink");                                                         // 一笔墨痕
                case 5: return S("s5", 0.66f, Rib.Dash, Snow, Ice, 0.055f, 0.20f, Dropping.Bubble, 7f, "splash");                                                     // 露珠
                case 6: return S("s6", 0.78f, Rib.Beam, Volt, C(0x3f7a1c), 0.075f, 0.11f, Dropping.Volt, 10f, "volt");                                                // 通电铆钉
                case 7: return S("s7", 0.76f, Rib.Dash, Sprout, Leaf, 0.04f, 0.22f, Dropping.Spore, 12f, "leaf");                                                     // 吹箭
                case 8: { var s = S("s8", 0.62f, Rib.None, Cream, Tan, 0f, 0f, Dropping.Crumb, 14f, "crumb").Turn(620f); s.Ragged = 0.28f; return s; }                // 胡椒粒
                case 9: return S("s9", 0.95f, Rib.Silk, Violet, Dusk, 0.16f, 0.40f, Dropping.Void, 34f, "void").Stand().Move(Flight.Stutter, 0f, 2.2f);              // 怀表黑洞，走走停停
                case 10: { var s = S("g2_4", 0.72f, Rib.Dash, Snow, Ice, 0.05f, 0.16f, Dropping.Frost, 10f, "frost"); s.Finale = "s10"; return s; }                   // 三拍冰弦，第四拍大和弦
                case 11: { var s = S("s11a s11b", 0.80f, Rib.Taper, Hot, Coal, 0.10f, 0.18f, Dropping.Steam, 16f, "ember"); s.Alt = new[] { PayloadEffect.IgniteBurn, PayloadEffect.FrostChill }; return s; }
                case 12: return S("s12", 0.82f, Rib.Brush, Sumi, Wash, 0.06f, 0.20f, Dropping.Ink, 7f, "ink").Move(Flight.Flap, 7f, 5f);                              // 墨鸦扑翅
                case 13: { var s = S("s13", 0.62f, Rib.None, Hot, Fire, 0f, 0f, Dropping.Ember, 14f, "ember").Move(Flight.Puff, 0.9f); s.Fps = 16f; s.HitScale = 0.65f; return s; }
                case 14: return S("s14", 0.86f, Rib.Staff, Pale, Gold, 0.075f, 0.42f, Dropping.Star, 9f, "star").Turn(200f);
                case 15: { var s = S("s15", 1.20f, Rib.Beam, Cyan, Teal, 0.17f, 0.34f, Dropping.Volt, 46f, "volt"); s.HitScale = 1.5f; s.Thud = 0.12f; return s; }
                case 16: { var s = S("s16", 0.95f, Rib.Dash, Violet, Dusk, 0.05f, 0.24f, Dropping.Spore, 22f, "spore").Stand().Move(Flight.Lob, 1.25f, 0.86f).Burst("g3_6", 8); s.HitScale = 1.7f; return s; }
                case 17: { var s = S("s17", 0.52f, Rib.None, Snow, Ice, 0f, 0f, Dropping.Frost, 9f, "steam").Move(Flight.Puff, 1.3f); s.HitScale = 0.6f; return s; }
                case 18: { var s = S("s18", 0.84f, Rib.Twin, Lilac, Violet, 0.075f, 0.34f, Dropping.None, 0f, "star").Move(Flight.Stutter, 0f, 4.5f); s.Fps = 8f; return s; }
                case 19: return S("s19", 0.80f, Rib.Taper, Hot, Coal, 0.08f, 0.14f, Dropping.Spark, 26f, "saw").Turn(-1300f);
                case 20: { var s = S("s20", 0.98f, Rib.Brush, Sumi, Paper, 0.20f, 0.26f, Dropping.Ink, 12f, "ink").Burst("s4", 4); s.HitScale = 1.2f; return s; }
                case 21: return S("s21", 0.84f, Rib.Taper, Fire, Coal, 0.08f, 0.20f, Dropping.Ember, 20f, "ember").Turn(-1080f);
                case 22: return S("s22", 0.78f, Rib.Silk, C(0xcbb8f4), Dusk, 0.12f, 0.36f, Dropping.Ghost, 14f, "ghost").Helix(9f, 11f);
                case 23: { var s = S("s23", 0.74f, Rib.Bolt, Cyan, Teal, 0.075f, 0.20f, Dropping.Volt, 24f, "volt").Move(Flight.Zigzag, 9f, 13f); s.Fps = 18f; return s; }
                case 24: return S("s24", 0.78f, Rib.Vine, Leaf, Moss, 0.055f, 0.62f, Dropping.Leaf, 5f, "leaf").Helix(8.5f, 10f);
                case 25: return S("s25", 0.76f, Rib.Prism, Ice, C(0xc8b0ff), 0.10f, 0.20f, Dropping.Star, 8f, "frost");
                case 26: { var s = S("s26", 0.72f, Rib.Taper, Hot, Fire, 0.06f, 0.10f, Dropping.Steam, 30f, "ember").Move(Flight.Rocket, 0f); s.Fps = 16f; s.HitScale = 1.05f; return s; }
                case 27: { var s = S("s27", 0.86f, Rib.None, Cream, Sugar, 0f, 0f, Dropping.Crumb, 16f, "crumb").Turn(400f).Move(Flight.Lob, 1.1f, 0.78f).Burst("s27", 8); s.HitScale = 1.6f; return s; }
                case 28: return S("s28", 0.90f, Rib.Beam, Violet, Dusk, 0.085f, 0.22f, Dropping.Star, 16f, "star");
                case 29: { var s = S("s29", 1.05f, Rib.Dash, C(0xc8502c), Tan, 0.09f, 0.18f, Dropping.Smoke, 10f, "stone").Stand().Move(Flight.Skip, 0.55f, 0.42f); s.HitScale = 1.6f; s.Thud = 0.16f; return s; }
                case 30: { var s = S("s30", 0.62f, Rib.Taper, Pale, Gold, 0.05f, 0.14f, Dropping.Gold, 9f, "gold").Stand(); s.Fps = 14f; s.HitScale = 0.8f; return s; }
                case 31: { var s = S("s31", 0.80f, Rib.Rings, Pale, Gold, 0.34f, 0.40f, Dropping.None, 0f, "sound").Move(Flight.Swell, 1.1f); s.HitScale = 1.1f; return s; }
                case 32: { var s = S("s32", 0.84f, Rib.None, Violet, Moss, 0f, 0f, Dropping.Spore, 9f, "spore").Stand().Move(Flight.Skip, 0.45f, 0.30f); s.Fps = 3f; s.HitScale = 1.6f; return s; }
                case 33: return S("s33", 0.86f, Rib.Twin, Cyan, Teal, 0.17f, 0.24f, Dropping.Volt, 14f, "volt").Turn(-1500f);
                case 34: { var s = S("s34", 0.95f, Rib.Taper, Hot, Coal, 0.17f, 0.24f, Dropping.Smoke, 22f, "ember"); s.HitScale = 1.35f; s.Thud = 0.10f; return s; }
                case 35: return S("s35", 0.70f, Rib.Dash, Snow, Ice, 0.045f, 0.16f, Dropping.Frost, 10f, "frost").Turn(980f);
                case 36: { var s = S("s36", 0.68f, Rib.Rings, C(0xffd8b0), C(0xd89a6a), 0.20f, 0.30f, Dropping.None, 0f, "sound"); s.Ragged = 0.22f; return s; }
                case 37: return S("s37", 0.78f, Rib.Taper, C(0xffe05a), Coal, 0.05f, 0.20f, Dropping.Ember, 20f, "ember").Move(Flight.Flutter, 3.4f, 13f);
                case 38: return S("s38", 0.78f, Rib.Silk, Pale, Violet, 0.08f, 0.30f, Dropping.Star, 18f, "star");
                case 39: return S("s39", 0.76f, Rib.Bolt, C(0xd8e87a), Moss, 0.05f, 0.18f, Dropping.Volt, 14f, "volt").Move(Flight.Flutter, 6f, 14f);
                case 40: return S("s40", 0.86f, Rib.Dash, C(0xffd0a0), C(0xd8501c), 0.05f, 0.16f, Dropping.Gold, 6f, "crumb");
                case 41: { var s = S("s41", 0.56f, Rib.Taper, Hot, Gold, 0.035f, 0.09f, Dropping.Spark, 7f, "saw"); s.HitScale = 0.65f; return s; }
                case 42: { var s = S("s42", 0.66f, Rib.Beam, Cyan, Teal, 0.035f, 0.26f, Dropping.None, 0f, "star"); s.HitScale = 0.6f; return s; }
                case 43: { var s = S("s43", 0.82f, Rib.Rings, Pale, Gold, 0.28f, 0.34f, Dropping.None, 0f, "sound").Move(Flight.Swell, 0.35f); s.Ragged = -0.30f; return s; }
                case 44: return S("s44a s44b", 0.88f, Rib.Brush, Wash, Paper, 0.10f, 0.40f, Dropping.Bubble, 14f, "splash").Helix(9.5f, 6.6f).Burst("s5", 4);
                case 45: { var s = S("s45", 1.10f, Rib.Rings, Snow, Ice, 0.42f, 0.44f, Dropping.Frost, 40f, "frost").Turn(70f); s.HitScale = 1.9f; s.Thud = 0.12f; return s; }
                case 46: { var s = S("s46", 0.72f, Rib.Bolt, Cyan, Teal, 0.05f, 0.16f, Dropping.Volt, 6f, "volt").Turn(-900f); s.Linked = true; return s; }
                case 47: { var s = S("s47", 0.62f, Rib.Dash, Sprout, Leaf, 0.028f, 0.24f, Dropping.None, 0f, "spore").Move(Flight.Flap, 11f, 9f); s.Fps = 24f; s.HitScale = 0.8f; return s; }
                case 48: { var s = S("s48a s48b s48c s48d", 0.86f, Rib.Twin, Cream, Tan, 0.05f, 0.26f, Dropping.Steam, 9f, "crumb").Stand(); return s; }
                case 49: { var s = S("s49", 0.88f, Rib.Dash, Fire, Coal, 0.05f, 0.16f, Dropping.Ember, 8f, "ember").Stand().Move(Flight.Skip, 0.5f, 0.32f); s.Fps = 3f; s.HitScale = 1.8f; s.Thud = 0.12f; return s; }
                case 50: { var s = S("s50", 0.80f, Rib.Prism, Violet, C(0xc8b0ff), 0.07f, 0.24f, Dropping.Star, 8f, "star"); s.Lane = 0.62f; return s; }
                case 51: { var s = S("s51", 0.68f, Rib.Dash, Pale, Gold, 0.05f, 0.20f, Dropping.None, 0f, "saw").Move(Flight.Stutter, 0f, 9f); s.Finale = "s51"; return s; }
                case 52: { var s = S("s52", 1.05f, Rib.Brush, C(0xd8501c), Sumi, 0.17f, 0.34f, Dropping.Ink, 14f, "ink"); s.HitScale = 1.6f; s.Thud = 0.08f; return s; }
                case 53: { var s = S("s53", 0.50f, Rib.Dash, Snow, Ice, 0.035f, 0.10f, Dropping.None, 0f, "frost").Turn(700f); s.HitScale = 0.6f; return s; }
                case 54: { var s = S("s54", 0.78f, Rib.Bolt, Cyan, Teal, 0.05f, 0.22f, Dropping.Volt, 12f, "volt").Stand(); s.Linked = true; return s; }
                case 55: { var s = S("s55", 0.94f, Rib.Taper, C(0xd8e87a), C(0x4c5a1c), 0.09f, 0.26f, Dropping.Spore, 20f, "spore").Stand().Move(Flight.Lob, 1.0f, 0.88f).Burst("g3_6", 6); s.HitScale = 1.8f; return s; }
                case 56: { var s = S("s56a s56a s56b", 0.56f, Rib.None, Snow, Ice, 0f, 0f, Dropping.Bubble, 11f, "splash").Turn(150f).Move(Flight.Bob, 0.16f, 9f); s.HitScale = 0.75f; return s; }
                case 57: { var s = S("s57", 1.12f, Rib.Taper, Hot, Coal, 0.22f, 0.22f, Dropping.Ember, 34f, "stone").Stand().Move(Flight.Skip, 0.8f, 0.55f); s.HitScale = 1.9f; s.Thud = 0.26f; return s; }
                case 58: { var s = S("s58", 1.02f, Rib.Taper, C(0xffd98a), Violet, 0.20f, 0.28f, Dropping.Star, 34f, "star").Move(Flight.Fall, 4.6f, 0.62f).Burst("g7_1", 6); s.HitScale = 1.9f; s.Thud = 0.16f; return s; }
                case 59: return S("s59", 0.88f, Rib.Rings, Pale, C(0xd8743a), 0.22f, 0.30f, Dropping.Gold, 5f, "sound").Turn(-900f);
                case 60: { var s = S("s60a s60b s60c", 0.60f, Rib.Dash, Paper, Sumi, 0.045f, 0.13f, Dropping.Ink, 5f, "ink").Turn(520f); s.Ragged = 0.30f; s.HitScale = 0.8f; return s; }
                case 61: return S("s61", 0.86f, Rib.Taper, Snow, Deep, 0.09f, 0.24f, Dropping.Frost, 18f, "frost").Turn(-900f).Burst("g2_4", 4);
                case 62: { var s = S("s62", 0.66f, Rib.Bolt, C(0xffe05a), Teal, 0.05f, 0.24f, Dropping.Volt, 10f, "volt").Turn(500f); s.HitScale = 1.1f; return s; }
                case 63: { var s = S("s63", 0.84f, Rib.Vine, Leaf, C(0x48331c), 0.045f, 1.5f, Dropping.None, 0f, "leaf").Move(Flight.Skip, 0.4f, 0.28f); s.Fps = 2.5f; s.HitScale = 1.6f; return s; }
                case 64: { var s = S("s64a s64b", 0.74f, Rib.Taper, Fire, Coal, 0.05f, 0.14f, Dropping.Steam, 10f, "crumb").Stand(); s.Finale = "s64c"; return s; }
            }
            return null;
        }

        /// <summary>器系的底子：拖尾画法、颜色、碎屑。</summary>
        private static readonly (Rib tail, Color a, Color b, Dropping drop)[] Kin =
        {
            (Rib.Taper, Hot, Coal, Dropping.Ember), (Rib.Silk, Lilac, Violet, Dropping.Star), (Rib.Staff, Pale, C(0xe8a868), Dropping.None), (Rib.Brush, Sumi, Paper, Dropping.Ink),
            (Rib.Dash, Snow, Ice, Dropping.Frost), (Rib.Bolt, Volt, C(0x3f7a1c), Dropping.Volt), (Rib.Vine, Leaf, Moss, Dropping.Spore), (Rib.Taper, Pale, Sugar, Dropping.Crumb)
        };

        /// <summary>词缀的脾气：命中爆花、碎屑、尾巴末端的颜色。</summary>
        private static readonly (string hit, Dropping drop, Color tint)[] Charm =
        {
            (null, Dropping.None, Color.clear), ("ember", Dropping.Ember, C(0xff8a2a)), ("frost", Dropping.Frost, C(0x7fdcf4)), ("volt", Dropping.Volt, C(0x4fe0e8)),
            ("ink", Dropping.Ink, C(0x262a48)), ("spore", Dropping.Spore, C(0x7cc850)), ("star", Dropping.Star, C(0xefe2ff)), ("saw", Dropping.Spark, C(0xffc04a)),
            ("leaf", Dropping.Leaf, C(0x2f6a3a)), ("void", Dropping.Void, C(0x4a3294)), ("steam", Dropping.Steam, C(0xeef2fb)), ("stone", Dropping.Smoke, C(0x8f8a9c)),
            ("gold", Dropping.Spark, C(0xffe05a)), ("splash", Dropping.Bubble, C(0xa8f0e8)), ("ghost", Dropping.Ghost, C(0x9a74f0)), ("gold", Dropping.Gold, C(0xf0b944))
        };
        private static readonly string[] KinHit = { "ember", "star", "sound", "ink", "frost", "volt", "spore", "crumb" };
        private static readonly Rib[] Alternate = { Rib.Twin, Rib.Prism, Rib.Rings, Rib.Brush, Rib.Silk, Rib.Beam, Rib.Dash, Rib.Twin };

        private static WeaponStyle Forged(WeaponDefinition d)
        {
            int f = (int)d.Family, p = (int)d.Pattern, y = (int)d.Payload, k = (d.Id - 65) % 32;
            bool second = k >= 16;                                  // 同器系同弹道的第二把，换拖尾也换飞法
            float r1 = Roll(d.Id, 1), r2 = Roll(d.Id, 2), r3 = Roll(d.Id, 3);
            var kin = Kin[f];
            var ch = Charm[y];
            var s = new WeaponStyle
            {
                Shots = new[] { $"g{p}_{f}" }, Tail = second ? Alternate[f] : kin.tail, A = kin.a, B = ch.tint.a > 0f ? Color.Lerp(kin.b, ch.tint, second ? 0.8f : 0.5f) : kin.b,
                Hit = ch.hit ?? KinHit[f], Drop = ch.drop != Dropping.None ? ch.drop : kin.drop, Rate = 9f + r1 * 9f,
                Width = 0.055f + r2 * 0.04f, Life = 0.15f + r3 * 0.10f, Scale = 0.70f + r1 * 0.12f, Child = $"g{(second ? 1 : 3)}_{f}", Children = 5 + k % 4
            };
            if (s.Tail == Rib.Staff) { s.Width = 0.07f + r2 * 0.025f; s.Life += 0.10f; }
            if (s.Tail == Rib.Rings) { s.Width = 0.18f + r2 * 0.10f; s.Life += 0.12f; }
            if (s.Tail == Rib.Vine) { s.Width = 0.04f + r2 * 0.02f; s.Life += 0.22f; }
            if (s.Tail == Rib.Silk) { s.Width = 0.10f + r2 * 0.05f; s.Life += 0.10f; }

            switch (d.Pattern)
            {
                case FirePattern.SinglePrecision: s.Scale += 0.08f; s.HitScale = 1.1f; if (second) s.Move(Flight.Rocket); break;
                case FirePattern.RapidStream: s.Scale = 0.56f + r1 * 0.08f; s.Rate *= 0.55f; s.HitScale = 0.7f; if (second) s.Move(Flight.Flutter, 1.6f + r2, 16f); break;
                case FirePattern.GatlingSpinUp: s.Scale = 0.54f; s.Rate *= 0.4f; s.Life *= 0.7f; s.HitScale = 0.62f; if (second) s.Move(Flight.Zigzag, 2.2f, 15f); break;
                case FirePattern.SpreadFan: s.Scale = 0.60f + r1 * 0.08f; s.Spin = 380f + r2 * 400f; s.Ragged = second ? -0.24f : 0.20f; s.Rate *= 0.6f; s.HitScale = 0.75f; break;
                case FirePattern.AlternatingWave: s.Spin = second ? 900f : 0f; s.Move(Flight.Flutter, 2.6f + r2 * 1.6f, 11f + r3 * 5f); break;
                case FirePattern.DoubleHelix: s.Helix(second ? 9f : 7.5f, second ? 9f + r1 * 3f : 15f + r1 * 6f); s.Life += 0.12f; break;
                case FirePattern.BoomerangReturn: s.Spin = second ? 1100f : -1100f; s.HitScale = 1f; break;
                case FirePattern.OrbitingBlades: s.Spin = second ? -700f : 560f; s.Life += 0.12f; s.Scale += 0.06f; s.Linked = d.Family == WeaponFamily.VoltRail; break;
                case FirePattern.RicochetPrism: s.Spin = second ? 640f : 0f; if (!second) s.Tail = Rib.Prism; s.Life += 0.08f; break;
                case FirePattern.ChainLightning: s.Spin = 420f; s.Fps = 16f; s.Tail = Rib.Bolt; s.Move(Flight.Zigzag, second ? 5f : 8f, second ? 17f : 11f); break;
                case FirePattern.GravitySingularity: s.Scale = 1.05f + r1 * 0.12f; s.Drop = Dropping.Void; s.Rate = 30f; s.HitScale = 1.7f; s.Move(second ? Flight.Stutter : Flight.Swell, 0.25f, 2.6f); break;
                case FirePattern.ClusterMortar: s.Scale = 0.92f; s.Spin = 260f; s.HitScale = 1.6f; s.Thud = 0.08f; s.Move(second ? Flight.Skip : Flight.Lob, second ? 0.6f : 1.05f + r2 * 0.3f, second ? 0.34f : 0.8f); break;
                case FirePattern.PiercingBeam: s.Scale = 0.95f; s.Tail = Rib.Beam; s.A = Color.Lerp(kin.a, kin.b, 0.55f); s.Width = 0.06f + r2 * 0.07f; s.Life = 0.18f + r3 * 0.14f; s.HitScale = 1.05f; if (d.Family == WeaponFamily.InkSpirit) { s.Tail = Rib.Brush; s.A = Sumi; s.B = Paper; s.Width = 0.11f; } break;
                case FirePattern.HomingSwarm: s.Scale = 0.62f; s.Fps = 20f; s.Width *= 0.6f; s.HitScale = 0.8f; s.Move(Flight.Flap, second ? 9f : 6f, second ? 8f : 5f); break;
                case FirePattern.HazardMine: s.Scale = 0.86f; s.Upright = true; s.Fps = 3f; s.HitScale = 1.6f; s.Move(Flight.Skip, 0.45f, 0.3f); if (s.Tail == Rib.Vine) s.Life = 0.6f; break;
                case FirePattern.RhythmFinale: s.Finale = $"g{(second ? 7 : 15)}_{f}"; s.Spin = second ? 0f : 300f; if (second) s.Move(Flight.Stutter, 0f, 8f); break;
            }
            return s;
        }

        private static float Roll(int id, int n) { float x = Mathf.Sin(id * 12.9898f + n * 78.233f) * 43758.5453f; return x - Mathf.Floor(x); }

        public static WeaponStyle For(WeaponDefinition d)
        {
            if (Cache.TryGetValue(d.Id, out WeaponStyle s)) return s;
            return Cache[d.Id] = Named(d.Id) ?? Forged(d);
        }

        /// <summary>不从枪里打出来的子弹（法器、灵宠、残影、怪物遗言）：按元素给样子。</summary>
        public static WeaponStyle Loose(PayloadEffect pay, FirePattern pattern)
        {
            int key = -1000 - (int)pay * 20 - (pattern == FirePattern.HomingSwarm ? 1 : 0);
            if (Cache.TryGetValue(key, out WeaponStyle s)) return s;
            int f = pay switch
            {
                PayloadEffect.IgniteBurn => 0, PayloadEffect.ArmorSunder => 0, PayloadEffect.FrostChill => 4, PayloadEffect.TimeDilation => 4, PayloadEffect.VoltShock => 5, PayloadEffect.InkBlind => 3,
                PayloadEffect.SporeInfect => 6, PayloadEffect.VampiricLeech => 6, PayloadEffect.WallSlam => 7, PayloadEffect.TransmuteGold => 7, PayloadEffect.CritChain => 2, _ => 1
            };
            s = new WeaponStyle
            {
                Shots = new[] { $"g{(pattern == FirePattern.HomingSwarm ? 7 : 1)}_{f}" }, Scale = 0.56f, Spin = pattern == FirePattern.HomingSwarm ? 700f : 0f, Tail = Kin[f].tail == Rib.Staff ? Rib.Taper : Kin[f].tail,
                A = Kin[f].a, B = Kin[f].b, Width = 0.05f, Life = 0.16f, Drop = Kin[f].drop, Rate = 7f, Hit = KinHit[f], HitScale = 0.75f
            };
            return Cache[key] = s;
        }

        /// <summary>炸开后的小弹：沿用母弹的爆花和碎屑，个头减半。</summary>
        public WeaponStyle Shard
        {
            get
            {
                if (_shard != null) return _shard;
                _shard = new WeaponStyle
                {
                    Shots = new[] { Child ?? Shots[0] }, Scale = Scale * 0.56f, Spin = Child == "s4" || Child == "s5" || Child == "g2_4" ? 0f : 760f, Fly = Fly == Flight.Lob ? Flight.Skip : Flight.Straight, Amp = 0.35f, Freq = 0.26f,
                    Tail = Tail == Rib.Staff || Tail == Rib.Rings || Tail == Rib.Vine ? Rib.Taper : Tail, A = A, B = B, Width = Mathf.Min(0.05f, Width * 0.6f), Life = 0.14f, Drop = Drop, Rate = Rate * 0.4f, Hit = Hit, HitScale = Mathf.Min(0.7f, HitScale * 0.6f)
                };
                return _shard;
            }
        }
        private WeaponStyle _shard;
    }
}
