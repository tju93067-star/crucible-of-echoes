using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 2D 地牢单房间控制器（无缝连接实体走廊架构）：
    /// • 房间之间由真实石砖火把长廊物理连通，零黑屏断层！
    /// • 角色跨过门廊深入房间内部阈值后，重型像素铁闸门落下开启战斗，清房后铁闸门升起！
    /// • 商店房拥有完整织金大地毯、雕花长木柜台、丝绒展台、陈列装饰与可对话互动的【墨商·万宝掌柜】！
    /// </summary>
    public class RoomController : MonoBehaviour
    {
        public Vector2Int GridCoord;
        public RoomType Type;
        public ChamberId Chamber;
        public int WidthTiles = 19;
        public int HeightTiles = 13;

        public bool Visited;
        public bool Cleared;
        public bool DoorsLocked;
        public bool SecretRevealed = true;
        public bool PlayerTookDamageInRoom;

        // 四向邻居: 0=北(Up), 1=东(Right), 2=南(Down), 3=西(Left)
        public readonly RoomController[] Neighbors = new RoomController[4];
        public readonly bool[] IsSecretConnection = new bool[4];

        private class DestructibleUrnOrBarrel
        {
            public GameObject Go;
            public Vector2 Pos;
            public bool IsExplosiveBarrel;
            public float Hp;
        }

        private bool[,] _solidGrid;
        private Vector2 _originBottomLeft;
        private readonly List<GateDrop> _doorBarriers = new List<GateDrop>();
        private readonly List<GameObject> _secretWallBlocks = new List<GameObject>();
        private readonly List<InteractableProp> _props = new List<InteractableProp>();
        private readonly List<DestructibleUrnOrBarrel> _destructibles = new List<DestructibleUrnOrBarrel>();
        private InteractableProp _shopkeeperNpc;

        private int _wavesRemaining;
        private int _aliveEnemiesInWave;
        private bool _isChallengeShrineWave;
        public BossComboDefinition AssignedBossCombo;

        /// <summary>这间房里的楼层机关，没有就是空。</summary>
        public FloorRule Rule { get; private set; }

        public Vector2 OriginBottomLeft => _originBottomLeft;
        public Vector3 WorldCenter => new Vector3(
            _originBottomLeft.x + WidthTiles * 0.5f,
            _originBottomLeft.y + HeightTiles * 0.5f,
            0f);

        public void BuildGeometry(Vector2 originBottomLeft, ChamberId chamber)
        {
            _originBottomLeft = originBottomLeft;
            Chamber = chamber;
            _solidGrid = new bool[WidthTiles, HeightTiles];

            Transform tileRoot = new GameObject("Tiles").transform;
            tileRoot.SetParent(transform);

            for (int x = 0; x < WidthTiles; x++)
            {
                for (int y = 0; y < HeightTiles; y++)
                {
                    bool border = (x == 0 || x == WidthTiles - 1 || y == 0 || y == HeightTiles - 1);
                    bool doorGap = IsDoorOpeningTile(x, y, out int doorDir);

                    if (border && !doorGap)
                    {
                        _solidGrid[x, y] = true;
                        bool wallBelow = (x == 0 || x == WidthTiles - 1) && y > 0 && !IsDoorOpeningTile(x, y - 1, out _);
                        SpawnTile(tileRoot, x, y, wallBelow ? 2 : 1);
                        if (!wallBelow && x % 4 == 2) RoomDecor.Lamp(tileRoot, Chamber, _originBottomLeft + new Vector2(x + 0.5f, y + 0.5f));
                    }
                    else
                    {
                        _solidGrid[x, y] = false;
                        SpawnTile(tileRoot, x, y, 0);
                        if (y == HeightTiles - 2) SpawnWallShade(tileRoot, x, y);

                        if (border && doorGap && doorDir >= 0 && IsSecretConnection[doorDir])
                        {
                            GameObject crack = SpawnTile(tileRoot, x, y, doorDir == 0 || doorDir == 2 ? 1 : 2);
                            crack.GetComponent<SpriteRenderer>().color = new Color(0.80f, 0.72f, 0.74f);
                            _secretWallBlocks.Add(crack);
                        }
                    }
                }
            }

            RoomDecor.Dress(this, tileRoot, _solidGrid);
            Abyss.AddLedge(tileRoot, new Rect(_originBottomLeft, new Vector2(WidthTiles, HeightTiles)), chamber);

            if (Type == RoomType.Combat || Type == RoomType.EliteArena)
            {
                BuildInteriorPillarsAndProps(tileRoot);
            }
            else if (Type == RoomType.StartSanctuary)
            {
                Cleared = true;
                Visited = true;
                // 出生圣所角落摆设火炬陶罐增加生活气息
                SpawnDestructible(WorldCenter + new Vector3(-4.5f, 3.2f, 0f), false);
                SpawnDestructible(WorldCenter + new Vector3(4.5f, 3.2f, 0f), false);
            }
            else if (Type == RoomType.TreasureChest)
            {
                Cleared = true;
                SpawnRug("rug_vault", WorldCenter);
                RarityTier rolled = RollChestTier();
                _props.Add(InteractableProp.CreateChest(this, WorldCenter, rolled, true, true));
                SpawnDestructible(WorldCenter + new Vector3(-3.0f, 1.8f, 0f), false);
                SpawnDestructible(WorldCenter + new Vector3(3.0f, 1.8f, 0f), false);
            }
            else if (Type == RoomType.ShopEmporium)
            {
                Cleared = true;
                BuildRichShopEmporium(tileRoot);
            }
            else if (Type == RoomType.MysteryShrine)
            {
                Cleared = true;
                ShrineType st = (ShrineType)Random.Range(0, 10);
                _props.Add(InteractableProp.CreateShrine(this, WorldCenter, st));
            }
            else if (Type == RoomType.ForgeAnvil)
            {
                Cleared = true;
                int price = 24 + (int)Chamber * 5;
                _props.Add(InteractableProp.CreateForgeAnvil(this, WorldCenter, price));
                _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(2.4f, 0f, 0f), SupplySubType.AmmoBox));
            }
            else if (Type == RoomType.SecretRoom)
            {
                Cleared = true;
                SecretRevealed = false;
                SpawnRug("rug_vault", WorldCenter);
                RarityTier secretTier = (RarityTier)Mathf.Clamp(1 + Random.Range(1, 4), 1, 4);
                _props.Add(InteractableProp.CreateChest(this, WorldCenter + new Vector3(-1.4f, 0.5f, 0f), secretTier, false, false));
                _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(1.4f, 0.5f, 0f), SupplySubType.AstralKey));
                _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0f, -1.2f, 0f), SupplySubType.ArmorPlate));
                gameObject.SetActive(false);
            }
        }

        private void SpawnRug(string key, Vector3 pos)
        {
            RoomDecor.Flat(transform, key, pos, 1f, 1f, 2);
        }

        private void BuildRichShopEmporium(Transform tileRoot)
        {
            // 1. 铺设大型绯红织金波斯商毯
            SpawnRug("rug_shop", WorldCenter + new Vector3(0f, -0.35f, 0f));

            // 2. 架设实心雕花长木柜台（具有物理阻挡，玩家隔着柜台或走到柜台旁与掌柜互动！）
            GameObject counter = new GameObject("MerchantCounter");
            counter.transform.SetParent(transform);
            counter.transform.position = WorldCenter + new Vector3(0f, 2.05f, 0f);
            var csr = counter.AddComponent<SpriteRenderer>();
            csr.sprite = ShotArt.Get("counter")[0];
            csr.sortingOrder = SortingOrders.Prop;

            int cy = Mathf.Clamp(Mathf.FloorToInt((WorldCenter.y + 2.05f) - _originBottomLeft.y), 1, HeightTiles - 2);
            int cxMid = WidthTiles / 2;
            for (int dx = -3; dx <= 3; dx++)
                _solidGrid[Mathf.Clamp(cxMid + dx, 1, WidthTiles - 2), cy] = true;

            // 3. 柜台后方：墨商·万宝掌柜 NPC + 两侧装饰铁砧/储宝金箱
            _shopkeeperNpc = InteractableProp.CreateShopkeeperNpc(this, WorldCenter + new Vector3(0f, 3.25f, 0f));
            _props.Add(_shopkeeperNpc);

            GameObject decoAnvil = new GameObject("ShopDecoAnvil");
            decoAnvil.transform.SetParent(transform);
            decoAnvil.transform.position = WorldCenter + new Vector3(-4.8f, 3.3f, 0f);
            var daSr = decoAnvil.AddComponent<SpriteRenderer>();
            SpriteLoop.Play(daSr, "anvil");
            daSr.sortingOrder = SortingOrders.Prop;

            GameObject decoChest = new GameObject("ShopDecoVaultChest");
            decoChest.transform.SetParent(transform);
            decoChest.transform.position = WorldCenter + new Vector3(4.8f, 3.3f, 0f);
            var dcSr = decoChest.AddComponent<SpriteRenderer>();
            dcSr.sprite = PixelArtFactory.GetChestSprite(RarityTier.A_Crimson, false);
            dcSr.sortingOrder = SortingOrders.Prop;

            // 4. 柜台前方整齐陈列6座丝绒带价签售货台（上排4件补给，下排2件高阶神兵与秘宝）
            int depthScale = (int)Chamber * 3;
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-4.5f, 0.25f, 0f), 14 + depthScale / 2, SupplySubType.FullHeart, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-1.5f, 0.25f, 0f), 18 + depthScale / 2, SupplySubType.ArmorPlate, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(1.5f, 0.25f, 0f), 20 + depthScale / 2, SupplySubType.AstralKey, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(4.5f, 0.25f, 0f), 16 + depthScale / 2, SupplySubType.AmmoBox, null, null));

            RarityTier shopTier = (RarityTier)Mathf.Clamp(1 + (int)Chamber / 3, 1, 4);
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-2.4f, -2.15f, 0f), 38 + depthScale, null,
                WeaponCatalog.RollByRarity(shopTier, RarityTier.S_Mythic), null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(2.4f, -2.15f, 0f), 34 + depthScale, null,
                null, RelicCatalog.RollRelic(shopTier, RarityTier.S_Mythic)));
        }

        public void ShopkeeperSay(string line, Color col)
        {
            if (_shopkeeperNpc != null)
                _shopkeeperNpc.SetOverheadSpeech(line, col, 3.6f);
        }

        public void NotifyPlayerFiredInRoom()
        {
            if (Type == RoomType.ShopEmporium && _shopkeeperNpc != null)
                _shopkeeperNpc.NotifyGunfireInShop();
        }

        public void HikeAllShopPrices(float factor)
        {
            for (int i = 0; i < _props.Count; i++)
                if (_props[i] != null) _props[i].MultiplyShopPrice(factor);
        }

        /// <summary>测试用：每间战斗房都放机关。</summary>
        public static bool ForceRule;

        private void BuildInteriorPillarsAndProps(Transform tileRoot)
        {
            int cx = WidthTiles / 2, cy = HeightTiles / 2;
            if (ForceRule || Random.value < 0.82f) Rule = FloorRule.Build(this, _solidGrid);
            foreach (Vector2Int c in PillarLayouts[Random.Range(0, PillarLayouts.Length)])
            {
                if (Rule != null && Rule.Occupies(_originBottomLeft + new Vector2(cx + c.x + 0.5f, cy + c.y + 0.5f), 0.45f)) continue;
                _solidGrid[cx + c.x, cy + c.y] = true;
                SpawnPillar(tileRoot, cx + c.x, cy + c.y);
            }

            TryTable(new Vector3(-2.3f, -1.5f, 0f));
            if (Random.value < 0.65f) TryTable(new Vector3(2.3f, 1.5f, 0f));

            int placed = 0;
            for (int tries = 0; tries < 60 && placed < 5; tries++)
            {
                Vector3 at = WorldCenter + new Vector3(Random.Range(-6.4f, 6.4f), Random.Range(-3.8f, 3.4f), 0f);
                if (!IsClearSpot(at, 1.7f)) continue;
                SpawnDestructible(at, placed == 0);
                placed++;
            }
        }

        /// <summary>柱子的六种摆法，坐标从房间正中算起；门口三格都留空。</summary>
        private static readonly Vector2Int[][] PillarLayouts =
        {
            new Vector2Int[0],
            new[] { new Vector2Int(-4, 0), new Vector2Int(4, 0) },
            new[] { new Vector2Int(-4, -2), new Vector2Int(-4, 2), new Vector2Int(4, -2), new Vector2Int(4, 2) },
            new[] { new Vector2Int(-5, 0), new Vector2Int(5, 0), new Vector2Int(0, 3), new Vector2Int(0, -3) },
            new[] { new Vector2Int(-6, 0), new Vector2Int(6, 0), new Vector2Int(-3, 3), new Vector2Int(3, 3), new Vector2Int(-3, -3), new Vector2Int(3, -3) },
            new[] { new Vector2Int(-5, -3), new Vector2Int(-5, 0), new Vector2Int(-5, 3), new Vector2Int(5, -3), new Vector2Int(5, 0), new Vector2Int(5, 3) }
        };

        private void TryTable(Vector3 offset)
        {
            Vector3 at = WorldCenter + offset;
            if (IsClearSpot(at, 1.4f, false)) _props.Add(InteractableProp.CreateWorkbench(this, at));
        }

        /// <summary>附近没有墙、柱子、桌子和别的罐子，也不挡在房间正中。</summary>
        private bool IsClearSpot(Vector3 at, float gap, bool keepCenter = true)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (IsLocalWallAtWorld(at + new Vector3(dx * 0.8f, dy * 0.9f, 0f))) return false;
            if (keepCenter && (at - WorldCenter).sqrMagnitude < 4f) return false;
            if (Rule != null && Rule.Occupies(at, 0.55f)) return false;
            foreach (InteractableProp p in _props) if (p != null && (p.transform.position - at).sqrMagnitude < gap * gap) return false;
            foreach (DestructibleUrnOrBarrel d in _destructibles) if (((Vector2)at - d.Pos).sqrMagnitude < gap * gap) return false;
            return true;
        }

        private void SpawnDestructible(Vector3 pos, bool explosiveBarrel)
        {
            if (IsLocalWallAtWorld(pos)) return;
            GameObject go = new GameObject(explosiveBarrel ? "FireBarrel" : "AshUrn");
            go.transform.SetParent(transform);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            SpriteLoop.Play(sr, explosiveBarrel ? "barrel" : "pot" + (int)Chamber);
            RoomDecor.Shadow(go.transform, (Vector2)pos + new Vector2(0f, explosiveBarrel ? -0.64f : -0.5f), 1f);
            sr.sortingOrder = SortingOrders.Prop;
            _destructibles.Add(new DestructibleUrnOrBarrel
            {
                Go = go,
                Pos = pos,
                IsExplosiveBarrel = explosiveBarrel,
                Hp = explosiveBarrel ? 16f : 8f
            });
        }

        public void CheckDestructiblePropHit(Vector2 hitPos, float radius, float dmg)
        {
            if (Rule != null) Rule.Hit(hitPos, radius);
            for (int i = _destructibles.Count - 1; i >= 0; i--)
            {
                var d = _destructibles[i];
                if (d.Go == null) { _destructibles.RemoveAt(i); continue; }
                float r = radius + 0.50f;
                if ((d.Pos - hitPos).sqrMagnitude <= r * r)
                {
                    d.Hp -= dmg;
                    if (d.Hp <= 0f)
                    {
                        Vector2 away = ((Vector2)d.Pos - hitPos).normalized;
                        ParticleField.Chunks(d.Pos, away, d.IsExplosiveBarrel ? 16 : 9, 75f, 4f, d.IsExplosiveBarrel ? new Color(0.80f, 0.28f, 0.18f) : new Color(0.74f, 0.46f, 0.26f), new Color(0.30f, 0.18f, 0.16f), 0.14f, 0.3f, 1.4f, 3.4f);
                        ParticleField.Dust(d.Pos, away, 6, 180f, 1.5f, new Color(0.5f, 0.44f, 0.42f, 0.8f), 0.13f);
                        if (d.IsExplosiveBarrel) { CameraRig2D.Instance?.AddShake(0.3f); GameFeel.HitStop(0.05f); ParticleField.Sparks(d.Pos, Vector2.up, 26, 180f, 11f, new Color(1f, 0.6f, 0.2f), 0.09f, 0.4f); }
                        if (d.IsExplosiveBarrel)
                        {
                            VfxManager.Instance?.SpawnShockwave(d.Pos, 0.2f, 2.8f, new Color(1f, 0.45f, 0.15f), 0.3f, 0.18f);
                            ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.85f);
                            ProjectileManager.Instance?.DamageEnemiesInRadius(d.Pos, 2.8f, 45f, PayloadEffect.IgniteBurn);
                            RevealSecretWallsNear(d.Pos, 3.8f);
                        }
                        else if (Random.value < 0.24f)
                        {
                            GameManager.Instance?.AddCrucibleShards(1, d.Pos);
                        }
                        Destroy(d.Go);
                        _destructibles.RemoveAt(i);
                    }
                }
            }

            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var p = _props[i];
                if (p == null) { _props.RemoveAt(i); continue; }
                if (p.Kind == InteractableKind.TreasureChest && !p.IsOpened)
                {
                    if (((Vector2)p.transform.position - hitPos).sqrMagnitude <= (radius + 0.65f) * (radius + 0.65f))
                        p.DamageBreakableProp(dmg);
                }
            }
        }

        public bool BlocksBulletByCover(Vector2 pos, bool isPlayerBullet)
        {
            if (isPlayerBullet) return false;
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var p = _props[i];
                if (p != null && p.Kind == InteractableKind.FlipWorkbench && p.TableFlipped)
                {
                    if (((Vector2)p.transform.position - pos).sqrMagnitude <= 0.72f * 0.72f)
                    {
                        p.DamageBreakableProp(8f);
                        return true;
                    }
                }
            }
            return false;
        }

        public void NotifyWallHit(Vector2 worldPos, bool isPlayerBullet, float dmg)
        {
            if (isPlayerBullet && Rule != null) Rule.Struck(worldPos);
            if (isPlayerBullet && dmg >= 28f)
                RevealSecretWallsNear(worldPos, 2.2f);
        }

        public void RevealSecretWallsNear(Vector2 worldPos, float radius)
        {
            for (int dir = 0; dir < 4; dir++)
            {
                if (!IsSecretConnection[dir] || Neighbors[dir] == null) continue;
                Vector2 doorPos = GetDoorWorldPosition(dir);
                if (Vector2.Distance(worldPos, doorPos) <= radius)
                {
                    UnlockSecretPassage(dir);
                }
            }
        }

        private void UnlockSecretPassage(int dir)
        {
            IsSecretConnection[dir] = false;
            RoomController secret = Neighbors[dir];
            int opp = (dir + 2) % 4;
            secret.IsSecretConnection[opp] = false;
            secret.SecretRevealed = true;
            secret.Visited = true;
            secret.gameObject.SetActive(true);
            DungeonGenerator.Instance?.RevealSecretCorridorBetween(this, secret);

            foreach (var b in _secretWallBlocks) if (b != null) Destroy(b);
            _secretWallBlocks.Clear();
            foreach (var b in secret._secretWallBlocks) if (b != null) Destroy(b);
            secret._secretWallBlocks.Clear();

            ProceduralAudioManager.Instance?.PlaySfx("chest_open", 0.9f, 0.85f);
            GameHUD.Instance?.ShowBanner("★ 轰开裂纹暗墙！发现【隐藏秘室】通道！ ★", new Color(1f, 0.88f, 0.32f));
        }

        public void OnPlayerEntered()
        {
            bool firstVisit = !Visited;
            Visited = true;

            if (Type == RoomType.ShopEmporium && firstVisit)
            {
                CharacterStory boss = CharacterStories.Find("npc_merchant");
                string hello = "「欢迎光临万宝行商铺！奇珍异宝应有尽有，切莫在店内动武哟！」";
                if (PlayerController.Instance != null && boss != null && boss.ToHero.TryGetValue(PlayerController.Instance.ClassDef.Id, out string own)) hello = own;
                ShopkeeperSay(hello, new Color(1f, 0.90f, 0.42f));
            }

            if (Cleared) return;

            PlayerTookDamageInRoom = false;
            LockDoors(true);

            if (Type == RoomType.BossCrucible)
            {
                AssignedBossCombo = MonsterAndBossCatalog.RollComboForChamber(Chamber);
                bool isFinalCore = Chamber == ChamberId.MyriadCrucibleCore;
                BossController.SpawnBossCombination(AssignedBossCombo, this, (int)Chamber, isFinalCore);
            }
            else if (Type == RoomType.Combat || Type == RoomType.EliteArena)
            {
                _wavesRemaining = Balance.Waves(Type == RoomType.EliteArena);
                SpawnNextMonsterWave(Type == RoomType.EliteArena);
                if (Type == RoomType.EliteArena) HeroVoice.Cry(HeroVoice.Cue.Elite);
            }
        }

        public void TriggerShrineChallengeAmbush()
        {
            Cleared = false;
            _isChallengeShrineWave = true;
            _wavesRemaining = 2;
            LockDoors(true);
            SpawnNextMonsterWave(true);
        }

        private void SpawnNextMonsterWave(bool forceElites)
        {
            _wavesRemaining--;
            var pool = MonsterAndBossCatalog.GetMonstersForChamber(Chamber);
            int count = Balance.WaveSize(Chamber);
            int curse = GameManager.Instance != null ? GameManager.Instance.EntropyCurse : 0;

            _aliveEnemiesInWave = 0;
            Vector2 playerPos = PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : (Vector2)WorldCenter;

            for (int i = 0; i < count; i++)
            {
                MonsterDefinition def = pool[Random.Range(0, pool.Count)];
                if (def.Archetype == MonsterArchetype.MimicLurker)
                    def = pool[(i * 3) % (pool.Count - 1)];

                Vector2 spawnPos = FindSafeSpawnPoint(playerPos);
                bool elite = forceElites || Random.value < (0.08f + curse * 0.05f);
                VfxManager.Instance?.SpawnShockwave(spawnPos, 0.7f, 0.15f, def.EyeOrCoreColor, 0.25f);
                EnemyController.Spawn(def, spawnPos, this, elite);
                _aliveEnemiesInWave++;
            }
        }

        private Vector2 FindSafeSpawnPoint(Vector2 avoidPos)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                int gx = Random.Range(2, WidthTiles - 2);
                int gy = Random.Range(2, HeightTiles - 2);
                if (_solidGrid[gx, gy]) continue;
                Vector2 wp = _originBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f);
                if (Vector2.Distance(wp, avoidPos) >= 3.2f)
                    return wp;
            }
            return (Vector2)WorldCenter + new Vector2(3f, 2f);
        }

        public void NotifyEnemyCleared()
        {
            int alive = 0;
            for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
            {
                var e = EnemyController.ActiveEnemies[i];
                if (e != null && !e.IsDead && e.OwnerRoom == this) alive++;
            }
            _aliveEnemiesInWave = alive;

            if (_aliveEnemiesInWave <= 0)
            {
                if (_wavesRemaining > 0)
                    SpawnNextMonsterWave(Type == RoomType.EliteArena || _isChallengeShrineWave);
                else
                    CompleteRoomClear();
            }
        }

        /// <summary>连着多少间没掉过红心，用来保底。</summary>
        private static int _dryRooms;

        private void DropHeart(Vector3 at, SupplySubType sub)
        {
            _props.Add(InteractableProp.CreateSupply(this, at, sub));
            _dryRooms = 0;
        }

        private void CompleteRoomClear()
        {
            Cleared = true;
            LockDoors(false);
            ProceduralAudioManager.Instance?.PlaySfx("reload_ok", 0.7f);

            if (!PlayerTookDamageInRoom)
                GameManager.Instance?.AddCrucibleShards(3, WorldCenter);

            if (_isChallengeShrineWave)
            {
                _isChallengeShrineWave = false;
                _props.Add(InteractableProp.CreateChest(this, WorldCenter + Vector3.down * 1.3f, RarityTier.A_Crimson, false, false));
                return;
            }

            PlayerController hurt = PlayerController.Instance;
            _dryRooms++;
            if (hurt != null && Random.value < Balance.HeartChance(hurt.CurrentHalfHearts, hurt.MaxHalfHearts, _dryRooms))
                DropHeart(WorldCenter + new Vector3(-1.5f, -0.6f, 0f), hurt.CurrentHalfHearts * 3 <= hurt.MaxHalfHearts ? SupplySubType.FullHeart : SupplySubType.HalfHeart);

            int cool = PlayerController.Instance != null ? PlayerController.Instance.GetCoolness() : 0;
            float dropChance = Mathf.Clamp(0.28f + cool * 0.05f, 0.15f, 0.75f);
            if (Type == RoomType.EliteArena)
            {
                _props.Add(InteractableProp.CreateChest(this, WorldCenter, RollChestTier(RarityTier.C_Cobalt), false, false));
            }
            else if (Random.value < dropChance)
            {
                float r = Random.value;
                if (r < 0.25f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.AstralKey));
                else if (r < 0.52f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.AmmoBox));
                else if (r < 0.80f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.HalfHeart));
                else if (r < 0.93f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.ArmorPlate));
                else _props.Add(InteractableProp.CreateChest(this, WorldCenter, RollChestTier(), true, false));
            }
        }

        public void NotifyBossEncounterCleared()
        {
            Cleared = true;
            LockDoors(false);

            if (!PlayerTookDamageInRoom)
                _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0f, 1.4f, 0f), SupplySubType.MasterSeal));

            DropHeart(WorldCenter + new Vector3(-0.8f, 0.7f, 0f), SupplySubType.FullHeart);
            _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0.8f, 0.7f, 0f), SupplySubType.AmmoBox));
            RarityTier bossTier = (RarityTier)Mathf.Clamp(2 + (int)Chamber / 3, 2, 4);
            _props.Add(InteractableProp.CreateWeaponDrop(this, WorldCenter + new Vector3(-2.1f, -0.5f, 0f), WeaponCatalog.RollByRarity(bossTier, RarityTier.S_Mythic)));
            _props.Add(InteractableProp.CreateRelicDrop(this, WorldCenter + new Vector3(2.1f, -0.5f, 0f), RelicCatalog.RollRelic(bossTier, RarityTier.S_Mythic)));

            if (Chamber == ChamberId.MyriadCrucibleCore)
            {
                GameManager.Instance?.TriggerCampaignVictory();
                return;
            }

            _props.Add(InteractableProp.CreatePortal(this, WorldCenter + new Vector3(0f, -2.3f, 0f), false));
            if (DungeonGenerator.HasSecretSubChamberAfter(Chamber))
                _props.Add(InteractableProp.CreatePortal(this, WorldCenter + new Vector3(3.6f, -2.3f, 0f), true));
        }

        private RarityTier RollChestTier(RarityTier min = RarityTier.D_Ash)
        {
            float r = Random.value + (int)Chamber * 0.04f;
            RarityTier rolled = r < 0.28f ? RarityTier.D_Ash
                : (r < 0.56f ? RarityTier.C_Cobalt
                : (r < 0.80f ? RarityTier.B_Jade
                : (r < 0.94f ? RarityTier.A_Crimson : RarityTier.S_Mythic)));
            return rolled < min ? min : rolled;
        }

        private void LockDoors(bool locked)
        {
            DoorsLocked = locked;
            if (!locked)
            {
                foreach (var d in _doorBarriers) if (d != null) d.Raise();
                _doorBarriers.Clear();
                return;
            }

            ProceduralAudioManager.Instance?.PlaySfx("hit_enemy", 0.75f, 0.7f);
            for (int x = 0; x < WidthTiles; x++)
            {
                for (int y = 0; y < HeightTiles; y++)
                {
                    if ((x == 0 || x == WidthTiles - 1 || y == 0 || y == HeightTiles - 1) && IsDoorOpeningTile(x, y, out int dir))
                    {
                        if (dir >= 0 && !IsSecretConnection[dir])
                        {
                            // 侧门三格上下叠着，下面的盖住上面的；依次落下
                            bool side = dir == 1 || dir == 3;
                            int nth = side ? HeightTiles / 2 + 1 - y : x - WidthTiles / 2 + 1;
                            _doorBarriers.Add(GateDrop.Create(transform, _originBottomLeft + new Vector2(x + 0.5f, y + 0.72f), SortingOrders.WallTop + (side ? nth : 0), nth * 0.05f));
                        }
                    }
                }
            }
        }

        public bool IsDoorOpeningTile(int x, int y, out int dir)
        {
            dir = -1;
            int midX = WidthTiles / 2;
            int midY = HeightTiles / 2;
            if (y == HeightTiles - 1 && Mathf.Abs(x - midX) <= 1 && Neighbors[0] != null) { dir = 0; return true; }
            if (x == WidthTiles - 1 && Mathf.Abs(y - midY) <= 1 && Neighbors[1] != null) { dir = 1; return true; }
            if (y == 0 && Mathf.Abs(x - midX) <= 1 && Neighbors[2] != null) { dir = 2; return true; }
            if (x == 0 && Mathf.Abs(y - midY) <= 1 && Neighbors[3] != null) { dir = 3; return true; }
            return false;
        }

        public Vector2 GetDoorWorldPosition(int dir)
        {
            int midX = WidthTiles / 2;
            int midY = HeightTiles / 2;
            return dir switch
            {
                0 => _originBottomLeft + new Vector2(midX + 0.5f, HeightTiles - 0.5f),
                1 => _originBottomLeft + new Vector2(WidthTiles - 0.5f, midY + 0.5f),
                2 => _originBottomLeft + new Vector2(midX + 0.5f, 0.5f),
                _ => _originBottomLeft + new Vector2(0.5f, midY + 0.5f)
            };
        }

        public bool ContainsInnerTriggerThreshold(Vector2 pos, float inset = 1.65f)
        {
            return pos.x >= _originBottomLeft.x + inset &&
                   pos.x <= _originBottomLeft.x + WidthTiles - inset &&
                   pos.y >= _originBottomLeft.y + inset &&
                   pos.y <= _originBottomLeft.y + HeightTiles - inset;
        }

        public bool ContainsWorldBounds(Vector2 pos)
        {
            return pos.x >= _originBottomLeft.x && pos.x <= _originBottomLeft.x + WidthTiles &&
                   pos.y >= _originBottomLeft.y && pos.y <= _originBottomLeft.y + HeightTiles;
        }

        /// <summary>
        /// 全局墙体判定代理：支持角色与弹幕在相连房间与石砖走廊中无缝穿梭！
        /// （怪物在房间封锁或游走时仍被约束在各自房间内部，不会跑到走廊外卡死）
        /// </summary>
        public bool IsWallAtWorld(Vector2 worldPos)
        {
            if (DungeonGenerator.Instance != null)
                return DungeonGenerator.Instance.IsSolidAtWorld(worldPos);
            return IsLocalWallAtWorld(worldPos);
        }

        public bool IsMonsterBlockedAtWorld(Vector2 worldPos)
        {
            int gx = Mathf.FloorToInt(worldPos.x - _originBottomLeft.x);
            int gy = Mathf.FloorToInt(worldPos.y - _originBottomLeft.y);
            if (gx <= 0 || gx >= WidthTiles - 1 || gy <= 0 || gy >= HeightTiles - 1)
                return true;
            return _solidGrid[gx, gy];
        }

        public bool IsLocalWallAtWorld(Vector2 worldPos)
        {
            int gx = Mathf.FloorToInt(worldPos.x - _originBottomLeft.x);
            int gy = Mathf.FloorToInt(worldPos.y - _originBottomLeft.y);
            if (gx < 0 || gx >= WidthTiles || gy < 0 || gy >= HeightTiles)
                return true;
            if (_solidGrid[gx, gy]) return true;

            if ((gx == 0 || gx == WidthTiles - 1 || gy == 0 || gy == HeightTiles - 1) && IsDoorOpeningTile(gx, gy, out int dir))
            {
                if (DoorsLocked || (dir >= 0 && IsSecretConnection[dir]))
                    return true;
            }
            return false;
        }

        public bool IsWalkableLocalFloor(Vector2 worldPos)
        {
            return ContainsWorldBounds(worldPos) && !IsLocalWallAtWorld(worldPos);
        }

        public InteractableProp FindNearestInteractable(Vector2 playerPos, float maxDist = 2.6f)
        {
            float best = maxDist * maxDist;
            InteractableProp bestProp = null;
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var p = _props[i];
                if (p == null || p.IsOpened || (p.Kind == InteractableKind.FlipWorkbench && p.TableFlipped)) continue;
                float limit = p.Kind == InteractableKind.ShopkeeperNpc ? 2.8f : 1.95f;
                float d2 = ((Vector2)p.transform.position - playerPos).sqrMagnitude;
                if (d2 <= limit * limit && d2 < best) { best = d2; bestProp = p; }
            }
            return bestProp;
        }

        public void RegisterDynamicProp(InteractableProp p)
        {
            if (p != null) _props.Add(p);
        }

        /// <summary>北墙脚下的接触阴影，给平铺的地砖一点纵深。</summary>
        private void SpawnWallShade(Transform parent, int gx, int gy)
        {
            GameObject go = new GameObject("WallShade");
            go.transform.SetParent(parent);
            go.transform.position = _originBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArtFactory.GetWallShadeSprite();
            sr.sortingOrder = SortingOrders.Floor + 1;
        }

        private void SpawnPillar(Transform parent, int gx, int gy)
        {
            Vector2 foot = _originBottomLeft + new Vector2(gx + 0.5f, gy);
            SpriteLoop.Put(parent, "col" + (int)Chamber, foot, SortingOrders.Prop - 1);
            RoomDecor.Shadow(parent, foot, 1.3f);
        }

        /// <summary>kind：0 地面，1 看得见正面的墙，2 只看得见顶的侧墙。</summary>
        private GameObject SpawnTile(Transform parent, int gx, int gy, int kind)
        {
            GameObject go = new GameObject(kind > 0 ? "W" : "F");
            go.transform.SetParent(parent);
            Vector2 at = _originBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f);
            go.transform.position = at;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = kind == 0 ? TileArt.Floor(Chamber, at) : (kind == 1 ? TileArt.Wall(Chamber, at) : TileArt.Side(Chamber, at));
            sr.sortingOrder = kind > 0 ? SortingOrders.WallBase : SortingOrders.Floor;
            return go;
        }
    }
}
