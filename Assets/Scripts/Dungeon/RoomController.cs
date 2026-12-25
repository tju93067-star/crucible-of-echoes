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

        /// <summary>宝箱有埋伏：不要钥匙，打开就关门来怪。</summary>
        public bool Ambush;
        /// <summary>精英房给炉印；不给炉印的给宝箱。</summary>
        public bool GivesFlame;
        /// <summary>隔壁就是首领：打完留半颗心和一箱弹，不让人空着枪进去。</summary>
        public bool BossDoor;
        /// <summary>离起点几间。</summary>
        public int Steps;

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
        private bool[,] _holes;
        private char[,] _plan;   // 房型；空就是整块长方形
        private int[,] _walk;    // 离目标还有几步，给怪绕路用
        private Vector2Int _walkTo = new Vector2Int(-1, -1);
        private Vector2 _originBottomLeft;
        private readonly List<GateDrop> _doorBarriers = new List<GateDrop>();
        private readonly List<GameObject> _secretWallBlocks = new List<GameObject>();
        private readonly List<InteractableProp> _props = new List<InteractableProp>();
        private readonly List<DestructibleUrnOrBarrel> _destructibles = new List<DestructibleUrnOrBarrel>();
        private InteractableProp _shopkeeperNpc;

        private int _wavesRemaining;
        private int _aliveEnemiesInWave;
        private bool _isChallengeShrineWave;
        public bool Charted; // 星图上照见了，还没走到

        /// <summary>这间房里的楼层机关，没有就是空。</summary>
        public FloorRule Rule { get; private set; }

        /// <summary>这间房用的房型。</summary>
        public string PlanName { get; private set; } = "";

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
            _holes = new bool[WidthTiles, HeightTiles];
            if (Type != RoomType.BossCrucible && Type != RoomType.ShopEmporium && Type != RoomType.SecretRoom)
            {
                bool fight = Type == RoomType.Combat || Type == RoomType.EliteArena;
                if (fight && (ForceRule || Random.value < 0.82f)) Rule = FloorRule.Build(this, _solidGrid);
                _plan = RoomPlan.Pick(Type, chamber, Rule, originBottomLeft + Vector2.one, WidthTiles - 2, HeightTiles - 2, out string plan);
                PlanName = plan;
                if (Rule != null) Rule.Trim(at => IsOpen(Mathf.FloorToInt(at.x - originBottomLeft.x), Mathf.FloorToInt(at.y - originBottomLeft.y)));
            }

            Transform tileRoot = new GameObject("Tiles").transform;
            tileRoot.SetParent(transform);

            for (int x = 0; x < WidthTiles; x++)
            {
                for (int y = 0; y < HeightTiles; y++)
                {
                    bool border = (x == 0 || x == WidthTiles - 1 || y == 0 || y == HeightTiles - 1);
                    bool doorGap = IsDoorOpeningTile(x, y, out int doorDir);

                    if (!IsOpen(x, y))
                    {
                        _solidGrid[x, y] = true;
                        if (!IsWallCell(x, y)) continue;
                        bool wallBelow = IsWallCell(x, y - 1);
                        SpawnTile(tileRoot, x, y, wallBelow ? 2 : 1);
                        if (!wallBelow && x % 4 == 2) RoomDecor.Lamp(tileRoot, Chamber, _originBottomLeft + new Vector2(x + 0.5f, y + 0.5f));
                    }
                    else
                    {
                        if (CellAt(x, y) == 'o') { _holes[x, y] = true; continue; }
                        SpawnTile(tileRoot, x, y, 0);
                        if (!border && IsWallCell(x, y + 1)) SpawnWallShade(tileRoot, x, y);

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
            Pit.Dress(this, tileRoot);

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
                // 一趟远征的第一枚炉印：出发前就定下打法
                if (GameManager.Instance != null && GameManager.Instance.RunRoute.Count == 1 && Marks.Owned.Count == 0)
                    _props.Add(InteractableProp.CreateSpiritFlame(this, WorldCenter + new Vector3(0f, 2.6f, 0f)));
            }
            else if (Type == RoomType.TreasureChest)
            {
                Cleared = true;
                SpawnRug("rug_vault", WorldCenter);
                _props.Add(InteractableProp.CreateChest(this, WorldCenter, RollChestTier(Ambush ? RarityTier.C_Cobalt : RarityTier.D_Ash), !Ambush, !Ambush));
                if (Ambush) // 四角的红灯是提示：这箱子不要钥匙，但有代价
                    for (int i = 0; i < 4; i++) AtmosphereController.AddFire(tileRoot, WorldCenter + new Vector3(i % 2 == 0 ? -2.6f : 2.6f, i < 2 ? 1.7f : -1.7f, 0f), new Color(1f, 0.16f, 0.20f), 2.6f, 0.75f);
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
            }
            else if (Type == RoomType.Camp)
            {
                Cleared = true;
                _props.Add(Camp.Build(this));
            }
            else if (Type == RoomType.Archive)
            {
                Cleared = true;
                BuildArchive();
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
            if (Type == RoomType.TreasureChest || Type == RoomType.MysteryShrine || Type == RoomType.ForgeAnvil || Type == RoomType.StartSanctuary) SpawnCornerPots();
        }

        /// <summary>书阁：中间一张书台，摊着残页；后面和两边立着书架。</summary>
        private void BuildArchive()
        {
            SpawnRug("rug_vault", WorldCenter);
            foreach (Vector2 at in new[] { new Vector2(-2.7f, 2.0f), new Vector2(0f, 2.4f), new Vector2(2.7f, 2.0f), new Vector2(-4.4f, -0.6f), new Vector2(4.4f, -0.6f) })
            {
                Vector2 p = (Vector2)WorldCenter + at;
                SpriteRenderer sr = SpriteLoop.Put(transform, "shelf", p, SortingOrders.Prop);
                Bounds b = sr.bounds;
                RoomDecor.Shadow(transform, new Vector2(b.center.x, b.min.y + 0.1f), b.size.x);
                for (float x = b.min.x + 0.3f; x < b.max.x; x += 0.8f) Block(new Vector2(x, b.min.y + 0.4f));
            }
            // 同一层有两间书阁时，两张纸不重样
            int page = OldPages.Pick(Chamber);
            if (_pageGiven.x == (int)Chamber && _pageGiven.y == page && _pageGiven.z == GameManager.Instance.RunRoute.Count) page ^= 1;
            _pageGiven = new Vector3Int((int)Chamber, page, GameManager.Instance.RunRoute.Count);
            _props.Add(InteractableProp.CreateOldPage(this, WorldCenter + new Vector3(0f, -0.2f, 0f), page));
        }

        private static Vector3Int _pageGiven = new Vector3Int(-1, -1, -1);

        /// <summary>这一格走不过去。</summary>
        public void Block(Vector2 at)
        {
            int x = Mathf.FloorToInt(at.x - _originBottomLeft.x), y = Mathf.FloorToInt(at.y - _originBottomLeft.y);
            if (x > 0 && y > 0 && x < WidthTiles - 1 && y < HeightTiles - 1) _solidGrid[x, y] = true;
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
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-4.5f, 0.25f, 0f), 20 + depthScale / 2, SupplySubType.FullHeart, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-1.5f, 0.25f, 0f), 24 + depthScale / 2, SupplySubType.ArmorPlate, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(1.5f, 0.25f, 0f), 24 + depthScale / 2, SupplySubType.AstralKey, null, null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(4.5f, 0.25f, 0f), 24 + depthScale / 2, SupplySubType.AmmoBox, null, null));

            RarityTier shopTier = (RarityTier)Mathf.Clamp(1 + (int)Chamber / 3, 1, 4);
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(-2.4f, -2.15f, 0f), 62 + depthScale, null,
                WeaponCatalog.RollByRarity(shopTier, RarityTier.S_Mythic), null));
            _props.Add(InteractableProp.CreateShopStall(this, WorldCenter + new Vector3(2.4f, -2.15f, 0f), 54 + depthScale, null,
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

        /// <summary>逛的房间四角各堆两三个罐子，不显得空。</summary>
        private void SpawnCornerPots()
        {
            float hw = WidthTiles * 0.5f - 2.6f, hh = HeightTiles * 0.5f - 2.8f;
            for (int i = 0; i < 4; i++)
            {
                if (Random.value < 0.25f) continue;
                var at = new Vector3((i & 1) == 0 ? -hw : hw, i < 2 ? hh - 0.6f : -hh, 0f);
                for (int n = Random.Range(2, 4); n > 0; n--)
                {
                    Vector3 p = WorldCenter + at + new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(-0.9f, 0.9f), 0f);
                    if (IsClearSpot(p, 0.95f)) SpawnDestructible(p, false);
                }
            }
        }

        /// <summary>测试用：每间战斗房都放机关。</summary>
        public static bool ForceRule;

        private void BuildInteriorPillarsAndProps(Transform tileRoot)
        {
            for (int x = 1; x < WidthTiles - 1; x++)
                for (int y = 1; y < HeightTiles - 1; y++)
                {
                    if (CellAt(x, y) != '#' || _solidGrid[x, y]) continue;
                    if (Rule != null && Rule.Occupies(_originBottomLeft + new Vector2(x + 0.5f, y + 0.5f), 0.45f)) continue;
                    _solidGrid[x, y] = true;
                    SpawnPillar(tileRoot, x, y);
                }

            TryTable(new Vector3(-3.4f, -2.2f, 0f));
            if (Random.value < 0.65f) TryTable(new Vector3(3.4f, 2.2f, 0f));

            int placed = 0;
            float hw = WidthTiles * 0.5f - 3.1f, hh = HeightTiles * 0.5f - 2.9f;
            for (int tries = 0; tries < 80 && placed < 8; tries++)
            {
                Vector3 at = WorldCenter + new Vector3(Random.Range(-hw, hw), Random.Range(-hh, hh - 0.4f), 0f);
                if (!IsClearSpot(at, 1.7f)) continue;
                SpawnDestructible(at, placed == 0 || placed == 5);
                placed++;
            }
        }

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
                    if (IsLocalWallAtWorld(at + new Vector3(dx * 0.8f, dy * 0.9f, 0f)) || HoleAt(at + new Vector3(dx * 0.7f, dy * 0.8f, 0f))) return false;
            if (keepCenter && (at - WorldCenter).sqrMagnitude < 4f) return false;
            if (Rule != null && Rule.Occupies(at, 0.55f)) return false;
            foreach (InteractableProp p in _props) if (p != null && (p.transform.position - at).sqrMagnitude < gap * gap) return false;
            foreach (DestructibleUrnOrBarrel d in _destructibles) if (((Vector2)at - d.Pos).sqrMagnitude < gap * gap) return false;
            return true;
        }

        private void SpawnDestructible(Vector3 pos, bool explosiveBarrel)
        {
            if (IsLocalWallAtWorld(pos) || HoleAt(pos)) return;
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

        public void CheckDestructiblePropHit(Vector2 hitPos, float radius, float dmg, HashSet<Transform> struck = null)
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
                            FloorScars.Stain("soot", d.Pos, 3.6f, new Color(0.10f, 0.06f, 0.10f, 0.55f));
                            ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.85f);
                            ProjectileManager.Instance?.DamageEnemiesInRadius(d.Pos, 2.8f, 45f, PayloadEffect.IgniteBurn);
                            RevealSecretWallsNear(d.Pos, 3.8f);
                        }
                        else if (Random.value < Balance.UrnCoin)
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
                    if (((Vector2)p.transform.position - hitPos).sqrMagnitude <= (radius + 0.65f) * (radius + 0.65f) && (struck == null || struck.Add(p.transform)))
                        p.KnockChest(hitPos);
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
                HashSet<int> met = GameManager.Instance.BossesMet;
                int who = MonsterAndBossCatalog.BossFor(Chamber, met);
                met.Add(who);
                List<int> known = GameManager.Instance.SaveData.MetBosses;
                if (!known.Contains(who)) known.Add(who);
                BossController.Spawn(MonsterAndBossCatalog.GetBoss(who), this, (int)Chamber);
            }
            else if (Type == RoomType.Combat || Type == RoomType.EliteArena)
            {
                _wavesRemaining = Balance.Waves(Type == RoomType.EliteArena, Chamber);
                SpawnNextMonsterWave(Type == RoomType.EliteArena);
                if (Type == RoomType.EliteArena) HeroVoice.Cry(HeroVoice.Cue.Elite);
            }
        }

        /// <summary>打开（或砸开）有埋伏的宝箱：门落下，来一两波。</summary>
        public void SpringAmbush()
        {
            if (!Ambush) return;
            Ambush = false;
            _spareDrop = true;
            Cleared = false;
            PlayerTookDamageInRoom = false;
            _wavesRemaining = (int)Chamber >= 4 ? 2 : 1;
            LockDoors(true);
            ProceduralAudioManager.Instance?.PlaySfx("boss_roar", 0.45f, 1.5f);
            CameraRig2D.Instance?.AddShake(0.22f);
            StartCoroutine(AmbushCome());
        }

        private bool _spareDrop;

        private System.Collections.IEnumerator AmbushCome()
        {
            yield return new WaitForSeconds(0.7f);
            SpawnNextMonsterWave(false);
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
            int curse = GameManager.Instance != null ? GameManager.Instance.EntropyCurse : 0;

            _aliveEnemiesInWave = 0;
            Vector2 playerPos = PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position : (Vector2)WorldCenter;
            var taken = new List<Vector2>();

            int more = Type != RoomType.Combat ? 0 : WidthTiles <= 21 ? -1 : WidthTiles >= 27 ? 1 : 0; // 小房间少来一只，大房间多来一只
            foreach (var (def, at) in Squads.Pick(Chamber, Balance.WaveSize(Chamber) + more, HasPits))
            {
                Vector2 spawnPos = FindSpawnPoint(playerPos, at, taken);
                taken.Add(spawnPos);
                bool elite = forceElites || (Vows.On(Vow.Bounty) && _aliveEnemiesInWave == 0) || Random.value < (0.08f + curse * 0.05f);
                EnemyController.Spawn(def, spawnPos, this, elite).Arrive(0.55f + _aliveEnemiesInWave * 0.06f + (elite ? 0.12f : 0f));
                _aliveEnemiesInWave++;
            }
            ProceduralAudioManager.Instance?.PlaySfx("wave", 0.6f);
        }

        /// <summary>随机看十几处空地，挑最合这个站位的一处；离主角太近或挤在一起的不要。</summary>
        private Vector2 FindSpawnPoint(Vector2 hero, Squads.Spot at, List<Vector2> taken)
        {
            Vector2 best = Ground(WorldCenter + new Vector3(3f, 2f, 0f)), axis = ((Vector2)WorldCenter - hero).normalized;
            float low = float.MaxValue;
            int seen = 0;
            for (int attempt = 0; attempt < 90 && seen < 16; attempt++)
            {
                int gx = Random.Range(2, WidthTiles - 2), gy = Random.Range(2, HeightTiles - 2);
                if (_solidGrid[gx, gy] || _holes[gx, gy]) continue;
                Vector2 p = _originBottomLeft + new Vector2(gx + 0.5f, gy + 0.5f), to = p - hero;
                float d = to.magnitude;
                if (d < 3.4f) continue;
                seen++;
                float score = at switch
                {
                    Squads.Spot.Front => Mathf.Abs(d - 4.6f) - Vector2.Dot(to / d, axis) * 1.2f,
                    Squads.Spot.Back => -d,
                    Squads.Spot.Flank => Mathf.Abs(d - 5.2f) * 0.5f + Vector2.Dot(to / d, axis) * 3f,
                    _ => (p - (Vector2)WorldCenter).magnitude
                };
                foreach (Vector2 other in taken) score += Mathf.Max(0f, 1.9f - (other - p).magnitude) * 4f;
                if (score < low) { low = score; best = p; }
            }
            return best;
        }

        // ---------------------------------------------------------------- 房型
        /// <summary>这一格是什么：“.”地面，“o”破洞，“#”柱子，空格是房间外面。</summary>
        public char CellAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= WidthTiles || y >= HeightTiles) return ' ';
            if (x == 0 || x == WidthTiles - 1 || y == 0 || y == HeightTiles - 1) return IsDoorOpeningTile(x, y, out _) ? '.' : ' ';
            return _plan == null ? '.' : _plan[x - 1, y - 1];
        }

        public bool IsOpen(int x, int y) => CellAt(x, y) != ' ';

        /// <summary>破洞够多，值得让怪利用起来。</summary>
        private bool HasPits
        {
            get
            {
                int n = 0;
                if (_holes != null) foreach (bool h in _holes) if (h) n++;
                return n >= 6;
            }
        }

        /// <summary>紧挨着地面的外圈就是墙。</summary>
        public bool IsWallCell(int x, int y)
        {
            if (x < 0 || y < 0 || x >= WidthTiles || y >= HeightTiles || IsOpen(x, y)) return false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (IsOpen(x + dx, y + dy)) return true;
            return false;
        }

        /// <summary>这个点是不是悬空。子弹飞得过去，脚踩上去会掉。</summary>
        public bool HoleAt(Vector2 at)
        {
            if (_holes == null) return false;
            int gx = Mathf.FloorToInt(at.x - _originBottomLeft.x), gy = Mathf.FloorToInt(at.y - _originBottomLeft.y);
            return gx >= 0 && gy >= 0 && gx < WidthTiles && gy < HeightTiles && _holes[gx, gy];
        }

        /// <summary>要放东西的地方如果是洞、墙或柱子，挪到最近的一块地面上。</summary>
        public Vector3 Ground(Vector3 want)
        {
            if (_holes == null || !ContainsWorldBounds(want) || (!HoleAt(want) && !IsLocalWallAtWorld(want))) return want;
            Vector3 best = want;
            float near = float.MaxValue;
            for (int x = 1; x < WidthTiles - 1; x++)
                for (int y = 1; y < HeightTiles - 1; y++)
                {
                    if (_solidGrid[x, y] || _holes[x, y]) continue;
                    var at = new Vector3(_originBottomLeft.x + x + 0.5f, _originBottomLeft.y + y + 0.5f, want.z);
                    float d = (at - want).sqrMagnitude;
                    if (d < near) { near = d; best = at; }
                }
            return best;
        }

        /// <summary>离这里最近、站得住脚的格子中心。</summary>
        public Vector2 Stand(Vector2 want)
        {
            Vector2 best = WorldCenter;
            float near = float.MaxValue;
            for (int x = 1; x < WidthTiles - 1; x++)
                for (int y = 1; y < HeightTiles - 1; y++)
                {
                    var at = _originBottomLeft + new Vector2(x + 0.5f, y + 0.5f);
                    float d = (at - want).sqrMagnitude;
                    if (d < near && !IsMonsterBlockedAtWorld(at)) { near = d; best = at; }
                }
            return best;
        }

        // ---------------------------------------------------------------- 绕路
        private bool Blocked(int x, int y) => x <= 0 || y <= 0 || x >= WidthTiles - 1 || y >= HeightTiles - 1 || _solidGrid[x, y] || _holes[x, y];
        private Vector2Int CellOf(Vector2 at) => new Vector2Int(Mathf.FloorToInt(at.x - _originBottomLeft.x), Mathf.FloorToInt(at.y - _originBottomLeft.y));

        /// <summary>两点之间能不能直着走过去。</summary>
        public bool Straight(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            d /= len;
            var side = new Vector2(-d.y, d.x) * 0.28f;
            for (float s = 0.3f; s < len; s += 0.35f)
            {
                Vector2 p = from + d * s;
                if (IsMonsterBlockedAtWorld(p + side) || IsMonsterBlockedAtWorld(p - side)) return false;
            }
            return true;
        }

        /// <summary>怪要去某处时该往哪边走：能直走就直走，不能就沿着最短的路绕过洞和墙。</summary>
        public Vector2 Steer(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            if (d.sqrMagnitude < 0.0001f) return Vector2.zero;
            Vector2Int a = CellOf(from), b = CellOf(to);
            if (_holes == null || a.x < 0 || a.y < 0 || a.x >= WidthTiles || a.y >= HeightTiles || Straight(from, to)) return d.normalized;
            if (b != _walkTo && b.x > 0 && b.y > 0 && b.x < WidthTiles - 1 && b.y < HeightTiles - 1 && !Blocked(b.x, b.y)) Flood(b);
            if (_walk == null) return d.normalized;

            int best = _walk[a.x, a.y] > 0 ? _walk[a.x, a.y] : int.MaxValue;
            var go = new Vector2Int(-1, -1);
            float close = float.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = a.x + dx, y = a.y + dy;
                    if ((dx == 0 && dy == 0) || Blocked(x, y) || _walk[x, y] <= 0) continue;
                    if (dx != 0 && dy != 0 && (Blocked(a.x + dx, a.y) || Blocked(a.x, a.y + dy))) continue; // 不斜着蹭墙角
                    float far = (_originBottomLeft + new Vector2(x + 0.5f, y + 0.5f) - to).sqrMagnitude;
                    if (_walk[x, y] < best || (_walk[x, y] == best && go.x >= 0 && far < close)) { best = _walk[x, y]; go = new Vector2Int(x, y); close = far; }
                }
            if (go.x < 0) return d.normalized;
            Vector2 step = _originBottomLeft + new Vector2(go.x + 0.5f, go.y + 0.5f) - from;
            return step.sqrMagnitude > 0.0001f ? step.normalized : d.normalized;
        }

        private static readonly Queue<Vector2Int> Front = new Queue<Vector2Int>();

        private void Flood(Vector2Int to)
        {
            if (_walk == null) _walk = new int[WidthTiles, HeightTiles];
            System.Array.Clear(_walk, 0, _walk.Length);
            _walkTo = to;
            Front.Clear();
            Front.Enqueue(to);
            _walk[to.x, to.y] = 1;
            while (Front.Count > 0)
            {
                Vector2Int c = Front.Dequeue();
                int n = _walk[c.x, c.y] + 1;
                for (int i = 0; i < 4; i++)
                {
                    int x = c.x + (i == 0 ? 1 : i == 1 ? -1 : 0), y = c.y + (i == 2 ? 1 : i == 3 ? -1 : 0);
                    if (Blocked(x, y) || _walk[x, y] > 0) continue;
                    _walk[x, y] = n;
                    Front.Enqueue(new Vector2Int(x, y));
                }
            }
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

        /// <summary>炉龙占着上边那面墙，铁闸挪到它身后。</summary>
        public void TuckTopGate()
        {
            foreach (GateDrop g in _doorBarriers) if (g != null && g.transform.position.y > WorldCenter.y + HeightTiles * 0.5f - 2.5f) g.Behind(SortingOrders.ActorBase - 12);
        }

        /// <summary>喘口气：一箱弹、半颗心。首领门前那间打完给一份，最终首领换段时各给一份。</summary>
        public void DropBreather(Vector3 at)
        {
            _props.Add(InteractableProp.CreateSupply(this, at + Vector3.left * 0.8f, SupplySubType.HalfHeart));
            _props.Add(InteractableProp.CreateSupply(this, at + Vector3.right * 0.8f, SupplySubType.AmmoBox));
        }

        private void DropHeart(Vector3 at, SupplySubType sub)
        {
            _props.Add(InteractableProp.CreateSupply(this, at, sub));
            _dryRooms = 0;
        }

        /// <summary>清场：最后一下慢半拍，一圈光从它倒下的地方推到墙边，还在飞的敌弹跟着熄掉。</summary>
        private void ClearFlourish()
        {
            Vector2 at = ContainsWorldBounds(EnemyController.LastFall) ? EnemyController.LastFall : (Vector2)WorldCenter;
            ProjectileManager.Instance?.FizzleFoeShots();
            GameFeel.HeavyStop(0.07f, 0.35f, 0.32f);
            Color gold = new Color(1f, 0.86f, 0.52f);
            VfxManager.Instance?.SpawnShockwave(at, 0.3f, 9f, gold, 0.6f, 0.10f);
            AtmosphereController.Flash(at, gold, 9f, 0.9f, 0.45f);
            ParticleField.Sparks(at, Vector2.up, 22, 180f, 11f, gold, 0.07f, 0.45f);
            ProceduralAudioManager.Instance?.PlaySfx("room_clear", 0.75f);
        }

        private void CompleteRoomClear()
        {
            Cleared = true;
            LockDoors(false);
            ClearFlourish();

            if (!PlayerTookDamageInRoom)
                GameManager.Instance?.AddCrucibleShards(Balance.CleanCoins, WorldCenter);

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

            if (BossDoor) DropBreather(WorldCenter + Vector3.down * 1.7f);

            int cool = PlayerController.Instance != null ? PlayerController.Instance.GetCoolness() : 0;
            if (Type == RoomType.EliteArena)
            {
                if (GivesFlame) _props.Add(InteractableProp.CreateSpiritFlame(this, WorldCenter));
                else // 岔路上的精英：一把钥匙加一样补给，不再送宝箱
                {
                    _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(-0.7f, 0f, 0f), SupplySubType.AstralKey));
                    _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0.7f, 0f, 0f), Random.value < 0.5f ? SupplySubType.ArmorPlate : SupplySubType.AmmoBox));
                    GameManager.Instance?.AddCrucibleShards(6, WorldCenter);
                }
            }
            else if (_spareDrop) _spareDrop = false; // 宝箱本身就是奖励
            else if (Random.value < Balance.SupplyChance(cool))
            {
                float r = Random.value;
                if (r < 0.34f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.AstralKey));
                else if (r < 0.52f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.AmmoBox));
                else if (r < 0.74f) _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.HalfHeart));
                else _props.Add(InteractableProp.CreateSupply(this, WorldCenter, SupplySubType.ArmorPlate));
            }
        }

        public void NotifyBossEncounterCleared()
        {
            Cleared = true;
            StartCoroutine(AfterTheFall());
        }

        /// <summary>等首领炸完最后一声，再开门、摆奖励，不抢它倒下的戏。</summary>
        private System.Collections.IEnumerator AfterTheFall()
        {
            yield return new WaitForSecondsRealtime(BossFall.Length);
            while (Time.timeScale == 0f) yield return null;
            LockDoors(false);
            ProceduralAudioManager.Instance?.PlaySfx("room_clear", 0.6f, 0.84f);
            VfxManager.Instance?.SpawnShockwave(WorldCenter, 0.3f, 4.2f, new Color(1f, 0.86f, 0.52f), 0.5f, 0.10f);
            ParticleField.Sparks(WorldCenter, Vector2.up, 26, 180f, 8f, new Color(1f, 0.86f, 0.52f), 0.08f, 0.5f);

            if (!PlayerTookDamageInRoom)
                _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0f, 1.4f, 0f), SupplySubType.MasterSeal));

            DropHeart(WorldCenter + new Vector3(-0.8f, 0.7f, 0f), SupplySubType.FullHeart);
            _props.Add(InteractableProp.CreateSupply(this, WorldCenter + new Vector3(0.8f, 0.7f, 0f), SupplySubType.AmmoBox));
            RarityTier bossTier = (RarityTier)Mathf.Clamp(2 + (int)Chamber / 3, 2, 4);
            _props.Add(InteractableProp.CreateWeaponDrop(this, WorldCenter + new Vector3(-2.1f, -0.5f, 0f), WeaponCatalog.RollByRarity(bossTier, RarityTier.S_Mythic)));
            _props.Add(InteractableProp.CreateRelicDrop(this, WorldCenter + new Vector3(2.1f, -0.5f, 0f), RelicCatalog.RollRelic(bossTier, RarityTier.S_Mythic)));

            if (Chamber == ChamberId.MyriadCrucibleCore)
            {
                Ending.Begin(); // 炉门前先选一条路，再收场
                yield break;
            }

            _props.Add(InteractableProp.CreateSpiritFlame(this, WorldCenter + new Vector3(0f, -0.6f, 0f)));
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

        /// <summary>脚底比身体中心低这么多，悬空按脚底算。</summary>
        public const float FootDrop = 0.34f;

        public bool IsMonsterBlockedAtWorld(Vector2 worldPos)
        {
            int gx = Mathf.FloorToInt(worldPos.x - _originBottomLeft.x);
            int gy = Mathf.FloorToInt(worldPos.y - _originBottomLeft.y);
            if (gx <= 0 || gx >= WidthTiles - 1 || gy <= 0 || gy >= HeightTiles - 1)
                return true;
            return _solidGrid[gx, gy] || HoleAt(worldPos + Vector2.down * FootDrop);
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
                if (p == null || p.IsOpened || p.Flying || (p.Kind == InteractableKind.FlipWorkbench && p.TableFlipped)) continue;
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
