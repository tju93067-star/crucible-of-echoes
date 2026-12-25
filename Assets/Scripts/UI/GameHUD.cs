using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 1920x1080 暗黑鎏金像素风 (Gilded Obsidian & Ember) uGUI 总控：
    /// • 《挺进地牢》裂口式可自由漫步主城轻量级顶部圣所铭牌（无遮挡展示整座2D圣所与篝火、NPC、木人桩、北侧深渊楼梯）
    /// • 底部鎏金 RPG 角色肖像剧情对话与多分支选择框（支持打字机逐字浮现、支线剧情、神匠淬炼、角色化身切换、升降梯选层）
    /// • 换层过场见 ChapterCard：黑幕合拢，刀口里露出下一层的版画
    /// • 局内战斗 HUD 与 3x4 像素图鉴卡片画廊【万象宝鉴】
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public static GameHUD Instance { get; private set; }

        public bool ShowCodexOverlay
        {
            get => _codexModalRoot != null && _codexModalRoot.activeSelf;
            set
            {
                if (_codexModalRoot != null && _codexModalRoot.activeSelf != value)
                {
                    _codexModalRoot.SetActive(value);
                    if (value) RefreshCodexGrid();
                }
            }
        }

        public bool IsDialogueOpen => (_dialogueRoot != null && _dialogueRoot.activeSelf) || HeroSelectScreen.IsOpen || BossIntro.IsOpen || MenuOpen || ChapterCard.IsOpen;
        /// <summary>标题、暂停、设置任意一个开着。</summary>
        public static bool MenuOpen => TitleScreen.IsOpen || PauseMenu.IsOpen || SettingsPanel.IsOpen || MarkPicker.IsOpen || VowPage.IsOpen || Ending.IsOpen;
        public bool IsSceneTransitioning => ChapterCard.IsOpen;

        public bool IsPointerOverInteractiveOverlay =>
            ShowCodexOverlay || IsDialogueOpen || IsSceneTransitioning ||
            (!Keys.UsingPad && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());

        private Canvas _canvas;
        private GameObject _hubHudRoot;
        private GameObject _hudRoot;
        private GameObject _dialogueRoot;
        private GameObject _codexModalRoot;
        private GameObject _endScreenRoot;

        // ===== 可漫步主城【拾烬圣所】轻量级顶部/底部指引栏 =====
        private Image _hubHeroAvatar;
        private Text _hubHeroLabel;
        private Text _hubCinderLabel;
        private Text _hubPactStatusLabel;

        // ===== RPG 肖像剧情对话与分支选项框 =====
        private Image _dlgPortraitImg;
        private LivingPortrait _dlgLiving;
        private CanvasGroup _dlgGroup;
        private RectTransform _dlgBoxRt;
        private float _dlgOpen;
        private Text _dlgSpeakerName;
        private Text _dlgSpeakerTitle;
        private Text _dlgBodyText;
        private string _dlgFullString = "";
        private float _dlgTypewriterChars;
        private readonly List<Button> _dlgChoiceBtns = new List<Button>();
        private readonly List<Image> _dlgChoiceBgs = new List<Image>();
        private readonly List<Text> _dlgChoiceLabels = new List<Text>();
        private readonly List<Action> _dlgChoiceCallbacks = new List<Action>();

        // ===== 电影感双扇黑曜巨门场景切换幕布 =====

        // ===== 局内战斗 HUD 控件引用 =====
        private readonly List<Image> _heartIcons = new List<Image>();
        private readonly List<Image> _armorIcons = new List<Image>();
        private Image _cinderBarFill;
        private Text _cinderBarText;
        private Text _keyCountText;
        private Text _coinCountText;
        private Text _curseCountText;
        private Text _chamberNameText;

        private Image _weaponDeckFrame;
        private Image _primaryWeaponIcon;
        private Text _primaryWeaponName;
        private Text _primaryWeaponMeta;
        private Text _primaryAmmoText;
        private Image _magFillBar;
        private GameObject _synergyRibbonGo;
        private Text _synergyRibbonText;
        private GameObject _secondaryPreviewGo;
        private Image _secondaryWeaponIcon;
        private Text _secondaryWeaponName;

        private Image _activeRelicFrame;
        private Image _activeRelicIcon;
        private Image _activeRelicChargeFill;
        private Text _activeRelicPct;

        private Image _portraitImg;
        private Text _synergyDescText;
        private Image _skillFrame;
        private Image _skillIcon;
        private Image _skillCooldownFill;
        private Text _skillCooldownText;
        private Text _runStatText;
        private GameObject _skillSlotGo;

        private GameObject _reloadBarGo;
        private RectTransform _reloadCursorRt;

        private GameObject _bossClusterGo;
        private Text _bossComboTitleText;
        private class BossBarSlot
        {
            public GameObject Root;
            public Image Portrait;
            public Image Fill;
            public Text NameLabel;
        }
        private readonly List<BossBarSlot> _bossBars = new List<BossBarSlot>();

        private RectTransform _minimapContentRt, _minimapPanel;
        private Vector2 _mapSize = new Vector2(252f, 196f);
        private readonly List<GameObject> _minimapNodes = new List<GameObject>();
        private RoomController _lastMinimapRoom;
        private int _lastClearedCount = -1;

        private GameObject _bannerGo;
        private CanvasGroup _bannerCg;
        private Text _bannerLabel;
        private float _bannerTimer;

        private GameObject _toastGo;
        private CanvasGroup _toastCg;
        private Image _toastIcon;
        private Text _toastTitleText;
        private Text _toastDescText;
        private float _toastTimer;

        // ===== 万象宝鉴 (3x4 像素图鉴卡片画廊) =====
        private int _codexTab;
        private int _codexFamilyFilter = -1;
        private int _codexPage;
        private string _codexSearch = "";
        private InputField _codexSearchInput;
        private readonly List<Image> _codexTabBgs = new List<Image>();
        private GameObject _codexFamilyBar;
        private readonly List<Image> _codexFamilyBtnBgs = new List<Image>();
        private Text _codexPageLabel;
        private Text _godModeBtnLabel;
        private GameObject _returnSanctuaryBtnGo;
        private GameObject _godModeBtnGo;

        private class CodexCardWidget
        {
            public GameObject Root;
            public Image IconA;
            public Image IconB;
            public Text Title;
            public Text Meta;
            public Text Lore;
            public GameObject ActionBtnGo;
            public Text ActionBtnLabel;
            public Action PendingAction;
        }
        private readonly List<CodexCardWidget> _codexCards = new List<CodexCardWidget>(12);
        private int _codexTotalPages = 1;


        private bool _crosshairActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            BuildEntireCanvasHierarchy();
            Reticle.Create(_canvas.transform);
        }

        public void ShowBanner(string text, Color color, float duration = 3.2f)
        {
            if (_bannerLabel == null) return;
            _bannerLabel.text = text;
            _bannerLabel.color = color;
            _bannerAt = Time.unscaledTime;
            if (!ScreenText.On) return;
            _bannerTimer = duration;
            _bannerGo.SetActive(true);
            _bannerCg.alpha = 1f;
        }

        // ---------------------------------------------------------------- 画面文字开关
        private float _bannerAt = -99f, _toastAt = -99f;
        private readonly List<Text> _wordy = new List<Text>();
        private RectTransform _hubPlaque, _bossCluster, _eyeRt, _secCardRt;
        private Image _eyeIcon, _comboCrestImg;
        private GameObject _echoKey;

        private void ApplyTextMode()
        {
            bool on = ScreenText.On;
            foreach (Text t in _wordy) if (t != null) t.gameObject.SetActive(on);
            _eyeIcon.sprite = ScreenText.Icon(on ? "eye_on" : "eye_off");
            _hubPlaque.sizeDelta = new Vector2(on ? 380f : 190f, 92f);
            _hubCinderLabel.fontSize = on ? 15 : 22;
            _secCardRt.sizeDelta = new Vector2(on ? 284f : 92f, 50f);
            _bossCluster.anchoredPosition = new Vector2(0f, on ? -18f : 20f);
            _comboCrestImg.enabled = on;
            _primaryAmmoText.rectTransform.anchoredPosition = new Vector2(152f, on ? -44f : -30f);
            _primaryWeaponMeta.rectTransform.anchoredPosition = new Vector2(252f, on ? -54f : -38f);
            if (!on)
            {
                _bannerTimer = _toastTimer = 0f;
                _bannerGo.SetActive(false);
                _toastGo.SetActive(false);
                return;
            }
            // 刚错过的横幅和拾取说明，打开时补给你看
            if (_bannerLabel.text.Length > 0 && Time.unscaledTime - _bannerAt < 15f) ShowBanner(_bannerLabel.text, _bannerLabel.color);
            if (_toastTitleText.text.Length > 0 && Time.unscaledTime - _toastAt < 25f)
            {
                _toastTimer = 5f;
                _toastGo.SetActive(true);
                _toastCg.alpha = 1f;
            }
        }

        private void BuildTextToggle(Transform root)
        {
            Vector2 br = new Vector2(1f, 0f);
            Button b = CrucibleUIBuilder.CreateStyledButton("TextToggle", root, "", 14, CrucibleUIBuilder.FrameHudGlass, br, br, br, new Vector2(-24f, 24f), new Vector2(60f, 60f), () => ScreenText.On = !ScreenText.On, out _);
            _eyeRt = (RectTransform)b.transform;
            Vector2 mid = new Vector2(0.5f, 0.5f);
            _eyeIcon = CrucibleUIBuilder.CreateSpriteIcon("Eye", b.transform, ScreenText.Icon("eye_off"), mid, mid, mid, Vector2.zero, new Vector2(48f, 48f));
            Image key = CrucibleUIBuilder.CreateSpriteIcon("Key", b.transform, ScreenText.Icon("key_h"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(36f, 36f));
            KeyGlyph.Bind(key.gameObject, "key_h");
            _eyeIcon.raycastTarget = false;
            b.gameObject.AddComponent<CanvasGroup>().alpha = 0.72f;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        }

        /// <summary>图标按钮：图鉴、换主角。文字关着时代替那两个带字的按钮。</summary>
        private static GameObject IconButton(Transform root, string icon, float x, UnityEngine.Events.UnityAction act)
        {
            Button b = CrucibleUIBuilder.CreateStyledButton($"Icon_{icon}", root, "", 14, CrucibleUIBuilder.FrameHudGlass, Vector2.one, Vector2.one, Vector2.one, new Vector2(x, -22f), new Vector2(64f, 64f), act, out _);
            Vector2 mid = new Vector2(0.5f, 0.5f);
            CrucibleUIBuilder.CreateSpriteIcon("I", b.transform, ScreenText.Icon(icon), mid, mid, mid, Vector2.zero, new Vector2(48f, 48f)).raycastTarget = false;
            return b.gameObject;
        }

        public void ShowToast(string title, string desc, Color color, Sprite icon = null)
        {
            if (_toastTitleText == null) return;
            _toastTitleText.text = title;
            _toastTitleText.color = color;
            _toastDescText.text = desc;
            if (_toastIcon != null)
                _toastIcon.sprite = icon != null ? icon : PixelArtFactory.GetHudIconSprite("cinder");
            _toastAt = Time.unscaledTime;
            if (!ScreenText.On) return;
            _toastTimer = 4.2f;
            _toastGo.SetActive(true);
            _toastCg.alpha = 1f;
        }

        public void OpenRpgDialogue(string speakerName, string speakerTitle, Sprite portrait, string dialogueBody, List<DialogueChoiceOption> choices, string livingKey = null)
        {
            if (_dialogueRoot == null) return;
            _dialogueRoot.SetActive(true);
            Keys.Eat();
            _dlgSpeakerName.text = speakerName;
            _dlgSpeakerTitle.text = speakerTitle;
            bool living = _dlgLiving.Show(livingKey);
            _dlgPortraitImg.enabled = !living;
            _dlgPortraitImg.sprite = portrait != null ? portrait : PixelArtFactory.GetHudIconSprite("cinder");
            // 普通空格会让中文提前折行，换成不断行空格
            _dlgFullString = CrucibleUIBuilder.Fit(_dlgBodyText, (dialogueBody ?? "").Replace(' ', '\u00A0'), 25, 18);
            _dlgTypewriterChars = 0f;
            _dlgShownChars = 0;
            _dlgBodyText.text = "";

            for (int i = 0; i < _dlgChoiceBtns.Count; i++)
            {
                if (choices != null && i < choices.Count)
                {
                    _dlgChoiceBtns[i].gameObject.SetActive(true);
                    _dlgChoiceLabels[i].text = choices[i].Label;
                    _dlgChoiceBgs[i].sprite = choices[i].ButtonTint == CrucibleUIBuilder.EmeraldFill
                        ? CrucibleUIBuilder.FrameBtnEmerald
                        : (choices[i].ButtonTint == CrucibleUIBuilder.EmberFill ? CrucibleUIBuilder.FrameBtnEmber : CrucibleUIBuilder.FrameBtnSlate);
                    _dlgChoiceCallbacks[i] = choices[i].OnSelect;
                }
                else
                {
                    _dlgChoiceBtns[i].gameObject.SetActive(false);
                    _dlgChoiceCallbacks[i] = null;
                }
            }
        }

        public void CloseDialogue()
        {
            if (_dialogueRoot != null) _dialogueRoot.SetActive(false);
            Keys.Eat();
        }

        /// <summary>vista：0–9 楼层，10 圣所。</summary>
        public void PlaySceneTransition(int vista, string destTitle, string destSubtitle, Action onBlackMidpoint) => ChapterCard.Instance.Play(vista, destTitle, destSubtitle, onBlackMidpoint);

        private void BuildEntireCanvasHierarchy()
        {
            _canvas = CrucibleUIBuilder.CreateRootCanvas(transform);

            BuildWalkableHubHud(_canvas.transform);
            BuildInGameHud(_canvas.transform);
            BuildRpgDialogueOverlay(_canvas.transform);
            _endScreenRoot = RunEnd.Create(_canvas.transform);
            BuildCodexModal(_canvas.transform);
            HeroSelectScreen.Create(_canvas.transform);
            BossIntro.Create(_canvas.transform);
            BuildTextToggle(_canvas.transform);
            UltCutIn.Create(_canvas.transform);
            PairClash.Create(_canvas.transform);
            MarkPicker.Create(_canvas.transform);
            VowPage.Create(_canvas.transform);
            Ending.Create(_canvas.transform);
            PauseMenu.Create(_canvas.transform);
            TitleScreen.Create(_canvas.transform);
            SettingsPanel.Create(_canvas.transform);
            ChapterCard.Create(_canvas.transform);
            _wordy.AddRange(new[] { _primaryWeaponName, _secondaryWeaponName, _chamberNameText, _runStatText, _bossComboTitleText, _cinderBarText });
            foreach (BossBarSlot slot in _bossBars) _wordy.Add(slot.NameLabel);
            ScreenText.Changed += ApplyTextMode;
            ApplyTextMode();

            ShowCodexOverlay = false;
            CloseDialogue();
        }

        // =====================================================================
        // 1. 可自由漫步主城【拾烬圣所·万象裂口】无遮挡轻量级 HUD
        // =====================================================================
        private void BuildWalkableHubHud(Transform root)
        {
            RectTransform hubRt = CrucibleUIBuilder.StretchRect("WalkableHubHUD", root);
            _hubHudRoot = hubRt.gameObject;

            // 左上角：当前化身英雄铭牌 + 永恒星烬计数
            Image heroBar = CrucibleUIBuilder.CreateSlicedPanel("HubHeroPlaque", hubRt, CrucibleUIBuilder.FrameHudGlass,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -22f), new Vector2(380f, 92f));
            _hubPlaque = heroBar.rectTransform;

            Image avBox = CrucibleUIBuilder.CreateSlicedPanel("AvatarBox", heroBar.transform, CrucibleUIBuilder.FrameObsidianGold,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(68f, 68f));
            _hubHeroAvatar = CrucibleUIBuilder.CreateSpriteIcon("Avatar", avBox.transform,
                PixelArtFactory.GetDiverSprite(0, Color.red, Color.yellow, 0),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 54f));

            _hubHeroLabel = CrucibleUIBuilder.CreateText("HeroTitle", heroBar.transform, "", 20,
                CrucibleUIBuilder.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(96f, -14f), new Vector2(-110f, 30f), true);

            CrucibleUIBuilder.CreateSpriteIcon("CinderGem", heroBar.transform, PixelArtFactory.GetHudIconSprite("cinder"),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(96f, 15f), new Vector2(24f, 24f));
            _hubCinderLabel = CrucibleUIBuilder.CreateText("CinderTxt", heroBar.transform, "永恒星烬 25", 15,
                new Color(0.92f, 0.72f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(126f, 14f), new Vector2(-140f, 26f));

            OneLine(_hubHeroLabel, _hubCinderLabel);

            Vector2 bottomMid = new Vector2(0.5f, 0f);
            _hubPactStatusLabel = CrucibleUIBuilder.CreateText("Hint", hubRt, "", 19, CrucibleUIBuilder.TextPrimary,
                TextAnchor.MiddleCenter, FontStyle.Normal, bottomMid, bottomMid, bottomMid, new Vector2(0f, 34f), new Vector2(1100f, 32f), true);

            // 右上角：万象宝鉴按钮
            CrucibleUIBuilder.CreateStyledButton("HubCodexBtn", hubRt, "图鉴  Tab", 17, CrucibleUIBuilder.FrameBtnSlate,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(150f, 52f),
                () => { ShowCodexOverlay = true; }, out Text codexTxt);
            CrucibleUIBuilder.CreateStyledButton("HubHeroBtn", hubRt, "更换主角  C", 17, CrucibleUIBuilder.FrameBtnEmber,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-186f, -22f), new Vector2(180f, 52f),
                () => HeroSelectScreen.Instance.Open(), out Text heroTxt);
            ScreenText.Bind(codexTxt.GetComponentInParent<Button>(true).gameObject);
            ScreenText.Bind(heroTxt.GetComponentInParent<Button>(true).gameObject);
            ScreenText.Bind(IconButton(hubRt, "book", -24f, () => ShowCodexOverlay = true), false);
            ScreenText.Bind(IconButton(hubRt, "mask", -98f, () => HeroSelectScreen.Instance.Open()), false);
            _wordy.Add(_hubHeroLabel);
            _wordy.Add(_hubPactStatusLabel);
        }

        // =====================================================================
        // 2. 底部鎏金 RPG 角色肖像剧情对话与多分支选择框
        // =====================================================================
        private void BuildRpgDialogueOverlay(Transform root)
        {
            RectTransform dlgWrap = CrucibleUIBuilder.StretchRect("RpgDialogueOverlay", root);
            _dialogueRoot = dlgWrap.gameObject;

            Image box = CrucibleUIBuilder.CreateSlicedPanel("DialogueBox", dlgWrap, CrucibleUIBuilder.FrameObsidianGold,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(1640f, 326f));
            _dlgBoxRt = box.rectTransform;
            _dlgGroup = _dialogueRoot.AddComponent<CanvasGroup>();
            PadFocus.Attach(_dialogueRoot, true, () => _dlgTypewriterChars >= _dlgFullString.Length);

            // 左侧立绘框：高出对话框一截，人物像站在框边说话
            Image portFrame = CrucibleUIBuilder.CreateSlicedPanel("PortraitFrame", box.transform, CrucibleUIBuilder.FrameCardSelected,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 18f), new Vector2(428f, 512f));
            _dlgPortraitImg = CrucibleUIBuilder.CreateSpriteIcon("PortraitSprite", portFrame.transform,
                PixelArtFactory.GetHubNpcSprite("blacksmith", 0),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(396f, 480f));
            _dlgLiving = LivingPortrait.Create(CrucibleUIBuilder.StretchRect("Living", portFrame.transform, 13f, 13f, 13f, 13f));
            _dlgLiving.Zoom = 0.56f;
            _dlgLiving.Focus = new Vector2(405f, 452f);

            // 说话人姓名与头衔铭牌
            _dlgSpeakerName = CrucibleUIBuilder.CreateText("SpeakerName", box.transform, "", 34, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(474f, -18f), new Vector2(680f, 46f));
            _dlgSpeakerName.font = CrucibleUIBuilder.GetTitleFont();

            _dlgSpeakerTitle = CrucibleUIBuilder.CreateText("SpeakerTitle", box.transform, "", 18, CrucibleUIBuilder.TextMuted,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(477f, -64f), new Vector2(680f, 26f));

            // 中部剧情正文区
            _dlgBodyText = CrucibleUIBuilder.CreateText("DialogueBody", box.transform, "", 19, CrucibleUIBuilder.TextPrimary,
                TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(476f, -104f), new Vector2(-966f, -124f));

            // 右侧分支互动选项按钮栈（最多 5 项）
            for (int i = 0; i < 5; i++)
            {
                int slot = i;
                Button cb = CrucibleUIBuilder.CreateStyledButton($"Choice_{i}", box.transform, "", 19, CrucibleUIBuilder.FrameBtnSlate,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f - i * 58f), new Vector2(436f, 50f),
                    () => _dlgChoiceCallbacks[slot]?.Invoke(), out Text lbl);
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.offsetMin = new Vector2(22f, 4f);
                _dlgChoiceBtns.Add(cb);
                _dlgChoiceBgs.Add(cb.GetComponent<Image>());
                _dlgChoiceLabels.Add(lbl);
                _dlgChoiceCallbacks.Add(null);
            }
        }

        // =====================================================================
        // 4. 局内战斗 HUD、万象宝鉴与结算界面
        // =====================================================================
        private int _dlgShownChars;

        /// <summary>逐字显示时跳过颜色标签，半截标签不会漏到屏幕上。</summary>
        private static string Reveal(string full, int count)
        {
            if (count >= full.Length) return full;
            int open = full.LastIndexOf('<', Mathf.Max(0, count - 1));
            if (open >= 0 && full.IndexOf('>', open) >= count) count = full.IndexOf('>', open) + 1;
            string cut = full.Substring(0, count);
            return cut.LastIndexOf("<color") > cut.LastIndexOf("</color>") ? cut + "</color>" : cut;
        }

        /// <summary>鼠标离屏幕中心多远，-1~1。立绘会朝它微微偏过去。</summary>
        public static Vector2 PointerLook()
        {
            if (ScriptedInput.On) return Vector2.zero;
            if (Keys.UsingPad) return Keys.PadLook;
            Vector3 m = Input.mousePosition;
            return new Vector2(Mathf.Clamp(m.x / Mathf.Max(1, Screen.width) * 2f - 1f, -1f, 1f), Mathf.Clamp(m.y / Mathf.Max(1, Screen.height) * 2f - 1f, -1f, 1f));
        }

        private Image _hurtVignette, _dyingEdge;
        private float _hurtTimer;

        /// <summary>受伤时屏幕四周压一圈暗红，提醒玩家“刚才挨了一下”。</summary>
        public void FlashHurt() => _hurtTimer = 0.45f;

        private static Sprite MakeVignette()
        {
            const int w = 64, h = 36;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / w - 0.5f) * 2f, dy = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.28f, Mathf.Sqrt(dx * dx + dy * dy)));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private void BuildInGameHud(Transform root)
        {
            RectTransform hud = CrucibleUIBuilder.StretchRect("InGameHUD", root);
            _hudRoot = hud.gameObject;

            CreateCornerShade(hud, new Vector2(0f, 1f), new Vector2(1080f, 560f));
            _hurtVignette = CrucibleUIBuilder.StretchRect("HurtVignette", hud).gameObject.AddComponent<Image>();
            _hurtVignette.sprite = MakeVignette();
            _hurtVignette.raycastTarget = false;
            _hurtVignette.color = Color.clear;
            // 濒死用的一圈放大了，只在最外沿露出来
            _dyingEdge = CrucibleUIBuilder.StretchRect("DyingEdge", hud).gameObject.AddComponent<Image>();
            _dyingEdge.sprite = _hurtVignette.sprite;
            _dyingEdge.raycastTarget = false;
            _dyingEdge.color = Color.clear;
            _dyingEdge.rectTransform.localScale = Vector3.one * 1.3f;
            Vector2 tl = new Vector2(0f, 1f);

            Image portraitBox = CrucibleUIBuilder.CreateSlicedPanel("PortraitBox", hud, CrucibleUIBuilder.FrameObsidianGold,
                tl, tl, tl, new Vector2(24f, -22f), new Vector2(116f, 116f));
            RectTransform portraitMask = CrucibleUIBuilder.StretchRect("Mask", portraitBox.transform, 9f, 9f, 9f, 9f);
            portraitMask.gameObject.AddComponent<RectMask2D>();
            _portraitImg = CrucibleUIBuilder.CreateSpriteIcon("Portrait", portraitMask, null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(98f, 98f));

            for (int i = 0; i < 10; i++)
                _heartIcons.Add(CrucibleUIBuilder.CreateSpriteIcon($"Heart_{i}", hud, PixelArtFactory.GetHudIconSprite("heart_full"),
                    tl, tl, tl, new Vector2(152f + i * 44f, -18f), new Vector2(46f, 46f)));
            for (int i = 0; i < 8; i++)
                _armorIcons.Add(CrucibleUIBuilder.CreateSpriteIcon($"Armor_{i}", hud, PixelArtFactory.GetHudIconSprite("armor"),
                    tl, tl, tl, new Vector2(152f + i * 34f, -64f), new Vector2(36f, 36f)));

            RectTransform cinderTrack = CrucibleUIBuilder.CreateRect("CinderTrack", hud, tl, tl, tl, new Vector2(156f, -106f), new Vector2(264f, 12f));
            cinderTrack.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.02f, 0.05f, 0.85f);
            _cinderBarFill = CreateFill(cinderTrack, 2f, Image.FillMethod.Horizontal, new Color(0.22f, 0.82f, 0.98f));
            _cinderBarText = CrucibleUIBuilder.CreateText("CinderLabel", hud, "", 16, Color.white,
                TextAnchor.MiddleLeft, FontStyle.Bold, tl, tl, tl, new Vector2(432f, -100f), new Vector2(300f, 24f));

            _echoKey = CrucibleUIBuilder.CreateSpriteIcon("EchoKey", hud, ScreenText.Icon("key_x"), tl, tl, tl, new Vector2(430f, -96f), new Vector2(34f, 34f)).gameObject;
            KeyGlyph.Bind(_echoKey, "key_x");
            _coinCountText = CreateEconomyChip(hud, "coin", new Vector2(28f, -154f), new Color(1f, 0.86f, 0.46f));
            _keyCountText = CreateEconomyChip(hud, "key", new Vector2(126f, -154f), new Color(1f, 0.93f, 0.66f));
            _curseCountText = CreateEconomyChip(hud, "curse", new Vector2(210f, -154f), new Color(0.88f, 0.66f, 1f));

            // 左下：主枪、副枪、双枪共鸣；右侧依次是专属技能与法器
            Vector2 bl = Vector2.zero;
            CreateCornerShade(hud, bl, new Vector2(1280f, 640f));
            _weaponDeckFrame = CrucibleUIBuilder.CreateSlicedPanel("WeaponDeck", hud, CrucibleUIBuilder.FrameObsidianGold,
                bl, bl, bl, new Vector2(24f, 24f), new Vector2(384f, 116f));
            _primaryWeaponIcon = CrucibleUIBuilder.CreateSpriteIcon("PrimaryWpnSprite", _weaponDeckFrame.transform,
                PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(1)),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(112f, 74f));
            _primaryWeaponName = CrucibleUIBuilder.CreateText("WpnName", _weaponDeckFrame.transform, "", 19, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleLeft, FontStyle.Bold, tl, tl, tl, new Vector2(152f, -14f), new Vector2(216f, 28f));
            _primaryWeaponMeta = CrucibleUIBuilder.CreateText("WpnMeta", _weaponDeckFrame.transform, "", 14, CrucibleUIBuilder.TextMuted,
                TextAnchor.MiddleRight, FontStyle.Normal, tl, tl, tl, new Vector2(252f, -54f), new Vector2(112f, 24f));
            _primaryAmmoText = CrucibleUIBuilder.CreateText("AmmoReadout", _weaponDeckFrame.transform, "", 28, Color.white,
                TextAnchor.MiddleLeft, FontStyle.Bold, tl, tl, tl, new Vector2(152f, -44f), new Vector2(120f, 38f));
            OneLine(_primaryWeaponName, _primaryWeaponMeta, _primaryAmmoText);
            RectTransform magTrack = CrucibleUIBuilder.CreateRect("MagTrack", _weaponDeckFrame.transform, tl, tl, tl, new Vector2(152f, -88f), new Vector2(210f, 8f));
            magTrack.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            _magFillBar = CreateFill(magTrack, 1f, Image.FillMethod.Horizontal, CrucibleUIBuilder.GoldBright);

            Image secCard = CrucibleUIBuilder.CreateSlicedPanel("SecondaryWpnPreview", hud, CrucibleUIBuilder.FrameHudGlass,
                bl, bl, bl, new Vector2(24f, 146f), new Vector2(284f, 50f));
            _secondaryPreviewGo = secCard.gameObject;
            _secCardRt = secCard.rectTransform;
            _secondaryWeaponIcon = CrucibleUIBuilder.CreateSpriteIcon("SecIcon", secCard.transform, PixelArtFactory.GetWeaponSprite(WeaponCatalog.Get(2)),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 32f));
            _secondaryWeaponName = CrucibleUIBuilder.CreateText("SecName", secCard.transform, "", 15, CrucibleUIBuilder.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, bl, Vector2.one, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(-92f, 0f));

            RectTransform syn = CrucibleUIBuilder.CreateRect("SynergyNote", hud, bl, bl, bl, new Vector2(28f, 204f), new Vector2(560f, 54f));
            _synergyRibbonGo = syn.gameObject;
            _synergyRibbonText = CrucibleUIBuilder.CreateText("SynTxt", syn, "", 17, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleLeft, FontStyle.Bold, tl, tl, tl, new Vector2(0f, 0f), new Vector2(560f, 26f));
            _synergyDescText = CrucibleUIBuilder.CreateText("SynDesc", syn, "", 15, new Color(0.88f, 0.85f, 0.92f),
                TextAnchor.MiddleLeft, FontStyle.Normal, tl, tl, tl, new Vector2(0f, -26f), new Vector2(560f, 24f));

            _skillFrame = CreateAbilitySlot(hud, 424f, "Shift", out _skillIcon, out _skillCooldownFill, out _skillCooldownText);
            _skillCooldownFill.fillMethod = Image.FillMethod.Radial360;
            _skillCooldownFill.fillOrigin = (int)Image.Origin360.Top;
            _skillCooldownFill.fillClockwise = false;
            _skillCooldownFill.color = new Color(0.02f, 0.01f, 0.04f, 0.74f);
            _skillSlotGo = _skillFrame.gameObject;
            _activeRelicFrame = CreateAbilitySlot(hud, 538f, "F", out _activeRelicIcon, out _activeRelicChargeFill, out _activeRelicPct);
            _activeRelicChargeFill.fillMethod = Image.FillMethod.Vertical;
            _activeRelicChargeFill.fillOrigin = (int)Image.OriginVertical.Top; // 没充满的部分从上往下盖暗，充满后图标全亮
            _activeRelicChargeFill.color = new Color(0.02f, 0.01f, 0.04f, 0.74f);

            // 完美装填游标条 (主城靶场练枪与地牢内均可生效)
            Image reloadTrack = CrucibleUIBuilder.CreateSlicedPanel("ActiveReloadGauge", _canvas.transform, CrucibleUIBuilder.FrameObsidianGold,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 76f), new Vector2(220f, 22f));
            _reloadBarGo = reloadTrack.gameObject;
            RectTransform sweetRt = CrucibleUIBuilder.CreateRect("GoldenSweetZone", reloadTrack.transform,
                new Vector2(0.34f, 0f), new Vector2(0.64f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, -6f));
            sweetRt.gameObject.AddComponent<Image>().color = new Color(1f, 0.85f, 0.22f, 0.9f);

            _reloadCursorRt = CrucibleUIBuilder.CreateRect("ReloadTick", reloadTrack.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 30f));
            _reloadCursorRt.gameObject.AddComponent<Image>().color = Color.white;
            _reloadBarGo.SetActive(false);

            // 双王组合血条
            RectTransform bossArea = CrucibleUIBuilder.CreateRect("BossEncounterCluster", hud,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(720f, 165f));
            _bossClusterGo = bossArea.gameObject;
            _bossCluster = bossArea;

            Image comboCrest = CrucibleUIBuilder.CreateSlicedPanel("ComboCrest", bossArea, CrucibleUIBuilder.FrameCardSelected,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(540f, 36f));
            _comboCrestImg = comboCrest;
            _bossComboTitleText = CrucibleUIBuilder.CreateText("ComboTitle", comboCrest.transform, "", 18, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Bold, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);

            for (int i = 0; i < 3; i++)
            {
                Image barBg = CrucibleUIBuilder.CreateSlicedPanel($"BossBar_{i}", bossArea, CrucibleUIBuilder.FrameObsidianGold,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f - i * 44f), new Vector2(680f, 38f));

                Image port = CrucibleUIBuilder.CreateSpriteIcon("Portrait", barBg.transform,
                    BossRig.Face(0),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(32f, 32f));

                RectTransform hpFillRt = CrucibleUIBuilder.CreateRect("HpFill", barBg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(-54f, -10f));
                Image hpFill = hpFillRt.gameObject.AddComponent<Image>();
                hpFill.sprite = PixelArtFactory.GetWhitePixel();
                hpFill.type = Image.Type.Filled;
                hpFill.fillMethod = Image.FillMethod.Horizontal;
                hpFill.color = new Color(0.92f, 0.24f, 0.30f);

                Text nm = CrucibleUIBuilder.CreateText("BossLabel", barBg.transform, "", 15, Color.white,
                    TextAnchor.MiddleCenter, FontStyle.Bold,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(-36f, 0f), true);

                _bossBars.Add(new BossBarSlot { Root = barBg.gameObject, Portrait = port, Fill = hpFill, NameLabel = nm });
            }
            _bossClusterGo.SetActive(false);

            // 右上：小地图与楼层信息
            Vector2 tr = Vector2.one;
            CreateCornerShade(hud, tr, new Vector2(1000f, 640f));
            Image mapPanel = CrucibleUIBuilder.CreateSlicedPanel("MinimapPanel", hud, CrucibleUIBuilder.FrameHudGlass,
                tr, tr, tr, new Vector2(-24f, -22f), new Vector2(252f, 196f));
            _minimapPanel = mapPanel.rectTransform;
            _minimapContentRt = CrucibleUIBuilder.StretchRect("MapViewport", mapPanel.transform, 12f, 12f, 12f, 12f);
            _minimapContentRt.gameObject.AddComponent<RectMask2D>();
            _chamberNameText = CrucibleUIBuilder.CreateText("ChamberTxt", hud, "", 22, new Color(0.98f, 0.93f, 0.84f),
                TextAnchor.MiddleRight, FontStyle.Bold, tr, tr, tr, new Vector2(-28f, -226f), new Vector2(420f, 32f));
            _chamberNameText.font = CrucibleUIBuilder.GetTitleFont();
            _runStatText = CrucibleUIBuilder.CreateText("RunStat", hud, "", 15, CrucibleUIBuilder.TextMuted,
                TextAnchor.MiddleRight, FontStyle.Normal, tr, tr, tr, new Vector2(-28f, -258f), new Vector2(420f, 24f));

            // 全局共用事件横幅与拾取鉴赏卡片（挂载在根Canvas上以便主城试射与地牢均可弹出）
            Image bannerImg = CrucibleUIBuilder.CreateSlicedPanel("EventBanner", _canvas.transform, CrucibleUIBuilder.FrameObsidianGold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(760f, 54f));
            _bannerGo = bannerImg.gameObject;
            _bannerCg = _bannerGo.AddComponent<CanvasGroup>();
            _bannerCg.blocksRaycasts = false;
            _bannerLabel = CrucibleUIBuilder.CreateText("BannerText", bannerImg.transform, "", 20, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Bold, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, 0f), true);
            _bannerGo.SetActive(false);

            Image toastImg = CrucibleUIBuilder.CreateSlicedPanel("PickupToast", _canvas.transform, CrucibleUIBuilder.FrameCardSelected,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(620f, 92f));
            _toastGo = toastImg.gameObject;
            _toastCg = _toastGo.AddComponent<CanvasGroup>();
            _toastCg.blocksRaycasts = false;
            _toastIcon = CrucibleUIBuilder.CreateSpriteIcon("ToastSprite", toastImg.transform, PixelArtFactory.GetHudIconSprite("cinder"),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(76f, 52f));
            _toastTitleText = CrucibleUIBuilder.CreateText("ToastTitle", toastImg.transform, "", 19, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(108f, -12f), new Vector2(-124f, 28f), true);
            _toastDescText = CrucibleUIBuilder.CreateText("ToastDesc", toastImg.transform, "", 14, CrucibleUIBuilder.TextPrimary,
                TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(108f, -44f), new Vector2(-124f, 40f));
            _toastGo.SetActive(false);
        }

        /// <summary>角落里的柔和压暗，让无底板的血量和弹药在任何地砖上都读得清。</summary>
        private static Image CreateCornerShade(Transform hud, Vector2 corner, Vector2 size)
        {
            Image shade = CrucibleUIBuilder.CreateSpriteIcon("CornerShade", hud, CrucibleUIBuilder.SoftGlow,
                corner, corner, new Vector2(0.5f, 0.5f), Vector2.zero, size, false);
            shade.color = new Color(0.02f, 0.01f, 0.04f, 0.70f);
            return shade;
        }

        private static Image CreateFill(Transform track, float pad, Image.FillMethod method, Color color)
        {
            Image img = CrucibleUIBuilder.StretchRect("Fill", track, pad, pad, pad, pad).gameObject.AddComponent<Image>();
            img.sprite = PixelArtFactory.GetWhitePixel();
            img.type = Image.Type.Filled;
            img.fillMethod = method;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateAbilitySlot(Transform hud, float x, string key, out Image icon, out Image fill, out Text state)
        {
            Vector2 bl = Vector2.zero, mid = new Vector2(0.5f, 0.5f);
            Image frame = CrucibleUIBuilder.CreateSlicedPanel($"Slot_{key}", hud, CrucibleUIBuilder.FrameObsidianGold, bl, bl, bl, new Vector2(x, 24f), new Vector2(102f, 116f));
            icon = CrucibleUIBuilder.CreateSpriteIcon("Icon", frame.transform, null, mid, mid, mid, new Vector2(0f, 10f), new Vector2(64f, 64f));
            fill = CreateFill(frame.transform, 10f, Image.FillMethod.Radial360, Color.white);
            state = CrucibleUIBuilder.CreateText("State", frame.transform, "", 24, Color.white,
                TextAnchor.MiddleCenter, FontStyle.Bold, mid, mid, mid, new Vector2(0f, 10f), new Vector2(90f, 40f), true);
            Text cap = CrucibleUIBuilder.CreateText("Key", frame.transform, key, 15, new Color(0.96f, 0.88f, 0.70f),
                TextAnchor.MiddleCenter, FontStyle.Bold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 11f), new Vector2(80f, 22f));
            ScreenText.Bind(cap.gameObject);
            return frame;
        }

        /// <summary>数字和名字永远只占一行：各系统字体宽窄不同，宁可伸出去一点也不折行。</summary>
        private static void OneLine(params Text[] texts)
        {
            foreach (Text t in texts) t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private static Text CreateEconomyChip(Transform parent, string iconKind, Vector2 pos, Color textColor)
        {
            CrucibleUIBuilder.CreateSpriteIcon($"Icon_{iconKind}", parent, PixelArtFactory.GetHudIconSprite(iconKind),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos + new Vector2(-4f, 4f), new Vector2(34f, 34f));
            Text val = CrucibleUIBuilder.CreateText($"Val_{iconKind}", parent, "0", 18, textColor,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos + new Vector2(30f, 1f), new Vector2(68f, 26f), true);
            OneLine(val);
            return val;
        }

        // =====================================================================
        // 5. 万象宝鉴 3x4 像素图鉴卡片画廊 & 结算界面
        // =====================================================================
        private void BuildCodexModal(Transform root)
        {
            RectTransform modalDim = CrucibleUIBuilder.StretchRect("CodexModalBackdrop", root);
            _codexModalRoot = modalDim.gameObject;
            PadFocus.Attach(_codexModalRoot, false);
            modalDim.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.015f, 0.04f, 0.86f);

            Image win = CrucibleUIBuilder.CreateSlicedPanel("CodexWindow", modalDim, CrucibleUIBuilder.FrameObsidianGold,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1740f, 960f));

            CrucibleUIBuilder.CreateText("Title", win.transform, "万象宝鉴", 26, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(680f, 38f), true);

            Button gmBtn = CrucibleUIBuilder.CreateStyledButton("BtnGodMode", win.transform, "无敌试武: 关", 15, CrucibleUIBuilder.FrameBtnSlate,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-336f, -16f), new Vector2(158f, 42f),
                () =>
                {
                    if (PlayerController.Instance != null)
                    {
                        PlayerController.Instance.GodModeSandbox = !PlayerController.Instance.GodModeSandbox;
                        GameManager.Instance.TestRun = true;
                        RefreshCodexGrid();
                    }
                }, out _godModeBtnLabel);
            _godModeBtnGo = gmBtn.gameObject;

            Button retBtn = CrucibleUIBuilder.CreateStyledButton("BtnReturnHub", win.transform, "归返拾烬圣所", 15, CrucibleUIBuilder.FrameBtnEmber,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-170f, -16f), new Vector2(154f, 42f),
                () =>
                {
                    ShowCodexOverlay = false;
                    GameManager.Instance.ReturnToSanctuary();
                }, out _);
            _returnSanctuaryBtnGo = retBtn.gameObject;

            CrucibleUIBuilder.CreateStyledButton("BtnClose", win.transform, "关闭 [Tab]", 15, CrucibleUIBuilder.FrameBtnEmerald,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -16f), new Vector2(134f, 42f),
                () =>
                {
                    ShowCodexOverlay = false;
                    if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
                }, out Text shut);
            KeyText.Bind(shut, "关闭 [{0}]", "Tab", "B", "○");

            string[] tabNames =
            {
                $"百器谱 ({WeaponCatalog.All.Count})",
                $"饰品法器 ({RelicCatalog.All.Count})",
                $"妄象孽物 ({MonsterAndBossCatalog.AllMonsters.Count})",
                $"双王 ({MonsterAndBossCatalog.AllCombos.Count})",
                $"合璧 ({GunPairs.All.Length})",
                $"炉印 ({Marks.All.Length})"
            };
            for (int t = 0; t < tabNames.Length; t++)
            {
                int tabIdx = t;
                Button tb = CrucibleUIBuilder.CreateStyledButton($"Tab_{t}", win.transform, tabNames[t], 16, CrucibleUIBuilder.FrameCardIdle,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f + t * 204f, -70f), new Vector2(192f, 44f),
                    () =>
                    {
                        _codexTab = tabIdx;
                        _codexPage = 0;
                        RefreshCodexGrid();
                    }, out _);
                _codexTabBgs.Add(tb.GetComponent<Image>());
            }

            Image searchBox = CrucibleUIBuilder.CreateSlicedPanel("SearchFieldBg", win.transform, CrucibleUIBuilder.FrameCardIdle,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -70f), new Vector2(360f, 44f));
            _codexSearchInput = searchBox.gameObject.AddComponent<InputField>();
            Text ph = CrucibleUIBuilder.CreateText("Placeholder", searchBox.transform, "输入名称或词条搜索…", 15, CrucibleUIBuilder.TextMuted,
                TextAnchor.MiddleLeft, FontStyle.Italic, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -8f));
            Text inpTxt = CrucibleUIBuilder.CreateText("InputText", searchBox.transform, "", 15, Color.white,
                TextAnchor.MiddleLeft, FontStyle.Normal, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -8f));
            _codexSearchInput.placeholder = ph;
            _codexSearchInput.textComponent = inpTxt;
            _codexSearchInput.onValueChanged.AddListener(val =>
            {
                _codexSearch = val ?? "";
                _codexPage = 0;
                RefreshCodexGrid();
            });

            RectTransform famBar = CrucibleUIBuilder.CreateRect("WeaponFamilyFilterBar", win.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(-56f, 36f));
            _codexFamilyBar = famBar.gameObject;
            for (int f = -1; f < 8; f++)
            {
                int famVal = f;
                string lbl = f < 0 ? "全部八系" : LoreAndClassesDatabase.GetFamilyNameCn((WeaponFamily)f);
                Button fb = CrucibleUIBuilder.CreateStyledButton($"Fam_{f}", famBar, lbl, 14, CrucibleUIBuilder.FrameCardIdle,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2((f + 1) * 132f, 0f), new Vector2(124f, 34f),
                    () =>
                    {
                        _codexFamilyFilter = famVal;
                        _codexPage = 0;
                        RefreshCodexGrid();
                    }, out _);
                _codexFamilyBtnBgs.Add(fb.GetComponent<Image>());
            }

            for (int i = 0; i < 12; i++)
            {
                int col = i % 3;
                int row = i / 3;
                Vector2 cardPos = new Vector2(28f + col * 566f, -172f - row * 176f);
                Image cBg = CrucibleUIBuilder.CreateSlicedPanel($"CodexCard_{i}", win.transform, CrucibleUIBuilder.FrameCardIdle,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), cardPos, new Vector2(552f, 164f));

                Image iconPed = CrucibleUIBuilder.CreateSlicedPanel("SpritePedestal", cBg.transform, CrucibleUIBuilder.FrameObsidianGold,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(118f, 132f));

                Image icA = CrucibleUIBuilder.CreateSpriteIcon("IconA", iconPed.transform, PixelArtFactory.GetHudIconSprite("cinder"),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 68f));
                Image icB = CrucibleUIBuilder.CreateSpriteIcon("IconB", iconPed.transform, PixelArtFactory.GetHudIconSprite("cinder"),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, -18f), new Vector2(58f, 58f));
                icB.gameObject.SetActive(false);

                Text cTitle = CrucibleUIBuilder.CreateText("Title", cBg.transform, "", 18, CrucibleUIBuilder.GoldBright,
                    TextAnchor.MiddleLeft, FontStyle.Bold,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(146f, -12f), new Vector2(-160f, 28f), true);

                Text cMeta = CrucibleUIBuilder.CreateText("Meta", cBg.transform, "", 13, CrucibleUIBuilder.CyanGlow,
                    TextAnchor.MiddleLeft, FontStyle.Bold,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(146f, -42f), new Vector2(-160f, 22f));

                Text cLore = CrucibleUIBuilder.CreateText("Lore", cBg.transform, "", 13, CrucibleUIBuilder.TextMuted,
                    TextAnchor.UpperLeft, FontStyle.Normal,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(146f, -68f), new Vector2(-160f, 56f));

                CodexCardWidget widget = new CodexCardWidget
                {
                    Root = cBg.gameObject,
                    IconA = icA,
                    IconB = icB,
                    Title = cTitle,
                    Meta = cMeta,
                    Lore = cLore
                };

                Button actBtn = CrucibleUIBuilder.CreateStyledButton("ActionBtn", cBg.transform, "装备试射", 13, CrucibleUIBuilder.FrameBtnEmerald,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 10f), new Vector2(142f, 34f),
                    () => widget.PendingAction?.Invoke(), out Text actLbl);
                widget.ActionBtnGo = actBtn.gameObject;
                widget.ActionBtnLabel = actLbl;

                _codexCards.Add(widget);
            }

            CrucibleUIBuilder.CreateStyledButton("PrevPage", win.transform, "◂ 上一页", 16, CrucibleUIBuilder.FrameBtnSlate,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 18f), new Vector2(140f, 44f),
                () => { _codexPage = (_codexPage - 1 + _codexTotalPages) % Mathf.Max(1, _codexTotalPages); RefreshCodexGrid(); }, out _);

            _codexPageLabel = CrucibleUIBuilder.CreateText("PageInfo", win.transform, "第 1 / 27 页", 17, CrucibleUIBuilder.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(210f, 44f));

            CrucibleUIBuilder.CreateStyledButton("NextPage", win.transform, "下一页 ▸", 16, CrucibleUIBuilder.FrameBtnSlate,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(190f, 18f), new Vector2(140f, 44f),
                () => { _codexPage = (_codexPage + 1) % Mathf.Max(1, _codexTotalPages); RefreshCodexGrid(); }, out _);
        }

        /// <summary>正式出征时试枪会让这一局不给奖励，按下去之前就写明白。</summary>
        private static string TestTag(string act) => GameManager.Instance != null && GameManager.Instance.IsInRun && !GameManager.Instance.TestRun ? act + " · 不计奖" : act;

        private void RefreshCodexGrid()
        {
            if (_codexModalRoot == null) return;
            bool inRun = GameManager.Instance != null && GameManager.Instance.IsInRun;
            bool canEquip = PlayerController.Instance != null; // 主城试武靶场与地牢内均可直接换枪试射！
            _godModeBtnGo.SetActive(inRun);
            _returnSanctuaryBtnGo.SetActive(inRun);
            if (inRun && PlayerController.Instance != null)
                _godModeBtnLabel.text = PlayerController.Instance.GodModeSandbox ? "✦ 无敌试武: 开启" : TestTag("无敌试武");

            for (int t = 0; t < _codexTabBgs.Count; t++)
                _codexTabBgs[t].sprite = (t == _codexTab) ? CrucibleUIBuilder.FrameCardSelected : CrucibleUIBuilder.FrameCardIdle;

            _codexFamilyBar.SetActive(_codexTab == 0);
            if (_codexTab == 0)
            {
                for (int f = 0; f < _codexFamilyBtnBgs.Count; f++)
                    _codexFamilyBtnBgs[f].sprite = (f - 1 == _codexFamilyFilter) ? CrucibleUIBuilder.FrameCardSelected : CrucibleUIBuilder.FrameCardIdle;
            }

            if (_codexTab == 0) PopulateWeaponCodexCards(canEquip);
            else if (_codexTab == 1) PopulateRelicCodexCards(inRun);
            else if (_codexTab == 2) PopulateMonsterCodexCards();
            else if (_codexTab == 3) PopulateBossComboCodexCards(inRun);
            else if (_codexTab == 4) PopulatePairCards(canEquip);
            else PopulateMarkCards();
        }

        private void PopulateWeaponCodexCards(bool canEquip)
        {
            List<WeaponDefinition> list = new List<WeaponDefinition>();
            foreach (var w in WeaponCatalog.All)
            {
                if (_codexFamilyFilter >= 0 && (int)w.Family != _codexFamilyFilter) continue;
                if (!string.IsNullOrEmpty(_codexSearch) && !w.NameCn.Contains(_codexSearch) && !w.LoreCn.Contains(_codexSearch)) continue;
                list.Add(w);
            }
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {list.Count} 把)";

            int start = _codexPage * 12;
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = start + i;
                if (idx >= list.Count) { card.Root.SetActive(false); continue; }
                card.Root.SetActive(true);

                WeaponDefinition w = list[idx];
                card.IconA.rectTransform.anchoredPosition = Vector2.zero;
                card.IconA.rectTransform.sizeDelta = new Vector2(96f, 54f);
                card.IconA.sprite = PixelArtFactory.GetWeaponSprite(w);
                card.IconB.gameObject.SetActive(false);
                card.Title.text = $"#{w.Id:D3}  {w.NameCn}";
                card.Title.color = PixelArtFactory.GetRarityColor(w.Rarity);
                card.Meta.text = $"{LoreAndClassesDatabase.GetRarityNameCn(w.Rarity)} · {LoreAndClassesDatabase.GetFamilyNameCn(w.Family)}  |  伤:{w.BaseDamage * Difficulty.Damage:0.#}  速:{w.FireRate}/s  匣:{w.MagazineSize}";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, w.LoreCn, 15, 13);
                card.ActionBtnGo.SetActive(canEquip);
                card.ActionBtnLabel.text = TestTag("装备试射");
                card.PendingAction = () =>
                {
                    PlayerController.Instance?.AcquireWeapon(w);
                    if (GameManager.Instance != null && GameManager.Instance.IsInRun) GameManager.Instance.TestRun = true;
                    ShowCodexOverlay = false;
                    if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
                };
            }
        }

        private void PopulatePairCards(bool canEquip)
        {
            var list = new List<GunPairs.Pair>();
            foreach (GunPairs.Pair p in GunPairs.All)
            {
                string names = p.NameCn + WeaponCatalog.Get(p.A).NameCn + WeaponCatalog.Get(p.B).NameCn + p.Text;
                if (string.IsNullOrEmpty(_codexSearch) || names.Contains(_codexSearch)) list.Add(p);
            }
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {list.Count} 对)";
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = _codexPage * 12 + i;
                card.Root.SetActive(idx < list.Count);
                if (idx >= list.Count) continue;
                GunPairs.Pair p = list[idx];
                WeaponDefinition a = WeaponCatalog.Get(p.A), b = WeaponCatalog.Get(p.B);
                card.IconA.rectTransform.anchoredPosition = new Vector2(0f, 28f);
                card.IconA.rectTransform.sizeDelta = new Vector2(96f, 50f);
                card.IconA.sprite = PixelArtFactory.GetWeaponSprite(a);
                card.IconB.gameObject.SetActive(true);
                card.IconB.rectTransform.anchoredPosition = new Vector2(0f, -28f);
                card.IconB.rectTransform.sizeDelta = new Vector2(96f, 50f);
                card.IconB.sprite = PixelArtFactory.GetWeaponSprite(b);
                card.Title.text = p.NameCn;
                card.Title.color = CrucibleUIBuilder.GoldBright;
                card.Meta.text = $"{a.NameCn} ＋ {b.NameCn}";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, $"两把都背着就生效，伤害加两成半。{p.Text}。", 15, 13);
                card.ActionBtnGo.SetActive(canEquip);
                card.ActionBtnLabel.text = TestTag("一起试射");
                card.PendingAction = () =>
                {
                    PlayerController.Instance?.AcquireWeapon(a, true);
                    PlayerController.Instance?.AcquireWeapon(b);
                    if (GameManager.Instance != null && GameManager.Instance.IsInRun) GameManager.Instance.TestRun = true;
                    ShowCodexOverlay = false;
                    if (GameManager.Instance != null) GameManager.Instance.IsPaused = false;
                };
            }
        }

        private void PopulateMarkCards()
        {
            var list = new List<MarkDefinition>();
            foreach (MarkDefinition m in Marks.All) if (string.IsNullOrEmpty(_codexSearch) || m.NameCn.Contains(_codexSearch) || m.Text.Contains(_codexSearch)) list.Add(m);
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {list.Count} 张)";
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = _codexPage * 12 + i;
                card.Root.SetActive(idx < list.Count);
                if (idx >= list.Count) continue;
                MarkDefinition m = list[idx];
                card.IconA.rectTransform.anchoredPosition = Vector2.zero;
                card.IconA.rectTransform.sizeDelta = new Vector2(96f, 122f);
                card.IconA.sprite = MarkPicker.Face(m);
                card.IconB.gameObject.SetActive(false);
                card.Title.text = m.NameCn;
                card.Title.color = Color.Lerp(MarkPicker.SuitColor(m.Suit), Color.white, 0.3f);
                card.Meta.text = Marks.Has(m.Id) ? "这一局已经烙上" : "器灵之火里，三张选一张";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, m.Text, 16, 13);
                card.ActionBtnGo.SetActive(false);
            }
        }

        private void PopulateRelicCodexCards(bool inRun)
        {
            List<RelicDefinition> list = new List<RelicDefinition>();
            foreach (var r in RelicCatalog.All)
            {
                if (!string.IsNullOrEmpty(_codexSearch) && !r.NameCn.Contains(_codexSearch) && !r.DescriptionCn.Contains(_codexSearch)) continue;
                list.Add(r);
            }
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {list.Count} 件)";

            int start = _codexPage * 12;
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = start + i;
                if (idx >= list.Count) { card.Root.SetActive(false); continue; }
                card.Root.SetActive(true);

                RelicDefinition r = list[idx];
                card.IconA.rectTransform.anchoredPosition = Vector2.zero;
                card.IconA.rectTransform.sizeDelta = new Vector2(64f, 64f);
                card.IconA.sprite = PixelArtFactory.GetRelicSprite(r);
                card.IconB.gameObject.SetActive(false);
                card.Title.text = $"#{r.Id:D3}  {r.NameCn}";
                card.Title.color = PixelArtFactory.GetRarityColor(r.Rarity);
                card.Meta.text = $"{(r.IsActive ? "【主动充能法器】" : "【被动秘宝饰品】")}  ·  {LoreAndClassesDatabase.GetRarityNameCn(r.Rarity)}";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, r.DescriptionCn, 15, 13);
                card.ActionBtnGo.SetActive(inRun);
                card.ActionBtnLabel.text = TestTag("穿戴试用");
                card.PendingAction = () =>
                {
                    PlayerController.Instance?.AcquireRelic(r);
                    GameManager.Instance.TestRun = true;
                    RefreshCodexGrid();
                };
            }
        }

        private static readonly string[] Habit = { "游走射击", "蓄力猛冲", "定点旋转弹幕", "瞄准狙击", "召唤仆从", "举盾推进", "死后分裂", "瞬移背刺", "抛射轰炸", "伪装成宝箱", "鼓舞同伴", "冲上来自爆", "螺旋弹幕", "护卫球环绕", "牵引与排斥", "分身换位" };

        private void PopulateMonsterCodexCards()
        {
            List<MonsterDefinition> list = new List<MonsterDefinition>();
            foreach (var m in MonsterAndBossCatalog.AllMonsters)
            {
                if (!string.IsNullOrEmpty(_codexSearch) && !m.NameCn.Contains(_codexSearch) && !m.LoreCn.Contains(_codexSearch)) continue;
                list.Add(m);
            }
            // 前五张是精英的纹章，后面才是一只只的怪
            var crests = new List<int>();
            for (int k = 0; k < EliteCrest.Book.Length; k++)
                if (string.IsNullOrEmpty(_codexSearch) || "精英纹章".Contains(_codexSearch) || EliteCrest.Book[k].Name.Contains(_codexSearch) || EliteCrest.Book[k].Text.Contains(_codexSearch)) crests.Add(k);
            int total = crests.Count + list.Count;
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(total / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {total} 种)";

            int start = _codexPage * 12;
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = start + i;
                if (idx >= total) { card.Root.SetActive(false); continue; }
                card.Root.SetActive(true);

                if (idx < crests.Count)
                {
                    int k = crests[idx];
                    card.IconA.rectTransform.anchoredPosition = Vector2.zero;
                    card.IconA.rectTransform.sizeDelta = new Vector2(84f, 84f);
                    card.IconA.sprite = EliteCrest.Face(k);
                    card.IconB.gameObject.SetActive(false);
                    card.Title.text = "精英 · " + EliteCrest.Book[k].Name;
                    card.Title.color = Color.Lerp(EliteCrest.ToneOf(k), Color.white, 0.25f);
                    card.Meta.text = EliteCrest.Book[k].Look;
                    card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, EliteCrest.Book[k].Text, 16, 13);
                    card.ActionBtnGo.SetActive(false);
                    continue;
                }
                MonsterDefinition m = list[idx - crests.Count];
                card.IconA.rectTransform.anchoredPosition = Vector2.zero;
                card.IconA.rectTransform.sizeDelta = new Vector2(78f, 78f);
                card.IconA.sprite = MobRig.Icon(m);
                card.IconB.gameObject.SetActive(false);
                card.Title.text = $"#{m.Id:D3}  {m.NameCn}";
                card.Title.color = Color.Lerp(m.EyeOrCoreColor, Color.white, 0.35f);
                card.Meta.text = $"{LoreAndClassesDatabase.GetChamberNameCn(m.Chamber)}  |  生命:{m.MaxHp}  打法:{Habit[(int)m.Archetype]}";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, m.LoreCn, 18, 13);
                card.ActionBtnGo.SetActive(false);
            }
        }

        private void PopulateBossComboCodexCards(bool inRun)
        {
            List<BossComboDefinition> list = new List<BossComboDefinition>();
            foreach (var c in MonsterAndBossCatalog.AllCombos)
            {
                if (!string.IsNullOrEmpty(_codexSearch) && !c.ComboTitleCn.Contains(_codexSearch) && !c.DescriptionCn.Contains(_codexSearch)) continue;
                list.Add(c);
            }
            _codexTotalPages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _codexPage = Mathf.Clamp(_codexPage, 0, _codexTotalPages - 1);
            _codexPageLabel.text = $"第 {_codexPage + 1} / {_codexTotalPages} 页 (共 {list.Count} 对)";

            int start = _codexPage * 12;
            for (int i = 0; i < 12; i++)
            {
                var card = _codexCards[i];
                int idx = start + i;
                if (idx >= list.Count) { card.Root.SetActive(false); continue; }
                card.Root.SetActive(true);

                BossComboDefinition c = list[idx];
                BossDefinition bA = MonsterAndBossCatalog.GetBoss(c.BossAId);
                BossDefinition bB = MonsterAndBossCatalog.GetBoss(c.BossBId);

                card.IconA.rectTransform.anchoredPosition = new Vector2(-18f, 14f);
                card.IconA.rectTransform.sizeDelta = new Vector2(68f, 68f);
                card.IconA.sprite = BossRig.Face(bA.Id);

                card.IconB.gameObject.SetActive(true);
                card.IconB.rectTransform.anchoredPosition = new Vector2(24f, -18f);
                card.IconB.rectTransform.sizeDelta = new Vector2(58f, 58f);
                card.IconB.sprite = BossRig.Face(bB.Id);

                card.Title.text = $"#{int.Parse(c.ComboId.Substring(4)):D3}  {c.ComboTitleCn}";
                card.Title.color = CrucibleUIBuilder.GoldBright;
                card.Meta.text = $"{c.ComboSubtitleCn}  ▸  觉醒：{c.FusionEnrageTitleCn}";
                card.Lore.text = CrucibleUIBuilder.Fit(card.Lore, c.DescriptionCn, 15, 13);
                card.ActionBtnGo.SetActive(inRun);
                card.ActionBtnLabel.text = TestTag("召唤挑战");
                card.PendingAction = () =>
                {
                    if (DungeonGenerator.Instance?.CurrentRoom != null)
                    {
                        ShowCodexOverlay = false;
                        GameManager.Instance.IsPaused = false;
                        GameManager.Instance.TestRun = true;
                        BossController.SpawnBossCombination(c, DungeonGenerator.Instance.CurrentRoom, (int)GameManager.Instance.CurrentChamber);
                    }
                };
            }
        }

        // =====================================================================
        // 6. 每帧状态同步、打字机剧情揭示与转场驱动
        // =====================================================================
        private float _beat;

        /// <summary>只剩一颗心以下时的心跳：屏幕边缘跟着一紧一松，配两下闷响。越危险跳得越快，边缘压得很轻，不挡子弹。</summary>
        private float Dying(float dt)
        {
            PlayerController p = PlayerController.Instance;
            bool on = p != null && GameManager.Instance.State == GameManager.AppScreenState.InDungeonRun && p.CurrentHalfHearts > 0 && p.CurrentHalfHearts <= 2 && p.MaxHalfHearts > 2
                && !PauseMenu.IsOpen && !IsDialogueOpen && !IsSceneTransitioning && !ShowCodexOverlay;
            if (!on) { _beat = 0f; return 0f; }
            float every = p.CurrentHalfHearts == 1 ? 0.82f : 1.15f, was = _beat;
            _beat += dt;
            if (was == 0f || _beat >= every)
            {
                if (_beat >= every) _beat -= every;
                if (_beat <= 0f) _beat = 0.0001f;
                ProceduralAudioManager.Instance?.PlaySfx("heart", p.CurrentHalfHearts == 1 ? 0.85f : 0.6f);
            }
            float a = Mathf.Exp(-_beat * 7f), b = _beat > 0.19f ? Mathf.Exp(-(_beat - 0.19f) * 6f) * 0.75f : 0f;
            return (p.CurrentHalfHearts == 1 ? 0.03f : 0.015f) + Mathf.Max(a, b) * (p.CurrentHalfHearts == 1 ? 0.13f : 0.08f);
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            float dt = GameFeel.RealDt;

            _dyingEdge.color = new Color(0.80f, 0.08f, 0.16f, Dying(dt));
            if (_hurtTimer > 0f || _hurtVignette.color.a > 0f)
            {
                _hurtTimer -= dt;
                _hurtVignette.color = new Color(0.78f, 0.08f, 0.14f, Mathf.Clamp01(_hurtTimer / 0.45f) * 0.5f);
            }

            var state = GameManager.Instance.State;
            bool inSanctuary = state == GameManager.AppScreenState.TitleSanctuary;
            bool inRun = state == GameManager.AppScreenState.InDungeonRun;
            bool inEnd = state == GameManager.AppScreenState.RunVictory || state == GameManager.AppScreenState.RunDefeat;

            bool hubHud = inSanctuary && !TitleScreen.IsOpen;
            if (_hubHudRoot.activeSelf != hubHud) _hubHudRoot.SetActive(hubHud);
            bool showHud = inRun && !BossIntro.IsOpen;
            if (_hudRoot.activeSelf != showHud) _hudRoot.SetActive(showHud);
            if (_endScreenRoot.activeSelf != inEnd) _endScreenRoot.SetActive(inEnd);

            bool wantCrosshair = (inRun || inSanctuary) && !ShowCodexOverlay && !IsDialogueOpen && !IsSceneTransitioning;
            if (wantCrosshair != _crosshairActive)
            {
                _crosshairActive = wantCrosshair;
                Reticle.Show(wantCrosshair);
            }

            // 对话框从下方弹入
            _dlgOpen = IsDialogueOpen ? Mathf.Min(1f, _dlgOpen + dt * 5f) : 0f;
            if (IsDialogueOpen)
            {
                float shut = Mathf.Pow(1f - _dlgOpen, 3f);
                _dlgGroup.alpha = Mathf.Clamp01(_dlgOpen * 1.6f);
                _dlgBoxRt.anchoredPosition = new Vector2(0f, 28f - shut * 90f);
                _dlgLiving.Look = PointerLook();
            }

            // RPG 剧情对话打字机逐字揭示
            if (IsDialogueOpen && _dlgFullString.Length > 0)
            {
                if (_dlgTypewriterChars < _dlgFullString.Length && (Keys.Down(KeyCode.Space) || Keys.Down(KeyCode.E) || Keys.Down(KeyCode.Return) || Input.GetMouseButtonDown(0)))
                {
                    _dlgTypewriterChars = _dlgFullString.Length;
                    Keys.Eat();
                }
                else
                    _dlgTypewriterChars = Mathf.Min(_dlgFullString.Length, _dlgTypewriterChars + dt * 65f);

                _dlgLiving.Talking = _dlgTypewriterChars < _dlgFullString.Length;
                int count = Mathf.FloorToInt(_dlgTypewriterChars);
                if (_dlgShownChars != count)
                {
                    _dlgShownChars = count;
                    _dlgBodyText.text = Reveal(_dlgFullString, count);
                }
            }

            // 完美装填游标条在主城练枪与地牢内通用
            PlayerController p = PlayerController.Instance;
            if (p != null && (inRun || inSanctuary))
            {
                bool bar = p.IsReloading && !_crosshairActive; // 准星外圈已经在走装填进度，别画两遍
                if (_reloadBarGo.activeSelf != bar) _reloadBarGo.SetActive(bar);
                if (bar)
                    _reloadCursorRt.anchoredPosition = new Vector2(Mathf.Clamp01(p.ReloadProgress) * 212f + 4f, 0f);
            }
            else if (_reloadBarGo.activeSelf) _reloadBarGo.SetActive(false);

            // 横幅与吐司淡出
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                _bannerCg.alpha = Mathf.Clamp01(_bannerTimer / 0.5f);
                // 首领血条占着顶部，横幅让到下面
                ((RectTransform)_bannerGo.transform).anchoredPosition = new Vector2(0f, BossController.ActiveBosses.Count > 0 ? -216f : -104f);
                if (_bannerTimer <= 0f) _bannerGo.SetActive(false);
            }
            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                _toastCg.alpha = Mathf.Clamp01(_toastTimer / 0.5f);
                if (_toastTimer <= 0f) _toastGo.SetActive(false);
            }

            // 按 H 开关文字；在图鉴里打字搜索时不响应
            if (Keys.Down(KeyCode.H) && !MenuOpen && !(_codexSearchInput != null && _codexSearchInput.isFocused)) ScreenText.On = !ScreenText.On;
            bool eye = (inSanctuary || inRun) && !IsDialogueOpen && !ShowCodexOverlay;
            if (_eyeRt.gameObject.activeSelf != eye) _eyeRt.gameObject.SetActive(eye);

            if (inSanctuary)
            {
                var cls = LoreAndClassesDatabase.Classes[GameManager.Instance.SelectedClassIndex];
                _hubHeroAvatar.sprite = PixelArtFactory.GetDiverSprite(cls.Id, cls.CloakColor, cls.ScarfColor, 0);
                HeroKit kit = HeroRoster.Find(cls.Id);
                _hubHeroLabel.text = kit != null ? $"{kit.ShortName}<size=16><color=#B4ABC4>　{kit.Role}</color></size>" : cls.NameCn;
                if (Keys.Down(KeyCode.C) && !IsDialogueOpen && !IsSceneTransitioning && !ShowCodexOverlay) HeroSelectScreen.Instance.Open();
                _hubCinderLabel.text = (ScreenText.On ? "永恒星烬 " : "") + GameManager.Instance.SaveData.SoulCinders;
                bool pact = Vows.SwornDegree > 0;
                _hubPactStatusLabel.text = pact
                    ? $"誓约 {Vows.SwornDegree} 度，星烬 +{Mathf.RoundToInt((Vows.Bonus(Vows.SwornDegree) - 1f) * 100f)}%。向北踏上深渊巨阶出征。"
                    : "向北踏上深渊巨阶，进入地牢";
                _hubPactStatusLabel.enabled = !IsDialogueOpen;
                _hubPactStatusLabel.color = pact ? new Color(1f, 0.52f, 0.86f) : CrucibleUIBuilder.TextPrimary;
            }
            else if (inRun)
            {
                UpdateLiveCombatHud();
            }
        }

        private void UpdateLiveCombatHud()
        {
            PlayerController p = PlayerController.Instance;
            if (p == null) return;

            int totalContainers = Mathf.Clamp((p.MaxHalfHearts + 1) / 2, 1, _heartIcons.Count);
            for (int i = 0; i < _heartIcons.Count; i++)
            {
                if (i >= totalContainers) { _heartIcons[i].gameObject.SetActive(false); continue; }
                _heartIcons[i].gameObject.SetActive(true);
                int containerHalfVal = p.CurrentHalfHearts - i * 2;
                string kind = containerHalfVal >= 2 ? "heart_full" : (containerHalfVal == 1 ? "heart_half" : "heart_empty");
                _heartIcons[i].sprite = PixelArtFactory.GetHudIconSprite(kind);
            }

            for (int i = 0; i < _armorIcons.Count; i++)
                _armorIcons[i].gameObject.SetActive(i < p.ArmorPlates);

            float cinderRatio = Mathf.Clamp01(p.CinderCharge / PlayerController.MaxCinderCharge);
            _cinderBarFill.fillAmount = cinderRatio;
            _cinderBarFill.color = p.CinderCharge >= 45f ? new Color(0.24f, 0.92f, 1f, 0.95f) : new Color(0.22f, 0.52f, 0.78f, 0.85f);
            _cinderBarText.text = p.CinderCharge >= 45f ? "[X] 回响震爆" : $"余烬 {p.CinderCharge:F0}%";
            bool echoReady = p.CinderCharge >= 45f && !ScreenText.On;
            if (_echoKey.activeSelf != echoReady) _echoKey.SetActive(echoReady);
            _cinderBarText.color = p.CinderCharge >= 45f ? new Color(0.62f, 0.96f, 1f) : CrucibleUIBuilder.TextMuted;

            Sprite face = HeroArt.Face(p.ClassDef.Id);
            _portraitImg.sprite = face != null ? face : PixelArtFactory.GetDiverSprite(p.ClassDef.Id, p.ClassDef.CloakColor, p.ClassDef.ScarfColor, 0);

            bool hasSkill = p.Skill != null && p.Skill.Kit != null;
            if (_skillSlotGo.activeSelf != hasSkill) _skillSlotGo.SetActive(hasSkill);
            if (hasSkill)
            {
                bool ready = p.Skill.CooldownRemaining <= 0f;
                _skillIcon.sprite = HeroArt.SkillIcon(p.ClassDef.Id);
                _skillFrame.sprite = ready ? CrucibleUIBuilder.FrameCardSelected : CrucibleUIBuilder.FrameObsidianGold;
                _skillCooldownFill.fillAmount = p.Skill.CooldownRatio;
                _skillCooldownText.text = ready ? "" : Mathf.CeilToInt(p.Skill.CooldownRemaining).ToString();
            }

            _keyCountText.text = GameManager.Instance.AstralKeys.ToString();
            _coinCountText.text = GameManager.Instance.CrucibleShards.ToString();
            _curseCountText.text = GameManager.Instance.EntropyCurse.ToString();
            _chamberNameText.text = LoreAndClassesDatabase.GetChamberNameCn(GameManager.Instance.CurrentChamber);
            _runStatText.text = $"讨伐 {GameManager.Instance.RunKills}　圣物 {p.PassiveRelics.Count}　图鉴 [{Keys.Word("Tab", "视图键", "触摸板")}]";

            var cur = p.CurrentWeapon;
            if (cur != null)
            {
                _primaryWeaponIcon.sprite = PixelArtFactory.GetWeaponSprite(cur.Def);
                string upg = cur.ForgeUpgradeLevel > 0 ? $" +{cur.ForgeUpgradeLevel}" : "";
                _primaryWeaponName.text = $"{cur.Def.NameCn}{upg}";
                _primaryWeaponName.color = Color.Lerp(PixelArtFactory.GetRarityColor(cur.Def.Rarity), Color.white, 0.25f);
                string bank = cur.ReserveAmmo < 0 ? "∞" : cur.ReserveAmmo.ToString();
                _primaryWeaponMeta.text = ScreenText.On ? "备弹 " + bank : bank;
                _primaryAmmoText.text = $"{cur.CurrentMag}<size=17><color=#A79FB8> / {cur.Def.MagazineSize}</color></size>";
                _magFillBar.fillAmount = Mathf.Clamp01(cur.CurrentMag / (float)Mathf.Max(1, cur.Def.MagazineSize));
            }

            bool hasSyn = p.ActiveSynergy != null && ScreenText.On;
            if (_synergyRibbonGo.activeSelf != hasSyn) _synergyRibbonGo.SetActive(hasSyn);
            if (hasSyn)
            {
                _synergyRibbonText.text = "双枪共鸣　" + p.ActiveSynergy.NameCn.Trim('【', '】').Replace("共鸣·", "").Replace("绝响·", "绝响 ");
                string note = p.ActiveSynergy.DescriptionCn;
                _synergyDescText.text = note.Substring(note.IndexOf('：') + 1).TrimEnd('！');
            }

            var sec = p.SecondaryWeapon;
            bool hasSec = sec != null;
            if (_secondaryPreviewGo.activeSelf != hasSec) _secondaryPreviewGo.SetActive(hasSec);
            if (hasSec)
            {
                _secondaryWeaponIcon.sprite = PixelArtFactory.GetWeaponSprite(sec.Def);
                _secondaryWeaponName.text = $"Q  {sec.Def.NameCn}";
            }

            if (p.ActiveRelic != null)
            {
                _activeRelicIcon.gameObject.SetActive(true);
                _activeRelicIcon.sprite = PixelArtFactory.GetRelicSprite(p.ActiveRelic);
                float ratio = Mathf.Clamp01(p.ActiveRelicCharge / Mathf.Max(1f, p.ActiveRelic.ActiveChargeNeeded));
                _activeRelicChargeFill.fillAmount = 1f - ratio;
                bool ready = ratio >= 0.999f;
                _activeRelicFrame.sprite = ready ? CrucibleUIBuilder.FrameCardSelected : CrucibleUIBuilder.FrameObsidianGold;
                _activeRelicPct.text = ready || !ScreenText.On ? "" : $"{Mathf.FloorToInt(ratio * 100f)}%";
            }
            else
            {
                _activeRelicIcon.gameObject.SetActive(false);
                _activeRelicChargeFill.fillAmount = 0f;
                _activeRelicFrame.sprite = CrucibleUIBuilder.FrameObsidianGold;
                _activeRelicPct.text = "";
            }

            bool hasBoss = BossController.ActiveBosses.Count > 0;
            if (_bossClusterGo.activeSelf != hasBoss) _bossClusterGo.SetActive(hasBoss);
            if (hasBoss)
            {
                var firstBoss = BossController.ActiveBosses[0];
                _bossComboTitleText.text = firstBoss.ActiveCombo != null
                    ? $"{firstBoss.ActiveCombo.ComboTitleCn}  ({firstBoss.ActiveCombo.ComboSubtitleCn})"
                    : firstBoss.Definition.TitleCn;

                for (int i = 0; i < _bossBars.Count; i++)
                {
                    if (i >= BossController.ActiveBosses.Count || BossController.ActiveBosses[i] == null || BossController.ActiveBosses[i].IsDead)
                    {
                        _bossBars[i].Root.SetActive(false);
                        continue;
                    }
                    BossController b = BossController.ActiveBosses[i];
                    var slot = _bossBars[i];
                    slot.Root.SetActive(true);
                    slot.Portrait.sprite = BossRig.Face(b.Definition.Id);
                    slot.Fill.fillAmount = Mathf.Clamp01(b.CurrentHp / Mathf.Max(1f, b.MaxHp));
                    slot.Fill.color = b.IsEnragedFusion ? new Color(1f, 0.22f, 0.48f) : Color.Lerp(b.Definition.PrimaryColor, new Color(0.95f, 0.2f, 0.28f), 0.35f);
                    slot.NameLabel.text = b.IsEnragedFusion
                        ? $"{b.ActiveCombo?.FusionEnrageTitleCn ?? b.Definition.NameCn}   ({b.CurrentHp:F0} / {b.MaxHp:F0})"
                        : $"{b.Definition.NameCn} · {b.Definition.TitleCn}   ({b.CurrentHp:F0} / {b.MaxHp:F0})";
                }
            }

            UpdateMinimapIfDirty();
        }

        private const int MapCols = 6, MapRows = 5;

        /// <summary>地图框只框住已经知道的房间，走得越多框越大；放不下时跟着当前房间移动。</summary>
        private Vector2 FitMap(RoomController cur)
        {
            Vector2Int lo = cur.GridCoord, hi = lo;
            foreach (var kv in DungeonGenerator.Instance.Rooms)
                if (OnMap(kv.Value)) { lo = Vector2Int.Min(lo, kv.Key); hi = Vector2Int.Max(hi, kv.Key); }
            int cols = Mathf.Clamp(hi.x - lo.x + 1, 2, MapCols), rows = Mathf.Clamp(hi.y - lo.y + 1, 2, MapRows);
            _mapSize = new Vector2(cols * 40f + 22f, rows * 32f + 24f);
            float cx = hi.x - lo.x + 1 <= MapCols ? (lo.x + hi.x) * 0.5f : Mathf.Clamp(cur.GridCoord.x, lo.x + (MapCols - 1) * 0.5f, hi.x - (MapCols - 1) * 0.5f);
            float cy = hi.y - lo.y + 1 <= MapRows ? (lo.y + hi.y) * 0.5f : Mathf.Clamp(cur.GridCoord.y, lo.y + (MapRows - 1) * 0.5f, hi.y - (MapRows - 1) * 0.5f);
            return new Vector2(cx, cy);
        }

        private static bool OnMap(RoomController rm)
        {
            if (rm == null || (rm.Type == RoomType.SecretRoom && !rm.SecretRevealed)) return false;
            if (rm.Visited) return true;
            for (int d = 0; d < 4; d++)
                if (rm.Neighbors[d] != null && rm.Neighbors[d].Visited && !rm.IsSecretConnection[d]) return true;
            return false;
        }

        private void UpdateMinimapIfDirty()
        {
            if ((_minimapPanel.sizeDelta - _mapSize).sqrMagnitude > 0.2f)
            {
                _minimapPanel.sizeDelta = Vector2.Lerp(_minimapPanel.sizeDelta, _mapSize, 1f - Mathf.Exp(-14f * GameFeel.RealDt));
                _chamberNameText.rectTransform.anchoredPosition = new Vector2(-28f, -30f - _minimapPanel.sizeDelta.y);
                _runStatText.rectTransform.anchoredPosition = new Vector2(-28f, -62f - _minimapPanel.sizeDelta.y);
            }
            if (DungeonGenerator.Instance == null) return;
            RoomController cur = DungeonGenerator.Instance.CurrentRoom;
            int stateHash = 0;
            foreach (var kv in DungeonGenerator.Instance.Rooms)
            {
                if (kv.Value.Visited) stateHash += 1;
                if (kv.Value.Cleared) stateHash += 10;
                if (kv.Value.SecretRevealed) stateHash += 100;
            }
            if (cur == _lastMinimapRoom && stateHash == _lastClearedCount) return;
            _lastMinimapRoom = cur;
            _lastClearedCount = stateHash;

            for (int i = 0; i < _minimapNodes.Count; i++)
                if (_minimapNodes[i] != null) Destroy(_minimapNodes[i]);
            _minimapNodes.Clear();

            if (cur == null) return;
            Vector2 mapCenter = FitMap(cur);

            foreach (var kv in DungeonGenerator.Instance.Rooms)
            {
                RoomController rm = kv.Value;
                if (!OnMap(rm)) continue;

                Vector2 rel = kv.Key - mapCenter;
                Vector2 pos = new Vector2(rel.x * 40f, rel.y * 32f);

                for (int d = 0; d < 2; d++)
                {
                    if (rm.Neighbors[d] != null && !rm.IsSecretConnection[d] && rm.Neighbors[d].Visited)
                    {
                        Vector2 linkOffset = d == 0 ? new Vector2(0f, 16f) : new Vector2(20f, 0f);
                        Vector2 linkSize = d == 0 ? new Vector2(4f, 8f) : new Vector2(8f, 4f);
                        RectTransform linkRt = CrucibleUIBuilder.CreateRect("Link", _minimapContentRt,
                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos + linkOffset, linkSize);
                        linkRt.gameObject.AddComponent<Image>().color = CrucibleUIBuilder.GoldTrim;
                        _minimapNodes.Add(linkRt.gameObject);
                    }
                }

                string tag = rm.Type switch
                {
                    RoomType.BossCrucible => "boss",
                    RoomType.TreasureChest => "chest",
                    RoomType.ShopEmporium => "coin",
                    RoomType.MysteryShrine => "shrine",
                    RoomType.ForgeAnvil => "anvil",
                    RoomType.SecretRoom => "secret",
                    RoomType.StartSanctuary => "start",
                    RoomType.EliteArena => "elite",
                    _ => rm.Cleared ? null : "fight"
                };

                RoomController targetRoom = rm;
                Button cellBtn = CrucibleUIBuilder.CreateStyledButton($"Cell_{kv.Key}", _minimapContentRt, "", 15, null,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(32f, 26f),
                    () => DungeonGenerator.Instance.TryTeleportToClearedRoom(targetRoom), out _);
                Image cellBg = cellBtn.GetComponent<Image>();
                cellBg.color = rm == cur ? new Color(0.94f, 0.78f, 0.46f) : (rm.Cleared ? new Color(0.31f, 0.27f, 0.42f) : new Color(0.17f, 0.15f, 0.24f));
                if (tag != null)
                {
                    Vector2 mid = new Vector2(0.5f, 0.5f);
                    Image ic = CrucibleUIBuilder.CreateSpriteIcon("Icon", cellBtn.transform, ScreenText.Icon(tag), mid, mid, mid, Vector2.zero, new Vector2(24f, 24f));
                    ic.raycastTarget = false;
                    if (rm.Cleared && rm != cur && rm.Type == RoomType.StartSanctuary) ic.color = new Color(1f, 1f, 1f, 0.7f);
                }
                _minimapNodes.Add(cellBtn.gameObject);
            }
        }
    }
}
