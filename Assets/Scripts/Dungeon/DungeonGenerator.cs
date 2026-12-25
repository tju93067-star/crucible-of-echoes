using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 无缝实体石砖长廊连接版 2D 迷宫拓扑生成器：
    /// 在所有相邻房间门廊之间铺设 5格宽（3格石板路 + 两侧火把石墙）的真实物理走廊！
    /// 玩家可直接步行或翻滚穿过火把走廊进入下一座房间，相机全程丝滑跟随，彻底消除黑屏断层！
    /// </summary>
    public class DungeonGenerator : MonoBehaviour
    {
        public static DungeonGenerator Instance { get; private set; }

        public class CorridorBridge
        {
            public RoomController RoomA;
            public RoomController RoomB;
            public Rect WalkableRect;
            public GameObject RootGo;
            public bool IsSecret;
            public bool Revealed;
        }

        public readonly Dictionary<Vector2Int, RoomController> Rooms = new Dictionary<Vector2Int, RoomController>();
        public readonly List<CorridorBridge> Corridors = new List<CorridorBridge>();
        public RoomController CurrentRoom { get; private set; }
        public bool IsPlayerInCorridor { get; private set; }

        private Transform _dungeonRoot;
        private const int CellStrideX = 31;
        private const int CellStrideY = 23;

        private static readonly Vector2Int[] DirOffsets =
        {
            new Vector2Int(0, 1),   // 0 北
            new Vector2Int(1, 0),   // 1 东
            new Vector2Int(0, -1),  // 2 南
            new Vector2Int(-1, 0)   // 3 西
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public static bool HasSecretSubChamberAfter(ChamberId c)
        {
            return c == ChamberId.AshenFoundry || c == ChamberId.InkScriptorium ||
                   c == ChamberId.ResonantBelfry || c == ChamberId.MagnetarObservatory;
        }

        public void GenerateChamber(ChamberId chamber)
        {
            RoomPlan.Fresh(chamber);
            FloorScars.Clear();
            ClearCurrentDungeon();
            _dungeonRoot = new GameObject($"Chamber_{chamber}").transform;
            _dungeonRoot.SetParent(transform);

            int targetRooms = Mathf.Clamp(9 + (int)chamber / 2, 9, 14);
            List<Vector2Int> coords = new List<Vector2Int> { Vector2Int.zero };
            HashSet<Vector2Int> occupied = new HashSet<Vector2Int> { Vector2Int.zero };

            int guard = 0;
            while (coords.Count < targetRooms && guard < 300)
            {
                guard++;
                Vector2Int baseCell = coords[Random.Range(0, coords.Count)];
                Vector2Int next = baseCell + DirOffsets[Random.Range(0, 4)];
                if (!occupied.Contains(next))
                {
                    occupied.Add(next);
                    coords.Add(next);
                }
            }

            foreach (var c in coords)
                Rooms[c] = CreateRoomNode(c, RoomType.Combat);
            Rooms[Vector2Int.zero].Type = RoomType.StartSanctuary;

            Vector2Int bossCoord = coords[coords.Count - 1];
            int bestDist = -1;
            foreach (var c in coords)
            {
                int d = Mathf.Abs(c.x) + Mathf.Abs(c.y);
                if (d > bestDist && c != Vector2Int.zero)
                {
                    bestDist = d;
                    bossCoord = c;
                }
            }
            Rooms[bossCoord].Type = RoomType.BossCrucible;

            List<Vector2Int> candidates = new List<Vector2Int>();
            foreach (var c in coords)
                if (c != Vector2Int.zero && c != bossCoord)
                    candidates.Add(c);
            Shuffle(candidates);

            // 确保紧邻起点的房间中至少有一间很快就能逛到商店或宝箱房，方便玩家探索！
            RoomType[] specials =
            {
                RoomType.ShopEmporium,
                RoomType.TreasureChest,
                RoomType.MysteryShrine,
                RoomType.TreasureChest,
                RoomType.ForgeAnvil,
                RoomType.EliteArena
            };
            for (int i = 0; i < Mathf.Min(specials.Length, candidates.Count - 2); i++)
                Rooms[candidates[i]].Type = specials[i];

            TryAttachSecretRoom(coords, occupied, bossCoord);

            foreach (var kv in Rooms)
            {
                Vector2Int pos = kv.Key;
                RoomController r = kv.Value;
                for (int d = 0; d < 4; d++)
                {
                    Vector2Int nb = pos + DirOffsets[d];
                    if (Rooms.TryGetValue(nb, out RoomController neighbor))
                    {
                        if ((r.Type == RoomType.SecretRoom || neighbor.Type == RoomType.SecretRoom) &&
                            !(r.IsSecretConnection[d] || neighbor.IsSecretConnection[(d + 2) % 4]))
                            continue;
                        r.Neighbors[d] = neighbor;
                    }
                }
            }

            // 打架的房间最宽敞，逛的房间紧凑一点
            foreach (RoomController r in Rooms.Values)
            {
                (r.WidthTiles, r.HeightTiles) = r.Type switch
                {
                    RoomType.BossCrucible => (27, 19),
                    RoomType.Combat or RoomType.EliteArena => (25, 17),
                    RoomType.SecretRoom => (19, 13),
                    _ => (21, 15)
                };
            }

            // 1. 生成所有房间2D瓦片与陈设
            foreach (var kv in Rooms)
            {
                Vector2 centerWorld = new Vector2(kv.Key.x * CellStrideX, kv.Key.y * CellStrideY);
                Vector2 bottomLeft = centerWorld - new Vector2(kv.Value.WidthTiles * 0.5f, kv.Value.HeightTiles * 0.5f);
                kv.Value.BuildGeometry(bottomLeft, chamber);
            }

            // 2. 在所有相邻房间之间建造无缝物理火把石砖长廊 (Corridor Bridges)！
            BuildAllPhysicalCorridors(chamber);
            foreach (RoomController r in Rooms.Values) DoorSign.Hang(r);

            EnterRoom(Rooms[Vector2Int.zero], true);
            HeroVoice.Cry(HeroVoice.Cue.Enter);
        }

        private void BuildAllPhysicalCorridors(ChamberId chamber)
        {
            Transform corrParent = new GameObject("Corridors").transform;
            corrParent.SetParent(_dungeonRoot);

            foreach (var kv in Rooms)
            {
                RoomController rA = kv.Value;
                // 只向北(0)和向东(1)各建一次，避免重复
                if (rA.Neighbors[1] != null)
                    CreateHorizontalCorridor(corrParent, rA, rA.Neighbors[1], chamber, rA.IsSecretConnection[1]);
                if (rA.Neighbors[0] != null)
                    CreateVerticalCorridor(corrParent, rA, rA.Neighbors[0], chamber, rA.IsSecretConnection[0]);
            }
        }

        private void CreateHorizontalCorridor(Transform parent, RoomController leftRoom, RoomController rightRoom, ChamberId chamber, bool isSecret)
        {
            float xStart = leftRoom.OriginBottomLeft.x + leftRoom.WidthTiles;
            float xEnd = rightRoom.OriginBottomLeft.x;
            float centerY = leftRoom.WorldCenter.y;
            int length = Mathf.Max(1, Mathf.RoundToInt(xEnd - xStart));

            GameObject go = new GameObject($"Corridor_H_{leftRoom.GridCoord}_{rightRoom.GridCoord}");
            go.transform.SetParent(parent);

            for (int ix = 0; ix < length; ix++)
            {
                float wx = xStart + ix + 0.5f;
                // 中间3行铺设走廊石砖地面 (centerY - 1, centerY, centerY + 1)
                for (int dy = -1; dy <= 1; dy++)
                {
                    SpawnCorridorTile(go.transform, new Vector2(wx, centerY + dy), chamber, 0);
                }
                // 上下两侧砌筑带火把的厚重走廊石墙 (centerY - 2, centerY + 2)
                SpawnCorridorTile(go.transform, new Vector2(wx, centerY + 2f), chamber, 1);
                SpawnCorridorTile(go.transform, new Vector2(wx, centerY - 2f), chamber, 1);
                if (ix == length / 2)
                {
                    RoomDecor.Lamp(go.transform, chamber, new Vector2(wx, centerY + 2f));
                    RoomDecor.Lamp(go.transform, chamber, new Vector2(wx, centerY - 2f));
                }
            }
            Abyss.AddLedge(go.transform, new Rect(xStart, centerY - 2.5f, length, 5f), chamber);

            if (isSecret) go.SetActive(false);

            Corridors.Add(new CorridorBridge
            {
                RoomA = leftRoom,
                RoomB = rightRoom,
                // 稍微向两侧房间内延伸0.6格使门洞与走廊行走判定100%丝滑重叠无接缝
                WalkableRect = new Rect(xStart - 0.6f, centerY - 1.45f, (xEnd - xStart) + 1.2f, 2.9f),
                RootGo = go,
                IsSecret = isSecret,
                Revealed = !isSecret
            });
        }

        private void CreateVerticalCorridor(Transform parent, RoomController bottomRoom, RoomController topRoom, ChamberId chamber, bool isSecret)
        {
            float yStart = bottomRoom.OriginBottomLeft.y + bottomRoom.HeightTiles;
            float yEnd = topRoom.OriginBottomLeft.y;
            float centerX = bottomRoom.WorldCenter.x;
            int length = Mathf.Max(1, Mathf.RoundToInt(yEnd - yStart));

            GameObject go = new GameObject($"Corridor_V_{bottomRoom.GridCoord}_{topRoom.GridCoord}");
            go.transform.SetParent(parent);

            for (int iy = 0; iy < length; iy++)
            {
                float wy = yStart + iy + 0.5f;
                for (int dx = -1; dx <= 1; dx++)
                {
                    SpawnCorridorTile(go.transform, new Vector2(centerX + dx, wy), chamber, 0);
                }
                SpawnCorridorTile(go.transform, new Vector2(centerX - 2f, wy), chamber, 2);
                SpawnCorridorTile(go.transform, new Vector2(centerX + 2f, wy), chamber, 2);
            }
            Abyss.AddLedge(go.transform, new Rect(centerX - 2.5f, yStart, 5f, length), chamber, false);

            if (isSecret) go.SetActive(false);

            Corridors.Add(new CorridorBridge
            {
                RoomA = bottomRoom,
                RoomB = topRoom,
                WalkableRect = new Rect(centerX - 1.45f, yStart - 0.6f, 2.9f, (yEnd - yStart) + 1.2f),
                RootGo = go,
                IsSecret = isSecret,
                Revealed = !isSecret
            });
        }

        private static void SpawnCorridorTile(Transform parent, Vector2 worldPos, ChamberId chamber, int kind)
        {
            GameObject t = new GameObject(kind > 0 ? "CW" : "CF");
            t.transform.SetParent(parent);
            t.transform.position = worldPos;
            var sr = t.AddComponent<SpriteRenderer>();
            sr.sprite = kind == 0 ? TileArt.Floor(chamber, worldPos) : (kind == 1 ? TileArt.Wall(chamber, worldPos) : TileArt.Side(chamber, worldPos));
            sr.sortingOrder = kind > 0 ? SortingOrders.WallBase : SortingOrders.Floor;
        }

        public void RevealSecretCorridorBetween(RoomController a, RoomController b)
        {
            for (int i = 0; i < Corridors.Count; i++)
            {
                var c = Corridors[i];
                if ((c.RoomA == a && c.RoomB == b) || (c.RoomA == b && c.RoomB == a))
                {
                    c.Revealed = true;
                    if (c.RootGo != null) c.RootGo.SetActive(true);
                }
            }
        }

        /// <summary>
        /// 全局无缝地形通行判定：只要位于任一开放房间可走地板，或位于任一已揭开且两端未锁门的实体石砖走廊内，即可自由畅行！
        /// </summary>
        public bool IsSolidAtWorld(Vector2 worldPos)
        {
            if (SanctuaryHubController.Instance != null && SanctuaryHubController.Instance.IsHubActive)
                return SanctuaryHubController.Instance.IsSolidAtWorld(worldPos);

            foreach (var kv in Rooms)
            {
                RoomController rm = kv.Value;
                if (rm == null || !rm.gameObject.activeInHierarchy) continue;
                if (rm.ContainsWorldBounds(worldPos))
                    return rm.IsLocalWallAtWorld(worldPos);
            }

            for (int i = 0; i < Corridors.Count; i++)
            {
                var c = Corridors[i];
                if (!c.Revealed) continue;
                if (c.RoomA.DoorsLocked || c.RoomB.DoorsLocked) continue;
                if (c.WalkableRect.Contains(worldPos))
                    return false;
            }

            return true;
        }

        private void TryAttachSecretRoom(List<Vector2Int> coords, HashSet<Vector2Int> occupied, Vector2Int bossCoord)
        {
            foreach (var c in coords)
            {
                if (c == bossCoord || c == Vector2Int.zero) continue;
                for (int d = 0; d < 4; d++)
                {
                    Vector2Int secPos = c + DirOffsets[d];
                    if (occupied.Contains(secPos)) continue;
                    RoomController sec = CreateRoomNode(secPos, RoomType.SecretRoom);
                    Rooms[secPos] = sec;
                    occupied.Add(secPos);

                    Rooms[c].Neighbors[d] = sec;
                    Rooms[c].IsSecretConnection[d] = true;
                    int opp = (d + 2) % 4;
                    sec.Neighbors[opp] = Rooms[c];
                    sec.IsSecretConnection[opp] = true;
                    return;
                }
            }
        }

        private RoomController CreateRoomNode(Vector2Int grid, RoomType type)
        {
            GameObject go = new GameObject($"Room_{grid.x}_{grid.y}_{type}");
            go.transform.SetParent(_dungeonRoot);
            RoomController rc = go.AddComponent<RoomController>();
            rc.GridCoord = grid;
            rc.Type = type;
            return rc;
        }

        public void EnterRoom(RoomController nextRoom, bool snapPlayerToCenter)
        {
            if (nextRoom == null) return;
            CurrentRoom = nextRoom;
            IsPlayerInCorridor = false;

            if (snapPlayerToCenter && PlayerController.Instance != null)
            {
                // 有的房型正中是柱子或破洞，传送过来要落在旁边站得住的地方
                Vector3 mid = nextRoom.WorldCenter;
                if ((nextRoom.Ground(mid) - mid).sqrMagnitude > 0.01f || nextRoom.HoleAt((Vector2)mid + Vector2.down * RoomController.FootDrop)) mid = nextRoom.Stand(mid);
                PlayerController.Instance.transform.position = mid;
                CameraRig2D.Instance?.SnapInstantToRoom(nextRoom);
            }
            else
            {
                CameraRig2D.Instance?.SmoothFocusRoom(nextRoom);
            }

            nextRoom.OnPlayerEntered();
        }

        public bool TryTeleportToClearedRoom(RoomController target)
        {
            if (target == null || CurrentRoom == null || CurrentRoom.DoorsLocked) return false;
            if (!target.Visited || !target.Cleared) return false;
            ProjectileManager.Instance?.ClearAllProjectiles();
            EnterRoom(target, true);
            ProceduralAudioManager.Instance?.PlaySfx("dash_phase", 0.8f);
            VfxManager.Instance?.SpawnShockwave(PlayerController.Instance != null ? PlayerController.Instance.transform.position : target.WorldCenter, 0.2f, 1.8f, Color.cyan, 0.25f);
            return true;
        }

        private void Update()
        {
            if (PlayerController.Instance == null || Rooms.Count == 0) return;
            if (CurrentRoom != null && CurrentRoom.DoorsLocked)
            {
                IsPlayerInCorridor = false;
                return;
            }

            Vector2 pPos = PlayerController.Instance.transform.position;

            // 检测玩家目前踏入了哪座房间或是否正在连接长廊中漫步
            RoomController containingRoom = null;
            foreach (var kv in Rooms)
            {
                RoomController rm = kv.Value;
                if (rm != null && rm.gameObject.activeInHierarchy && rm.ContainsWorldBounds(pPos))
                {
                    containingRoom = rm;
                    break;
                }
            }

            if (containingRoom == null)
            {
                // 玩家正走在两座房间之间的火把长廊里：相机切换为100%自由跟随主角，零跳屏、零黑边！
                IsPlayerInCorridor = true;
            }
            else
            {
                IsPlayerInCorridor = false;
                if (containingRoom != CurrentRoom)
                {
                    // 当玩家从走廊迈入新房间内部1.65格安全阈值后，正式激活该房间（关铁闸门刷怪或触发商店欢迎语）！
                    if (containingRoom.Cleared || containingRoom.ContainsInnerTriggerThreshold(pPos, 1.65f))
                    {
                        EnterRoom(containingRoom, false);
                    }
                    else
                    {
                        CameraRig2D.Instance?.SmoothFocusRoom(containingRoom);
                    }
                }
            }
        }

        public void ClearCurrentDungeon()
        {
            ProjectileManager.Instance?.ClearAllProjectiles();
            for (int i = EnemyController.ActiveEnemies.Count - 1; i >= 0; i--)
                if (EnemyController.ActiveEnemies[i] != null) Destroy(EnemyController.ActiveEnemies[i].gameObject);
            EnemyController.ActiveEnemies.Clear();

            for (int i = BossController.ActiveBosses.Count - 1; i >= 0; i--)
                if (BossController.ActiveBosses[i] != null) Destroy(BossController.ActiveBosses[i].gameObject);
            BossController.ActiveBosses.Clear();

            for (int i = EchoHusk.ActiveHusks.Count - 1; i >= 0; i--)
                if (EchoHusk.ActiveHusks[i] != null) Destroy(EchoHusk.ActiveHusks[i].gameObject);
            EchoHusk.ActiveHusks.Clear();

            Rooms.Clear();
            Corridors.Clear();
            CurrentRoom = null;
            if (_dungeonRoot != null) Destroy(_dungeonRoot.gameObject);
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
