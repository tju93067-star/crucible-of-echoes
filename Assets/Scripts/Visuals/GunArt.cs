using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>320 把枪的图集：外形，以及握把、护木、枪口在图上的位置，都由画图脚本一起导出。</summary>
    public static class GunArt
    {
        [Serializable] private class Gun { public int id, two, bow; public float x, y, w, h, gx, gy, fx, fy, mx, my, reach, kick; }
        [Serializable] private class Sheet { public float ppu; public Gun[] guns; }

        private static Texture2D _tex;
        private static float _ppu;
        private static Dictionary<int, Gun> _guns;
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();

        private static void Open()
        {
            if (_guns != null && _tex != null) return;
            Cache.Clear();
            _tex = Resources.Load<Texture2D>("Rigs/guns");
            var sheet = JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Rigs/guns").text);
            _ppu = sheet.ppu;
            _guns = new Dictionary<int, Gun>();
            foreach (Gun g in sheet.guns) _guns[g.id] = g;
        }

        private static Gun Find(int id) { Open(); return _guns.TryGetValue(id, out Gun g) ? g : _guns[1]; }

        public static Sprite Get(int id)
        {
            Gun g = Find(id);
            if (Cache.TryGetValue(id, out Sprite s) && s != null) return s;
            s = Sprite.Create(_tex, new Rect(g.x, g.y, g.w, g.h), new Vector2(0.5f, 0.5f), _ppu, 0, SpriteMeshType.FullRect);
            s.name = "gun_" + id;
            return Cache[id] = s;
        }

        public static WeaponHold Hold(int id)
        {
            Gun g = Find(id);
            return new WeaponHold
            {
                Grip = new Vector2(g.gx, g.gy), Fore = new Vector2(g.fx, g.fy), Muzzle = new Vector2(g.mx, g.my),
                TwoHanded = g.two == 1, Bow = g.bow == 1, Reach = g.reach, Kick = g.kick
            };
        }
    }
}
