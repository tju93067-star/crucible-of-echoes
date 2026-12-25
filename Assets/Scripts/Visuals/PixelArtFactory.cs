using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 高精度 2D 像素美术精灵工厂（对标《挺进枪牢》精细Chibi像素画质，28~32 PPU，FilterMode.Point）。
    /// 包含：
    /// • 36x36 精细五官主角（清晰灵动大眼+高光瞳孔+眉毛+鼻影+嘴巴表情+发型刘海+10职业专属冠饰+双手+靴子+衣摆褶皱）
    /// • 6帧 360° 屈体空翻滚动画帧（起跳曲腿 -> 团身翻滚旋转 -> 落地缓冲）+ 翻滚烟尘粒子
    /// • 36x36 精细解剖结构怪物精灵（彻底杜绝几何三角块，具备头甲、怒目獠牙、肢体利爪、武器与层次阴影）
    /// • 64x64 恢弘巨型司炉 Boss 精灵 + 44x44 商店掌柜 NPC（眼镜/算盘/胡须/商帽）+ 铺面地毯/长柜台/铁闸门
    /// </summary>
    public static class PixelArtFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static Sprite _whitePixel;

        public static Sprite GetWhitePixel()
        {
            if (_whitePixel != null) return _whitePixel;
            Texture2D tex = NewTex(2, 2);
            FillRect(tex, 0, 0, 2, 2, Color.white);
            _whitePixel = FinalizeSprite(tex, 2f, refine: false);
            return _whitePixel;
        }

        public static Sprite GetShadowOvalSprite()
        {
            const string key = "actor_shadow_oval";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;
            Texture2D tex = NewTex(24, 10);
            DrawEllipse(tex, 12, 5, 9, 3, new Color(0f, 0f, 0f, 0.38f));
            DrawEllipse(tex, 12, 5, 6, 2, new Color(0f, 0f, 0f, 0.52f));
            s = FinalizeSprite(tex, 24f, refine: false);
            Cache[key] = s;
            return s;
        }

        // =====================================================================
        // 1. 36x36 高精细五官主角精灵 (4帧步行/呼吸 + 眨眼/射击表情 + 6帧翻滚动画)
        // =====================================================================
        public static Sprite GetDiverSprite(int classId, Color cloak, Color scarf, int animFrame, int rollFrame = -1, bool shooting = false)
        {
            Sprite drawn = HeroArt.Body(classId, animFrame, rollFrame, shooting);
            if (drawn != null) return drawn;

            string key = $"diver_hd_{classId}_{animFrame}_{rollFrame}_{(shooting ? 1 : 0)}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            if (rollFrame >= 0)
            {
                s = BuildDiverDodgeRollSprite(classId, cloak, scarf, rollFrame);
                Cache[key] = s;
                return s;
            }

            Texture2D tex = NewTex(36, 36);
            Color outline = new Color(0.06f, 0.05f, 0.09f, 1f);
            Color skin = new Color(0.98f, 0.85f, 0.73f, 1f);
            Color skinShade = new Color(0.86f, 0.68f, 0.55f, 1f);
            Color blush = new Color(0.96f, 0.58f, 0.56f, 1f);
            Color cloakMid = cloak;
            Color cloakDark = Color.Lerp(cloak, new Color(0.05f, 0.03f, 0.12f), 0.42f);
            Color cloakLight = Color.Lerp(cloak, Color.white, 0.25f);
            Color scarfLight = Color.Lerp(scarf, Color.white, 0.32f);
            Color scarfDark = Color.Lerp(scarf, Color.black, 0.32f);
            Color bootLeather = new Color(0.26f, 0.18f, 0.15f, 1f);
            Color bootHighlight = new Color(0.45f, 0.33f, 0.26f, 1f);
            Color goldBuckle = new Color(0.98f, 0.82f, 0.30f, 1f);

            Color hairCol = (classId % 5) switch
            {
                0 => new Color(0.22f, 0.17f, 0.18f), // 墨黑短发
                1 => new Color(0.88f, 0.86f, 0.96f), // 银白星发
                2 => new Color(0.62f, 0.32f, 0.18f), // 栗棕长发
                3 => new Color(0.16f, 0.24f, 0.36f), // 苍青束发
                _ => new Color(0.92f, 0.74f, 0.34f)  // 金色碎发
            };
            Color hairShade = Color.Lerp(hairCol, Color.black, 0.35f);

            int bob = (animFrame % 2 == 1) ? 1 : 0;
            int stride = animFrame switch { 1 => 2, 3 => -2, _ => 0 };

            // 1) 双靴与步态动画
            DrawOutlinedBox(tex, 11 + stride, 2, 5, 5, bootLeather, outline);
            FillRect(tex, 12 + stride, 5, 2, 1, bootHighlight);
            DrawOutlinedBox(tex, 20 - stride, 2, 5, 5, bootLeather, outline);
            FillRect(tex, 21 - stride, 5, 2, 1, bootHighlight);

            // 2) 飘动后披风下摆
            DrawOutlinedBox(tex, 8, 6 + bob, 20, 9, cloakDark, outline);

            // 3) 躯干风衣、褶皱阴影与金扣腰带
            DrawOutlinedBox(tex, 10, 6 + bob, 16, 11, cloakMid, outline);
            FillRect(tex, 11, 7 + bob, 4, 9, cloakDark);
            FillRect(tex, 21, 8 + bob, 4, 8, cloakLight);
            // 腰带与金属扣
            FillRect(tex, 11, 9 + bob, 14, 2, bootLeather);
            FillRect(tex, 17, 9 + bob, 3, 2, goldBuckle);

            // 4) 左右双手（带肤色小手掌与袖口，极其灵动！）
            DrawOutlinedBox(tex, 7, 9 + bob - (stride / 2), 4, 5, cloakDark, outline);
            FillRect(tex, 8, 9 + bob - (stride / 2), 2, 2, skin);
            DrawOutlinedBox(tex, 25, 9 + bob + (stride / 2), 4, 5, cloakMid, outline);
            FillRect(tex, 26, 9 + bob + (stride / 2), 2, 2, skin);

            // 5) 飘逸围巾与飘带
            DrawOutlinedBox(tex, 9, 14 + bob, 18, 4, scarf, outline);
            FillRect(tex, 10, 16 + bob, 15, 1, scarfLight);
            DrawOutlinedBox(tex, 4, 13 + bob + (animFrame % 2), 6, 4, scarfDark, outline);
            FillRect(tex, 5, 15 + bob + (animFrame % 2), 4, 1, scarf);

            // 6) 大比例精致 Chibi 头部与五官 (14x13 脸部画布：清晰眉毛、大眼白+深瞳+高光、小鼻子、嘴巴/微笑/咬牙表情！)
            bool isRobot = classId == 5;
            Color faceMain = isRobot ? new Color(0.22f, 0.28f, 0.36f) : skin;
            Color faceShadow = isRobot ? new Color(0.14f, 0.18f, 0.25f) : skinShade;

            DrawOutlinedBox(tex, 10, 17 + bob, 16, 13, faceMain, outline);
            // 下巴与左脸立体阴影 + 耳朵
            FillRect(tex, 11, 18 + bob, 14, 1, faceShadow);
            FillRect(tex, 11, 18 + bob, 2, 9, faceShadow);
            FillRect(tex, 9, 21 + bob, 2, 3, faceShadow);
            FillRect(tex, 25, 21 + bob, 2, 3, faceMain);

            if (!isRobot)
            {
                // 脸颊红晕
                FillRect(tex, 12, 20 + bob, 2, 1, blush);
                FillRect(tex, 23, 20 + bob, 2, 1, blush);

                // 灵动双眼 (3x3 大眼：眼白 + 深色虹膜 + 亮白高光点！)
                // 左眼
                FillRect(tex, 13, 21 + bob, 3, 3, Color.white);
                FillRect(tex, 14, 21 + bob, 2, 3, outline);
                tex.SetPixel(14, 23 + bob, Color.white); // 眼神高光！
                // 右眼
                FillRect(tex, 21, 21 + bob, 3, 3, Color.white);
                FillRect(tex, 22, 21 + bob, 2, 3, outline);
                tex.SetPixel(22, 23 + bob, Color.white); // 眼神高光！

                // 眉毛（射击时呈凌厉战斗挑眉，平时自然舒展）
                if (shooting)
                {
                    FillRect(tex, 13, 25 + bob, 2, 1, outline);
                    tex.SetPixel(15, 24 + bob, outline);
                    tex.SetPixel(21, 24 + bob, outline);
                    FillRect(tex, 22, 25 + bob, 2, 1, outline);
                }
                else
                {
                    FillRect(tex, 13, 25 + bob, 3, 1, hairShade);
                    FillRect(tex, 21, 25 + bob, 3, 1, hairShade);
                }

                // 精致小鼻梁鼻尖阴影 (中心偏右1px立体鼻尖)
                tex.SetPixel(18, 21 + bob, skinShade);
                tex.SetPixel(18, 20 + bob, Color.Lerp(skinShade, outline, 0.35f));

                // 清晰嘴巴表情（老饕带小八字胡，射击时张口战吼，平时自信浅笑！）
                if (classId == 7)
                {
                    // 厨神老饕标志性翘胡子 + 豪爽笑容
                    FillRect(tex, 15, 19 + bob, 3, 1, hairCol);
                    FillRect(tex, 19, 19 + bob, 3, 1, hairCol);
                    FillRect(tex, 17, 18 + bob, 3, 1, new Color(0.75f, 0.28f, 0.28f));
                }
                else if (shooting)
                {
                    // 战斗张口表情
                    FillRect(tex, 17, 19 + bob, 3, 2, new Color(0.55f, 0.16f, 0.22f));
                    tex.SetPixel(18, 20 + bob, Color.white); // 小虎牙高光
                }
                else
                {
                    // 灵动微笑嘴角
                    FillRect(tex, 17, 19 + bob, 3, 1, new Color(0.62f, 0.28f, 0.28f));
                    tex.SetPixel(16, 20 + bob, new Color(0.62f, 0.28f, 0.28f));
                }

                // 额前刘海与鬓角发丝
                FillRect(tex, 11, 27 + bob, 14, 3, hairCol);
                FillRect(tex, 11, 24 + bob, 2, 4, hairShade);
                FillRect(tex, 24, 24 + bob, 2, 4, hairCol);
                tex.SetPixel(15, 26 + bob, hairCol);
                tex.SetPixel(19, 26 + bob, hairShade);
            }
            else
            {
                // 5号磁枢机兵：超酷发光战术面甲双目 + 呼吸格栅嘴
                FillRect(tex, 12, 21 + bob, 12, 4, outline);
                FillRect(tex, 13, 22 + bob, 4, 2, new Color(0.35f, 1f, 0.85f));
                FillRect(tex, 20, 22 + bob, 4, 2, new Color(0.35f, 1f, 0.85f));
                tex.SetPixel(14, 23 + bob, Color.white);
                tex.SetPixel(21, 23 + bob, Color.white);
                for (int mx = 15; mx <= 21; mx += 2)
                    FillRect(tex, mx, 19 + bob, 1, 2, new Color(0.45f, 0.9f, 1f));
            }

            // 7) 10大职业辨识度拉满的专属头饰/礼帽/护目镜
            DrawHeroHeadgear(tex, classId, bob, cloakMid, cloakDark, scarfLight, goldBuckle, outline);

            s = FinalizeSprite(tex, 26f);
            Cache[key] = s;
            return s;
        }

        private static void DrawHeroHeadgear(Texture2D tex, int classId, int bob, Color cMain, Color cDark, Color accent, Color gold, Color outline)
        {
            switch (classId)
            {
                case 0: // 烬川：锻工防风护目镜发带
                    FillRect(tex, 10, 27 + bob, 16, 3, cDark);
                    DrawOutlinedBox(tex, 12, 27 + bob, 5, 4, new Color(0.35f, 0.88f, 1f), outline);
                    DrawOutlinedBox(tex, 19, 27 + bob, 5, 4, new Color(0.35f, 0.88f, 1f), outline);
                    tex.SetPixel(14, 29 + bob, Color.white);
                    tex.SetPixel(21, 29 + bob, Color.white);
                    break;
                case 1: // 璇玑：星轨双月发簪与星冠
                    DrawOutlinedBox(tex, 14, 29 + bob, 8, 4, cMain, outline);
                    FillRect(tex, 17, 30 + bob, 2, 2, gold);
                    FillRect(tex, 9, 29 + bob, 3, 4, accent);
                    FillRect(tex, 24, 29 + bob, 3, 4, accent);
                    break;
                case 2: // 商羽：游吟诗人宽檐羽帽
                    DrawOutlinedBox(tex, 7, 28 + bob, 22, 3, cDark, outline);
                    DrawOutlinedBox(tex, 11, 30 + bob, 14, 4, cMain, outline);
                    FillRect(tex, 24, 30 + bob, 4, 5, accent);
                    break;
                case 3: // 青砚：书生高冠发髻与玉簪
                    DrawOutlinedBox(tex, 14, 29 + bob, 8, 6, cDark, outline);
                    FillRect(tex, 11, 31 + bob, 14, 2, accent);
                    break;
                case 4: // 白芷：炼金兜帽与草药护耳
                    DrawOutlinedBox(tex, 9, 28 + bob, 18, 6, cMain, outline);
                    FillRect(tex, 12, 29 + bob, 12, 2, accent);
                    break;
                case 5: // 零号机兵：双极电磁天线角
                    FillRect(tex, 10, 29 + bob, 2, 6, gold);
                    FillRect(tex, 24, 29 + bob, 2, 6, gold);
                    FillRect(tex, 15, 29 + bob, 6, 3, accent);
                    break;
                case 6: // 蕈歌：斑点大蘑菇巫师帽
                    DrawOutlinedBox(tex, 6, 28 + bob, 24, 5, cMain, outline);
                    DrawOutlinedBox(tex, 11, 32 + bob, 14, 4, cMain, outline);
                    FillRect(tex, 10, 30 + bob, 3, 2, Color.white);
                    FillRect(tex, 21, 30 + bob, 3, 2, Color.white);
                    FillRect(tex, 16, 33 + bob, 2, 2, accent);
                    break;
                case 7: // 老饕：高耸洁白厨神高帽
                    DrawOutlinedBox(tex, 11, 28 + bob, 14, 8, Color.white, outline);
                    FillRect(tex, 12, 29 + bob, 12, 2, accent);
                    break;
                case 8: // 逆晷：蒸汽朋克钟表高礼帽 + 单片眼镜框
                    DrawOutlinedBox(tex, 8, 28 + bob, 20, 3, cDark, outline);
                    DrawOutlinedBox(tex, 12, 30 + bob, 12, 6, cDark, outline);
                    FillRect(tex, 13, 31 + bob, 10, 2, gold);
                    DrawOutlinedBox(tex, 20, 20 + bob, 5, 5, new Color(0.4f, 0.9f, 1f, 0.5f), gold);
                    break;
                default: // 万象：悬浮曜星圣冕
                    FillRect(tex, 11, 31 + bob, 3, 4, gold);
                    FillRect(tex, 16, 32 + bob, 4, 4, accent);
                    FillRect(tex, 22, 31 + bob, 3, 4, gold);
                    break;
            }
        }

        /// <summary>
        /// 6帧真·挺进枪牢式屈体翻滚像素动画（0起跳蹬地 -> 1前扑收颌 -> 2/3空中360°团身滚转衣摆飞旋 -> 4舒展准备触地 -> 5微蹲卸力缓冲）。
        /// </summary>
        private static Sprite BuildDiverDodgeRollSprite(int classId, Color cloak, Color scarf, int rollFrame)
        {
            Texture2D tex = NewTex(36, 36);
            Color outline = new Color(0.06f, 0.05f, 0.09f, 1f);
            Color cloakDark = Color.Lerp(cloak, Color.black, 0.38f);
            Color cloakLight = Color.Lerp(cloak, Color.white, 0.28f);
            Color skin = new Color(0.98f, 0.85f, 0.73f, 1f);
            Color boot = new Color(0.26f, 0.18f, 0.15f, 1f);

            int f = Mathf.Clamp(rollFrame, 0, 5);
            if (f == 0 || f == 5)
            {
                // 起跳蓄力 / 落地微蹲卸力姿态（压低重心、宽幅下蹲、眼神专注）
                DrawOutlinedBox(tex, 9, 3, 6, 4, boot, outline);
                DrawOutlinedBox(tex, 21, 3, 6, 4, boot, outline);
                DrawOutlinedBox(tex, 8, 6, 20, 9, cloak, outline);
                FillRect(tex, 9, 7, 6, 7, cloakDark);
                DrawOutlinedBox(tex, 8, 13, 20, 3, scarf, outline);
                DrawOutlinedBox(tex, 11, 15, 15, 11, skin, outline);
                FillRect(tex, 14, 19, 2, 2, outline);
                FillRect(tex, 22, 19, 2, 2, outline);
                FillRect(tex, 11, 23, 15, 4, cloakDark);
            }
            else
            {
                // 空中团身高速滚转球体（每帧90°旋转披风亮面、围巾弧线、靴子与头部位置，形成丝滑翻滚视觉！）
                DrawCircle(tex, 18, 18, 12, outline);
                DrawCircle(tex, 18, 18, 10, cloakDark);
                DrawCircle(tex, 18, 18, 8, cloak);

                float angle = (f - 1) * 90f * Mathf.Deg2Rad;
                int hx = 18 + Mathf.RoundToInt(Mathf.Cos(angle) * 5f);
                int hy = 18 + Mathf.RoundToInt(Mathf.Sin(angle) * 5f);
                int bx = 18 - Mathf.RoundToInt(Mathf.Cos(angle) * 7f);
                int by = 18 - Mathf.RoundToInt(Mathf.Sin(angle) * 7f);

                // 滚动中的头部/脸庞闪现
                DrawCircle(tex, hx, hy, 4, skin);
                tex.SetPixel(hx + 1, hy, outline);

                // 翻飞的双靴剪影
                DrawOutlinedBox(tex, bx - 2, by - 2, 5, 4, boot, outline);

                // 旋转残影围巾旋风弧线
                int sx = 18 + Mathf.RoundToInt(Mathf.Cos(angle + 1.6f) * 8f);
                int sy = 18 + Mathf.RoundToInt(Mathf.Sin(angle + 1.6f) * 8f);
                DrawCircle(tex, sx, sy, 3, scarf);
                DrawCircle(tex, 18 - (sx - 18), 18 - (sy - 18), 2, cloakLight);
            }

            return FinalizeSprite(tex, 26f);
        }

        public static Sprite GetMuzzleFlashSprite()
        {
            Sprite drawn = HeroArt.Load("Weapons/fx_muzzle");
            if (drawn != null) return drawn;
            const string key = "fx_muzzle_flash";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;
            Texture2D tex = NewTex(16, 16);
            Color outer = new Color(1f, 0.65f, 0.18f, 0.95f);
            DrawCircle(tex, 6, 8, 5, outer);
            FillRect(tex, 6, 6, 8, 4, outer);
            FillRect(tex, 8, 7, 6, 2, Color.white);
            DrawCircle(tex, 6, 8, 3, Color.white);
            s = FinalizeSprite(tex, 24f, new Vector2(0.15f, 0.5f), refine: false);
            Cache[key] = s;
            return s;
        }

        public static Sprite GetWeaponSprite(WeaponDefinition def) => GunArt.Get(def.Id);
        public static Sprite GetChestSprite(RarityTier tier, bool opened) => ShotArt.Get("chest" + (int)tier + (opened ? "o" : "c"))[0];
        public static Sprite GetHudIconSprite(string kind) => ShotArt.Get("hud_" + kind)[0];
        public static Sprite GetRelicSprite(RelicDefinition def) => ShotArt.Get("r" + def.Id)[0];

        // =====================================================================
        // 3. 36x36 高精细解剖结构怪物精灵 (8大具象造型，怒目獠牙/甲胄/四肢齐全，零三角块！)
        // =====================================================================
        public static Sprite GetMonsterSprite(MonsterDefinition def, int frame)
        {
            string key = $"mob_hd_{def.Id}_{frame}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            Texture2D tex = NewTex(36, 36);
            Color outline = new Color(0.05f, 0.04f, 0.08f, 1f);
            Color body = def.BodyColor;
            Color dark = Color.Lerp(body, Color.black, 0.42f);
            Color light = Color.Lerp(body, Color.white, 0.28f);
            Color core = Color.Lerp(def.EyeOrCoreColor, Color.white, 0.22f);
            int bob = frame % 2;
            int step = frame % 2 == 1 ? 2 : -1;
            int shape = def.SpriteShapeType % 8;

            switch (shape)
            {
                case 0: // 发条重甲机兵（双腿战靴+齿轮胸甲+双臂铆钉锤+独眼怒视面甲+头顶蒸汽烟囱）
                    DrawOutlinedBox(tex, 10 + step, 2, 5, 6, dark, outline);
                    DrawOutlinedBox(tex, 21 - step, 2, 5, 6, dark, outline);
                    DrawOutlinedBox(tex, 8, 7 + bob, 20, 15, body, outline);
                    FillRect(tex, 9, 8 + bob, 5, 13, dark);
                    FillRect(tex, 15, 11 + bob, 6, 6, core); // 胸口炉芯
                    DrawOutlinedBox(tex, 4, 10 + bob, 5, 9, dark, outline);
                    DrawOutlinedBox(tex, 27, 10 + bob, 5, 9, body, outline);
                    DrawOutlinedBox(tex, 10, 21 + bob, 16, 10, light, outline);
                    FillRect(tex, 12, 24 + bob, 12, 4, outline); // 面甲眼槽
                    FillRect(tex, 14, 25 + bob, 3, 2, core);
                    FillRect(tex, 20, 25 + bob, 3, 2, core);
                    tex.SetPixel(15, 26 + bob, Color.white);
                    tex.SetPixel(21, 26 + bob, Color.white);
                    DrawOutlinedBox(tex, 16, 30 + bob, 4, 5, dark, outline);
                    break;

                case 1: // 深渊浮空魔眼观测者（触须下摆+骨质外环+硕大充血瞳孔+双侧浮游晶翼）
                    for (int t = 0; t < 4; t++)
                        DrawOutlinedBox(tex, 10 + t * 5, 3 + ((t + frame) % 2) * 2, 3, 7, dark, outline);
                    DrawOutlinedBox(tex, 3, 14 + bob, 6, 10, core, outline);
                    DrawOutlinedBox(tex, 27, 14 + bob, 6, 10, core, outline);
                    DrawCircle(tex, 18, 19 + bob, 11, outline);
                    DrawCircle(tex, 18, 19 + bob, 9, body);
                    DrawCircle(tex, 18, 19 + bob, 6, Color.white);
                    DrawCircle(tex, 18, 19 + bob, 3, core);
                    DrawCircle(tex, 18, 19 + bob, 1, outline);
                    FillRect(tex, 16, 21 + bob, 2, 2, Color.white);
                    break;

                case 2: // 狂草画妖 / 咒术祭司（兜帽巫师袍+清晰骷髅/符箓面孔+发光双目+双手持法珠，彻底告别三角块！）
                    DrawOutlinedBox(tex, 10, 3, 16, 13, dark, outline);
                    DrawOutlinedBox(tex, 12, 5 + bob, 12, 12, body, outline);
                    // 双袖与悬浮法珠
                    DrawOutlinedBox(tex, 5, 11 + bob, 7, 6, body, outline);
                    DrawOutlinedBox(tex, 24, 11 + bob, 7, 6, body, outline);
                    DrawCircle(tex, 6, 18 + bob, 3, core);
                    // 兜帽与精雕面孔
                    DrawOutlinedBox(tex, 10, 17 + bob, 16, 13, body, outline);
                    DrawOutlinedBox(tex, 13, 18 + bob, 10, 9, new Color(0.92f, 0.90f, 0.85f), outline);
                    FillRect(tex, 14, 22 + bob, 3, 2, outline);
                    FillRect(tex, 19, 22 + bob, 3, 2, outline);
                    tex.SetPixel(15, 22 + bob, core);
                    tex.SetPixel(20, 22 + bob, core);
                    FillRect(tex, 15, 19 + bob, 6, 1, outline); // 诡异裂口嘴
                    DrawOutlinedBox(tex, 13, 29 + bob, 10, 5, dark, outline);
                    break;

                case 3: // 变异毒蕈兽（粗壮菌柄双足+呆萌凶狠五官+硕大荧光斑点伞盖）
                    DrawOutlinedBox(tex, 12 + step, 2, 5, 5, dark, outline);
                    DrawOutlinedBox(tex, 19 - step, 2, 5, 5, dark, outline);
                    DrawOutlinedBox(tex, 11, 6 + bob, 14, 12, new Color(0.92f, 0.86f, 0.76f), outline);
                    // 怒目与锯齿嘴
                    FillRect(tex, 13, 12 + bob, 3, 3, outline);
                    FillRect(tex, 20, 12 + bob, 3, 3, outline);
                    tex.SetPixel(14, 13 + bob, core);
                    tex.SetPixel(21, 13 + bob, core);
                    FillRect(tex, 15, 8 + bob, 6, 2, outline);
                    tex.SetPixel(16, 9 + bob, Color.white);
                    tex.SetPixel(19, 9 + bob, Color.white);
                    // 巨型斑点菌盖
                    DrawEllipse(tex, 18, 22 + bob, 14, 8, outline);
                    DrawEllipse(tex, 18, 22 + bob, 12, 6, body);
                    DrawCircle(tex, 12, 23 + bob, 2, core);
                    DrawCircle(tex, 23, 22 + bob, 3, light);
                    DrawCircle(tex, 18, 26 + bob, 2, Color.white);
                    break;

                case 4: // 黄金钟楼音律构装体（底座旋轮+雕花铜钟躯干+怒目表情+撞锤双臂）
                    DrawCircle(tex, 18, 5, 4, core);
                    DrawOutlinedBox(tex, 7, 7 + bob, 22, 5, core, outline);
                    DrawOutlinedBox(tex, 9, 11 + bob, 18, 16, body, outline);
                    FillRect(tex, 11, 12 + bob, 4, 14, light);
                    FillRect(tex, 13, 18 + bob, 3, 3, outline);
                    FillRect(tex, 20, 18 + bob, 3, 3, outline);
                    tex.SetPixel(14, 19 + bob, Color.white);
                    tex.SetPixel(21, 19 + bob, Color.white);
                    FillRect(tex, 15, 14 + bob, 6, 2, outline);
                    DrawOutlinedBox(tex, 14, 27 + bob, 8, 5, dark, outline);
                    break;

                case 5: // 重盾铁卫骑士（重装头盔+怒视红瞳+右手持钉锤+左手擎半身巨盾）
                    DrawOutlinedBox(tex, 10 + step, 2, 5, 5, dark, outline);
                    DrawOutlinedBox(tex, 19 - step, 2, 5, 5, dark, outline);
                    DrawOutlinedBox(tex, 9, 7 + bob, 16, 13, body, outline);
                    DrawOutlinedBox(tex, 10, 19 + bob, 14, 11, light, outline);
                    FillRect(tex, 12, 23 + bob, 10, 3, outline);
                    FillRect(tex, 14, 24 + bob, 2, 1, core);
                    FillRect(tex, 19, 24 + bob, 2, 1, core);
                    // 左侧钉锤
                    DrawOutlinedBox(tex, 4, 11 + bob, 5, 10, dark, outline);
                    // 右侧镶金塔盾
                    DrawOutlinedBox(tex, 23, 4 + bob, 10, 22, core, outline);
                    FillRect(tex, 25, 6 + bob, 6, 18, dark);
                    FillRect(tex, 27, 12 + bob, 2, 6, Color.white);
                    break;

                case 6: // 霜甲镰刀掠食螳螂（四足虫肢+复眼口器+双臂巨型发光冰镰）
                    DrawOutlinedBox(tex, 8 + step, 2, 4, 6, dark, outline);
                    DrawOutlinedBox(tex, 24 - step, 2, 4, 6, dark, outline);
                    DrawOutlinedBox(tex, 11, 7 + bob, 14, 12, body, outline);
                    DrawOutlinedBox(tex, 12, 18 + bob, 12, 10, light, outline);
                    DrawCircle(tex, 13, 24 + bob, 3, core);
                    DrawCircle(tex, 23, 24 + bob, 3, core);
                    tex.SetPixel(13, 25 + bob, Color.white);
                    tex.SetPixel(23, 25 + bob, Color.white);
                    // 左右锋利巨镰
                    DrawOutlinedBox(tex, 3, 12 + bob, 8, 12, core, outline);
                    DrawOutlinedBox(tex, 25, 12 + bob, 8, 12, core, outline);
                    break;

                default: // 獠牙拟态宝箱魔（箱体木纹金边+狰狞血盆大口上下利齿+邪异三眼+猩红长舌）
                    DrawOutlinedBox(tex, 5, 4 + bob, 26, 23, body, outline);
                    FillRect(tex, 6, 14 + bob, 24, 6, new Color(0.28f, 0.05f, 0.10f)); // 巨口深渊
                    for (int tx = 8; tx <= 26; tx += 4)
                    {
                        FillRect(tex, tx, 18 + bob, 2, 2, Color.white); // 上排尖牙
                        FillRect(tex, tx + 2, 14 + bob, 2, 2, Color.white); // 下排尖牙
                    }
                    DrawOutlinedBox(tex, 15, 10 + bob, 6, 6, new Color(0.95f, 0.22f, 0.35f), outline); // 猩红长舌
                    FillRect(tex, 9, 22 + bob, 4, 3, core);
                    FillRect(tex, 23, 22 + bob, 4, 3, core);
                    tex.SetPixel(11, 23 + bob, outline);
                    tex.SetPixel(24, 23 + bob, outline);
                    break;
            }

            s = FinalizeSprite(tex, 25f, smooth: true);
            Cache[key] = s;
            return s;
        }

        // =====================================================================
        // 4. 64x64 恢弘巨型司炉 Boss 像素精灵
        // =====================================================================
        public static Sprite GetBossSprite(BossDefinition boss, int frame, bool enraged)
        {
            string key = $"boss_hd_{boss.Id}_{frame}_{(enraged ? 1 : 0)}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            Texture2D tex = NewTex(64, 64);
            Color outline = new Color(0.04f, 0.03f, 0.07f, 1f);
            Color c1 = enraged ? Color.Lerp(boss.PrimaryColor, new Color(1f, 0.18f, 0.34f), 0.45f) : boss.PrimaryColor;
            Color c2 = enraged ? new Color(1f, 0.92f, 0.45f) : boss.SecondaryColor;
            Color dark = Color.Lerp(c1, Color.black, 0.45f);
            Color light = Color.Lerp(c1, Color.white, 0.28f);
            int bob = (frame % 2) * 2;

            // 背后神环与披风
            DrawCircle(tex, 32, 34 + bob, 25, outline);
            DrawCircle(tex, 32, 34 + bob, 23, dark);
            DrawOutlinedBox(tex, 14, 6, 36, 26, dark, outline);

            // 左右悬浮巨型肩铠与副炮臂膀
            DrawOutlinedBox(tex, 4, 20 + bob, 12, 22, c2, outline);
            FillRect(tex, 7, 24 + bob, 6, 14, c1);
            DrawOutlinedBox(tex, 48, 20 + bob, 12, 22, c2, outline);
            FillRect(tex, 51, 24 + bob, 6, 14, c1);

            // 核心重装胸甲与熔炉之心
            DrawOutlinedBox(tex, 16, 14 + bob, 32, 24, c1, outline);
            FillRect(tex, 18, 16 + bob, 8, 20, dark);
            FillRect(tex, 38, 16 + bob, 8, 20, light);
            DrawCircle(tex, 32, 25 + bob, 6, outline);
            DrawCircle(tex, 32, 25 + bob, 4, c2);
            DrawCircle(tex, 32, 25 + bob, 2, Color.white);

            // 司炉长威严头颅、怒目与皇冠角饰
            DrawOutlinedBox(tex, 20, 36 + bob, 24, 16, light, outline);
            FillRect(tex, 22, 41 + bob, 20, 5, outline);
            FillRect(tex, 24, 42 + bob, 5, 3, c2);
            FillRect(tex, 35, 42 + bob, 5, 3, c2);
            tex.SetPixel(26, 44 + bob, Color.white);
            tex.SetPixel(37, 44 + bob, Color.white);
            // 威严战盔护齿面罩
            for (int gx = 25; gx <= 39; gx += 3)
                FillRect(tex, gx, 37 + bob, 2, 3, outline);

            // 三重王冠尖峰
            DrawOutlinedBox(tex, 18, 50 + bob, 6, 10, c2, outline);
            DrawOutlinedBox(tex, 29, 52 + bob, 6, 11, Color.white, outline);
            DrawOutlinedBox(tex, 40, 50 + bob, 6, 10, c2, outline);

            s = FinalizeSprite(tex, 24f, smooth: true);
            Cache[key] = s;
            return s;
        }

        // =====================================================================
        // 5. 44x44 活灵活现的商店老板【墨商·万宝掌柜】与铺面设施精灵
        // =====================================================================
        public static Sprite GetShopkeeperSprite(int frame, bool angry)
        {
            string key = $"npc_shopkeeper_{frame}_{(angry ? 1 : 0)}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            Texture2D tex = NewTex(44, 44);
            Color outline = new Color(0.06f, 0.05f, 0.09f, 1f);
            Color robe = angry ? new Color(0.72f, 0.16f, 0.22f) : new Color(0.26f, 0.18f, 0.44f);
            Color robeTrim = new Color(0.96f, 0.78f, 0.26f);
            Color skin = new Color(0.96f, 0.82f, 0.68f);
            Color beard = new Color(0.88f, 0.88f, 0.92f);
            int bob = frame % 2;

            // 宽大富态锦缎商袍与金边腰带
            DrawOutlinedBox(tex, 10, 4, 24, 18, robe, outline);
            FillRect(tex, 19, 5, 6, 16, robeTrim);
            DrawOutlinedBox(tex, 6, 10 + bob, 7, 9, robe, outline);  // 左袖端金算盘
            DrawOutlinedBox(tex, 7, 12 + bob, 6, 5, robeTrim, outline);
            DrawOutlinedBox(tex, 31, 10 + bob, 7, 9, robe, outline); // 右袖提琉璃灯笼
            DrawCircle(tex, 35, 8 + bob, 3, new Color(1f, 0.85f, 0.35f));

            // 掌柜圆润笑脸、圆框金丝眼镜与白胡须
            DrawOutlinedBox(tex, 13, 21 + bob, 18, 13, skin, outline);
            // 花白长胡须
            DrawOutlinedBox(tex, 15, 17 + bob, 14, 6, beard, outline);
            // 金丝圆框眼镜 + 眯眯笑眼(发怒时变赤红怒目！)
            DrawOutlinedBox(tex, 15, 25 + bob, 6, 5, Color.white, robeTrim);
            DrawOutlinedBox(tex, 23, 25 + bob, 6, 5, Color.white, robeTrim);
            Color pupil = angry ? Color.red : outline;
            FillRect(tex, 17, 26 + bob, 2, 2, pupil);
            FillRect(tex, 25, 26 + bob, 2, 2, pupil);

            // 员外金玉商帽
            DrawOutlinedBox(tex, 11, 32 + bob, 22, 4, outline, outline);
            DrawOutlinedBox(tex, 14, 34 + bob, 16, 7, robe, outline);
            DrawCircle(tex, 22, 36 + bob, 2, new Color(0.25f, 0.95f, 0.68f)); // 帽正翡翠宝石

            s = FinalizeSprite(tex, 26f);
            Cache[key] = s;
            return s;
        }

        // =====================================================================
        // 5B. 主城圣所【万象裂口】专属 44x44 剧情 NPC、深渊阶梯、篝火、木人桩与陈设精灵
        // =====================================================================
        public static Sprite GetHubNpcSprite(string npcRole, int frame)
        {
            string key = $"hub_npc_{npcRole}_{frame}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            if (npcRole == "merchant")
                return GetShopkeeperSprite(frame, false);

            Texture2D tex = NewTex(44, 44);
            Color outline = new Color(0.06f, 0.05f, 0.09f, 1f);
            Color skin = new Color(0.96f, 0.83f, 0.70f, 1f);
            Color skinShade = new Color(0.84f, 0.67f, 0.54f, 1f);
            int bob = frame % 2;

            switch (npcRole)
            {
                case "blacksmith": // 神匠婆婆·赤锤：银白发髻、独眼护镜、赤铁皮围裙、右手高举烧红锻造铁锤
                    DrawOutlinedBox(tex, 12, 4, 20, 17, new Color(0.45f, 0.22f, 0.16f), outline);
                    FillRect(tex, 15, 5, 14, 14, new Color(0.28f, 0.16f, 0.13f)); // 铁匠皮围裙
                    FillRect(tex, 19, 10, 6, 6, new Color(1f, 0.55f, 0.18f));     // 炉火徽记
                    DrawOutlinedBox(tex, 7, 10 + bob, 6, 9, skinShade, outline);
                    DrawOutlinedBox(tex, 31, 11 + bob, 6, 9, skin, outline);
                    // 右手赤红锻锤
                    FillRect(tex, 34, 16 + bob, 2, 14, new Color(0.42f, 0.26f, 0.16f));
                    DrawOutlinedBox(tex, 30, 27 + bob, 10, 6, new Color(1f, 0.48f, 0.16f), outline);
                    // 慈祥又威严的面庞 + 银发丸子头 + 独眼放大镜
                    DrawOutlinedBox(tex, 14, 20 + bob, 16, 12, skin, outline);
                    DrawOutlinedBox(tex, 16, 24 + bob, 5, 4, new Color(0.4f, 0.92f, 1f), new Color(0.95f, 0.78f, 0.25f));
                    FillRect(tex, 24, 25 + bob, 3, 2, outline);
                    tex.SetPixel(25, 26 + bob, Color.white);
                    FillRect(tex, 19, 22 + bob, 5, 1, new Color(0.65f, 0.32f, 0.30f));
                    DrawOutlinedBox(tex, 13, 30 + bob, 18, 5, new Color(0.90f, 0.90f, 0.95f), outline);
                    DrawOutlinedBox(tex, 17, 34 + bob, 10, 6, new Color(0.90f, 0.90f, 0.95f), outline);
                    break;

                case "chronicler": // 盲眼史官·司马烬：苍青长袍、白绸蒙眼带、长须、怀抱发光竹简古卷
                    DrawOutlinedBox(tex, 11, 4, 22, 18, new Color(0.18f, 0.36f, 0.46f), outline);
                    FillRect(tex, 19, 5, 6, 16, new Color(0.75f, 0.86f, 0.92f));
                    DrawOutlinedBox(tex, 8, 10 + bob, 7, 9, new Color(0.15f, 0.30f, 0.40f), outline);
                    DrawOutlinedBox(tex, 29, 10 + bob, 7, 9, new Color(0.18f, 0.36f, 0.46f), outline);
                    DrawOutlinedBox(tex, 15, 11 + bob, 14, 5, new Color(0.95f, 0.84f, 0.48f), outline); // 发光古卷
                    DrawOutlinedBox(tex, 14, 21 + bob, 16, 13, skin, outline);
                    DrawOutlinedBox(tex, 17, 17 + bob, 10, 5, new Color(0.92f, 0.94f, 0.96f), outline); // 白须
                    FillRect(tex, 14, 26 + bob, 16, 4, new Color(0.94f, 0.96f, 1f)); // 灵视白绸蒙眼带
                    FillRect(tex, 19, 27 + bob, 6, 2, new Color(0.35f, 0.92f, 1f));  // 额心天眼符纹
                    DrawOutlinedBox(tex, 16, 33 + bob, 12, 7, new Color(0.16f, 0.24f, 0.32f), outline);
                    break;

                case "priestess": // 绯誓神官·夜阑：绯红金纹巫女袍、紫晶双眸、赤金彼岸冠、手持熵火法杖
                    DrawOutlinedBox(tex, 11, 4, 22, 18, new Color(0.68f, 0.14f, 0.26f), outline);
                    FillRect(tex, 18, 5, 8, 16, new Color(0.18f, 0.12f, 0.24f));
                    DrawOutlinedBox(tex, 8, 10 + bob, 6, 8, new Color(0.68f, 0.14f, 0.26f), outline);
                    DrawOutlinedBox(tex, 30, 10 + bob, 6, 8, new Color(0.68f, 0.14f, 0.26f), outline);
                    FillRect(tex, 35, 6, 2, 26, new Color(0.88f, 0.72f, 0.28f));
                    DrawCircle(tex, 36, 33 + bob, 4, new Color(0.85f, 0.32f, 1f));
                    DrawOutlinedBox(tex, 14, 21 + bob, 16, 12, skin, outline);
                    FillRect(tex, 16, 25 + bob, 3, 3, new Color(0.82f, 0.28f, 0.98f));
                    FillRect(tex, 25, 25 + bob, 3, 3, new Color(0.82f, 0.28f, 0.98f));
                    tex.SetPixel(17, 27 + bob, Color.white);
                    tex.SetPixel(26, 27 + bob, Color.white);
                    FillRect(tex, 20, 23 + bob, 4, 1, new Color(0.82f, 0.22f, 0.32f));
                    DrawOutlinedBox(tex, 12, 31 + bob, 20, 5, new Color(0.18f, 0.12f, 0.26f), outline);
                    FillRect(tex, 18, 34 + bob, 8, 5, new Color(1f, 0.82f, 0.28f));
                    break;

                case "veteran": // 迷途老兵·铁叔：战损披风、刀疤脸、刚毅眼神、背负巨剑
                    FillRect(tex, 8, 8, 4, 28, new Color(0.52f, 0.56f, 0.65f)); // 背后阔剑
                    DrawOutlinedBox(tex, 11, 4, 22, 18, new Color(0.28f, 0.34f, 0.42f), outline);
                    FillRect(tex, 13, 6, 18, 4, new Color(0.62f, 0.24f, 0.20f));
                    DrawOutlinedBox(tex, 14, 21 + bob, 16, 12, skin, outline);
                    FillRect(tex, 16, 25 + bob, 3, 2, outline);
                    FillRect(tex, 25, 25 + bob, 3, 2, outline);
                    tex.SetPixel(17, 26 + bob, Color.white);
                    tex.SetPixel(26, 26 + bob, Color.white);
                    // 左脸英勇战疤
                    FillRect(tex, 16, 23 + bob, 1, 5, new Color(0.75f, 0.32f, 0.30f));
                    FillRect(tex, 19, 22 + bob, 6, 1, outline);
                    FillRect(tex, 13, 31 + bob, 18, 4, new Color(0.32f, 0.26f, 0.22f));
                    break;

                default: // 守梯工匠·鲁机：工装背带裤、黄色工程安全盔与扳手
                    DrawOutlinedBox(tex, 12, 4, 20, 17, new Color(0.24f, 0.46f, 0.72f), outline);
                    FillRect(tex, 15, 5, 14, 10, new Color(0.82f, 0.58f, 0.20f));
                    DrawOutlinedBox(tex, 14, 20 + bob, 16, 12, skin, outline);
                    FillRect(tex, 16, 24 + bob, 3, 3, outline);
                    FillRect(tex, 25, 24 + bob, 3, 3, outline);
                    tex.SetPixel(17, 26 + bob, Color.white);
                    tex.SetPixel(26, 26 + bob, Color.white);
                    FillRect(tex, 19, 22 + bob, 6, 1, new Color(0.65f, 0.32f, 0.28f));
                    DrawOutlinedBox(tex, 12, 30 + bob, 20, 7, new Color(0.96f, 0.78f, 0.18f), outline);
                    DrawCircle(tex, 22, 33 + bob, 2, Color.white); // 矿灯盔
                    break;
            }

            s = FinalizeSprite(tex, 26f);
            Cache[key] = s;
            return s;
        }

        // =====================================================================
        // 6. 弹幕、地砖、墙壁、宝箱、道具与 9-Slice UI 图标精灵
        // =====================================================================
        private static Color Shift(Color c, float amount)
        {
            Color to = amount >= 0f ? new Color(1f, 0.94f, 0.86f) : new Color(0.05f, 0.02f, 0.10f);
            Color r = Color.Lerp(c, to, Mathf.Abs(amount));
            r.a = c.a;
            return r;
        }

        public static Sprite GetWallShadeSprite()
        {
            const string key = "wall_shade";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;
            Texture2D tex = NewTex(16, 16);
            for (int y = 0; y < 16; y++)
                FillRect(tex, 0, y, 16, 1, new Color(0.02f, 0.01f, 0.05f, 0.62f * Mathf.Pow(y / 15f, 1.6f)));
            s = FinalizeSprite(tex, 16f, refine: false);
            Cache[key] = s;
            return s;
        }

        public static Sprite GetUiFrameSprite(string styleKey, Color fill, Color outerBorder, Color innerBorder, Color cornerGem)
        {
            Sprite drawn = HeroArt.Load($"UI/ui_{styleKey}");
            if (drawn != null) return drawn;

            string key = $"uiframe_{styleKey}";
            if (Cache.TryGetValue(key, out Sprite s) && s != null) return s;

            const int size = 24;
            Texture2D tex = NewTex(size, size);
            FillRect(tex, 1, 1, size - 2, size - 2, outerBorder);
            FillRect(tex, 2, 2, size - 4, size - 4, innerBorder);
            FillRect(tex, 3, 3, size - 6, size - 6, fill);

            Color topHighlight = Color.Lerp(fill, Color.white, 0.10f);
            Color botShadow = Color.Lerp(fill, Color.black, 0.25f);
            FillRect(tex, 3, size - 5, size - 6, 2, topHighlight);
            FillRect(tex, 3, 3, size - 6, 2, botShadow);

            int[] cx = { 2, size - 4 };
            int[] cy = { 2, size - 4 };
            foreach (int x in cx)
                foreach (int y in cy)
                    FillRect(tex, x, y, 2, 2, cornerGem);

            tex.Apply(false, false);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
            Cache[key] = s;
            return s;
        }

        public static Texture2D GetCrosshairCursorTexture()
        {
            Texture2D tex = NewTex(24, 24);
            Color dark = new Color(0.05f, 0.05f, 0.08f, 0.95f);
            Color glow = new Color(1f, 0.88f, 0.32f, 1f);

            FillRect(tex, 10, 2, 4, 6, dark);
            FillRect(tex, 11, 3, 2, 4, glow);
            FillRect(tex, 10, 16, 4, 6, dark);
            FillRect(tex, 11, 17, 2, 4, glow);
            FillRect(tex, 2, 10, 6, 4, dark);
            FillRect(tex, 3, 11, 4, 2, glow);
            FillRect(tex, 16, 10, 6, 4, dark);
            FillRect(tex, 17, 11, 4, 2, glow);
            FillRect(tex, 10, 10, 4, 4, dark);
            FillRect(tex, 11, 11, 2, 2, Color.white);
            tex.Apply(false, false);
            return tex;
        }

        public static Color GetRarityColor(RarityTier tier)
        {
            return tier switch
            {
                RarityTier.D_Ash => new Color(0.68f, 0.54f, 0.42f),
                RarityTier.C_Cobalt => new Color(0.30f, 0.68f, 0.98f),
                RarityTier.B_Jade => new Color(0.26f, 0.90f, 0.52f),
                RarityTier.A_Crimson => new Color(0.96f, 0.28f, 0.36f),
                _ => new Color(0.82f, 0.42f, 1.00f)
            };
        }

        public static Color GetFamilyColor(WeaponFamily family)
        {
            return family switch
            {
                WeaponFamily.PyroClockwork => new Color(0.96f, 0.44f, 0.16f),
                WeaponFamily.AstralLoom => new Color(0.48f, 0.38f, 0.98f),
                WeaponFamily.HarmonicVox => new Color(0.98f, 0.78f, 0.24f),
                WeaponFamily.InkSpirit => new Color(0.25f, 0.86f, 0.78f),
                WeaponFamily.CryoAlchemy => new Color(0.36f, 0.84f, 1.00f),
                WeaponFamily.VoltRail => new Color(0.58f, 0.95f, 0.28f),
                WeaponFamily.MycoBiotic => new Color(0.72f, 0.34f, 0.82f),
                _ => new Color(0.96f, 0.38f, 0.56f)
            };
        }

        public static void GetChamberPalette(ChamberId chamber, out Color floor, out Color accent, out Color wall, out Color trim)
        {
            switch (chamber)
            {
                case ChamberId.AshenFoundry:
                    floor = new Color(0.20f, 0.17f, 0.18f); accent = new Color(0.40f, 0.25f, 0.18f);
                    wall = new Color(0.34f, 0.26f, 0.24f); trim = new Color(0.84f, 0.48f, 0.24f);
                    break;
                case ChamberId.SunkenSlagSewers:
                    floor = new Color(0.15f, 0.21f, 0.18f); accent = new Color(0.26f, 0.44f, 0.28f);
                    wall = new Color(0.24f, 0.33f, 0.27f); trim = new Color(0.48f, 0.82f, 0.38f);
                    break;
                case ChamberId.InkScriptorium:
                    floor = new Color(0.18f, 0.20f, 0.26f); accent = new Color(0.26f, 0.38f, 0.48f);
                    wall = new Color(0.28f, 0.32f, 0.42f); trim = new Color(0.45f, 0.82f, 0.86f);
                    break;
                case ChamberId.ForbiddenAbbey:
                    floor = new Color(0.22f, 0.15f, 0.20f); accent = new Color(0.45f, 0.22f, 0.30f);
                    wall = new Color(0.36f, 0.22f, 0.28f); trim = new Color(0.90f, 0.34f, 0.48f);
                    break;
                case ChamberId.ResonantBelfry:
                    floor = new Color(0.21f, 0.19f, 0.15f); accent = new Color(0.40f, 0.34f, 0.20f);
                    wall = new Color(0.36f, 0.31f, 0.22f); trim = new Color(0.94f, 0.78f, 0.32f);
                    break;
                case ChamberId.ClockworkRatVault:
                    floor = new Color(0.19f, 0.18f, 0.16f); accent = new Color(0.38f, 0.33f, 0.22f);
                    wall = new Color(0.32f, 0.29f, 0.24f); trim = new Color(0.78f, 0.68f, 0.34f);
                    break;
                case ChamberId.CryoMycelium:
                    floor = new Color(0.16f, 0.22f, 0.28f); accent = new Color(0.34f, 0.26f, 0.48f);
                    wall = new Color(0.26f, 0.36f, 0.46f); trim = new Color(0.50f, 0.90f, 1.00f);
                    break;
                case ChamberId.MagnetarObservatory:
                    floor = new Color(0.14f, 0.15f, 0.25f); accent = new Color(0.28f, 0.31f, 0.54f);
                    wall = new Color(0.23f, 0.26f, 0.44f); trim = new Color(0.66f, 0.56f, 1.00f);
                    break;
                case ChamberId.VoidAstralForge:
                    floor = new Color(0.12f, 0.11f, 0.19f); accent = new Color(0.30f, 0.18f, 0.46f);
                    wall = new Color(0.22f, 0.17f, 0.36f); trim = new Color(0.85f, 0.46f, 1.00f);
                    break;
                default:
                    floor = new Color(0.17f, 0.12f, 0.16f); accent = new Color(0.48f, 0.20f, 0.26f);
                    wall = new Color(0.30f, 0.18f, 0.24f); trim = new Color(1.00f, 0.58f, 0.26f);
                    break;
            }
        }

        private static void DrawOutlinedBox(Texture2D tex, int x, int y, int w, int h, Color fill, Color outline)
        {
            FillRect(tex, x, y, w, h, outline);
            if (w > 2 && h > 2)
                FillRect(tex, x + 1, y + 1, w - 2, h - 2, fill);
        }

        private static void DrawEllipse(Texture2D tex, int cx, int cy, int rx, int ry, Color col)
        {
            for (int dx = -rx; dx <= rx; dx++)
            {
                for (int dy = -ry; dy <= ry; dy++)
                {
                    float nx = dx / (float)Mathf.Max(1, rx);
                    float ny = dy / (float)Mathf.Max(1, ry);
                    if (nx * nx + ny * ny <= 1f)
                    {
                        int px = cx + dx;
                        int py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
                }
            }
        }

        private static Texture2D NewTex(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color[] px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            tex.SetPixels(px);
            return tex;
        }

        private static void FillRect(Texture2D tex, int x, int y, int w, int h, Color col)
        {
            int xMax = Mathf.Min(tex.width, x + w);
            int yMax = Mathf.Min(tex.height, y + h);
            int xMin = Mathf.Max(0, x);
            int yMin = Mathf.Max(0, y);
            for (int ix = xMin; ix < xMax; ix++)
                for (int iy = yMin; iy < yMax; iy++)
                    tex.SetPixel(ix, iy, col);
        }

        private static void DrawCircle(Texture2D tex, int cx, int cy, int r, Color col)
        {
            int r2 = r * r;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (dx * dx + dy * dy <= r2)
                    {
                        int px = cx + dx;
                        int py = cy + dy;
                        if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                            tex.SetPixel(px, py, col);
                    }
                }
            }
        }

        /// <summary>所有程序化像素图的统一出口。默认先精修，使像素密度和明暗与手绘主角一致。</summary>
        private static Sprite FinalizeSprite(Texture2D tex, float ppu, Vector2? pivot = null, bool refine = true, bool mute = true, bool smooth = false)
        {
            if (refine)
            {
                tex = RefinePixelArt(tex, mute);
                ppu *= 2f;
            }
            if (smooth)
            {
                tex = Enlarge(tex, 3);
                ppu *= 3f;
            }
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot ?? new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }

        /// <summary>会旋转、挤压的精灵用：像素放大后改双线性采样，移动时边缘不再一跳一跳。</summary>
        private static Texture2D Enlarge(Texture2D src, int k)
        {
            int w = src.width, h = src.height;
            Color32[] s = src.GetPixels32();
            var o = new Color32[w * k * h * k];
            for (int y = 0; y < h * k; y++)
                for (int x = 0, row = y / k * w, i = y * w * k; x < w * k; x++) o[i + x] = s[row + x / k];
            // 透明处填入轮廓墨色，避免双线性采样把边缘混成灰边
            for (int i = 0; i < o.Length; i++) if (o[i].a == 0) o[i] = new Color32(22, 17, 31, 0);
            var big = new Texture2D(w * k, h * k, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            big.SetPixels32(o);
            if (Application.isPlaying) Object.Destroy(src); else Object.DestroyImmediate(src);
            return big;
        }

        /// <summary>降低过高的饱和度与亮度，使旧素材落进版画的四色油墨范围。</summary>
        private static Color32 MuteInk(Color32 c)
        {
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            sat = sat > 0.55f ? 0.55f + (sat - 0.55f) * 0.45f : sat;
            val = val > 0.60f ? 0.60f + (val - 0.60f) * 0.55f : val;
            Color o = Color.HSVToRGB(hue, sat, val);
            o.a = c.a / 255f;
            return o;
        }

        /// <summary>Scale2x 平滑放大一倍，再套用与主角相同的版画规则：墨色轮廓、右下一整块硬边阴影、阴影边缘的刻刀排线、左上受光边。</summary>
        private static Texture2D RefinePixelArt(Texture2D src, bool mute)
        {
            int w = src.width, h = src.height, w2 = w * 2, h2 = h * 2;
            Color32[] s = src.GetPixels32();
            var big = new Color32[w2 * h2];
            Color32 At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? new Color32(0, 0, 0, 0) : s[y * w + x];
            bool Same(Color32 a, Color32 b) => (a.a == 0 && b.a == 0) || (a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a);

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 p = At(x, y), up = At(x, y + 1), dn = At(x, y - 1), lf = At(x - 1, y), rt = At(x + 1, y);
                    Color32 tl = p, tr = p, bl = p, br = p;
                    if (!Same(up, dn) && !Same(lf, rt))
                    {
                        if (Same(lf, up)) tl = lf;
                        if (Same(up, rt)) tr = rt;
                        if (Same(lf, dn)) bl = lf;
                        if (Same(dn, rt)) br = rt;
                    }
                    int i = y * 2 * w2 + x * 2;
                    big[i] = bl; big[i + 1] = br; big[i + w2] = tl; big[i + w2 + 1] = tr;
                }

            var dst = new Color32[big.Length];
            // 大面积的颜色压成版画油墨的沉色；只占一点点的亮色是眼睛、火光、宝石，保持原样
            var area = new Dictionary<int, int>();
            int opaque = 0;
            int KeyOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;
            foreach (Color32 c in big)
            {
                if (c.a < 40) continue;
                opaque++;
                area.TryGetValue(KeyOf(c), out int n);
                area[KeyOf(c)] = n + 1;
            }
            bool Edge(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w2 || y >= h2) return true;
                Color32 c = big[y * w2 + x];
                return c.a < 40 || c.r + c.g + c.b < 78;
            }
            int plane = Mathf.Clamp(Mathf.Min(w2, h2) / 16, 2, 4);
            // 往右下走 n 步内碰到轮廓，就落在背光面里
            bool InShade(int x, int y, int n)
            {
                for (int k = 1; k <= n; k++) if (Edge(x + k, y - (k * 3 + 2) / 4)) return true;
                return false;
            }
            for (int y = 0; y < h2; y++)
                for (int x = 0; x < w2; x++)
                {
                    int i = y * w2 + x;
                    Color32 c = big[i];
                    if (c.a < 40) { dst[i] = c; continue; }
                    if (c.r + c.g + c.b < 78) { dst[i] = new Color32(22, 17, 31, c.a); continue; }
                    float amount = Mathf.Lerp(-0.08f, 0.04f, y / (float)h2);
                    bool glow = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 225 && area[KeyOf(c)] < opaque * 0.03f;
                    if (mute && !glow) c = MuteInk(c);
                    if (!glow && InShade(x, y, plane)) amount -= 0.36f;
                    else if (!glow && (x + y) % 3 == 0 && InShade(x, y, plane * 2)) amount -= 0.30f;
                    else if (Edge(x, y + 1) || Edge(x - 1, y)) amount += 0.26f;
                    dst[i] = Shift(c, amount);
                }

            Texture2D big2 = NewTex(w2, h2);
            big2.SetPixels32(dst);
            // 完整性校验会在编辑模式下生成贴图，那里只能立即销毁
            if (Application.isPlaying) Object.Destroy(src);
            else Object.DestroyImmediate(src);
            return big2;
        }
    }
}
