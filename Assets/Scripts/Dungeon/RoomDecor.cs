using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 给房间布置陈设：北墙挂饰、墙角立件、地贴和中央大徽，每层一套。
    /// 立件占地的格子会标成实心，角色、怪物和子弹都绕开。
    /// </summary>
    public static class RoomDecor
    {
        /// <summary>会发光的立件，旁边补一盏灯。</summary>
        private static readonly HashSet<string> Lit = new HashSet<string> { "s0_0", "s1_0", "s2_1", "s3_2", "s5_1", "s6_1", "s7_2", "s8_0", "s8_1", "s9_0", "s9_1", "s9_2" };

        public static SpriteRenderer Flat(Transform parent, string key, Vector2 at, float alpha = 1f, float scale = 1f, int order = 0)
        {
            SpriteRenderer sr = SpriteLoop.Put(parent, key, at, SortingOrders.FloorDecal + order);
            sr.color = new Color(1f, 1f, 1f, alpha);
            sr.transform.localScale = Vector3.one * scale;
            return sr;
        }

        public static void Lamp(Transform parent, ChamberId chamber, Vector2 wallTile)
        {
            SpriteRenderer sr = SpriteLoop.Put(parent, "lamp" + (int)chamber, wallTile + new Vector2(0f, -0.08f), SortingOrders.WallBase + 3, 8f);
            AtmosphereController.AddFire(sr.transform, wallTile, TileArt.LampColor(chamber), 3.8f, 0.85f);
        }

        /// <summary>立件：at 是脚底中点。</summary>
        public static SpriteRenderer Stand(Transform parent, string key, Vector2 at, ChamberId chamber)
        {
            SpriteRenderer sr = SpriteLoop.Put(parent, key, at, SortingOrders.Prop - 1);
            Shadow(sr.transform, at, sr.sprite.bounds.size.x);
            if (Lit.Contains(key)) AtmosphereController.AddFire(sr.transform, at + new Vector2(0f, 0.9f), TileArt.LampColor(chamber), 3.4f, 0.7f);
            return sr;
        }

        public static void Shadow(Transform parent, Vector2 at, float width)
        {
            var go = new GameObject("Shadow");
            go.transform.SetParent(parent);
            go.transform.position = at + new Vector2(0f, 0.04f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArtFactory.GetShadowOvalSprite();
            sr.sortingOrder = SortingOrders.Shadow;
            float k = width * 1.12f / Mathf.Max(0.01f, sr.sprite.bounds.size.x);
            go.transform.localScale = new Vector3(k, k * 0.8f, 1f);
        }

        public static void Dress(RoomController room, Transform root, bool[,] solid)
        {
            int w = room.WidthTiles, h = room.HeightTiles, k = (int)room.Chamber;
            Vector2 o = room.OriginBottomLeft, mid = room.WorldCenter;
            bool fight = room.Type == RoomType.Combat || room.Type == RoomType.EliteArena, boss = room.Type == RoomType.BossCrucible, shop = room.Type == RoomType.ShopEmporium;
            bool northDoor = room.Neighbors[0] != null;

            // 中央大徽：首领房放大；战斗房约四成有；其余房间都有，衬在主角物件下面
            bool emblem = !shop && (!fight || Random.value < 0.42f);
            if (emblem) Flat(root, "e" + k, mid, boss ? 0.95f : 0.85f, boss ? 1.55f : 1f);

            // 北墙挂饰：避开门洞和灯
            var walls = new List<int>();
            for (int x = 3; x <= w - 4; x++) if (x % 4 == 0 && !(northDoor && Mathf.Abs(x - w / 2) <= 2)) walls.Add(x);
            int skip = walls.Count > 3 ? Random.Range(0, walls.Count) : -1;
            for (int i = 0; i < walls.Count; i++)
            {
                if (i == skip) continue;
                string key = $"w{k}_{(i + (int)(mid.x + mid.y)) & 1}";
                SpriteLoop.Put(root, key, o + new Vector2(walls[i] + 0.5f, h - 0.78f), SortingOrders.WallBase + 2, 5f);
            }

            // 墙角立件
            if (!shop)
            {
                int first = Random.Range(0, 3);
                Corner(room, root, solid, $"s{k}_{first}", true);
                Corner(room, root, solid, $"s{k}_{(first + 1 + Random.Range(0, 2)) % 3}", false);
            }

            // 地贴
            var used = new List<Vector2>();
            int want = fight ? Random.Range(3, 6) : (boss ? 4 : 2);
            for (int tries = 0; tries < 40 && used.Count < want; tries++)
            {
                var p = new Vector2(Random.Range(3f, w - 3f), Random.Range(2.6f, h - 3.2f));
                Vector2 at = o + p;
                if (emblem && (at - mid).magnitude < (boss ? 5.2f : 3.6f)) continue;
                if (shop && Mathf.Abs(at.x - mid.x) < 6f) continue;
                bool near = false;
                foreach (Vector2 q in used) if ((q - at).sqrMagnitude < 9f) near = true;
                if (near || solid[(int)p.x, (int)p.y]) continue;
                SpriteRenderer sr = Flat(root, $"d{k}_{(used.Count + tries) % 3}", at, 0.92f, 1f, 1);
                sr.flipX = Random.value < 0.5f;
                used.Add(at);
            }
        }

        private static void Corner(RoomController room, Transform root, bool[,] solid, string key, bool left)
        {
            float half = ShotArt.Get(key)[0].bounds.size.x * 0.5f;
            float x = left ? 1.12f + half : room.WidthTiles - 1.12f - half;
            int row = room.HeightTiles - 2;
            Stand(root, key, room.OriginBottomLeft + new Vector2(x, row + 0.02f), room.Chamber);
            for (int gx = Mathf.FloorToInt(x - half + 0.2f); gx <= Mathf.FloorToInt(x + half - 0.2f); gx++) solid[gx, row] = true;
        }
    }
}
