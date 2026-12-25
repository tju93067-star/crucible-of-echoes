using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>门边挂的牌子，画着门后是什么。封门时暗下去，开门时亮起来晃两下。普通战斗房不挂；密室要先找到才挂。</summary>
    public class DoorSign : MonoBehaviour
    {
        private RoomController _room;
        private int _dir;
        private SpriteRenderer _board, _icon;
        private float _t, _lit, _seed;
        private bool _open = true;
        private Spring _swing;

        public static string IconFor(RoomType t) => t switch
        {
            RoomType.BossCrucible => "boss",
            RoomType.EliteArena => "elite",
            RoomType.TreasureChest => "chest",
            RoomType.ShopEmporium => "coin",
            RoomType.MysteryShrine => "shrine",
            RoomType.ForgeAnvil => "anvil",
            RoomType.SecretRoom => "secret",
            RoomType.Camp => "camp",
            RoomType.Archive => "book",
            _ => null
        };

        public static void Hang(RoomController room)
        {
            for (int d = 0; d < 4; d++)
            {
                RoomController next = room.Neighbors[d];
                string icon = next != null ? IconFor(next.Type) : null;
                if (icon == null) continue;
                // 上下的门挂在门洞右侧，左右的门挂在门洞上方，都贴着墙
                Vector2 at = room.GetDoorWorldPosition(d) + (d == 0 ? new Vector2(2.35f, 0.62f) : d == 2 ? new Vector2(2.35f, 0.72f) : new Vector2(d == 1 ? 0.05f : -0.05f, 3.05f));
                var go = new GameObject("DoorSign");
                go.transform.SetParent(room.transform, false);
                go.transform.position = at;
                var s = go.AddComponent<DoorSign>();
                s._room = room;
                s._dir = d;
                s._seed = Random.value * 9f;
                bool hot = next.Type == RoomType.BossCrucible || next.Type == RoomType.EliteArena;
                s._board = SpriteLoop.Put(go.transform, hot ? "sign_hot" : "sign", at, SortingOrders.WallTop + 8);
                s._icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
                s._icon.transform.SetParent(go.transform, false);
                s._icon.transform.localPosition = new Vector3(0f, -0.86f, 0f);
                s._icon.sprite = ScreenText.Icon(icon);
                s._icon.sortingOrder = SortingOrders.WallTop + 9;
                s._icon.transform.localScale = Vector3.one * (0.62f / s._icon.sprite.bounds.size.y);
                s.Show();
            }
        }

        private void Show()
        {
            bool known = !_room.IsSecretConnection[_dir];
            _board.enabled = _icon.enabled = known;
        }

        private void Update()
        {
            if (DungeonGenerator.Instance == null || DungeonGenerator.Instance.CurrentRoom != _room) return;
            Show();
            float dt = Time.deltaTime;
            bool open = !_room.DoorsLocked;
            if (open != _open) { _open = open; _swing.V += open ? 260f : 120f; }
            _t += dt;
            _lit = Mathf.MoveTowards(_lit, open ? 1f : 0f, dt * 3f);
            float b = Mathf.Lerp(0.42f, 1f, _lit);
            _board.color = new Color(b, b, b, 1f);
            _icon.color = new Color(b, b, b, 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, _swing.Step(0f, 60f, 3.4f, dt) + Mathf.Sin(_t * 1.3f + _seed) * 1.6f);
        }
    }
}
