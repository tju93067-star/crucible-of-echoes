using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>图鉴的七个架子。</summary>
    public enum Shelf { Gun, Relic, Mob, Boss, Pair, Mark, Page }

    /// <summary>
    /// 图鉴：没见过的只有一团黑影，自己在路上碰到、打赢、拿到，才会点亮。
    /// 枪和法器拿到手就亮；怪和首领要打倒；合璧要两把一起背过；炉印要选过；残页要亲眼读过。
    /// </summary>
    public static class Codex
    {
        public static readonly string[] Names = { "枪械", "法器", "孽物", "司炉", "合璧", "炉印", "残页" };
        public static readonly string[] Icons = { "gun", "spirit", "elite", "boss", "atk", "start", "book" };
        public const int Shelves = 7;
        /// <summary>怪那一架最前面五格是精英纹章，编号从这里往后数。</summary>
        public const int CrestBase = 1000;

        private static List<int>[] _ids;

        private static List<int>[] Ids
        {
            get
            {
                if (_ids != null) return _ids;
                _ids = new List<int>[Shelves];
                for (int i = 0; i < Shelves; i++) _ids[i] = new List<int>();
                var guns = new List<WeaponDefinition>(WeaponCatalog.All);
                guns.Sort((a, b) => a.Family != b.Family ? a.Family.CompareTo(b.Family) : a.Rarity != b.Rarity ? a.Rarity.CompareTo(b.Rarity) : a.Id.CompareTo(b.Id));
                foreach (WeaponDefinition w in guns) _ids[0].Add(w.Id);
                var relics = new List<RelicDefinition>(RelicCatalog.All);
                relics.Sort((a, b) => a.IsActive != b.IsActive ? b.IsActive.CompareTo(a.IsActive) : a.Rarity != b.Rarity ? a.Rarity.CompareTo(b.Rarity) : a.Id.CompareTo(b.Id));
                foreach (RelicDefinition r in relics) _ids[1].Add(r.Id);
                for (int k = 0; k < EliteCrest.Book.Length; k++) _ids[2].Add(CrestBase + k);
                foreach (MonsterDefinition m in MonsterAndBossCatalog.AllMonsters) _ids[2].Add(m.Id);
                var bosses = new List<BossDefinition>(MonsterAndBossCatalog.AllBosses);
                bosses.Sort((a, b) => a.NativeChamber != b.NativeChamber ? a.NativeChamber.CompareTo(b.NativeChamber) : a.Id.CompareTo(b.Id));
                foreach (BossDefinition b in bosses) _ids[3].Add(b.Id);
                for (int k = 0; k < GunPairs.All.Length; k++) _ids[4].Add(k);
                for (int k = 0; k < Marks.All.Length; k++) _ids[5].Add(k);
                for (int k = 0; k < OldPages.All.Length; k++) _ids[6].Add(k);
                return _ids;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _ids = null;

        private static PersistentSaveData Save => GameManager.Instance != null ? GameManager.Instance.SaveData : null;

        private static List<int> Lights(Shelf s, ref int id)
        {
            PersistentSaveData d = Save;
            if (d == null) return null;
            switch (s)
            {
                case Shelf.Gun: return d.DiscoveredWeapons;
                case Shelf.Relic: return d.DiscoveredRelics;
                case Shelf.Mob: if (id >= CrestBase) { id -= CrestBase; return d.SeenCrests; } return d.DefeatedMonsters;
                case Shelf.Boss: return d.BossesBeaten;
                case Shelf.Pair: return d.SeenPairs;
                case Shelf.Mark: return d.SeenMarks;
                default: return d.PagesRead;
            }
        }

        public static IReadOnlyList<int> All(Shelf s) => Ids[(int)s];
        public static int Total(Shelf s) => Ids[(int)s].Count;

        public static bool Lit(Shelf s, int id)
        {
            List<int> l = Lights(s, ref id);
            return l != null && l.Contains(id);
        }

        public static int Count(Shelf s)
        {
            int n = 0;
            foreach (int id in Ids[(int)s]) if (Lit(s, id)) n++;
            return n;
        }

        public static int CountAll { get { int n = 0; for (int i = 0; i < Shelves; i++) n += Count((Shelf)i); return n; } }
        public static int TotalAll { get { int n = 0; for (int i = 0; i < Shelves; i++) n += Total((Shelf)i); return n; } }

        private static string KeyOf(Shelf s, int id) => (int)s + ":" + id;
        public static bool IsFresh(Shelf s, int id) => Save != null && Save.CodexFresh.Contains(KeyOf(s, id));
        public static bool AnyFresh(Shelf s) { if (Save != null) foreach (string k in Save.CodexFresh) if (k[0] - '0' == (int)s) return true; return false; }
        public static void Look(Shelf s, int id) { Save?.CodexFresh.Remove(KeyOf(s, id)); }

        /// <summary>点亮一格。头一回点亮时，在 at 这个位置冒一枚小书。</summary>
        public static bool Light(Shelf s, int id, Vector3? at = null)
        {
            int slot = id;
            List<int> l = Lights(s, ref slot);
            if (l == null || l.Contains(slot)) return false;
            l.Add(slot);
            Save.CodexFresh.Add(KeyOf(s, id));
            if (at.HasValue && GameManager.Instance.IsInRun)
                VfxManager.Instance?.SpawnFloatingText(at.Value + Vector3.up * 0.7f, "图鉴点亮", new Color(1f, 0.86f, 0.48f), 0.9f, icon: "book");
            return true;
        }

        /// <summary>残页背面画着的东西：先挑这一层还没点亮的怪，不够再从枪和法器里补。</summary>
        public static List<(Shelf on, int id)> Reveal(ChamberId chamber, int count, Vector3 at)
        {
            var got = new List<(Shelf, int)>();
            var bag = new List<(Shelf, int)>();
            foreach (MonsterDefinition m in MonsterAndBossCatalog.GetMonstersForChamber(chamber)) if (!Lit(Shelf.Mob, m.Id)) bag.Add((Shelf.Mob, m.Id));
            while (got.Count < count)
            {
                if (bag.Count == 0)
                {
                    foreach (int id in All(Shelf.Gun)) if (!Lit(Shelf.Gun, id)) bag.Add((Shelf.Gun, id));
                    foreach (int id in All(Shelf.Relic)) if (!Lit(Shelf.Relic, id)) bag.Add((Shelf.Relic, id));
                    if (bag.Count == 0) break;
                }
                int i = Random.Range(0, bag.Count);
                (Shelf on, int what) = bag[i];
                bag.RemoveAt(i);
                Light(on, what);
                got.Add((on, what));
            }
            return got;
        }

        // ---------------------------------------------------------------- 每一格长什么样
        public static Sprite Art(Shelf s, int id)
        {
            switch (s)
            {
                case Shelf.Gun: return PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(id));
                case Shelf.Relic: return PixelArtFactory.GetRelicSprite(RelicCatalog.Get(id));
                case Shelf.Mob: return id >= CrestBase ? EliteCrest.Face(id - CrestBase) : MobRig.Icon(MonsterAndBossCatalog.GetMonster(id));
                case Shelf.Boss: return Body(id);
                case Shelf.Pair: return PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(GunPairs.All[id].A));
                case Shelf.Mark: return Lit(s, id) ? MarkPicker.Face(Marks.All[id]) : Resources.Load<Sprite>("UI/mark_back");
                default: return Resources.Load<Sprite>(Lit(s, id) ? $"UI/page_{id}" : "UI/note");
            }
        }

        private static readonly Dictionary<int, Sprite> _bodies = new Dictionary<int, Sprite>();

        /// <summary>首领的全身像，剪影比头像好认。</summary>
        private static Sprite Body(int id)
        {
            if (_bodies.TryGetValue(id, out Sprite s) && s != null) return s;
            var t = Resources.Load<Texture2D>($"Rigs/boss_{id}_full");
            if (t == null) return BossRig.Face(id);
            t.filterMode = FilterMode.Point;
            return _bodies[id] = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>没点亮时要不要涂成黑影；炉印有牌背，不用涂。</summary>
        public static bool Shadowed(Shelf s) => s != Shelf.Mark;

        public static Color Tone(Shelf s, int id)
        {
            switch (s)
            {
                case Shelf.Gun: return PixelArtFactory.GetRarityColor(WeaponCatalog.Get(id).Rarity);
                case Shelf.Relic: return PixelArtFactory.GetRarityColor(RelicCatalog.Get(id).Rarity);
                case Shelf.Mob: return id >= CrestBase ? EliteCrest.ToneOf(id - CrestBase) : new Color(0.72f, 0.30f, 0.24f);
                case Shelf.Boss: return MonsterAndBossCatalog.GetBoss(id).PrimaryColor;
                case Shelf.Mark: return MarkPicker.SuitColor(Marks.All[id].Suit);
                default: return new Color(0.85f, 0.62f, 0.26f);
            }
        }

        private static readonly string[] Habit = { "游走射击", "蓄力猛冲", "定点旋转弹幕", "瞄准狙击", "召唤仆从", "举盾推进", "死后分裂", "瞬移背刺", "抛射轰炸", "伪装成宝箱", "鼓舞同伴", "冲上来自爆", "螺旋弹幕", "护卫球环绕", "牵引与排斥", "分身换位" };

        /// <summary>右页上的字。没点亮时只给一句去哪儿找。</summary>
        public static void Describe(Shelf s, int id, out string name, out string meta, out string text)
        {
            bool lit = Lit(s, id);
            name = "？？？";
            meta = text = "";
            switch (s)
            {
                case Shelf.Gun:
                {
                    WeaponDefinition w = WeaponCatalog.Get(id);
                    meta = $"{LoreAndClassesDatabase.GetRarityNameCn(w.Rarity)} · {LoreAndClassesDatabase.GetFamilyNameCn(w.Family)}";
                    if (!lit) { text = "还没拿到过。宝箱、货架，或者首领倒下的地方，都可能有它。"; return; }
                    name = w.NameCn;
                    meta += $"\n伤害 {w.BaseDamage * Difficulty.Damage:0.#}　射速 {w.FireRate:0.#}　弹匣 {w.MagazineSize}";
                    text = w.LoreCn;
                    int mate = GunPairs.Mate(id);
                    if (mate > 0) text += Lit(Shelf.Gun, mate) ? $"\n它和「{WeaponCatalog.Get(mate).NameCn}」是一对。" : "\n它有一把成对的枪，你还没见过。";
                    return;
                }
                case Shelf.Relic:
                {
                    RelicDefinition r = RelicCatalog.Get(id);
                    meta = $"{LoreAndClassesDatabase.GetRarityNameCn(r.Rarity)} · {(r.IsActive ? "主动法器" : "随身饰品")}";
                    if (!lit) { text = "还没拿到过。宝箱和商店里找找看。"; return; }
                    name = r.NameCn;
                    text = r.DescriptionCn;
                    return;
                }
                case Shelf.Mob:
                    if (id >= CrestBase)
                    {
                        var c = EliteCrest.Book[id - CrestBase];
                        meta = "精英纹章";
                        if (!lit) { text = "打倒一只带着这枚纹章的精英，就会记下来。"; return; }
                        name = c.Name;
                        meta += "\n" + c.Look;
                        text = c.Text;
                        return;
                    }
                    MonsterDefinition m = MonsterAndBossCatalog.GetMonster(id);
                    meta = LoreAndClassesDatabase.GetChamberNameCn(m.Chamber);
                    if (!lit) { text = "只看见一个影子。打倒一只，就看清了。"; return; }
                    name = m.NameCn;
                    meta += $"\n生命 {m.MaxHp:0}　{Habit[(int)m.Archetype]}";
                    text = m.LoreCn;
                    return;
                case Shelf.Boss:
                {
                    BossDefinition b = MonsterAndBossCatalog.GetBoss(id);
                    BossStory story = BossStories.Find(id);
                    bool met = Save != null && Save.MetBosses.Contains(id);
                    meta = LoreAndClassesDatabase.GetChamberNameCn(b.NativeChamber);
                    if (!lit)
                    {
                        if (met) { name = b.NameCn; text = $"交过手，还没赢过。它说：「{story?.Intro}」"; }
                        else text = "守在这一层的最深处。还没有人见过它的样子。";
                        return;
                    }
                    name = b.NameCn;
                    meta += "\n" + b.TitleCn;
                    text = b.LoreCn + (story != null ? $"\n它倒下时说：「{story.Death}」" : "");
                    return;
                }
                case Shelf.Pair:
                {
                    GunPairs.Pair p = GunPairs.All[id];
                    bool a = lit || Lit(Shelf.Gun, p.A), b = lit || Lit(Shelf.Gun, p.B);
                    meta = $"{(a ? WeaponCatalog.Get(p.A).NameCn : "？？？")} ＋ {(b ? WeaponCatalog.Get(p.B).NameCn : "？？？")}";
                    if (!lit) { text = a && b ? "两把都见过了。把它们一起背在身上试试。" : a || b ? "已经找到一把。另一把在等它。" : "两把枪本来是一对，走散了。"; return; }
                    name = p.NameCn;
                    text = $"两把都背着就生效，伤害加两成半。{p.Text}。";
                    return;
                }
                case Shelf.Mark:
                {
                    MarkDefinition k = Marks.All[id];
                    meta = Marks.Has(k.Id) ? "这一趟已经烙上" : "炉印";
                    if (!lit) { text = "在器灵之火里选过一次，就会记下来。"; return; }
                    name = k.NameCn;
                    text = k.Text + "。";
                    return;
                }
                default:
                {
                    OldPages.Page g = OldPages.All[id];
                    meta = LoreAndClassesDatabase.GetChamberNameCn((ChamberId)(id / 2));
                    if (!lit) { text = "有人在这一层的某间屋子里，留了一张纸。"; return; }
                    name = g.Title;
                    text = g.Text;
                    return;
                }
            }
        }
    }
}
