using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 房间的空气：地面上慢慢移动的光和影（齿轮、窗格、枝影、钟影……），加上每层自己的飘浮物。
    /// 全部压在弹幕下面，颜色避开敌弹的红；数量有上限，不影响看子弹。
    /// </summary>
    public class RoomAir : MonoBehaviour
    {
        private class Gobo { public Transform Pivot; public SpriteRenderer Sr; public float Alpha, Spin, Swing, Freq, Phase, Breath, Drift; public Vector2 Home; }

        private class Bit
        {
            public Transform T; public SpriteRenderer Sr; public Sprite[] F;
            public Vector2 Pos, Vel; public float Fall, Age, Life, Sway, Freq, Phase, Spin, Rot, Alpha, Fps, Size; public int Kind; // 0 飘 1 滴落 2 原地闪 3 闪一下 4 向心转
        }

        private const int Order = SortingOrders.WallTop + 2;
        private static readonly Color Shade = new Color(0.035f, 0.02f, 0.06f);

        private readonly List<Gobo> _gobos = new List<Gobo>();
        private readonly List<Bit> _bits = new List<Bit>();
        private readonly Stack<Bit> _pool = new Stack<Bit>();
        private RoomController _room;
        private float _fade, _clock, _clock2;

        private void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            RoomController room = gm != null && gm.IsInRun && DungeonGenerator.Instance != null ? DungeonGenerator.Instance.CurrentRoom : null;
            float dt = Time.deltaTime;
            if (room != _room)
            {
                foreach (Gobo g in _gobos) if (g.Pivot != null) Destroy(g.Pivot.gameObject);
                _gobos.Clear();
                foreach (Bit b in _bits) { b.T.gameObject.SetActive(false); _pool.Push(b); }
                _bits.Clear();
                _room = room;
                _fade = 0f;
                if (room != null) { Paint(room); for (int i = 0; i < 90; i++) { Emit(room, 0.1f); Move(0.1f); } } // 进门时空气已经在动
            }
            if (room == null) return;

            _fade = Mathf.Min(1f, _fade + dt * 1.6f);
            float t = Time.time;
            foreach (Gobo g in _gobos)
            {
                if (g.Spin != 0f) g.Pivot.Rotate(0f, 0f, g.Spin * dt);
                if (g.Swing != 0f) g.Pivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * g.Freq + g.Phase) * g.Swing);
                if (g.Drift != 0f) g.Pivot.position = g.Home + new Vector2(Mathf.Sin(t * 0.31f + g.Phase), Mathf.Cos(t * 0.23f + g.Phase)) * g.Drift;
                Color c = g.Sr.color;
                c.a = g.Alpha * _fade * (1f - g.Breath * (0.5f + 0.5f * Mathf.Sin(t * g.Freq * 1.3f + g.Phase)));
                g.Sr.color = c;
            }
            Emit(room, dt);
            Move(dt);
        }

        // ------------------------------------------------------------------ 光影
        private Gobo Put(string key, Vector2 at, float scale, Color c, float alpha, Vector2 offset = default)
        {
            var p = new GameObject("Air_" + key).transform;
            p.SetParent(transform, false);
            p.position = at;
            var go = new GameObject("Art");
            go.transform.SetParent(p, false);
            go.transform.localPosition = offset;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ShotArt.Get("g_" + key)[0];
            sr.sortingOrder = SortingOrders.FloorDecal + 5;
            sr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask; // 光影不落在破洞上
            if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            sr.color = new Color(c.r, c.g, c.b, 0f);
            var g = new Gobo { Pivot = p, Sr = sr, Alpha = alpha, Home = at, Phase = Random.value * 6f, Freq = 1f };
            _gobos.Add(g);
            return g;
        }

        private void Paint(RoomController room)
        {
            Vector2 m = room.WorldCenter;
            float k = (room.HeightTiles - 2) / 11f, side = ((room.GridCoord.x + room.GridCoord.y) & 1) == 0 ? 1f : -1f;
            float top = (room.HeightTiles - 2) * 0.5f - 0.1f, wide = (room.WidthTiles - 2) * 0.5f;
            Gobo g;
            switch (room.Chamber)
            {
                case ChamberId.AshenFoundry: // 头顶的大齿轮
                    g = Put("gear", m + new Vector2(side * 2.1f * k, 0f), 0.92f * k, Shade, 0.46f); g.Spin = 5f;
                    g = Put("gear2", m + new Vector2(-side * 5.4f * k, 1.6f * k), 0.96f * k, Shade, 0.46f); g.Spin = -8.2f;
                    break;
                case ChamberId.SunkenSlagSewers: // 水光
                    g = Put("caus0", m, 1.16f * k, new Color(0.62f, 0.95f, 0.45f), 0.20f); g.Drift = 0.9f; g.Breath = 0.55f; g.Freq = 0.9f;
                    g = Put("caus1", m, 1.16f * k, new Color(0.50f, 0.92f, 0.62f), 0.20f); g.Drift = 1.1f; g.Breath = 0.55f; g.Freq = 1.1f; g.Phase = 3f;
                    break;
                case ChamberId.InkScriptorium: // 高窗的月光
                    g = Put("win", m + new Vector2(0.4f, 0.2f), 0.96f * k, new Color(0.66f, 0.80f, 1f), 0.13f); g.Breath = 0.35f; g.Freq = 0.4f;
                    break;
                case ChamberId.ForbiddenAbbey: // 枯枝的影子
                    g = Put("bough", m + new Vector2(wide - 0.2f, top), 0.98f * k, Shade, 0.55f, new Vector2(-6.4f, -4.6f) * 0.98f * k); g.Swing = 1.5f; g.Freq = 0.8f;
                    break;
                case ChamberId.ResonantBelfry: // 大钟的影子来回摆
                    g = Put("bell", m + new Vector2(0f, top), 1.02f * k, Shade, 0.50f, new Vector2(0f, -4.3f) * 1.02f * k); g.Swing = 13f; g.Freq = 0.95f;
                    break;
                case ChamberId.ClockworkRatVault: // 钟面投在地上
                    g = Put("clock", m, 0.98f * k, new Color(1f, 0.84f, 0.46f), 0.10f); g.Breath = 0.2f; g.Freq = 0.6f;
                    g = Put("hand", m, 0.98f * k, new Color(1f, 0.84f, 0.46f), 0.12f, new Vector2(2.2f, 0f) * k); g.Spin = -14f;
                    g = Put("hand", m, 0.66f * k, new Color(1f, 0.84f, 0.46f), 0.12f, new Vector2(1.45f, 0f) * k); g.Spin = -2.4f;
                    break;
                case ChamberId.CryoMycelium: // 蕨叶的影子
                    g = Put("fern", m + new Vector2(-wide, top), 0.86f * k, Shade, 0.50f, new Vector2(4.26f, -4.1f) * 0.86f * k); g.Swing = 2.6f; g.Freq = 0.7f;
                    g = Put("fern", m + new Vector2(wide, top), 0.72f * k, Shade, 0.46f, new Vector2(-4.26f, -4.1f) * 0.72f * k); g.Sr.flipX = true; g.Swing = 2.8f; g.Freq = 0.62f;
                    break;
                case ChamberId.MagnetarObservatory: // 星图
                    g = Put("armil", m, 1.02f * k, new Color(0.50f, 0.88f, 1f), 0.13f); g.Spin = 2.6f; g.Breath = 0.3f; g.Freq = 0.7f;
                    break;
                case ChamberId.VoidAstralForge:
                    g = Put("swirl", m, 0.98f * k, new Color(0.60f, 0.40f, 1f), 0.20f); g.Spin = 9f; g.Breath = 0.3f; g.Freq = 0.6f;
                    break;
                default: // 炉心的光一涨一落
                    g = Put("rays", m, 0.98f * k, new Color(1f, 0.62f, 0.26f), 0.15f); g.Spin = 3.2f; g.Breath = 0.6f; g.Freq = 1.9f;
                    break;
            }
        }

        // ------------------------------------------------------------------ 飘浮物
        private void Emit(RoomController room, float dt)
        {
            _clock += dt;
            _clock2 += dt;
            float big = room.WidthTiles * room.HeightTiles / 247f;
            switch (room.Chamber)
            {
                case ChamberId.AshenFoundry:
                    if (Due(ref _clock, 0.24f, big)) Rise(room, Random.value < 0.6f ? "a_ember" : "a_spark", 0.5f, 1.1f, 2.6f, 0.80f);
                    if (Due(ref _clock2, 0.42f, big)) Sink(room, "a_ash", 0.22f, 5f, 0.6f, 60f);
                    break;
                case ChamberId.SunkenSlagSewers:
                    if (Due(ref _clock, 0.55f, big)) { Bit b = Add(room, "a_bub", 1.7f, 0.85f); b.Vel = Vector2.up * 0.12f; b.Fps = 3f; }
                    if (Due(ref _clock2, 0.8f, big)) { Bit b = Add(room, "a_drop", 9f, 0.9f); b.Kind = 1; b.Fall = 5.5f; }
                    break;
                case ChamberId.InkScriptorium:
                    if (Due(ref _clock, 1.1f, big)) { Bit b = Sink(room, "a_page", 0.55f, 6.5f, 0.85f, 0f); b.Fps = 5f; b.Sway = 1.1f; b.Freq = 1.5f; }
                    if (Due(ref _clock2, 0.45f, big)) Rise(room, "a_ink", 0.15f, 0.45f, 4f, 0.9f);
                    break;
                case ChamberId.ForbiddenAbbey:
                    if (Due(ref _clock, 0.55f, big)) { Bit b = Sink(room, "a_petal", 0.55f, 6f, 0.75f, 40f); b.Vel += Vector2.left * Random.Range(0.4f, 0.9f); b.Fps = 4f; }
                    break;
                case ChamberId.ResonantBelfry:
                    if (Due(ref _clock, 0.95f, big)) { Bit b = Rise(room, Random.value < 0.5f ? "a_note0" : "a_note1", 0.45f, 0.8f, 3.6f, 0.62f); b.Sway = 0.7f; b.Freq = 2.2f; }
                    if (Due(ref _clock2, 0.4f, big)) Rise(room, "a_dust", 0.08f, 0.25f, 4.5f, 0.7f);
                    break;
                case ChamberId.ClockworkRatVault:
                    if (Due(ref _clock, 0.30f, big)) Twinkle(room, "a_glint", 1.1f, 0.85f);
                    if (Due(ref _clock2, 0.45f, big)) Rise(room, "a_dust", 0.08f, 0.25f, 4.5f, 0.7f);
                    break;
                case ChamberId.CryoMycelium:
                    if (Due(ref _clock, 0.34f, big)) { Bit b = Sink(room, Random.value < 0.5f ? "a_snow0" : "a_snow1", 0.6f, 7f, 0.72f, 30f); b.Vel += Vector2.right * 0.25f; b.Size *= Random.Range(0.55f, 1f); }
                    if (Due(ref _clock2, 0.7f, big)) Rise(room, "a_spore", 0.12f, 0.35f, 5f, 0.75f);
                    break;
                case ChamberId.MagnetarObservatory:
                    if (Due(ref _clock, 0.30f, big)) Twinkle(room, "a_star", 1.6f, 0.75f);
                    if (Due(ref _clock2, 1.5f, big)) { Bit b = Add(room, "a_volt", 0.26f, 0.8f); b.Kind = 3; b.Fps = 16f; b.Rot = Random.Range(0f, 180f); }
                    break;
                case ChamberId.VoidAstralForge:
                    if (Due(ref _clock, 0.22f, big)) { Bit b = Add(room, "a_vio", 5f, 0.8f); b.Kind = 4; b.Fps = 4f; }
                    if (Due(ref _clock2, 1.6f, big)) { Bit b = Rise(room, Random.value < 0.5f ? "a_shard0" : "a_shard1", 0.10f, 0.28f, 7f, 0.85f); b.Spin = Random.Range(-18f, 18f); }
                    break;
                default:
                    if (Due(ref _clock, 0.12f, big)) Rise(room, Random.value < 0.5f ? "a_ember" : "a_spark", 0.9f, 2.0f, 2.2f, 0.85f);
                    break;
            }
        }

        private static bool Due(ref float clock, float every, float big)
        {
            if (clock < every / big) return false;
            clock = 0f;
            return true;
        }

        private Bit Add(RoomController room, string key, float life, float alpha)
        {
            Bit b;
            if (_pool.Count > 0) b = _pool.Pop();
            else
            {
                b = new Bit();
                var go = new GameObject("Bit");
                go.transform.SetParent(transform, false);
                b.T = go.transform;
                b.Sr = go.AddComponent<SpriteRenderer>();
                b.Sr.sortingOrder = Order;
                if (AtmosphereController.Instance != null) b.Sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
            }
            b.F = ShotArt.Get(key);
            b.Pos = (Vector2)room.WorldCenter + new Vector2(Random.Range(-0.5f, 0.5f) * (room.WidthTiles - 2.6f), Random.Range(-0.5f, 0.5f) * (room.HeightTiles - 2.8f));
            b.Vel = Vector2.zero;
            b.Fall = b.Age = b.Sway = b.Spin = b.Rot = b.Fps = 0f;
            b.Freq = 1f;
            b.Phase = Random.value * 6.28f;
            b.Life = life * Random.Range(0.8f, 1.2f);
            b.Alpha = alpha;
            b.Size = 0.5f;
            b.Kind = 0;
            b.Sr.sprite = b.F[0];
            b.T.gameObject.SetActive(true);
            _bits.Add(b);
            return b;
        }

        private Bit Rise(RoomController room, string key, float slow, float fast, float life, float alpha)
        {
            Bit b = Add(room, key, life, alpha);
            b.Vel = Vector2.up * Random.Range(slow, fast);
            b.Sway = 0.35f;
            b.Freq = Random.Range(1.4f, 2.6f);
            return b;
        }

        private Bit Sink(RoomController room, string key, float speed, float life, float alpha, float spin)
        {
            Bit b = Add(room, key, life, alpha);
            b.Vel = Vector2.down * speed * Random.Range(0.7f, 1.3f);
            b.Sway = 0.5f;
            b.Freq = Random.Range(0.8f, 1.6f);
            b.Spin = Random.Range(-spin, spin);
            return b;
        }

        private void Twinkle(RoomController room, string key, float life, float alpha)
        {
            Bit b = Add(room, key, life, alpha);
            b.Kind = 2;
            b.Size = Random.Range(0.35f, 0.62f);
        }

        private void Move(float dt)
        {
            Vector2 mid = _room != null ? (Vector2)_room.WorldCenter : Vector2.zero;
            float hw = _room != null ? _room.WidthTiles * 0.5f - 0.9f : 0f, hh = _room != null ? _room.HeightTiles * 0.5f - 0.9f : 0f;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                Bit b = _bits[i];
                b.Age += dt;
                float u = b.Age / b.Life, a = Mathf.Clamp01(u * 6f) * Mathf.Clamp01((1f - u) * 4f);
                Vector2 at;
                if (b.Kind == 1) // 从高处滴下来，落地成一圈涟漪
                {
                    if (b.Fall > 0f)
                    {
                        b.Vel.y += 13f * dt;
                        b.Fall -= b.Vel.y * dt;
                        a = Mathf.Clamp01((5.5f - b.Fall) * 1.2f);
                        if (b.Fall <= 0f) { b.Fall = 0f; b.F = ShotArt.Get("a_rip"); b.Age = 0f; b.Life = 0.42f; b.Fps = 7f; }
                    }
                    else a = 1f - u;
                    at = b.Pos + Vector2.up * b.Fall;
                }
                else if (b.Kind == 4)
                {
                    Vector2 to = mid - b.Pos;
                    b.Pos += (to.normalized * 0.55f + new Vector2(-to.y, to.x).normalized * 0.9f) * dt;
                    at = b.Pos;
                }
                else
                {
                    b.Pos += b.Vel * dt;
                    at = b.Pos + new Vector2(Mathf.Sin(b.Age * b.Freq + b.Phase) * b.Sway, 0f);
                    if (b.Kind == 2) a = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                }
                if (b.Age >= b.Life || Mathf.Abs(at.x - mid.x) > hw || (at.y - mid.y < -hh && b.Kind != 1))
                {
                    b.T.gameObject.SetActive(false);
                    _bits.RemoveAt(i);
                    _pool.Push(b);
                    continue;
                }
                if (at.y - mid.y > hh) a *= Mathf.Clamp01(1f - (at.y - mid.y - hh) * 1.5f);
                int n = b.F.Length;
                if (n > 1) b.Sr.sprite = b.F[b.Kind == 2 ? Mathf.Min(n - 1, (int)(u * n)) : b.F.Length == 5 ? Mathf.Min(n - 1, (int)(u * n)) : b.Life < 0.5f ? Mathf.Min(n - 1, (int)(u * n)) : (int)(b.Age * Mathf.Max(1f, b.Fps)) % n];
                b.Rot += b.Spin * dt;
                b.T.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, b.Rot + (b.Fps == 5f ? Mathf.Sin(b.Age * b.Freq + b.Phase) * 24f : 0f)));
                b.T.localScale = Vector3.one * b.Size;
                b.Sr.color = new Color(1f, 1f, 1f, a * b.Alpha * Mathf.Max(0.001f, _fade));
            }
        }
    }
}
