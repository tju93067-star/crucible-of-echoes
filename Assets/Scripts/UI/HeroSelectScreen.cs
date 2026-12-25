using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>选角界面：左侧大立绘，右侧职业、双枪、专属技能与特长，底部五位主角页签。</summary>
    public class HeroSelectScreen : MonoBehaviour
    {
        public static HeroSelectScreen Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root != null && Instance._root.activeSelf;

        private static readonly Vector2 TL = new Vector2(0f, 1f);
        private static readonly Vector2 BL = Vector2.zero;
        private static readonly Color Muted = new Color(0.74f, 0.71f, 0.80f);

        private GameObject _root;
        private int _index;
        private float _swapTimer;
        private float _animTimer;
        private int _animFrame;

        private LivingPortrait _living;
        private Image _glow, _portrait, _posterEdge, _skillIcon, _accentBar;
        private Text _role, _name, _epithet, _tagline, _tip, _skillMeta, _skillTitle, _skillDesc, _specTitle, _specDesc;
        private readonly Image[,] _pips = new Image[4, 5];
        private readonly Image[] _wpnIcon = new Image[2];
        private readonly Text[] _wpnName = new Text[2];
        private readonly Text[] _wpnMeta = new Text[2];
        private readonly Text[] _wpnLore = new Text[2];
        private readonly List<Image> _tabBg = new List<Image>();
        private readonly List<Image> _tabBody = new List<Image>();
        private readonly List<Text> _tabName = new List<Text>();
        private readonly Image[] _drops = new Image[Inks.Count], _locks = new Image[Inks.Count];
        private Image _dropRing;
        private Text _inkName, _inkNeed;
        private int _ink;
        private float _inkPop;

        public static HeroSelectScreen Create(Transform canvasRoot)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("HeroSelectScreen", canvasRoot);
            Instance = canvasRoot.gameObject.AddComponent<HeroSelectScreen>();
            Instance._root = rt.gameObject;
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
            return Instance;
        }

        public void Open()
        {
            int current = GameManager.Instance != null ? GameManager.Instance.SelectedClassIndex : 0;
            _index = Mathf.Max(0, HeroRoster.Kits.FindIndex(k => k.ClassId == current));
            Keys.Eat();
            _root.SetActive(true);
            Dress(Inks.Worn(HeroRoster.Kits[_index].ClassId));
            Refresh();
        }

        public void Close()
        {
            Keys.Eat();
            int hero = HeroRoster.Kits[_index].ClassId;
            HeroArt.TryHero = -1;
            _living.Show($"hero_{hero}");
            Inks.Tidy(hero, Inks.Worn(hero));
            _root.SetActive(false);
        }

        public void Select(int i)
        {
            int n = HeroRoster.Kits.Count;
            _index = ((i % n) + n) % n;
            _swapTimer = 0.22f;
            ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.4f, 1.1f);
            Dress(Inks.Worn(HeroRoster.Kits[_index].ClassId));
            Refresh();
        }

        private void Dress(int ink)
        {
            _ink = ink;
            HeroArt.TryHero = HeroRoster.Kits[_index].ClassId;
            HeroArt.TryInk = ink;
        }

        /// <summary>换一套墨色：解锁了的直接穿上；没解锁的也能先看看印出来什么样。</summary>
        public void PickInk(int k)
        {
            k = ((k % Inks.Count) + Inks.Count) % Inks.Count;
            if (k == _ink) return;
            int hero = HeroRoster.Kits[_index].ClassId, was = _ink;
            Dress(k);
            _inkPop = 0.25f;
            bool own = Inks.Unlocked(hero, k);
            if (own) Inks.Wear(hero, k);
            ProceduralAudioManager.Instance?.PlaySfx(own ? "echo_pulse" : "pickup", own ? 0.5f : 0.35f, own ? 1.4f : 0.7f);
            Refresh();
            Inks.Tidy(hero, k);
        }

        public void Confirm()
        {
            Close();
            GameManager.Instance?.SwitchHeroInHub(HeroRoster.Kits[_index].ClassId);
        }

        private Text Label(Transform p, int size, Color c, Vector2 pos, Vector2 dim, bool title = false, FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.UpperLeft)
        {
            Text t = CrucibleUIBuilder.CreateText("Txt", p, "", size, c, align, style, TL, TL, TL, pos, dim);
            if (title) t.font = CrucibleUIBuilder.GetTitleFont();
            return t;
        }

        private void Build(RectTransform root)
        {
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.040f, 0.030f, 0.062f, 1f);

            _glow = CrucibleUIBuilder.CreateSpriteIcon("Glow", root, CrucibleUIBuilder.SoftGlow, BL, BL, new Vector2(0.5f, 0.5f), new Vector2(1180f, 760f), new Vector2(1500f, 1100f));
            // 立绘是整幅版画海报，铺满左栏；外层遮罩让缓慢推近时不溢出
            RectTransform poster = CrucibleUIBuilder.CreateRect("Poster", root, BL, BL, BL, new Vector2(0f, 170f), new Vector2(800f, 910f));
            poster.gameObject.AddComponent<RectMask2D>();
            _portrait = CrucibleUIBuilder.CreateSpriteIcon("Portrait", poster, null, BL, BL, new Vector2(0.5f, 0.5f), new Vector2(400f, 455f), new Vector2(800f, 910f));
            _living = LivingPortrait.Create(poster);
            _living.Focus = new Vector2(400f, 455f);
            _posterEdge = CrucibleUIBuilder.CreateRect("PosterEdge", root, BL, BL, BL, new Vector2(800f, 170f), new Vector2(4f, 910f)).gameObject.AddComponent<Image>();
            // 重印：海报下沿一排墨滴
            Image inkPlate = CrucibleUIBuilder.CreateRect("InkPlate", root, BL, BL, BL, new Vector2(0f, 171f), new Vector2(800f, 104f)).gameObject.AddComponent<Image>();
            inkPlate.color = new Color(0.026f, 0.020f, 0.042f, 0.80f);
            inkPlate.gameObject.AddComponent<Canvas>(); // 立绘是独立画布，要盖在它上面也得独立
            inkPlate.gameObject.AddComponent<GraphicRaycaster>();
            _dropRing = CrucibleUIBuilder.CreateSpriteIcon("Ring", inkPlate.transform, CrucibleUIBuilder.SoftGlow, BL, BL, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f), false);
            for (int i = 0; i < Inks.Count; i++)
            {
                int k = i;
                _drops[i] = CrucibleUIBuilder.CreateSpriteIcon($"Ink_{i}", inkPlate.transform, null, BL, BL, new Vector2(0.5f, 0.5f), new Vector2(104f + i * 92f, 52f), new Vector2(80f, 80f));
                _drops[i].raycastTarget = true;
                Button b = _drops[i].gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => PickInk(k));
                _locks[i] = CrucibleUIBuilder.CreateSpriteIcon("Lock", _drops[i].transform, Resources.Load<Sprite>("UI/ink_lock"), BL, BL, new Vector2(0.5f, 0.5f), new Vector2(60f, 20f), new Vector2(46f, 46f));
            }
            _inkName = CrucibleUIBuilder.CreateText("InkName", inkPlate.transform, "", 34, new Color(0.98f, 0.95f, 0.90f), TextAnchor.MiddleLeft, FontStyle.Bold, BL, BL, new Vector2(0f, 0.5f), new Vector2(462f, 66f), new Vector2(320f, 48f));
            _inkName.font = CrucibleUIBuilder.GetTitleFont();
            _inkNeed = CrucibleUIBuilder.CreateText("InkNeed", inkPlate.transform, "", 17, Muted, TextAnchor.MiddleLeft, FontStyle.Normal, BL, BL, new Vector2(0f, 0.5f), new Vector2(464f, 30f), new Vector2(330f, 26f));
            Image plate = CrucibleUIBuilder.CreateRect("HeadPlate", root, TL, TL, TL, new Vector2(0f, -30f), new Vector2(352f, 58f)).gameObject.AddComponent<Image>();
            plate.color = new Color(0.026f, 0.020f, 0.042f, 0.88f);

            Image shelf = CrucibleUIBuilder.CreateRect("Shelf", root, BL, new Vector2(1f, 0f), BL, Vector2.zero, new Vector2(0f, 170f)).gameObject.AddComponent<Image>();
            shelf.color = new Color(0.026f, 0.020f, 0.042f, 1f);
            _accentBar = CrucibleUIBuilder.CreateRect("Accent", root, BL, new Vector2(1f, 0f), BL, new Vector2(0f, 168f), new Vector2(0f, 3f)).gameObject.AddComponent<Image>();

            Text head = Label(root, 26, new Color(0.86f, 0.80f, 0.72f), new Vector2(64f, -44f), new Vector2(600f, 40f), true);
            head.text = "选择你的拾烬者";

            const float x = 860f;
            _role = Label(root, 20, Color.white, new Vector2(x, -62f), new Vector2(500f, 30f), false, FontStyle.Bold);
            _name = Label(root, 76, new Color(0.98f, 0.95f, 0.90f), new Vector2(x - 4f, -88f), new Vector2(360f, 104f), true, FontStyle.Bold);
            _epithet = Label(root, 24, Muted, new Vector2(x + 190f, -144f), new Vector2(300f, 36f), true);
            _tagline = Label(root, 19, Muted, new Vector2(x, -200f), new Vector2(560f, 30f));

            string[] stats = { "火力", "生存", "机动", "控场" };
            for (int s = 0; s < 4; s++)
            {
                float sy = -74f - s * 36f;
                Text st = Label(root, 17, Muted, new Vector2(1530f, sy), new Vector2(60f, 26f));
                st.text = stats[s];
                for (int k = 0; k < 5; k++)
                {
                    RectTransform pr = CrucibleUIBuilder.CreateRect("Pip", root, TL, TL, TL, new Vector2(1592f + k * 42f, sy - 7f), new Vector2(36f, 9f));
                    _pips[s, k] = pr.gameObject.AddComponent<Image>();
                }
            }

            for (int w = 0; w < 2; w++)
            {
                Image card = CrucibleUIBuilder.CreateSlicedPanel($"Weapon_{w}", root, CrucibleUIBuilder.FrameCardIdle, TL, TL, TL, new Vector2(x + w * 482f, -264f), new Vector2(468f, 178f));
                Image box = CrucibleUIBuilder.CreateSlicedPanel("Box", card.transform, CrucibleUIBuilder.FrameHudGlass, TL, TL, TL, new Vector2(20f, -23f), new Vector2(132f, 132f));
                _wpnIcon[w] = CrucibleUIBuilder.CreateSpriteIcon("Icon", box.transform, null, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 66f));
                _wpnMeta[w] = Label(card.transform, 15, Muted, new Vector2(168f, -20f), new Vector2(286f, 24f));
                _wpnName[w] = Label(card.transform, 23, Color.white, new Vector2(168f, -44f), new Vector2(286f, 32f), false, FontStyle.Bold);
                _wpnLore[w] = Label(card.transform, 15, Muted, new Vector2(168f, -80f), new Vector2(284f, 76f));
            }

            Text tipHead = Label(root, 17, CrucibleUIBuilder.GoldBright, new Vector2(x, -470f), new Vector2(90f, 28f), false, FontStyle.Bold);
            tipHead.text = "双枪搭配";
            _tip = Label(root, 17, new Color(0.92f, 0.89f, 0.93f), new Vector2(x + 92f, -470f), new Vector2(860f, 56f));

            Image skill = CrucibleUIBuilder.CreateSlicedPanel("Skill", root, CrucibleUIBuilder.FrameObsidianGold, TL, TL, TL, new Vector2(x, -544f), new Vector2(950f, 160f));
            _skillIcon = CrucibleUIBuilder.CreateSpriteIcon("Icon", skill.transform, null, TL, TL, TL, new Vector2(26f, -26f), new Vector2(108f, 108f));
            _skillTitle = Label(skill.transform, 26, CrucibleUIBuilder.GoldBright, new Vector2(156f, -24f), new Vector2(770f, 38f), false, FontStyle.Bold);
            _skillMeta = Label(skill.transform, 17, Muted, new Vector2(626f, -30f), new Vector2(296f, 30f), false, FontStyle.Normal, TextAnchor.UpperRight);
            _skillDesc = Label(skill.transform, 19, new Color(0.94f, 0.92f, 0.95f), new Vector2(156f, -68f), new Vector2(770f, 66f));

            Image spec = CrucibleUIBuilder.CreateSlicedPanel("Specialty", root, CrucibleUIBuilder.FrameCardIdle, TL, TL, TL, new Vector2(x, -722f), new Vector2(950f, 100f));
            _specTitle = Label(spec.transform, 20, Color.white, new Vector2(26f, -34f), new Vector2(190f, 32f), false, FontStyle.Bold);
            _specDesc = Label(spec.transform, 18, new Color(0.90f, 0.88f, 0.92f), new Vector2(222f, -35f), new Vector2(706f, 52f));

            for (int i = 0; i < HeroRoster.Kits.Count; i++)
            {
                int slot = i;
                Button b = CrucibleUIBuilder.CreateStyledButton($"Tab_{i}", root, "", 17, CrucibleUIBuilder.FrameCardIdle, BL, BL, BL,
                    new Vector2(64f + i * 236f, 20f), new Vector2(220f, 130f), () => Select(slot), out Text lbl);
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.offsetMin = new Vector2(116f, 8f);
                _tabBg.Add(b.GetComponent<Image>());
                _tabName.Add(lbl);
                _tabBody.Add(CrucibleUIBuilder.CreateSpriteIcon("Body", b.transform, null, BL, BL, BL, new Vector2(14f, 14f), new Vector2(92f, 101f)));
            }
            CrucibleUIBuilder.CreateStyledButton("Confirm", root, "就选这位  [Enter]", 24, CrucibleUIBuilder.FrameBtnEmber, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-64f, 46f), new Vector2(330f, 78f), Confirm, out Text go);
            KeyText.Bind(go, "就选这位  [{0}]", "Enter", "A", "✕");
            Keys.Changed += OnDevice;
        }

        private static string SkillMeta(HeroKit kit) => $"{Keys.Word("左 Shift", "LB", "L1")}　冷却 {kit.SkillCooldown:F0} 秒";
        private void OnDestroy() => Keys.Changed -= OnDevice;
        private void OnDevice() { if (_skillMeta != null) _skillMeta.text = SkillMeta(HeroRoster.Kits[_index]); }

        private void Refresh()
        {
            HeroKit kit = HeroRoster.Kits[_index];
            Color tone = _ink > 0 ? Inks.Get(kit.ClassId, _ink).C : kit.Theme, theme = Color.Lerp(tone, Color.white, 0.18f); // 整页跟着墨色走

            _glow.color = new Color(tone.r, tone.g, tone.b, 0.16f);
            _accentBar.color = tone;
            _posterEdge.color = tone;
            _portrait.sprite = HeroArt.Portrait(kit.ClassId);
            _portrait.enabled = !_living.Show($"hero_{kit.ClassId}");
            _role.text = kit.Role;
            _role.color = theme;
            _name.text = kit.ShortName;
            _epithet.text = kit.Epithet;
            _tagline.text = kit.Tagline;
            _tip.text = CrucibleUIBuilder.Fit(_tip, kit.PairingTip, 17, 15);

            for (int k = 0; k < Inks.Count; k++)
            {
                bool own = Inks.Unlocked(kit.ClassId, k);
                _drops[k].sprite = Inks.Drop(kit.ClassId, k);
                _drops[k].color = own ? Color.white : new Color(0.55f, 0.52f, 0.60f);
                _locks[k].enabled = !own;
            }
            _dropRing.rectTransform.anchoredPosition = new Vector2(104f + _ink * 92f, 52f);
            Color wet = Inks.Get(kit.ClassId, _ink).C;
            _dropRing.color = new Color(wet.r, wet.g, wet.b, 0.55f);
            _inkName.text = Inks.Get(kit.ClassId, _ink).NameCn;
            _inkNeed.text = Inks.Unlocked(kit.ClassId, _ink) ? Keys.Word("W / S 换墨色", "十字键上下换墨色", "方向键上下换墨色")
                : Inks.Need[_ink] <= 0 ? $"用{kit.ShortName}凯旋一次解锁" : $"用{kit.ShortName}背着 {Inks.Need[_ink]} 度誓约凯旋解锁";

            int[] vals = { kit.Firepower, kit.Survival, kit.Mobility, kit.Control };
            for (int s = 0; s < 4; s++)
                for (int k = 0; k < 5; k++)
                    _pips[s, k].color = k < vals[s] ? theme : new Color(1f, 1f, 1f, 0.10f);

            int[] ids = { kit.Class.StarterInfiniteWeaponId, kit.Class.StarterSecondaryWeaponId };
            for (int w = 0; w < 2; w++)
            {
                WeaponDefinition d = WeaponCatalog.Get(ids[w]);
                _wpnIcon[w].sprite = PixelArtFactory.GetWeaponSprite(d);
                _wpnName[w].text = d.NameCn;
                _wpnMeta[w].text = w == 0 ? "主枪 · 无限弹药" : $"副枪 · 备弹 {d.Reserve}";
                _wpnLore[w].text = CrucibleUIBuilder.Fit(_wpnLore[w], d.LoreCn, 15, 13);
            }

            _skillIcon.sprite = HeroArt.SkillIcon(kit.ClassId);
            _skillTitle.text = kit.SkillName;
            _skillMeta.text = SkillMeta(kit);
            _skillDesc.text = CrucibleUIBuilder.Fit(_skillDesc, kit.SkillDesc, 19, 17);
            _specTitle.text = $"特长 · {kit.SpecialtyName}";
            _specDesc.text = CrucibleUIBuilder.Fit(_specDesc, kit.SpecialtyDesc, 18, 16);

            for (int i = 0; i < _tabBg.Count; i++)
            {
                HeroKit k = HeroRoster.Kits[i];
                bool on = i == _index;
                _tabBg[i].sprite = on ? CrucibleUIBuilder.FrameCardSelected : CrucibleUIBuilder.FrameCardIdle;
                _tabBody[i].sprite = HeroArt.Body(k.ClassId, 0, -1, false);
                _tabBody[i].color = on ? Color.white : new Color(0.62f, 0.60f, 0.70f);
                _tabName[i].text = $"{k.ShortName}\n<size=14><color=#B4ABC4>{k.Role}</color></size>";
                _tabName[i].color = on ? Color.white : Muted;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;
            float dt = GameFeel.RealDt;
            _swapTimer = Mathf.Max(0f, _swapTimer - dt);
            float slide = Mathf.Pow(_swapTimer / 0.22f, 2f);
            _living.Look = GameHUD.PointerLook();
            _living.Zoom = 1.012f + slide * 0.03f;
            _portrait.rectTransform.anchoredPosition = new Vector2(400f - slide * 70f, 455f);
            _portrait.color = new Color(1f, 1f, 1f, 1f - slide);
            _portrait.rectTransform.localScale = Vector3.one * (1.012f + Mathf.Sin(Time.unscaledTime * 0.5f) * 0.012f + slide * 0.04f);
            _glow.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 1.1f) * 0.05f);

            _inkPop = Mathf.Max(0f, _inkPop - dt);
            for (int k = 0; k < Inks.Count; k++)
                _drops[k].rectTransform.localScale = Vector3.one * (k == _ink ? 1.08f + 0.35f * Mathf.Sin(_inkPop / 0.25f * Mathf.PI) * (_inkPop > 0f ? 1f : 0f) : 0.86f);

            _animTimer += dt;
            if (_animTimer > 0.16f)
            {
                _animTimer = 0f;
                _animFrame = (_animFrame + 1) % 4;
                _tabBody[_index].sprite = HeroArt.Body(HeroRoster.Kits[_index].ClassId, _animFrame, -1, false);
            }

            if (Keys.Down(KeyCode.A) || Keys.Down(KeyCode.LeftArrow)) Select(_index - 1);
            else if (Keys.Down(KeyCode.D) || Keys.Down(KeyCode.RightArrow)) Select(_index + 1);
            else if (Keys.Down(KeyCode.W) || Keys.Down(KeyCode.UpArrow)) PickInk(_ink - 1);
            else if (Keys.Down(KeyCode.S) || Keys.Down(KeyCode.DownArrow)) PickInk(_ink + 1);
            else if (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.KeypadEnter)) Confirm();
            else
                for (int i = 0; i < HeroRoster.Kits.Count; i++)
                    if (Keys.Down(KeyCode.Alpha1 + i)) Select(i);
        }
    }
}
