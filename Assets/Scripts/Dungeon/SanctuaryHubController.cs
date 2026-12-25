using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    public class DialogueChoiceOption
    {
        public string Label;
        public Color ButtonTint;
        public Action OnSelect;
    }

    /// <summary>
    /// 《挺进地牢》裂口(The Breach)风格的完全可自由行走 2D 像素主城堡垒 ——【拾烬圣所 · 万象裂口】。
    /// • 无需死板主菜单：开局直接操控角色在 37x29 恢弘像素圣所中漫步、翻滚、在靶场试射百器！
    /// • 6 位性格鲜明的主城专属 NPC + 9 位在篝火旁休憩的其他可选英雄（走近按 E 对话、触发多阶段支线剧情、直接切换化身角色！）
    /// • 走向主城最北端的【深渊石阶】（或踏上右侧修复好的【裂界捷径升降梯】），自动触发电影感场景切换潜入地牢！
    /// </summary>
    public class SanctuaryHubController : MonoBehaviour
    {
        public static SanctuaryHubController Instance { get; private set; }

        public const int WidthTiles = 37;
        public const int HeightTiles = 29;

        private class HubInteractiveActor
        {
            public string Id;
            public GameObject Go;
            public SpriteRenderer Sr;
            public ActorRig Rig; // 人物有骨架；书台、武器架这类摆设没有
            public string StoryKey;
            public SpeechBubble Bubble;
            public float NextBark;
            public int BarkStep;
            public float NextStoryCheck;
            public bool Unread;
            public bool Greeted;
            public float MarkerY = 1.15f;
            public SpriteRenderer QuestMarkerSr;
            public GameObject PromptRoot;
            public TextMesh PromptText;
            public SpriteRenderer PromptPlate;
            public Vector2 Pos;
            public float TriggerRadius = 2.1f;
            public string NpcRoleKey; // 若为空则可能是休憩英雄或摆设台
            public int HeroClassId = -1;
            public bool HasUnreadStory;
            public Action OnInteract;
        }

        private class TrainingDummy
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Vector2 Pos;
            public float FlashTimer;
            public float WobbleTimer;
            public float WobbleSign = 1f;
            public float AccumulatedDamage;
        }

        public bool IsHubActive => _hubRoot != null && _hubRoot.gameObject.activeSelf;

        // 下一局出征临时圣所祝福与誓约状态
        public bool PreorderedWanbaoSupply;
        public bool VeteranArmorBlessing;
        public ChamberId SelectedElevatorChamber = ChamberId.InkScriptorium;

        private Transform _hubRoot;
        private Vector2 _originBottomLeft;
        private bool[,] _solidGrid;

        private SpriteRenderer _bonfireSr;
        private SpriteRenderer _stairwaySr;
        private SpriteRenderer _elevatorPlatformSr;
        private TextMesh _elevatorFloorLabel;

        private readonly List<HubInteractiveActor> _actors = new List<HubInteractiveActor>();
        private readonly List<TrainingDummy> _dummies = new List<TrainingDummy>();

        private float _animTimer;
        private int _animFrame;
        private bool _stairTransitionTriggered;
        private bool _asking; // 正在问难度

        // 剧情推进进度标记
        private static List<string> StoryFlags => GameManager.Instance.SaveData.StoryFlags;
        private int _chroniclerChapter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public Vector3 GetSpawnPoint() => new Vector3(0f, -2.0f, 0f);

        public void BuildOrEnterHub()
        {
            ClearHub();
            _stairTransitionTriggered = false;
            _asking = false;

            _hubRoot = new GameObject("SanctuaryCitadel_TheBreach").transform;
            _hubRoot.SetParent(transform);

            _originBottomLeft = new Vector2(-WidthTiles * 0.5f, -HeightTiles * 0.5f);
            _solidGrid = new bool[WidthTiles, HeightTiles];

            BuildCitadelArchitecture();
            BuildCenterBonfireAndRestingHeroes();
            BuildWestBlacksmithForgeWing();
            BuildEastLibraryAndGuildWing();
            BuildSouthShootingRangeAndShrineWings();
            BuildNorthAbyssStairwayAndElevator();
        }

        public void ClearHub()
        {
            _actors.Clear();
            _dummies.Clear();
            if (_hubRoot != null)
            {
                Destroy(_hubRoot.gameObject);
                _hubRoot = null;
            }
        }

        private void BuildCitadelArchitecture()
        {
            Transform tileParent = new GameObject("CitadelTiles").transform;
            tileParent.SetParent(_hubRoot);

            for (int gx = 0; gx < WidthTiles; gx++)
            {
                for (int gy = 0; gy < HeightTiles; gy++)
                {
                    int wx = gx - WidthTiles / 2;
                    int wy = gy - HeightTiles / 2;
                    bool isWall = IsHubWall(gx, gy);
                    _solidGrid[gx, gy] = isWall;
                    // 左右和下方三格都是墙的格子看不见，留黑
                    if (isWall && gx > 0 && gx < WidthTiles - 1 && gy > 0 && IsHubWall(gx - 1, gy) && IsHubWall(gx + 1, gy) && IsHubWall(gx, gy - 1) && IsHubWall(gx - 1, gy - 1) && IsHubWall(gx + 1, gy - 1)) continue;

                    // 不同侧翼采用富有层次的圣所砖石配色
                    ChamberId wingPalette = wx <= -10 ? ChamberId.AshenFoundry
                        : (wx >= 10 ? ChamberId.InkScriptorium
                        : (wy >= 7 ? ChamberId.MagnetarObservatory : ChamberId.ResonantBelfry));

                    bool face = isWall && !(gy > 0 && IsHubWall(gx, gy - 1));
                    Vector2 at = _originBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f);
                    GameObject t = new GameObject(isWall ? "HW" : "HF");
                    t.transform.SetParent(tileParent);
                    t.transform.position = at;
                    var sr = t.AddComponent<SpriteRenderer>();
                    sr.sprite = !isWall ? TileArt.Floor(wingPalette, at) : (face ? TileArt.Wall(wingPalette, at) : TileArt.Side(wingPalette, at));
                    sr.sortingOrder = isWall ? SortingOrders.WallBase : SortingOrders.Floor;
                    if (face && gx % 4 == 2) RoomDecor.Lamp(t.transform, wingPalette, at);
                }
            }

            // 圣所也是一块浮台：一圈投影，南沿三段崖壁各用自己那一翼的砖
            Vector2 o = _originBottomLeft;
            Abyss.AddLedge(tileParent, new Rect(o, new Vector2(WidthTiles, HeightTiles)), ChamberId.ResonantBelfry, false);
            Abyss.AddLedge(tileParent, new Rect(o.x, o.y, 9f, 1f), ChamberId.AshenFoundry, true, false);
            Abyss.AddLedge(tileParent, new Rect(o.x + 9f, o.y, 19f, 1f), ChamberId.ResonantBelfry, true, false);
            Abyss.AddLedge(tileParent, new Rect(o.x + 28f, o.y, 9f, 1f), ChamberId.InkScriptorium, true, false);

            // 铺设主城中轴迎宾红金长毯（从中央圣火一路延伸至北侧深渊楼梯脚下！）与东西翼精美地毯
            RoomDecor.Flat(_hubRoot, "e9", new Vector2(0f, 0.6f), 1f, 1.5f);
            RoomDecor.Flat(_hubRoot, "rug_run", new Vector2(0f, 6.2f), 1f, 1f, 1);
            RoomDecor.Flat(_hubRoot, "rug_west", new Vector2(-13.2f, 0.9f), 1f, 1f, 1);
            RoomDecor.Flat(_hubRoot, "rug_east", new Vector2(13.2f, 0.9f), 1f, 1f, 1);
            RoomDecor.Flat(_hubRoot, "rug_teal", new Vector2(12.8f, -10f), 1f, 1f, 1);
            DressHub();
        }

        /// <summary>主城的陈设：四翼各用一层的家具，南庭是钟楼的乐器。</summary>
        private void DressHub()
        {
            RoomDecor.Flat(_hubRoot, "e7", new Vector2(-5.6f, 10.3f), 0.9f);
            RoomDecor.Flat(_hubRoot, "e4", new Vector2(0f, -9f), 0.9f);
            foreach ((string key, float x, float y) in new[]
            {
                ("d0_0", -15f, -3.4f), ("d0_1", -11.6f, -2.6f), ("d0_2", -14.6f, -8.8f), ("d2_0", 15.4f, -1.6f), ("d2_1", 11.4f, -4f), ("d2_2", 14.6f, -4.4f),
                ("d4_0", -5.2f, -6.6f), ("d4_2", 5.4f, -7f), ("d4_1", -6.6f, -11.4f), ("d3_0", 12.8f, -10f), ("d7_1", 4.6f, 7.4f)
            }) RoomDecor.Flat(_hubRoot, key, new Vector2(x, y), 0.9f, 1f, key == "d3_0" ? 2 : 1);

            foreach ((string key, float x, float y) in new[]
            {
                ("s0_2", -16f, -4.6f), ("s2_1", 15.8f, -7.9f), ("s2_2", 16.4f, 0.4f), ("s7_1", -6.6f, 10.4f), ("s7_0", -4.4f, 10.6f),
                ("s4_0", -6.4f, -11.6f), ("s4_1", 0f, -12.4f), ("s4_2", 6.2f, -11.7f), ("s3_2", 16f, -12.6f), ("pot2", 16.8f, 3.2f), ("pot0", -10.4f, -4.6f), ("pot0", -16.6f, 1.4f), ("pot4", 3.4f, -11.8f)
            }) SpawnStaticFurniture(key, new Vector3(x, y, 0f));

            foreach ((string key, float x, float y) in new[] { ("w0_0", -11f, -6f), ("w2_0", 11f, -6f), ("w4_0", -7f, -6f), ("w4_0", 7f, -6f) })
                SpriteLoop.Put(_hubRoot, key, new Vector3(x, y - 0.3f, 0f), SortingOrders.WallBase + 2, 5f);

            foreach (float x in new[] { -4.6f, 4.6f })
            {
                SpriteLoop.Put(_hubRoot, "col4", new Vector3(x, -9.6f, 0f), SortingOrders.Prop);
                RoomDecor.Shadow(_hubRoot, new Vector2(x, -9.6f), 1.3f);
                MarkSolidWorldPos(new Vector2(x, -9.3f));
            }
        }

        private bool IsHubWall(int gx, int gy)
        {
            int wx = gx - WidthTiles / 2;
            int wy = gy - HeightTiles / 2;

            // 北侧正中央深渊阶梯口留出走廊
            if (wy >= 9 && wy <= 13 && Mathf.Abs(wx) <= 3) return false;

            bool outerWall = gx == 0 || gx == WidthTiles - 1 || gy == 0 || gy == HeightTiles - 1;
            // 北侧凹进的门厅，突出中央巨阶与右侧升降梯井
            bool northCornerCutout = wy >= 8 && Mathf.Abs(wx) >= 12;
            // 东西两翼的拱墙，中间留出通道
            bool partition = Mathf.Abs(wx) == 9 && Mathf.Abs(wy) >= 3 && wy <= 7;
            bool southRangeFence = wy == -6 && Mathf.Abs(wx) >= 6 && Mathf.Abs(wx) <= 13 && Mathf.Abs(wx) != 9;
            return outerWall || northCornerCutout || partition || southRangeFence;
        }

        private void BuildCenterBonfireAndRestingHeroes()
        {
            // 中央不灭余烬圣火盆
            GameObject fireGo = new GameObject("EternalHearthBonfire");
            fireGo.transform.SetParent(_hubRoot);
            fireGo.transform.position = new Vector3(0f, 1.3f, 0f);
            _bonfireSr = fireGo.AddComponent<SpriteRenderer>();
            SpriteLoop.Play(_bonfireSr, HubMood.Now == Ending.Way.Door ? "bonfire_door" : "bonfire", 9f);
            _bonfireSr.sortingOrder = SortingOrders.Prop + 1;
            MarkSolidWorldPos(new Vector2(0f, 0.6f));
            HubMood.Kindle(_bonfireSr, _hubRoot); // 火有多旺，看你上次凯旋选了什么

            CreateWorldSignpost(new Vector3(0f, 2.0f, 0f), "🔥 拾烬圣所 · 不灭炉心", new Color(1f, 0.84f, 0.36f));

            // 其余 9 名可选英雄在圣所各处围炉休憩（走过去按 E 即可攀谈触发专属对话，并直接切换化身为该英雄！）
            Vector2[] loungeSpots =
            {
                new Vector2(-3.4f, 1.8f),  new Vector2(3.4f, 1.8f),
                new Vector2(-4.4f, -1.2f), new Vector2(4.4f, -1.2f),
                new Vector2(-2.6f, -3.8f), new Vector2(2.6f, -3.8f),
                new Vector2(-6.5f, 3.2f),  new Vector2(6.5f, 3.2f),
                new Vector2(-6.5f, -3.6f), new Vector2(6.5f, -3.6f)
            };

            int activeClassId = GameManager.Instance != null ? GameManager.Instance.SelectedClassIndex : 0;
            var classes = LoreAndClassesDatabase.Classes;
            int spotIdx = 0;
            for (int i = 0; i < classes.Count; i++)
            {
                // 圣所里只留选角名单中的同伴；其余职业的数据保留，后续作为解锁角色回归
                if (i == activeClassId || HeroRoster.Find(i) == null) continue;
                DiverClassDefinition cls = classes[i];
                Vector2 pos = loungeSpots[spotIdx % loungeSpots.Length];
                spotIdx++;

                bool unlocked = GameManager.Instance.IsClassUnlocked(cls);
                Sprite spr = PixelArtFactory.GetDiverSprite(cls.Id, cls.CloakColor, cls.ScarfColor, i % 2);
                string prompt = unlocked
                    ? $"{cls.NameCn} ({cls.TitleCn})  [E] 交谈 / 切换操控"
                    : $"🔒 {cls.NameCn}  [E] 交谈 / {cls.UnlockSoulCinderCost}星烬唤醒";

                var actor = CreateHubActor($"Hero_{cls.Id}", pos, spr, prompt,
                    unlocked ? new Color(0.45f, 0.96f, 1f) : new Color(1f, 0.78f, 0.28f),
                    false,
                    () => OpenRestingHeroDialogue(cls));
                actor.HeroClassId = cls.Id;
                GiveRig(actor, $"hero_{cls.Id}", unlocked ? Color.white : new Color(0.62f, 0.62f, 0.74f, 1f));
            }
        }

        private void BuildWestBlacksmithForgeWing()
        {
            CreateWorldSignpost(new Vector3(-13.2f, 5.2f, 0f), "⚒ 西翼 · 百炼神匠坊", new Color(1f, 0.65f, 0.25f));

            SpawnStaticFurniture("anvil", new Vector3(-12.05f, 2.15f, 0f)); // 就在婆婆手边，锤子落得到
            SpawnStaticFurniture("rack", new Vector3(-15.9f, 4.4f, 0f));
            SpawnStaticFurniture("s0_0", new Vector3(-13.4f, 3.7f, 0f));
            SpawnStaticFurniture("s0_1", new Vector3(-10.9f, 3.9f, 0f));

            CreateHubActor("NPC_Blacksmith", new Vector2(-13.2f, 2.4f),
                PixelArtFactory.GetHubNpcSprite("blacksmith", 0),
                "神匠婆婆·赤锤  [E] 司炉往事 / 星烬永久淬炼",
                new Color(1f, 0.78f, 0.30f),
                true,
                OpenBlacksmithDialogue,
                "blacksmith");
        }

        private void BuildEastLibraryAndGuildWing()
        {
            CreateWorldSignpost(new Vector3(13.2f, 5.2f, 0f), "📜 东翼 · 万宝藏书阁", new Color(0.48f, 0.92f, 1f));

            SpawnStaticFurniture("shelf", new Vector3(11.3f, 4.6f, 0f));
            SpawnStaticFurniture("shelf", new Vector3(13.8f, 4.6f, 0f));
            SpawnStaticFurniture("shelf", new Vector3(16.3f, 4.6f, 0f));

            // 盲眼史官·司马烬
            CreateHubActor("NPC_Chronicler", new Vector2(12.2f, 2.2f),
                PixelArtFactory.GetHubNpcSprite("chronicler", 0),
                "盲眼史官·司马烬  [E] 追索十二司炉叛誓真相",
                new Color(0.55f, 0.95f, 1f),
                true,
                OpenChroniclerDialogue,
                "chronicler");

            // 万象宝鉴圣典书台
            CreateHubActor("Lectern_Codex", new Vector2(15.2f, 1.6f),
                ShotArt.Get("lectern")[0],
                "图鉴书台  [E] 翻开图鉴",
                new Color(1f, 0.88f, 0.34f),
                false,
                () => { if (GameHUD.Instance != null) GameHUD.Instance.ShowCodexOverlay = true; });

            // 主城茶歇中的墨商·万宝掌柜
            CreateHubActor("NPC_HubMerchant", new Vector2(13.4f, -2.0f),
                PixelArtFactory.GetHubNpcSprite("merchant", 0),
                "墨商·万宝掌柜  [E] 闲话秘闻 / 预订下局开局神兵补给",
                new Color(0.45f, 1f, 0.68f),
                !PreorderedWanbaoSupply,
                OpenHubMerchantDialogue,
                "merchant");
        }

        private void BuildSouthShootingRangeAndShrineWings()
        {
            // 西南：打木桩的靶场
            CreateWorldSignpost(new Vector3(-11.5f, -6.8f, 0f), "🎯 靶场 · 打打木桩", new Color(0.95f, 0.82f, 0.42f));

            Vector2[] dummyCoords = { new Vector2(-15.4f, -10.4f), new Vector2(-13f, -11f), new Vector2(-10.6f, -10.4f) };
            for (int i = 0; i < dummyCoords.Length; i++)
            {
                GameObject dGo = new GameObject($"TrainingDummy_{i}");
                dGo.transform.SetParent(_hubRoot);
                dGo.transform.position = dummyCoords[i];
                RoomDecor.Shadow(dGo.transform, dummyCoords[i] + new Vector2(0f, -0.86f), 1.1f);
                var sr = dGo.AddComponent<SpriteRenderer>();
                sr.sprite = ShotArt.Get("dummy")[0];
                sr.sortingOrder = SortingOrders.ActorBase;
                _dummies.Add(new TrainingDummy { Go = dGo, Sr = sr, Pos = dummyCoords[i] });
            }

            SpawnStaticFurniture("rack", new Vector3(-16.6f, -7.6f, 0f));

            // 东南：绯誓挑战神官 & 迷途老兵
            CreateWorldSignpost(new Vector3(11.5f, -6.8f, 0f), "⛩ 绯誓祭坛 · 远征誓约", new Color(1f, 0.45f, 0.62f));

            CreateHubActor("NPC_Priestess", new Vector2(12.8f, -9.6f),
                PixelArtFactory.GetHubNpcSprite("priestess", 0),
                "绯誓神官·夜阑  [E] 立誓：更难，也带回更多星烬",
                new Color(1f, 0.48f, 0.76f),
                Vows.SwornDegree == 0,
                OpenPriestessDialogue,
                "priestess");

            CreateHubActor("NPC_Veteran", new Vector2(-3.2f, 6.8f),
                PixelArtFactory.GetHubNpcSprite("veteran", 0),
                "迷途老兵·铁叔  [E] 讨教打法 & 领取老兵护甲",
                new Color(0.65f, 0.88f, 1f),
                !VeteranArmorBlessing,
                OpenVeteranDialogue,
                "veteran");
        }

        private void BuildNorthAbyssStairwayAndElevator()
        {
            // 北侧正中央：恢弘深渊石阶与漩涡裂口巨门（直接走上去即触发场景切换！）
            GameObject stairGo = new GameObject("GrandAbyssStairway");
            stairGo.transform.SetParent(_hubRoot);
            stairGo.transform.position = new Vector3(0f, 11.4f, 0f);
            _stairwaySr = stairGo.AddComponent<SpriteRenderer>();
            SpriteLoop.Play(_stairwaySr, "stairs", 6f);
            _stairwaySr.sortingOrder = SortingOrders.FloorDecal + 4;

            CreateWorldSignpost(new Vector3(0f, 8.2f, 0f), "⬆ 踏上【深渊巨阶】 · 潜入第一层灰烬锻坊 ⬆", new Color(0.45f, 0.96f, 1f));

            // 东北侧：裂界捷径升降梯与守梯工匠·鲁机
            GameObject elevGo = new GameObject("ShortcutElevatorPlatform");
            elevGo.transform.SetParent(_hubRoot);
            elevGo.transform.position = new Vector3(7.6f, 9.8f, 0f);
            _elevatorPlatformSr = elevGo.AddComponent<SpriteRenderer>();
            SpriteLoop.Play(_elevatorPlatformSr, "lift", 5f);
            _elevatorPlatformSr.sortingOrder = SortingOrders.FloorDecal + 3;

            _elevatorFloorLabel = CreateWorldSignpost(new Vector3(7.6f, 11.4f, 0f),
                $"⚡ 捷径升降梯：{LoreAndClassesDatabase.GetChamberNameCn(SelectedElevatorChamber)} (踏上直达)",
                new Color(1f, 0.86f, 0.32f));

            CreateHubActor("NPC_Tinker", new Vector2(5.0f, 9.4f),
                PixelArtFactory.GetHubNpcSprite("tinker", 0),
                "守梯工匠·鲁机  [E] 切换捷径升降梯直达楼层",
                new Color(1f, 0.84f, 0.28f),
                false,
                OpenTinkerDialogue,
                "tinker");
        }

        // =====================================================================
        // 主城帧循环：动画、木人桩受击恢复、E键NPC交互、走上北侧楼梯自动场景切换！
        // =====================================================================
        private void Update()
        {
            if (!IsHubActive || GameManager.Instance == null || GameManager.Instance.State != GameManager.AppScreenState.TitleSanctuary)
                return;

            float dt = Time.deltaTime;
            _animTimer += dt;
            if (_animTimer >= 0.38f)
            {
                _animTimer = 0f;
                _animFrame = 1 - _animFrame;

                for (int i = 0; i < _actors.Count; i++)
                {
                    var a = _actors[i];
                    if (a.Sr == null) continue;
                    if (a.Rig != null) continue;
                    if (!string.IsNullOrEmpty(a.NpcRoleKey))
                        a.Sr.sprite = PixelArtFactory.GetHubNpcSprite(a.NpcRoleKey, _animFrame);
                }
            }

            // 头顶标记每帧平滑浮动
            for (int i = 0; i < _actors.Count; i++)
                if (_actors[i].QuestMarkerSr != null)
                    _actors[i].QuestMarkerSr.transform.localPosition = new Vector3(0f, _actors[i].MarkerY + Mathf.Sin(Time.time * 2.6f + i) * 0.07f, 0f);

            // 木人桩受击闪白与摇晃回弹
            for (int i = 0; i < _dummies.Count; i++)
            {
                var d = _dummies[i];
                if (d.FlashTimer > 0f)
                {
                    d.FlashTimer -= dt;
                    if (d.FlashTimer <= 0f && d.Sr != null)
                        d.Sr.sprite = ShotArt.Get("dummy")[0];
                }
                if (d.WobbleTimer > 0f)
                {
                    d.WobbleTimer -= dt;
                    float past = 0.42f - d.WobbleTimer;
                    float ang = Mathf.Sin(past * 30f) * 20f * Mathf.Exp(-past * 7f) * d.WobbleSign;
                    d.Go.transform.rotation = Quaternion.Euler(0f, 0f, ang);
                }
                else d.Go.transform.rotation = Quaternion.identity;
            }

            PlayerController player = PlayerController.Instance;
            if (player == null) return;

            Vector2 pPos = player.transform.position;
            for (int i = 0; i < _actors.Count; i++)
                if (_actors[i].Rig != null) UpdateChatter(_actors[i], player, dt);

            // 更新最近可交互 NPC / 英雄头顶提示牌
            HubInteractiveActor nearest = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _actors.Count; i++)
            {
                var a = _actors[i];
                float dist = Vector2.Distance(pPos, a.Pos);
                bool within = dist <= a.TriggerRadius && !GameHUD.Instance.IsDialogueOpen && !GameHUD.Instance.ShowCodexOverlay;
                if (a.PromptRoot != null && a.PromptRoot.activeSelf != within)
                    a.PromptRoot.SetActive(within);
                if (within && dist < bestDist)
                {
                    bestDist = dist;
                    nearest = a;
                }
            }

            if (nearest != null && !GameHUD.Instance.IsDialogueOpen && !GameHUD.Instance.ShowCodexOverlay && Keys.Down(KeyCode.E))
            {
                Keys.Eat();
                ProceduralAudioManager.Instance?.PlaySfx("pickup", 0.6f, 1.05f);
                if (nearest.Rig == null) nearest.HasUnreadStory = false;
                if (nearest.Rig == null && nearest.QuestMarkerSr != null)
                    nearest.QuestMarkerSr.sprite = ShotArt.Get("mark0")[0];
                nearest.OnInteract?.Invoke();
                return;
            }

            // 问难度时按 Esc 走开了：离开台阶再回来，铁叔会重新问
            if (_asking && !GameHUD.Instance.IsDialogueOpen && pPos.y < 8.4f)
            {
                _asking = false;
                _stairTransitionTriggered = false;
            }

            // ★ 核心场景切换触发1：直接走上北侧【深渊巨阶】即刻触发转场潜入第1层地牢！
            if (!_stairTransitionTriggered && !GameHUD.Instance.IsDialogueOpen &&
                Mathf.Abs(pPos.x) <= 2.4f && pPos.y >= 9.35f)
            {
                Descend(ChamberId.AshenFoundry);
                return;
            }

            // ★ 核心场景切换触发2：踏上东北侧【裂界捷径升降梯圆盘】直达选定深层回廊！
            if (!_stairTransitionTriggered && !GameHUD.Instance.IsDialogueOpen &&
                Vector2.Distance(pPos, new Vector2(7.6f, 9.8f)) <= 1.05f)
            {
                Descend(SelectedElevatorChamber);
            }
        }

        /// <summary>踏上台阶或升降梯。第一次下去之前先挑难度，以后直接走；想换随时去设置里换。</summary>
        private void Descend(ChamberId to)
        {
            _stairTransitionTriggered = true;
            if (GameManager.Instance.HasRunToResume) { AskWhichRun(to); return; }
            SetOff(to);
        }

        /// <summary>上一趟还没走完：先问清楚，免得一脚踏下去把它冲掉。</summary>
        private void AskWhichRun(ChamberId to)
        {
            _asking = true;
            RunSave left = RunSave.Now;
            HeroKit who = HeroRoster.Find(left.Hero);
            string where = LoreAndClassesDatabase.GetChamberNameCn((ChamberId)left.Chamber);
            where = where.Substring(where.LastIndexOf(' ') + 1); // 只留地名
            GameHUD.Instance.OpenRpgDialogue("迷途老兵 · 铁叔", "初代拾烬远征队长", PixelArtFactory.GetHubNpcSprite("veteran", 0),
                $"「{(who != null ? who.ShortName : "你")}上一趟还停在{where}。是接着走，还是从头来？从头来，那一趟就不作数了。」",
                new List<DialogueChoiceOption>
                {
                    new DialogueChoiceOption
                    {
                        Label = "接着走", ButtonTint = CrucibleUIBuilder.EmberFill,
                        OnSelect = () => { _asking = false; GameHUD.Instance.CloseDialogue(); GameManager.Instance.ResumeRun(); }
                    },
                    new DialogueChoiceOption
                    {
                        Label = "从头来", ButtonTint = CrucibleUIBuilder.SlateTrim,
                        OnSelect = () => { _asking = false; GameHUD.Instance.CloseDialogue(); SetOff(to); }
                    }
                }, "npc_veteran");
        }

        private void SetOff(ChamberId to)
        {
            if (Difficulty.Chosen) { GameManager.Instance.TriggerHubToDungeonTransition(to); return; }
            _asking = true;
            var choices = new List<DialogueChoiceOption>();
            string[] hint = { "随便逛逛（轻松）", "按规矩来（标准）", "别留手（噩梦）" };
            Color[] tint = { CrucibleUIBuilder.SlateTrim, CrucibleUIBuilder.EmberFill, new Color(0.45f, 0.12f, 0.20f) };
            foreach (int i in new[] { Difficulty.Normal, Difficulty.Easy, Difficulty.Hard })
            {
                int level = i;
                choices.Add(new DialogueChoiceOption
                {
                    Label = hint[level],
                    ButtonTint = tint[level],
                    OnSelect = () =>
                    {
                        _asking = false;
                        Difficulty.Level = level;
                        GameHUD.Instance.CloseDialogue();
                        GameManager.Instance.TriggerHubToDungeonTransition(to);
                    }
                });
            }
            GameHUD.Instance.OpenRpgDialogue("迷途老兵 · 铁叔", "初代拾烬远征队长", PixelArtFactory.GetHubNpcSprite("veteran", 0),
                "「头一回下去？先跟我说一声，你想怎么打。以后改主意了，去设置里换。」", choices, "npc_veteran");
        }

        public bool CheckTrainingDummyHit(Vector2 bulletPos, float bulletRadius, float damage, bool isCrit, Vector2 dir = default)
        {
            if (!IsHubActive) return false;
            damage *= Difficulty.Damage;
            for (int i = 0; i < _dummies.Count; i++)
            {
                var d = _dummies[i];
                float r = bulletRadius + 0.56f;
                if ((d.Pos - bulletPos).sqrMagnitude <= r * r)
                {
                    d.FlashTimer = 0.08f;
                    d.WobbleTimer = 0.42f;
                    d.WobbleSign = dir.x < 0f ? 1f : -1f;
                    ParticleField.Sparks(bulletPos, -dir, isCrit ? 10 : 4, 55f, 6f, new Color(1f, 0.86f, 0.5f), 0.055f, 0.2f);
                    ParticleField.Chunks(d.Pos, dir, 2, 60f, 2f, new Color(0.86f, 0.72f, 0.38f), new Color(0.62f, 0.44f, 0.22f), 0.08f, 0.4f, 0.8f, 2.6f);
                    CameraRig2D.Instance?.Kick(dir, isCrit ? 0.06f : 0.015f);
                    if (isCrit) GameFeel.HitStop(0.03f);
                    d.AccumulatedDamage += damage;
                    d.Sr.sprite = ShotArt.Get("dummy")[1];
                    ProceduralAudioManager.Instance?.PlaySfx(isCrit ? "crit_hit" : "hit_enemy", 0.45f);
                    VfxManager.Instance?.SpawnFloatingText(d.Pos + Vector2.up * 0.4f,
                        isCrit ? $"暴击 {damage:F0}!" : $"{damage:F0}",
                        isCrit ? new Color(1f, 0.88f, 0.25f) : Color.white, isCrit ? 1.2f : 0.95f, 0.55f);
                    return true;
                }
            }
            return false;
        }

        public bool IsSolidAtWorld(Vector2 worldPos)
        {
            int gx = Mathf.FloorToInt(worldPos.x - _originBottomLeft.x);
            int gy = Mathf.FloorToInt(worldPos.y - _originBottomLeft.y);
            if (gx < 0 || gx >= WidthTiles || gy < 0 || gy >= HeightTiles)
                return true;
            return _solidGrid[gx, gy];
        }

        private void MarkSolidWorldPos(Vector2 worldPos)
        {
            int gx = Mathf.FloorToInt(worldPos.x - _originBottomLeft.x);
            int gy = Mathf.FloorToInt(worldPos.y - _originBottomLeft.y);
            if (gx >= 0 && gx < WidthTiles && gy >= 0 && gy < HeightTiles)
                _solidGrid[gx, gy] = true;
        }

        // =====================================================================
        // 6 大 NPC 与 9 大休憩英雄的分支剧情与功能交互对话树
        // =====================================================================
        /// <summary>剧情进度写入存档，避免神匠赠礼等一次性事件在每次启动后重复触发。</summary>
        private static void MarkStoryRead(string flag)
        {
            if (StoryFlags.Contains(flag)) return;
            StoryFlags.Add(flag);
            GameManager.Instance.SaveProgress();
        }

        private void OpenRestingHeroDialogue(DiverClassDefinition cls)
        {
            MarkStoryRead($"hero_{cls.Id}");
            bool unlocked = GameManager.Instance.IsClassUnlocked(cls);
            HeroKit kit = HeroRoster.Find(cls.Id);
            Sprite portrait = HeroArt.Bust(cls.Id);
            if (portrait == null) portrait = PixelArtFactory.GetDiverSprite(cls.Id, cls.CloakColor, cls.ScarfColor, 0);
            WeaponDefinition wpn = cls.StarterInfiniteWeaponId > 0 ? WeaponCatalog.Get(cls.StarterInfiniteWeaponId) : WeaponCatalog.Get(9);

            string body = $"{cls.PassiveTraitCn}\n本命器灵：【{wpn.NameCn}】 · {cls.BackstoryCn}";

            var choices = new List<DialogueChoiceOption>();
            if (unlocked)
            {
                choices.Add(new DialogueChoiceOption
                {
                    Label = kit != null ? $"换{kit.ShortName}出战" : $"换{cls.NameCn}出战",
                    ButtonTint = CrucibleUIBuilder.EmeraldFill,
                    OnSelect = () =>
                    {
                        GameHUD.Instance.CloseDialogue();
                        GameManager.Instance.SwitchHeroInHub(cls.Id);
                    }
                });
            }
            else
            {
                choices.Add(new DialogueChoiceOption
                {
                    Label = $"消耗 {cls.UnlockSoulCinderCost} 星烬 唤醒【{cls.NameCn}】",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () =>
                    {
                        if (GameManager.Instance.TryUnlockClass(cls))
                        {
                            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.9f);
                            GameHUD.Instance.CloseDialogue();
                            GameManager.Instance.SwitchHeroInHub(cls.Id);
                        }
                        else
                        {
                            VfxManager.Instance?.SpawnFloatingText(PlayerController.Instance.transform.position, "永恒星烬不足!", Color.red, 1.1f, icon: "cinder!");
                        }
                    }
                });
            }

            string key = $"hero_{cls.Id}";
            if (kit != null) choices.Add(StoryChoice(key, kit.ShortName, kit.Role, () => OpenRestingHeroDialogue(cls)));

            choices.Add(new DialogueChoiceOption
            {
                Label = "暂别离开",
                ButtonTint = CrucibleUIBuilder.SlateTrim,
                OnSelect = () => GameHUD.Instance.CloseDialogue()
            });

            if (kit != null)
                body = $"{kit.Tagline}\n\n专属技能 · {kit.SkillName}：{kit.SkillDesc}\n特长 · {kit.SpecialtyName}：{kit.SpecialtyDesc}";
            GameHUD.Instance.OpenRpgDialogue(kit != null ? kit.ShortName : cls.NameCn, kit != null ? kit.Role : cls.TitleCn, portrait, body, choices, key);
        }

        private void OpenBlacksmithDialogue()
        {
            var sd = GameManager.Instance.SaveData;
            Sprite portrait = PixelArtFactory.GetHubNpcSprite("blacksmith", 0);

            string storyIntro;
            if (!StoryFlags.Contains("smith_gift"))
            {
                MarkStoryRead("smith_gift");
                sd.SoulCinders += 15;
                GameManager.Instance.SaveProgress();
                storyIntro = "「哟，新醒过来的拾烬娃子！老婆子赤锤当年可是给第一层那个独眼赫菲斯打下手的首席匠师。拿着这【15枚永恒星烬】见面礼，把炉心和锋芒淬一淬再往北下楼梯！」";
            }
            else if (sd.TotalVictories > 0)
            {
                storyIntro = $"「好小子，居然真能从无铭炉心杀个来回（已凯旋 {sd.TotalVictories} 次）！如今母炉余火渐稳，还要继续淬炼你的本源吗？」";
            }
            else
            {
                storyIntro = $"「已经在下面闯荡 {sd.TotalRuns} 回了吧？记住，首领剩一半血就要发怒，那会儿它还藏着一招没使。子弹留到那时候用！来，看看今天要淬炼哪一项？（当前星烬：{sd.SoulCinders}）」";
            }

            int costVit = 12 + sd.MetaVitalityLevel * 10;
            int costAtk = 10 + sd.MetaAttackLevel * 8;
            int costGold = 10 + sd.MetaWealthLevel * 8;

            var choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption
                {
                    Label = $"淬炼【赤金炉心 Lv.{sd.MetaVitalityLevel}】 (+0.5心上限 · {costVit}星烬)",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () =>
                    {
                        if (sd.SoulCinders >= costVit)
                        {
                            sd.SoulCinders -= costVit; sd.MetaVitalityLevel++;
                            GameManager.Instance.SaveProgress();
                            PlayerController.Instance?.AddMaxHeartContainer(1, true);
                            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.85f);
                            OpenBlacksmithDialogue();
                        }
                        else VfxManager.Instance?.SpawnFloatingText(PlayerController.Instance.transform.position, "星烬不足!", Color.red, 1.0f, icon: "cinder!");
                    }
                },
                new DialogueChoiceOption
                {
                    Label = $"淬炼【百器锋芒 Lv.{sd.MetaAttackLevel}】 (+6%全伤害 · {costAtk}星烬)",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () =>
                    {
                        if (sd.SoulCinders >= costAtk)
                        {
                            sd.SoulCinders -= costAtk; sd.MetaAttackLevel++;
                            GameManager.Instance.SaveProgress();
                            if (PlayerController.Instance != null) PlayerController.Instance.BonusDamageMultiplier += 0.06f;
                            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.85f);
                            OpenBlacksmithDialogue();
                        }
                        else VfxManager.Instance?.SpawnFloatingText(PlayerController.Instance.transform.position, "星烬不足!", Color.red, 1.0f, icon: "cinder!");
                    }
                },
                new DialogueChoiceOption
                {
                    Label = $"缝制【行商钱袋 Lv.{sd.MetaWealthLevel}】 (+12初始铸币 · {costGold}星烬)",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () =>
                    {
                        if (sd.SoulCinders >= costGold)
                        {
                            sd.SoulCinders -= costGold; sd.MetaWealthLevel++;
                            GameManager.Instance.SaveProgress();
                            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.85f);
                            OpenBlacksmithDialogue();
                        }
                        else VfxManager.Instance?.SpawnFloatingText(PlayerController.Instance.transform.position, "星烬不足!", Color.red, 1.0f, icon: "cinder!");
                    }
                },
                StoryChoice("npc_blacksmith", "神匠婆婆 · 赤锤", "前代母炉首席铸造师", OpenBlacksmithDialogue),
                new DialogueChoiceOption
                {
                    Label = "多谢婆婆，我去准备出征",
                    ButtonTint = CrucibleUIBuilder.SlateTrim,
                    OnSelect = () => GameHUD.Instance.CloseDialogue()
                }
            };

            GameHUD.Instance.OpenRpgDialogue("神匠婆婆 · 赤锤", "前代母炉首席铸造师", portrait, storyIntro, choices, "npc_blacksmith");
        }

        /// <summary>图鉴每新点亮这么多格，史官给一枚星烬。</summary>
        private const int CodexRate = 4;

        private void OpenChroniclerDialogue()
        {
            Sprite portrait = PixelArtFactory.GetHubNpcSprite("chronicler", 0);
            string chapterText = LoreAndClassesDatabase.WorldLoreChapters[_chroniclerChapter % LoreAndClassesDatabase.WorldLoreChapters.Length];
            var sd = GameManager.Instance.SaveData;

            int lit = Codex.CountAll, due = (lit - sd.CodexPaid) / CodexRate;
            string statsNote = $"\n<color=#9A8FB0>【批注】图鉴点亮 {lit} / {Codex.TotalAll}。每新添 {CodexRate} 格，换 1 枚星烬。</color>";

            var choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption
                {
                    Label = due > 0 ? $"交上新点亮的图鉴（领 {due} 枚星烬）" : $"再点亮 {CodexRate - (lit - sd.CodexPaid) % CodexRate} 格，就能来领赏",
                    ButtonTint = due > 0 ? CrucibleUIBuilder.EmberFill : CrucibleUIBuilder.SlateTrim,
                    OnSelect = () =>
                    {
                        if (due <= 0) return;
                        sd.CodexPaid += due * CodexRate;
                        sd.SoulCinders += due;
                        GameManager.Instance.SaveProgress();
                        ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.85f);
                        OpenChroniclerDialogue();
                    }
                },
                new DialogueChoiceOption
                {
                    Label = "请史官诵读下一卷《万象创世纪事》",
                    ButtonTint = CrucibleUIBuilder.EmeraldFill,
                    OnSelect = () =>
                    {
                        _chroniclerChapter = (_chroniclerChapter + 1) % LoreAndClassesDatabase.WorldLoreChapters.Length;
                        OpenChroniclerDialogue();
                    }
                },
                StoryChoice("npc_chronicler", "盲眼史官 · 司马烬", "裂界纪年守卷人", OpenChroniclerDialogue),
                new DialogueChoiceOption
                {
                    Label = "翻开图鉴",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () =>
                    {
                        GameHUD.Instance.CloseDialogue();
                        GameHUD.Instance.ShowCodexOverlay = true;
                    }
                },
                new DialogueChoiceOption
                {
                    Label = "合卷告辞",
                    ButtonTint = CrucibleUIBuilder.SlateTrim,
                    OnSelect = () => GameHUD.Instance.CloseDialogue()
                }
            };

            GameHUD.Instance.OpenRpgDialogue("盲眼史官 · 司马烬", "裂界纪年守卷人", portrait, chapterText + statsNote, choices, "npc_chronicler");
        }

        private void OpenHubMerchantDialogue()
        {
            Sprite portrait = PixelArtFactory.GetHubNpcSprite("merchant", 0);
            var sd = GameManager.Instance.SaveData;
            string msg = PreorderedWanbaoSupply
                ? "「嘿嘿，客官放心！空投契约已经签好啦——待会儿你走上北面那座深渊楼梯一落地，老夫保准给你塞一把好枪外加一把星铸灵钥！」"
                : $"「在圣所咱们是街坊，下了地牢那可就是亲兄弟明算账喽！客官要不要花【8枚永恒星烬】签一份万宝商会预购契约？待会儿一下楼梯，直接送你一把翠玉/绯金好武器 + 1把灵钥！（当前星烬：{sd.SoulCinders}）」";

            var choices = new List<DialogueChoiceOption>();
            if (!PreorderedWanbaoSupply)
            {
                choices.Add(new DialogueChoiceOption
                {
                    Label = "签下契约！(耗8星烬：下局开局直获高阶神兵+1灵钥)",
                    ButtonTint = CrucibleUIBuilder.EmeraldFill,
                    OnSelect = () =>
                    {
                        if (sd.SoulCinders >= 8)
                        {
                            sd.SoulCinders -= 8;
                            PreorderedWanbaoSupply = true;
                            GameManager.Instance.SaveProgress();
                            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.9f);
                            OpenHubMerchantDialogue();
                        }
                        else VfxManager.Instance?.SpawnFloatingText(PlayerController.Instance.transform.position, "星烬不足!", Color.red, 1.0f, icon: "cinder!");
                    }
                });
            }
            choices.Add(new DialogueChoiceOption
            {
                Label = "探听隐藏暗层入口情报 (剧情)",
                ButtonTint = CrucibleUIBuilder.SlateTrim,
                OnSelect = () =>
                {
                    GameHUD.Instance.OpenRpgDialogue("墨商 · 万宝掌柜", "万宝行商会首", portrait,
                        "「嘘——小声点！第1、2、3、5层的首领倒下后，祭坛旁边都会裂开一道紫色暗门。只要手头留着1把灵钥钻进去，就能潜入【沉渣暗渠】【禁断碑林】【发条鼠王窟】和【虚空星砧】四大秘密宝库！」",
                        new List<DialogueChoiceOption>
                        {
                            new DialogueChoiceOption { Label = "多谢掌柜指点！", ButtonTint = CrucibleUIBuilder.EmeraldFill, OnSelect = () => GameHUD.Instance.CloseDialogue() }
                        }, "npc_merchant");
                }
            });
            choices.Add(StoryChoice("npc_merchant", "墨商 · 万宝掌柜", "万宝行商会首", OpenHubMerchantDialogue));
            choices.Add(new DialogueChoiceOption
            {
                Label = "回见，地牢铺子里见",
                ButtonTint = CrucibleUIBuilder.SlateTrim,
                OnSelect = () => GameHUD.Instance.CloseDialogue()
            });

            GameHUD.Instance.OpenRpgDialogue("墨商 · 万宝掌柜", "万宝行商会首", portrait, msg, choices, "npc_merchant");
        }

        private void OpenPriestessDialogue()
        {
            Sprite portrait = PixelArtFactory.GetHubNpcSprite("priestess", 0);
            int degree = Vows.SwornDegree;
            string msg = degree > 0
                ? $"「你身上有{degree}度的誓。烫吗？烫就对了，它们醒着。\n想加，想揭，都由你。一踏上台阶，就改不了了。」"
                : "「这里有十二枚印。每盖一枚，路就难一分，带回来的星烬也多一分。\n没人逼你。盖哪枚，盖几枚，你自己说了算。」";

            var choices = new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption
                {
                    Label = degree > 0 ? $"看看身上的誓约（{degree} 度）" : "立誓",
                    ButtonTint = CrucibleUIBuilder.EmberFill,
                    OnSelect = () => { GameHUD.Instance.CloseDialogue(); VowPage.Instance.Open(); }
                },
                StoryChoice("npc_priestess", "绯誓神官 · 夜阑", "熵裂祭礼司祭", OpenPriestessDialogue),
                new DialogueChoiceOption
                {
                    Label = "离开祭坛",
                    ButtonTint = CrucibleUIBuilder.SlateTrim,
                    OnSelect = () => GameHUD.Instance.CloseDialogue()
                }
            };

            GameHUD.Instance.OpenRpgDialogue("绯誓神官 · 夜阑", "熵裂祭礼司祭", portrait, msg, choices, "npc_priestess");
        }

        private void OpenVeteranDialogue()
        {
            Sprite portrait = PixelArtFactory.GetHubNpcSprite("veteran", 0);
            string msg;
            if (!VeteranArmorBlessing)
            {
                VeteranArmorBlessing = true;
                PlayerController.Instance?.AddArmor(1);
                msg = "「正准备踏上北面那座深渊巨阶？拿着这块【老兵备用护甲片】（下局开局额外+1层超导护甲）！记住老哥一句话：遇上正面举盾的铁卫别硬灌子弹，按空格翻滚把残影留在它身后，再按 X 引爆残影直接从背后秒了它！」";
            }
            else
            {
                msg = "「护甲片给你扣紧啦！要是想先热热身，西南角有我扎的三个木人桩，随便打。别的枪？那得自己下去找。准备妥当了，往北直走上楼梯就行！」";
            }

            GameHUD.Instance.OpenRpgDialogue("迷途老兵 · 铁叔", "初代拾烬远征队长", portrait, msg,
                new List<DialogueChoiceOption>
                {
                    new DialogueChoiceOption { Label = "谢了铁叔，这就出发！", ButtonTint = CrucibleUIBuilder.EmeraldFill, OnSelect = () => GameHUD.Instance.CloseDialogue() },
                    StoryChoice("npc_veteran", "迷途老兵 · 铁叔", "初代拾烬远征队长", OpenVeteranDialogue)
                }, "npc_veteran");
        }

        private void OpenTinkerDialogue()
        {
            string msg = $"「嗨！北面正中央的大楼梯是通往第一层【灰烬锻坊】的正门；不过俺鲁机修好了旁边这座【裂界捷径升降梯】！当前校准在【{LoreAndClassesDatabase.GetChamberNameCn(SelectedElevatorChamber)}】，想改调到哪一层就跟俺说，调好直接踩上右边发光圆盘就能瞬间空降！」";
            GameHUD.Instance.OpenRpgDialogue("守梯工匠 · 鲁机", "深渊升降井总工程师", null, msg, new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { Label = "帮我改调楼层", ButtonTint = CrucibleUIBuilder.EmberFill, OnSelect = OpenElevatorMenu },
                StoryChoice("npc_tinker", "守梯工匠 · 鲁机", "深渊升降井总工程师", OpenTinkerDialogue),
                new DialogueChoiceOption { Label = "先这样，回头见", ButtonTint = CrucibleUIBuilder.SlateTrim, OnSelect = () => GameHUD.Instance.CloseDialogue() }
            }, "npc_tinker");
        }

        private void OpenElevatorMenu()
        {
            const string msg = "「好嘞！要停哪一层？俺这就去拧。」";

            ChamberId[] shortcutTargets =
            {
                ChamberId.InkScriptorium,
                ChamberId.ResonantBelfry,
                ChamberId.CryoMycelium,
                ChamberId.MagnetarObservatory
            };

            var choices = new List<DialogueChoiceOption>();
            foreach (var ch in shortcutTargets)
            {
                ChamberId target = ch;
                choices.Add(new DialogueChoiceOption
                {
                    Label = $"校准升降梯至：{LoreAndClassesDatabase.GetChamberNameCn(target)}",
                    ButtonTint = SelectedElevatorChamber == target ? CrucibleUIBuilder.EmeraldFill : CrucibleUIBuilder.SlateTrim,
                    OnSelect = () =>
                    {
                        SelectedElevatorChamber = target;
                        if (_elevatorFloorLabel != null)
                            _elevatorFloorLabel.text = $"⚡ 捷径升降梯：{LoreAndClassesDatabase.GetChamberNameCn(target)} (踏上直达)";
                        GameHUD.Instance.CloseDialogue();
                    }
                });
            }

            GameHUD.Instance.OpenRpgDialogue("守梯工匠 · 鲁机", "深渊升降井总工程师", null, msg, choices, "npc_tinker");
        }

        // =====================================================================
        // 辅助生成函数
        // =====================================================================
        private HubInteractiveActor CreateHubActor(string id, Vector2 pos, Sprite sprite, string prompt, Color color, bool unreadStory, Action onInteract, string npcRole = null)
        {
            GameObject go = new GameObject(id);
            go.transform.SetParent(_hubRoot);
            go.transform.position = pos;
            SpawnFootShadow(go.transform, new Vector3(0f, -0.56f, 0f), 1.25f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = SortingOrders.ActorBase;

            // 头顶剧情叹号 "!" 或对话气泡 "..."
            GameObject qGo = new GameObject("QuestIndicator");
            qGo.transform.SetParent(go.transform);
            qGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            var qSr = qGo.AddComponent<SpriteRenderer>();
            qSr.sprite = ShotArt.Get(unreadStory ? "mark1" : "mark0")[0];
            qSr.sortingOrder = SortingOrders.FloatingText - 2;

            // 走近浮现的黑曜鎏金提示牌
            GameObject pRoot = new GameObject("Prompt");
            pRoot.transform.SetParent(go.transform);
            pRoot.transform.localPosition = new Vector3(0f, -0.74f, 0f); // 提示牌放脚下，头顶留给对话泡

            GameObject pText = new GameObject("Text");
            pText.transform.SetParent(pRoot.transform, false);
            ScreenText.Bind(pText);
            ScreenText.Bind(IconStrip.Create(pRoot.transform, Vector3.zero, "key_e").gameObject, false);
            GameObject plate = new GameObject("Plate");
            plate.transform.SetParent(pText.transform);
            plate.transform.localPosition = Vector3.zero;
            var plateSr = plate.AddComponent<SpriteRenderer>();
            plateSr.sprite = PixelArtFactory.GetWhitePixel();
            plateSr.color = new Color(0.04f, 0.03f, 0.08f, 0.90f);
            plateSr.sortingOrder = SortingOrders.FloatingText - 2;
            plate.transform.localScale = new Vector3(Mathf.Clamp(prompt.Length * 0.22f + 0.7f, 2.5f, 8.2f), 0.56f, 1f);

            GameObject lblGo = new GameObject("Text");
            lblGo.transform.SetParent(pText.transform);
            lblGo.transform.localPosition = Vector3.zero;
            lblGo.transform.localScale = Vector3.one * 0.062f;
            TextMesh tm = lblGo.AddComponent<TextMesh>();
            tm.font = CrucibleUIBuilder.GetFont();
            tm.text = prompt;
            tm.fontSize = 36;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.25f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = color;
            WorldText.Fit(tm, 0.27f, plateSr);
            MeshRenderer mr = lblGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = tm.font.material;
                mr.sortingOrder = SortingOrders.FloatingText;
            }
            pRoot.SetActive(false);

            var actor = new HubInteractiveActor
            {
                Id = id,
                Go = go,
                Sr = sr,
                QuestMarkerSr = qSr,
                PromptRoot = pRoot,
                PromptText = tm,
                PromptPlate = plateSr,
                Pos = pos,
                NpcRoleKey = npcRole,
                HasUnreadStory = unreadStory,
                OnInteract = onInteract
            };
            _actors.Add(actor);
            if (npcRole != null) GiveRig(actor, $"npc_{npcRole}", Color.white);
            return actor;
        }

        private int _talkingCount;

        /// <summary>走近时有人自言自语，走到跟前会按你现在用的角色打招呼。同一时刻最多两个人开口。</summary>
        private void UpdateChatter(HubInteractiveActor a, PlayerController player, float dt)
        {
            a.Rig.LookTarget = player.transform;
            a.Rig.Talking = a.Bubble.Typing;
            bool speaking = a.Bubble.Showing;
            if (Time.time >= a.NextStoryCheck) { a.NextStoryCheck = Time.time + 0.5f; a.Unread = HasNewChapter(a.StoryKey) || RunMemory.Remark(a.StoryKey, false) != null; }
            bool unread = a.Unread;
            if (unread != a.HasUnreadStory || a.QuestMarkerSr.enabled == speaking)
            {
                a.HasUnreadStory = unread;
                a.QuestMarkerSr.sprite = ShotArt.Get(unread ? "mark1" : "mark0")[0];
                a.QuestMarkerSr.enabled = !speaking;
            }
            if (GameHUD.Instance.IsDialogueOpen || GameHUD.Instance.ShowCodexOverlay || HeroSelectScreen.IsOpen) { if (speaking) a.Bubble.Dismiss(); return; }

            CharacterStory s = CharacterStories.Find(a.StoryKey);
            float dist = Vector2.Distance(player.transform.position, a.Pos);
            if (s == null || dist > 7.5f) return;
            a.NextBark -= dt;
            if (speaking) return;
            if (!a.Greeted && dist < 2.6f)
            {
                a.Greeted = true;
                a.NextBark = Random.Range(9f, 16f);
                string hello = s.Barks[a.BarkStep++ % s.Barks.Length];
                if (s.ToHero != null && s.ToHero.TryGetValue(player.ClassDef.Id, out string own)) hello = own;
                a.Bubble.Say(hello);
                a.Rig.Hop(1.5f);
                return;
            }
            if (a.NextBark > 0f) return;
            a.NextBark = Random.Range(8f, 17f);
            _talkingCount = 0;
            foreach (HubInteractiveActor o in _actors) if (o.Bubble != null && o.Bubble.Showing) _talkingCount++;
            if (_talkingCount >= 2) return;
            a.Bubble.Say(s.Barks[a.BarkStep++ % s.Barks.Length]);
        }

        private static readonly Dictionary<string, (string Name, string Title)> People = new Dictionary<string, (string, string)>
        {
            ["npc_blacksmith"] = ("神匠婆婆 · 赤锤", "前代母炉首席铸造师"), ["npc_chronicler"] = ("盲眼史官 · 司马烬", "裂界纪年守卷人"), ["npc_merchant"] = ("墨商 · 万宝掌柜", "万宝行商会首"),
            ["npc_priestess"] = ("绯誓神官 · 夜阑", "熵裂祭礼司祭"), ["npc_veteran"] = ("迷途老兵 · 铁叔", "初代拾烬远征队长"), ["npc_tinker"] = ("守梯工匠 · 鲁机", "深渊升降井总工程师")
        };

        /// <summary>从深渊回来后头一次搭话，先说一句上一趟的事，再谈别的。</summary>
        private static bool Recall(string key, Action then)
        {
            string line = RunMemory.Remark(key, true);
            if (line == null) return false;
            (string name, string title) who;
            if (!People.TryGetValue(key, out who))
            {
                HeroKit kit = HeroRoster.Find(int.Parse(key.Substring(5)));
                who = (CharacterStories.Find(key)?.Name ?? "", kit != null ? kit.Role : "");
            }
            GameHUD.Instance.OpenRpgDialogue(who.name, who.title, null, $"「{line}」", new List<DialogueChoiceOption>
            {
                new DialogueChoiceOption { Label = "说说别的", ButtonTint = CrucibleUIBuilder.EmeraldFill, OnSelect = () => { GameHUD.Instance.CloseDialogue(); then?.Invoke(); } },
                new DialogueChoiceOption { Label = "回头再聊", ButtonTint = CrucibleUIBuilder.SlateTrim, OnSelect = () => GameHUD.Instance.CloseDialogue() }
            }, key);
            return true;
        }

        // ---------------------------------------------------------------- 每个人的三章故事
        private static int NextChapter(string key)
        {
            for (int i = 0; i < 3; i++) if (!StoryFlags.Contains(CharacterStories.Flag(key, i))) return i;
            return 3;
        }

        private static bool HasNewChapter(string key)
        {
            int n = NextChapter(key);
            PersistentSaveData sd = GameManager.Instance.SaveData;
            return n < 3 && CharacterStories.Unlocked(n, sd.TotalRuns, sd.TotalVictories);
        }

        private DialogueChoiceOption StoryChoice(string key, string speaker, string title, Action back)
        {
            int next = NextChapter(key);
            string label = next >= 3 ? "再听一遍那些事" : (HasNewChapter(key) ? $"聊聊你的过去 · 新的一章（{next + 1}/3）" : $"聊聊你的过去（{next}/3）");
            return new DialogueChoiceOption
            {
                Label = label,
                ButtonTint = HasNewChapter(key) ? CrucibleUIBuilder.EmeraldFill : CrucibleUIBuilder.SlateTrim,
                OnSelect = () => OpenStory(key, speaker, title, next >= 3 ? 0 : next, back)
            };
        }

        private void OpenStory(string key, string speaker, string title, int chapter, Action back)
        {
            CharacterStory s = CharacterStories.Find(key);
            PersistentSaveData sd = GameManager.Instance.SaveData;
            var choices = new List<DialogueChoiceOption>();
            string body;
            if (!CharacterStories.Unlocked(chapter, sd.TotalRuns, sd.TotalVictories))
            {
                body = $"「{CharacterStories.LockHint(chapter)}」";
                choices.Add(new DialogueChoiceOption { Label = "把听过的再讲一遍", ButtonTint = CrucibleUIBuilder.SlateTrim, OnSelect = () => OpenStory(key, speaker, title, 0, back) });
            }
            else
            {
                body = $"<color=#E8B95A>{"一二三"[chapter]} · {s.Titles[chapter]}</color>\n{s.Chapters[chapter]}";
                MarkStoryRead(CharacterStories.Flag(key, chapter));
                if (chapter < 2)
                    choices.Add(new DialogueChoiceOption { Label = "后来呢？", ButtonTint = CrucibleUIBuilder.EmeraldFill, OnSelect = () => OpenStory(key, speaker, title, chapter + 1, back) });
            }
            choices.Add(new DialogueChoiceOption { Label = "说说别的", ButtonTint = CrucibleUIBuilder.SlateTrim, OnSelect = back });
            choices.Add(new DialogueChoiceOption { Label = "我记下了", ButtonTint = CrucibleUIBuilder.SlateTrim, OnSelect = () => GameHUD.Instance.CloseDialogue() });
            GameHUD.Instance.OpenRpgDialogue(speaker, title, null, body, choices, key);
        }

        /// <summary>给人物换上骨架：会呼吸、眨眼、做自己的小动作，玩家走近时转头看过来。</summary>
        private static void GiveRig(HubInteractiveActor actor, string key, Color tint)
        {
            actor.Rig = ActorRig.Create(actor.Go.transform, key, SortingOrders.ActorBase);
            if (actor.Rig == null) return;
            actor.Rig.TintColor = tint;
            actor.Rig.FaceInstant(actor.Pos.x > 0f ? -1 : 1);
            actor.Sr.enabled = false;
            actor.StoryKey = key;
            Action talk = actor.OnInteract;
            actor.OnInteract = () => { if (!Recall(key, talk)) talk?.Invoke(); };
            actor.MarkerY = actor.Rig.Top - 0.5f + 0.34f;
            actor.Bubble = SpeechBubble.Create(actor.Go.transform, actor.Rig.Top - 0.5f + 0.06f);
            actor.NextBark = Random.Range(1.5f, 9f);
        }

        private void SpawnStaticFurniture(string key, Vector3 pos)
        {
            SpriteRenderer sr = SpriteLoop.Put(_hubRoot, key, pos, SortingOrders.Prop);
            Bounds b = sr.bounds;
            RoomDecor.Shadow(sr.transform, new Vector2(b.center.x, b.min.y + 0.1f), b.size.x);
            // 脚下整排格子都站不了人
            for (float x = b.min.x + 0.3f; x < b.max.x; x += 0.8f) MarkSolidWorldPos(new Vector2(x, b.min.y + 0.4f));
        }

        private TextMesh CreateWorldSignpost(Vector3 pos, string label, Color col)
        {
            GameObject root = new GameObject("ZoneSign");
            root.transform.SetParent(_hubRoot);
            root.transform.position = pos;
            ScreenText.Bind(root);

            GameObject plate = new GameObject("Plate");
            plate.transform.SetParent(root.transform);
            plate.transform.localPosition = Vector3.zero;
            var psr = plate.AddComponent<SpriteRenderer>();
            psr.sprite = PixelArtFactory.GetWhitePixel();
            psr.color = new Color(0.05f, 0.04f, 0.09f, 0.80f);
            psr.sortingOrder = SortingOrders.Prop + 2;
            plate.transform.localScale = new Vector3(Mathf.Clamp(label.Length * 0.21f + 0.6f, 2.4f, 8.6f), 0.50f, 1f);

            GameObject tGo = new GameObject("Txt");
            tGo.transform.SetParent(root.transform);
            tGo.transform.localPosition = Vector3.zero;
            tGo.transform.localScale = Vector3.one * 0.058f;
            TextMesh tm = tGo.AddComponent<TextMesh>();
            tm.font = CrucibleUIBuilder.GetFont();
            tm.text = label;
            tm.fontSize = 34;
            tm.fontStyle = FontStyle.Bold;
            tm.characterSize = 0.25f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = col;
            WorldText.Fit(tm, 0.30f, psr);
            MeshRenderer mr = tGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = tm.font.material;
                mr.sortingOrder = SortingOrders.Prop + 3;
            }
            return tm;
        }

        private static void SpawnFootShadow(Transform parent, Vector3 offset, float scale)
        {
            GameObject sh = new GameObject("Shadow");
            sh.transform.SetParent(parent);
            sh.transform.localPosition = offset;
            sh.transform.localScale = Vector3.one * scale;
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArtFactory.GetShadowOvalSprite();
            sr.sortingOrder = SortingOrders.Shadow;
        }
    }
}
