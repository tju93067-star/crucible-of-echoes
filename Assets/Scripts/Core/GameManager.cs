using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    [Serializable]
    public class PersistentSaveData
    {
        public int SoulCinders = 25;
        public int FloorCinders;                     // 其中有多少是在还没走完的这一层挣的；从这层重打时要退回去
        public int TotalRuns;
        public int TotalVictories;
        public int MetaVitalityLevel;
        public int MetaAttackLevel;
        public int MetaWealthLevel;
        public int LastHeroId;
        public List<string> StoryFlags = new List<string>();
        public List<int> UnlockedClassIds = new List<int> { 0, 1, 2, 3, 4, 5 };
        public List<int> DiscoveredWeapons = new List<int>();
        public List<int> DiscoveredRelics = new List<int>();
        public List<int> DefeatedMonsters = new List<int>();
        public List<int> BossesBeaten = new List<int>();
        public List<int> MetBosses = new List<int>();  // 见过面的首领，图鉴里先给个名字
        public List<int> SeenCrests = new List<int>();
        public List<int> SeenPairs = new List<int>();
        public List<int> SeenMarks = new List<int>();
        public List<int> PagesRead = new List<int>();
        public List<string> CodexFresh = new List<string>(); // 刚点亮、还没看过的格子
        public int CodexPaid;                        // 已经找史官领过赏的格数
        public List<int> Vows = new List<int>();     // 立在祭坛上的誓约
        public List<int> BestVows = new List<int>(); // 按主角编号，凯旋过的最高度数；-1 是没有
        public List<int> Endings = new List<int>();  // 按主角编号，走过哪几条路（按位记）
        public int World;                            // 最近一次凯旋选的路，圣所照着它变样
        public List<int> WornInks = new List<int>(); // 按主角编号，穿第几套墨色
        public RunRecord Last = new RunRecord();
    }

    /// <summary>
    /// 全局战役流程、可自由漫步的《挺进地牢》裂口式主城堡垒【拾烬圣所】、阶梯/升降梯电影感场景切换与持久化存档总控。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public enum AppScreenState
        {
            TitleSanctuary, // 现为完全可自由行走、可与NPC对话触发剧情的2D主城堡垒！
            InDungeonRun,
            RunVictory,
            RunDefeat
        }

        public AppScreenState State = AppScreenState.TitleSanctuary;
        public bool IsInRun => State == AppScreenState.InDungeonRun;
        public bool IsPaused;

        public ChamberId CurrentChamber = ChamberId.AshenFoundry;
        public int CrucibleShards;
        public int AstralKeys;
        public int EntropyCurse;
        public int SelectedClassIndex;
        public int RunKills;
        /// <summary>这一趟依次走过的楼层、打倒的首领（Stop 是第几层）和挣到的星烬，收场页要用。</summary>
        public readonly List<ChamberId> RunRoute = new List<ChamberId>();
        /// <summary>这一局已经登场过的首领，不会再来第二次。</summary>
        public readonly HashSet<int> BossesMet = new HashSet<int>();
        public readonly List<(int Stop, int Id)> RunBosses = new List<(int Stop, int Id)>();
        public int RunCinders;
        /// <summary>自动检查用：这一局不给星烬，也不算凯旋。</summary>
        public bool TestRun;
        public float RunElapsedSeconds;

        public PersistentSaveData SaveData = new PersistentSaveData();
        private const string SavePrefKey = "CrucibleOfEchoes_Save_v1";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _ = WeaponCatalog.All;
            _ = RelicCatalog.All;
            _ = MonsterAndBossCatalog.AllMonsters;

            LoadProgress();
        }

        private void Start()
        {
            EnterWalkableSanctuaryImmediate();
            if (ScriptedInput.SkipTitle || TitleScreen.Instance == null) HeroSelectScreen.Instance?.Open();
            else TitleScreen.Instance.Open();
        }

        private void Update()
        {
            if (IsInRun && !IsPaused)
                RunElapsedSeconds += Time.deltaTime;

            if (GameHUD.Instance != null && GameHUD.Instance.IsSceneTransitioning)
                return;

            if (BossIntro.IsOpen) return; // 亮相时按任意键都是跳过
            if (TitleScreen.IsOpen || PauseMenu.IsOpen || SettingsPanel.IsOpen || MarkPicker.IsOpen || VowPage.IsOpen || NotePage.IsOpen || Ending.IsOpen || SlashMenu.ClosedFrame == Time.frameCount) return;

            if (Keys.Down(KeyCode.Escape))
            {
                if (HeroSelectScreen.IsOpen)
                {
                    HeroSelectScreen.Instance.Close();
                    return;
                }
                if (GameHUD.Instance != null && GameHUD.Instance.IsDialogueOpen)
                {
                    GameHUD.Instance.CloseDialogue();
                    return;
                }
                if (GameHUD.Instance != null && GameHUD.Instance.ShowCodexOverlay)
                {
                    GameHUD.Instance.ShowCodexOverlay = false;
                    IsPaused = false;
                    return;
                }
                if (IsInRun || State == AppScreenState.TitleSanctuary) PauseMenu.Instance?.Open();
            }
            else if (Keys.Down(KeyCode.M) && IsInRun && !IsPaused && GameHUD.Instance != null)
            {
                RoomController here = DungeonGenerator.Instance != null ? DungeonGenerator.Instance.CurrentRoom : null;
                if (here != null && !here.DoorsLocked)
                {
                    GameHUD.Instance.WideMap = !GameHUD.Instance.WideMap;
                    ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.45f, 1.3f);
                }
            }
            else if (Keys.Down(KeyCode.Tab))
            {
                if (GameHUD.Instance != null && GameHUD.Instance.IsDialogueOpen) return;
                if (GameHUD.Instance != null)
                {
                    bool next = !GameHUD.Instance.ShowCodexOverlay;
                    GameHUD.Instance.ShowCodexOverlay = next;
                    if (IsInRun) IsPaused = next;
                }
            }
        }

        public void EnterWalkableSanctuaryImmediate()
        {
            IsPaused = false;
            State = AppScreenState.TitleSanctuary;
            DungeonGenerator.Instance?.ClearCurrentDungeon();
            ProjectileManager.Instance?.ClearAllProjectiles();

            EnsurePlayerExistsAndInitialized(SelectedClassIndex);
            SanctuaryHubController.Instance?.BuildOrEnterHub();

            Vector3 spawn = SanctuaryHubController.Instance != null
                ? SanctuaryHubController.Instance.GetSpawnPoint()
                : Vector3.zero;
            PlayerController.Instance.transform.position = spawn;
            Vows.Clear(); // 誓约只管在下面的时候
            if (Ending.Pending) Ending.Forget();
            CameraRig2D.Instance?.Focus(null); // 倒下时镜头盯着主角倒地的地方，回来要松开
            if (CameraRig2D.Instance != null)
                CameraRig2D.Instance.transform.position = new Vector3(spawn.x, spawn.y, -10f);

        }

        public void SwitchHeroInHub(int newClassIndex)
        {
            SelectedClassIndex = Mathf.Clamp(newClassIndex, 0, LoreAndClassesDatabase.Classes.Count - 1);
            SaveData.LastHeroId = SelectedClassIndex;
            SaveProgress();
            Vector3 currentPos = PlayerController.Instance != null
                ? PlayerController.Instance.transform.position
                : new Vector3(0f, -2f, 0f);

            EnsurePlayerExistsAndInitialized(SelectedClassIndex);
            PlayerController.Instance.transform.position = currentPos;
            SanctuaryHubController.Instance?.BuildOrEnterHub();

            var cls = LoreAndClassesDatabase.Classes[SelectedClassIndex];
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.8f, 1.12f);
            VfxManager.Instance?.SpawnShockwave(currentPos, 0.2f, 2.4f, cls.ScarfColor, 0.3f, 0.14f);
            GameHUD.Instance?.ShowBanner($"{cls.NameCn}　出战", cls.ScarfColor, 2.5f);
        }

        /// <summary>
        /// 当玩家在主城走上北侧【深渊巨阶】或踏上【捷径升降梯】时触发电影感转场并正式进入地牢场景！
        /// </summary>
        public void TriggerHubToDungeonTransition(ChamberId entryChamber)
        {
            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.9f, 0.82f);
            string title = LoreAndClassesDatabase.GetChamberNameCn(entryChamber);
            string sub = LoreAndClassesDatabase.GetChamberSubtitleCn(entryChamber);

            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.PlaySceneTransition((int)entryChamber, title, sub, () =>
                {
                    StartNewRunInternal(SelectedClassIndex, entryChamber);
                });
            }
            else
            {
                StartNewRunInternal(SelectedClassIndex, entryChamber);
            }
        }

        public void StartNewRun(int classIndex)
        {
            TriggerHubToDungeonTransition(ChamberId.AshenFoundry);
        }

        private void StartNewRunInternal(int classIndex, ChamberId entryChamber)
        {
            SaveData.TotalRuns++;
            SetOut(classIndex, entryChamber);

            // 兑现主城 NPC 剧情祝福与誓约！
            if (SanctuaryHubController.Instance != null)
            {
                if (SanctuaryHubController.Instance.PreorderedWanbaoSupply)
                {
                    SanctuaryHubController.Instance.PreorderedWanbaoSupply = false;
                    AstralKeys += 1;
                    PlayerController.Instance.AcquireWeapon(WeaponCatalog.RollByRarity(RarityTier.B_Jade, RarityTier.A_Crimson), true);
                }
                if (SanctuaryHubController.Instance.VeteranArmorBlessing)
                {
                    SanctuaryHubController.Instance.VeteranArmorBlessing = false;
                    PlayerController.Instance.AddArmor(1);
                }
            }
            if (Vows.On(Vow.Curse)) EntropyCurse += 3;
            if (Vows.On(Vow.Frail))
            {
                PlayerController hero = PlayerController.Instance;
                if (hero.MaxHalfHearts >= 4) hero.AddMaxHeartContainer(-2, false);
                else hero.ArmorPlates = Mathf.Max(0, hero.ArmorPlates - 2); // 零号只有一颗心，改扣护甲
            }

            RunSave.BeforeFloor();
            DungeonGenerator.Instance.GenerateChamber(CurrentChamber);
            GreetFloor();
            KeepRun();
        }

        /// <summary>有没有走到一半的远征。</summary>
        public bool HasRunToResume => RunSave.Now != null;

        /// <summary>从上次存下的那一层入口接着打。</summary>
        public void ResumeRun()
        {
            RunSave s = RunSave.Now;
            if (s == null) return;
            ChamberId at = (ChamberId)s.Chamber;
            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.9f, 0.82f);
            Action swap = () => ResumeRunInternal(s);
            if (GameHUD.Instance != null) GameHUD.Instance.PlaySceneTransition(s.Chamber, LoreAndClassesDatabase.GetChamberNameCn(at), LoreAndClassesDatabase.GetChamberSubtitleCn(at), swap);
            else swap();
        }

        private void ResumeRunInternal(RunSave s)
        {
            SetOut(s.Hero, (ChamberId)s.Chamber);
            s.Restore(this);
            DungeonGenerator.Instance.GenerateChamber(CurrentChamber);
            GreetFloor();
        }

        private void GreetFloor() => GameHUD.Instance?.ShowBanner($"{LoreAndClassesDatabase.GetChamberNameCn(CurrentChamber)} — {LoreAndClassesDatabase.GetChamberSubtitleCn(CurrentChamber)}", new Color(1f, 0.84f, 0.35f));

        /// <summary>刚踏进新的一层：存档，这之前挣的星烬都算落袋了。</summary>
        private void KeepRun()
        {
            RunSave.Keep(this);
            SaveData.FloorCinders = 0;
            SaveProgress();
        }

        /// <summary>这一趟有了结果，不能再接着打。</summary>
        private void DropRun()
        {
            RunSave.Clear();
            SaveData.FloorCinders = 0;
        }

        /// <summary>走到一半回标题：这一层以后从头打，在这一层挣的星烬也退回去。</summary>
        public void LeaveForTitle()
        {
            RefundFloor();
            SaveProgress();
            EnterWalkableSanctuaryImmediate();
            TitleScreen.Instance?.Open();
        }

        private void RefundFloor()
        {
            SaveData.SoulCinders = Mathf.Max(0, SaveData.SoulCinders - SaveData.FloorCinders);
            SaveData.FloorCinders = 0;
        }

        private void OnApplicationQuit()
        {
            if (IsInRun && !TestRun) SaveProgress(); // 直接关掉窗口，这一层点亮的图鉴也要留住
        }

        /// <summary>出发前把上一趟的痕迹清干净，主角按职业重新装备。新开一趟和接着打都从这里走。</summary>
        private void SetOut(int classIndex, ChamberId entryChamber)
        {
            SelectedClassIndex = Mathf.Clamp(classIndex, 0, LoreAndClassesDatabase.Classes.Count - 1);
            SanctuaryHubController.Instance?.ClearHub();

            RunKills = 0;
            RunCinders = 0;
            TestRun = false;
            RunRoute.Clear();
            RunRoute.Add(entryChamber);
            RunBosses.Clear();
            BossesMet.Clear();
            Marks.Clear();
            Camp.Forget();
            GunPairs.Clear();
            RunMemory.Clear();
            Ending.Forget();
            Vows.SetOut();
            CameraRig2D.Instance?.Focus(null);
            RunElapsedSeconds = 0f;
            IsPaused = false;
            State = AppScreenState.InDungeonRun;
            CurrentChamber = entryChamber;

            EnsurePlayerExistsAndInitialized(SelectedClassIndex);
        }

        private void EnsurePlayerExistsAndInitialized(int classIndex)
        {
            DiverClassDefinition cls = LoreAndClassesDatabase.Classes[Mathf.Clamp(classIndex, 0, LoreAndClassesDatabase.Classes.Count - 1)];
            if (PlayerController.Instance == null)
            {
                GameObject pGo = new GameObject("Player_CinderDiver");
                DontDestroyOnLoad(pGo);
                pGo.AddComponent<PlayerController>();
            }
            PlayerController.Instance.gameObject.SetActive(true);
            PlayerController.Instance.InitializeForClass(
                cls,
                SaveData.MetaVitalityLevel,
                SaveData.MetaAttackLevel * 0.06f,
                SaveData.MetaWealthLevel * 12);
        }

        public void AdvanceToNextChamber(bool enterSecretBranch)
        {
            ChamberId next = ResolveNextChamber(CurrentChamber, enterSecretBranch);
            string title = LoreAndClassesDatabase.GetChamberNameCn(next);
            string sub = LoreAndClassesDatabase.GetChamberSubtitleCn(next);

            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.85f);

            Action performSwap = () =>
            {
                CurrentChamber = next;
                RunRoute.Add(next);
                if (PlayerController.Instance != null && PlayerController.Instance.ClassDef.Id == 9)
                    PlayerController.Instance.UpgradeCurrentWeaponAtAnvil();

                RunSave.BeforeFloor();
                DungeonGenerator.Instance.GenerateChamber(CurrentChamber);
                Marks.NewFloor();
                GameHUD.Instance?.ShowBanner($"{title} — {sub}",
                    enterSecretBranch ? new Color(0.95f, 0.48f, 1f) : new Color(0.45f, 0.92f, 1f));
                KeepRun();
            };

            if (GameHUD.Instance != null)
                GameHUD.Instance.PlaySceneTransition((int)next, title, sub, performSwap);
            else
                performSwap();
        }

        private static ChamberId ResolveNextChamber(ChamberId current, bool secret)
        {
            if (secret)
            {
                return current switch
                {
                    ChamberId.AshenFoundry => ChamberId.SunkenSlagSewers,
                    ChamberId.InkScriptorium => ChamberId.ForbiddenAbbey,
                    ChamberId.ResonantBelfry => ChamberId.ClockworkRatVault,
                    ChamberId.MagnetarObservatory => ChamberId.VoidAstralForge,
                    _ => ChamberId.MyriadCrucibleCore
                };
            }

            return current switch
            {
                ChamberId.AshenFoundry => ChamberId.InkScriptorium,
                ChamberId.SunkenSlagSewers => ChamberId.InkScriptorium,
                ChamberId.InkScriptorium => ChamberId.ResonantBelfry,
                ChamberId.ForbiddenAbbey => ChamberId.ResonantBelfry,
                ChamberId.ResonantBelfry => ChamberId.CryoMycelium,
                ChamberId.ClockworkRatVault => ChamberId.CryoMycelium,
                ChamberId.CryoMycelium => ChamberId.MagnetarObservatory,
                ChamberId.MagnetarObservatory => ChamberId.MyriadCrucibleCore,
                ChamberId.VoidAstralForge => ChamberId.MyriadCrucibleCore,
                _ => ChamberId.MyriadCrucibleCore
            };
        }

        public void TriggerCampaignVictory()
        {
            State = AppScreenState.RunVictory;
            DropRun();
            if (!TestRun) SaveData.TotalVictories++;
            int before = Vows.Best(SelectedClassIndex);
            if (!TestRun) Vows.Triumph(SelectedClassIndex);
            RunMemory.NewInks = Inks.Between(before, Vows.Best(SelectedClassIndex));
            AddSoulCinders(40);
            Ending.Record(this);
            RunMemory.Keep(this, true);
            SaveProgress();
        }

        public void TriggerPlayerDefeat()
        {
            State = AppScreenState.RunDefeat;
            DropRun();
            RunMemory.Keep(this, false);
            PlayerController p = PlayerController.Instance;
            if (p != null)
            {
                Vector3 at = p.transform.position;
                HeroKit kit = HeroRoster.Find(p.ClassDef.Id);
                p.FallDown(kit != null ? kit.Theme : new Color(1f, 0.5f, 0.2f));
                ProjectileManager.Instance?.ClearAllProjectiles();
                CameraRig2D.Instance?.Focus((Vector2)at + Vector2.up * 0.3f, 4.6f);
                GameFeel.HeavyStop(0.20f, 0.25f, 1.1f);
                AtmosphereController.Flash(at, Color.white, 6f, 1.8f, 0.4f);
                p.gameObject.SetActive(false);
            }
            SaveProgress();
        }

        public void ReturnToSanctuary()
        {
            if (IsInRun) DropRun(); // 半路放弃
            SaveProgress();
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.CloseDialogue();
                GameHUD.Instance.ShowCodexOverlay = false;
                GameHUD.Instance.PlaySceneTransition(10, "拾烬圣所", "不灭余烬在篝火旁静候你的归来", EnterWalkableSanctuaryImmediate);
            }
            else
            {
                EnterWalkableSanctuaryImmediate();
            }
        }

        public void AddCrucibleShards(int amount, Vector3 worldPos)
        {
            if (amount <= 0) return;
            CrucibleShards += amount;
            ProceduralAudioManager.Instance?.PlaySfx("coin", 0.35f, UnityEngine.Random.Range(0.95f, 1.12f));
        }

        public void SpendShards(int amount) => CrucibleShards = Mathf.Max(0, CrucibleShards - amount);

        public void AddSoulCinders(int amount)
        {
            if (TestRun && State != AppScreenState.TitleSanctuary) return;
            if (State != AppScreenState.TitleSanctuary && amount > 0) amount = Mathf.CeilToInt(amount * Difficulty.Reward * Vows.Reward);
            SaveData.SoulCinders += amount;
            if (IsInRun) SaveData.FloorCinders += amount;
            if (State != AppScreenState.TitleSanctuary) RunCinders += amount;
            VfxManager.Instance?.SpawnFloatingText(
                PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero,
                $"+{amount} 永恒星烬!", new Color(0.85f, 0.45f, 1f), 1.2f);
        }

        public bool IsClassUnlocked(DiverClassDefinition cls)
        {
            return cls.StartsUnlocked || SaveData.UnlockedClassIds.Contains(cls.Id);
        }

        public bool TryUnlockClass(DiverClassDefinition cls)
        {
            if (IsClassUnlocked(cls)) return true;
            if (SaveData.SoulCinders < cls.UnlockSoulCinderCost) return false;
            SaveData.SoulCinders -= cls.UnlockSoulCinderCost;
            SaveData.UnlockedClassIds.Add(cls.Id);
            SaveProgress();
            return true;
        }

        public void RecordWeaponDiscovered(int id)
        {
            Codex.Light(Shelf.Gun, id);
        }

        public void RecordRelicDiscovered(int id)
        {
            Codex.Light(Shelf.Relic, id);
        }

        public void RecordMonsterKill(int id, Vector3 at)
        {
            RunKills++;
            Codex.Light(Shelf.Mob, id, at);
        }

        public void SaveProgress()
        {
            string json = JsonUtility.ToJson(SaveData);
            PlayerPrefs.SetString(SavePrefKey, json);
            PlayerPrefs.Save();
        }

        private void LoadProgress()
        {
            if (!PlayerPrefs.HasKey(SavePrefKey)) return;
            try
            {
                PersistentSaveData loaded = JsonUtility.FromJson<PersistentSaveData>(PlayerPrefs.GetString(SavePrefKey));
                if (loaded != null) SaveData = loaded;
                RefundFloor(); // 上次是打到一半关掉的
                if (HeroRoster.Find(SaveData.LastHeroId) != null) SelectedClassIndex = SaveData.LastHeroId;
            }
            catch
            {
                SaveData = new PersistentSaveData();
            }
        }
    }
}
