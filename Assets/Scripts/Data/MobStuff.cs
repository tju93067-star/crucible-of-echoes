using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>每种怪是什么做的：决定打上去的声音、碎掉的声音和留在地上的印子。</summary>
    public static class MobStuff
    {
        // 每层十二只，顺序和图鉴一致。M 金属 S 石 F 皮肉 G 黏液 I 冰 P 纸 W 木 C 晶玻璃 E 灵体
        private static readonly string[] Of12 =
        {
            "MSMMFMGEWWWM", "FFGFFMGGSWFG", "PPSWESGPSWWP", "SFSSFSGESWSC", "MMMFFMGEWWWC",
            "FMMFFMGFFMWF", "FIIIFWGPCIFF", "MMMCFMEESMCE", "MMMFFMSESSSE", "MMMMFMGESCSE"
        };

        public static char Of(MonsterDefinition def) => Of12[(int)def.Chamber][(def.Id - 1) % 12];

        /// <summary>倒下时在地上留什么。</summary>
        public static void Mark(MonsterDefinition def, Vector2 foot, float size)
        {
            Color ink = Color.Lerp(new Color(0.10f, 0.07f, 0.12f), def.BodyColor, 0.18f);
            switch (Of(def))
            {
                case 'M': case 'W': case 'E': FloorScars.Stain("soot", foot, 1.7f * size, A(ink, 0.42f)); break;
                case 'S': FloorScars.Stain("crack", foot, 1.9f * size, A(ink, 0.55f)); break;
                case 'I': case 'C': FloorScars.Stain("shard", foot, 1.7f * size, new Color(0.62f, 0.78f, 0.88f, 0.34f)); break;
                default: FloorScars.Stain("splat", foot, 1.8f * size, A(Color.Lerp(ink, def.BodyColor, 0.34f), 0.50f)); break;
            }
        }

        private static Color A(Color c, float a) { c.a = a; return c; }
    }
}
