using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>这一趟的经过，画成图标：走过的楼层、打倒的首领、带着的枪和圣物。收场页逐个弹出，暂停页一次显示。</summary>
    public static class RunSummary
    {
        public struct Step { public RectTransform Rt; public float Seconds, Pitch; public string Sfx; }

        private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

        public static RectTransform Hidden(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            RectTransform r = CrucibleUIBuilder.CreateRect(name, parent, Mid, Mid, Mid, pos, size);
            r.gameObject.SetActive(false);
            return r;
        }

        public static Image Icon(Transform p, Sprite s, Vector2 pos, Vector2 size) => CrucibleUIBuilder.CreateSpriteIcon("Icon", p, s, Mid, Mid, Mid, pos, size);

        public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject); }

        public static void ShowAll(List<Step> steps) { foreach (Step s in steps) s.Rt.gameObject.SetActive(true); }

        /// <summary>走过的每层一枚徽章，下面是在那层打倒的首领；fell 表示倒在最后一层。</summary>
        public static List<Step> Route(RectTransform host, GameManager gm, bool fell)
        {
            var steps = new List<Step>();
            int n = Mathf.Max(1, gm.RunRoute.Count);
            float gap = Mathf.Min(172f, 980f / n), size = Mathf.Min(104f, gap - 16f);
            Transform lines = CrucibleUIBuilder.CreateRect("Lines", host, Mid, Mid, Mid, new Vector2(0f, 44f), Vector2.zero);
            for (int i = 0; i < gm.RunRoute.Count; i++)
            {
                float x = (i - (n - 1) * 0.5f) * gap;
                if (i > 0)
                    for (int d = 0; d < 3; d++)
                    {
                        RectTransform dot = Hidden("Dot", lines, new Vector2(x - gap * 0.5f + (d - 1) * 13f, 0f), new Vector2(7f, 7f));
                        dot.gameObject.AddComponent<Image>().color = new Color(0.83f, 0.63f, 0.25f, 1f);
                        dot.localRotation = Quaternion.Euler(0f, 0f, 45f);
                        steps.Add(new Step { Rt = dot, Seconds = 0.03f });
                    }

                RectTransform node = Hidden("Node", host, new Vector2(x, 44f), new Vector2(size, size));
                Image badge = Icon(node, Resources.Load<Sprite>("UI/badge" + (int)gm.RunRoute[i]), Vector2.zero, new Vector2(size, size));
                if (fell && i == n - 1)
                {
                    badge.color = new Color(0.46f, 0.42f, 0.56f);
                    Icon(node, PixelArtFactory.GetHudIconSprite("curse"), new Vector2(size * 0.36f, -size * 0.32f), Vector2.one * size * 0.56f);
                }
                steps.Add(new Step { Rt = node, Seconds = 0.13f, Sfx = "pickup", Pitch = 0.85f + i * 0.08f });

                int k = 0, total = 0;
                foreach (var b in gm.RunBosses) if (b.Stop == i) total++;
                foreach (var b in gm.RunBosses)
                {
                    Sprite head = b.Stop == i ? BossRig.Face(b.Id) : null;
                    if (head == null) continue;
                    RectTransform face = Hidden("Boss", host, new Vector2(x + (k - (total - 1) * 0.5f) * Mathf.Min(62f, gap / total), -52f), new Vector2(62f, 62f));
                    Icon(face, head, Vector2.zero, new Vector2(62f, 62f));
                    steps.Add(new Step { Rt = face, Seconds = 0.07f });
                    k++;
                }
            }
            return steps;
        }

        /// <summary>这一趟烙上的炉印，一排小卡面。</summary>
        public static List<Step> Seals(RectTransform host, float y, float height)
        {
            var steps = new List<Step>();
            int n = Marks.Owned.Count;
            float w = height * 0.75f, gap = Mathf.Min(w + 12f, 1040f / Mathf.Max(1, n));
            for (int i = 0; i < n; i++)
            {
                MarkDefinition d = Marks.Owned[i];
                RectTransform r = Hidden("Seal", host, new Vector2((i - (n - 1) * 0.5f) * gap, y), new Vector2(w, height));
                Image trim = r.gameObject.AddComponent<Image>();
                trim.color = MarkPicker.SuitColor(d.Suit);
                trim.raycastTarget = false;
                RawImage art = CrucibleUIBuilder.StretchRect("Art", r, 2f, 2f, 2f, 2f).gameObject.AddComponent<RawImage>();
                art.texture = MarkPicker.Picture(d);
                art.raycastTarget = false;
                steps.Add(new Step { Rt = r, Seconds = 0.06f, Sfx = "pickup", Pitch = 0.9f + i * 0.05f });
            }
            return steps;
        }

        public static List<Step> Loot(RectTransform host, PlayerController p)
        {
            var steps = new List<Step>();
            int guns = Mathf.Min(8, p.Arsenal.Count);
            for (int i = 0; i < guns; i++)
            {
                RectTransform box = Hidden("Gun", host, new Vector2((i - (guns - 1) * 0.5f) * 132f, 48f), new Vector2(122f, 76f));
                Image frame = CrucibleUIBuilder.CreateSlicedPanel("Frame", box, CrucibleUIBuilder.FrameHudGlass, Mid, Mid, Mid, Vector2.zero, new Vector2(122f, 76f));
                Icon(frame.transform, PixelArtFactory.GetWeaponSprite(p.Arsenal[i].Def), Vector2.zero, new Vector2(98f, 54f));
                steps.Add(new Step { Rt = box, Seconds = 0.08f, Sfx = "pickup", Pitch = 1.2f + i * 0.05f });
            }

            const int perRow = 17;
            int all = p.PassiveRelics.Count, n = Mathf.Min(perRow, all);
            for (int i = 0; i < n; i++)
            {
                RectTransform r = Hidden("Relic", host, new Vector2((i - (n - 1) * 0.5f) * 60f, -44f), new Vector2(56f, 56f));
                if (i == perRow - 1 && all > perRow)
                    CrucibleUIBuilder.CreateText("More", r, $"+{all - perRow + 1}", 24, CrucibleUIBuilder.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, Mid, Mid, Mid, Vector2.zero, new Vector2(60f, 40f));
                else Icon(r, PixelArtFactory.GetRelicSprite(p.PassiveRelics[i]), Vector2.zero, new Vector2(56f, 56f));
                steps.Add(new Step { Rt = r, Seconds = 0.04f });
            }
            return steps;
        }
    }
}
