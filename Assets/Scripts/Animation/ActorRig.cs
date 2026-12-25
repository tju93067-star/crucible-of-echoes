using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 部件骨架：头、身、发、手臂、腿、饰物各是一张小图，每一帧实时摆姿势，不再切换整张贴图。
    /// 走跑步态由移动距离驱动（脚不打滑），头发、披风、帽羽用弹簧跟随，手用反向运动学握住武器的握把和护木。
    /// 素材由 Resources/Rigs/{key}.png + .json 提供，画布与旧小人相同（每单位 34 像素，朝右）。
    /// </summary>
    public class ActorRig : MonoBehaviour
    {
        // ---------------------------------------------------------------- 数据
        [Serializable] private class RectI { public int x, y, w, h; }
        [Serializable] private class PartData { public string name, parent; public int order, view; public float x, y, len, px, py; public bool show; public RectI fill, line; }
        [Serializable] private class RigData { public string key; public float ppu; public PartData[] parts; }

        private class PartArt { public PartData D; public Sprite Fill, Line; }
        private static readonly Dictionary<string, PartArt[]> ArtCache = new Dictionary<string, PartArt[]>();
        private static readonly Dictionary<Texture, Material> GhostMats = new Dictionary<Texture, Material>();

        private class Part
        {
            public string Name;
            public Transform T;
            public SpriteRenderer Fill, Line;
            public Vector2 Rest;
            public float Len;
            public int Order, View; // View：0 正反都有，1 只在正面，2 只在背面
            public Material Mat;
            public bool Glow;
            // 每帧重置的附加姿势
            public float Ang;
            public Vector2 Pos;
            public Vector2 Scale;
            public Spring Sway;
            public Dangle D;
        }

        /// <summary>头发、披风这类软部件：Idle 静止角度，Vx/Vy 被速度带起的角度，Flutter/Freq 飘动，K/C 弹簧。</summary>
        private struct Dangle
        {
            public float Idle, Vx, Vy, Flutter, Freq, K, C;
            public Dangle(float idle, float vx, float vy, float flutter, float freq, float k = 130f, float c = 13f) { Idle = idle; Vx = vx; Vy = vy; Flutter = flutter; Freq = freq; K = k; C = c; }
            public bool Any => K > 0f;
        }

        private struct Gait
        {
            public float Stride, Swing, Bob, Lean;
            public Gait(float stride, float swing, float bob, float lean) { Stride = stride; Swing = swing; Bob = bob; Lean = lean; }
        }

        private static Dangle DangleFor(string key, string name)
        {
            switch (key + "/" + name)
            {
                case "hero_0/back": return new Dangle(16f, -13f, 9f, 5f, 5.5f, 120f, 10f);
                case "hero_0/hair": return new Dangle(0f, 5f, 0f, 1.6f, 3f, 260f, 13f);
                case "hero_1/back": return new Dangle(0f, -17f, -5f, 3.2f, 1.7f, 60f, 8f);
                case "hero_1/lock": return new Dangle(0f, -5f, 0f, 1.2f, 1.9f, 120f, 11f);
                case "hero_1/top": return new Dangle(0f, 3f, 0f, 1.5f, 1.3f, 220f, 11f);
                case "hero_2/back": return new Dangle(0f, -6f, 4f, 0.8f, 2.2f, 150f, 12f);
                case "hero_2/hair": return new Dangle(0f, -15f, -4f, 2f, 2.2f, 100f, 10f);
                case "hero_2/cape": return new Dangle(0f, -13f, -4f, 1.6f, 2.4f, 130f, 12f);
                case "hero_2/feather": return new Dangle(0f, 15f, 6f, 3f, 2.8f, 190f, 9f);
                case "hero_2/hat": return new Dangle(0f, 2.5f, 0f, 0.5f, 1.5f, 260f, 15f);
                case "hero_2/scarf": return new Dangle(0f, -16f, -6f, 3f, 3.1f, 120f, 9f);
                case "hero_4/top": return new Dangle(0f, 9f, 4f, 2.6f, 2.1f, 200f, 9f);
                case "hero_4/vial": return new Dangle(0f, -26f, 0f, 3f, 2.3f, 90f, 5f);
                case "hero_4/hood": return new Dangle(0f, -2f, 0f, 0.6f, 1.6f, 200f, 14f);
                case "hero_5/flower": return new Dangle(0f, 20f, 6f, 7f, 1.6f, 90f, 5f);
                case "hero_5/top": return new Dangle(0f, 8f, 0f, 0.8f, 1.1f, 420f, 9f);
                case "npc_blacksmith/bun": return new Dangle(0f, 6f, 0f, 2f, 2.1f, 200f, 9f);
                case "npc_chronicler/ribbon": return new Dangle(0f, -10f, 6f, 8f, 1.5f, 70f, 6f);
                case "npc_chronicler/beard": return new Dangle(0f, -8f, 0f, 4.5f, 1.2f, 80f, 7f);
                case "npc_chronicler/hat": return new Dangle(0f, 3f, 0f, 1f, 1.1f, 200f, 10f);
                case "npc_merchant/lantern": return new Dangle(0f, -14f, 0f, 7f, 1.9f, 60f, 3f);
                case "npc_merchant/beard": return new Dangle(0f, -5f, 0f, 1.8f, 1.7f, 120f, 9f);
                case "npc_merchant/hat": return new Dangle(0f, 3f, 0f, 0.8f, 1.4f, 220f, 10f);
                case "npc_priestess/back": return new Dangle(0f, -8f, 0f, 2.6f, 1.1f, 60f, 8f);
                case "npc_priestess/crown": return new Dangle(0f, 3f, 0f, 2.2f, 1.7f, 200f, 8f);
                case "npc_veteran/cape": return new Dangle(0f, -10f, 0f, 4f, 1.6f, 80f, 8f);
                case "npc_veteran/sword": return new Dangle(0f, -2f, 0f, 0.4f, 1f, 220f, 14f);
                case "npc_tinker/wrench": return new Dangle(0f, -3f, 0f, 1.6f, 2.6f, 220f, 9f);
                case "npc_tinker/hair": return new Dangle(0f, -8f, 0f, 3f, 2.8f, 160f, 8f);
                case "npc_tinker/hat": return new Dangle(0f, 4f, 0f, 1f, 2.4f, 240f, 9f);
            }
            if (name == "skirt") return new Dangle(0f, -7f, 0f, 1.2f, 1.6f, 140f, 12f);
            return default;
        }

        private static Gait GaitFor(string key)
        {
            switch (key)
            {
                case "hero_1": return new Gait(2.0f, 16f, 0.030f, 9f);   // 裙摆掠地，像在滑行
                case "hero_2": return new Gait(2.75f, 44f, 0.070f, 11f); // 轻快，踩着拍子
                case "hero_4": return new Gait(2.55f, 30f, 0.050f, 7f);  // 小步快走
                case "hero_5": return new Gait(1.95f, 34f, 0.085f, 5f);  // 沉，每一步都落地有声
                default: return new Gait(2.45f, 42f, 0.062f, 10f);
            }
        }

        // ---------------------------------------------------------------- 对外接口
        public string Key { get; private set; }
        public bool HasArms => _uF != null;
        public Vector2 Velocity;           // 每帧由控制者写入；没写就自动归零
        public Vector2 AimDir = Vector2.right;
        public bool Aiming;                // true 表示手里有武器并跟随瞄准
        public bool Firing;
        public bool Talking;
        public bool Angry;
        public Transform LookTarget;       // NPC：靠近时会转头看向玩家
        public float Reload = -1f;         // 0~1，小于 0 表示没在装填
        public float RefSpeed = 6.2f;
        public Color TintColor = Color.white;
        public int Facing => _faceTarget;
        /// <summary>从脚底到头顶（含帽冠）的高度，用来摆放头顶标记和对话泡。</summary>
        public float Top { get; private set; }

        private Transform _spin, _body, _hips, _torso, _head;
        private readonly List<Part> _parts = new List<Part>();
        private readonly Dictionary<string, Part> _map = new Dictionary<string, Part>();
        private Part _uF, _fF, _uB, _fB, _legF, _legB, _lid, _act, _skirt, _pTorso, _pHead;
        private SortingGroup _group;

        private Transform _gun, _gunArt;
        private SpriteRenderer _gunSr, _flashSr;
        private Sprite[] _flashFrames;
        private WeaponHold _hold;
        private Vector2 _foreLocal, _muzzleLocal;
        private Spring _kickX, _kickA, _gunSwing, _squash, _leanSp, _headLag, _bobSp, _shoveX, _shoveY;
        private float _gunAng, _gunScale = 1f, _flashTimer, _whiteTimer, _gunHidden;
        private bool _gunUp, _hasBack;
        /// <summary>正背对着镜头：往上瞄或往上走的时候。</summary>
        public bool Back { get; private set; }

        private float _face = 1f, _time, _phase, _moveW, _calm, _blink = 2f, _seed, _hop, _hopV;
        private int _faceTarget = 1, _stepSide;
        private Gait _gait;
        private Vector2 _vel;
        private int _velFrame;
        private bool _white;
        private Color _shownTint = Color.white;
        private float _spawn = 1f;

        // 翻滚
        private float _roll = -1f;
        private Vector2 _rollDir;
        public float JumpHeight { get; private set; }

        public static ActorRig Create(Transform parent, string key, int order, float footY = -0.5f)
        {
            PartArt[] art = LoadArt(key);
            if (art == null) return null;
            var go = new GameObject("Rig_" + key);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, footY, 0f);
            var rig = go.AddComponent<ActorRig>();
            rig.Build(key, art, order, footY);
            return rig;
        }

        private float _footY;

        private static PartArt[] LoadArt(string key)
        {
            int hero = Inks.HeroOf(key), ink = Inks.Worn(hero);
            string slot = ink > 0 ? key + "#" + ink : key;
            if (ArtCache.TryGetValue(slot, out PartArt[] a) && a.Length > 0 && a[0].Fill != null) return a;
            var tex = Resources.Load<Texture2D>("Rigs/rig_" + key);
            var json = Resources.Load<TextAsset>("Rigs/rig_" + key);
            if (tex == null || json == null) return null;
            tex = Inks.Print(tex, hero, ink);
            RigData data = JsonUtility.FromJson<RigData>(json.text);
            a = new PartArt[data.parts.Length];
            for (int i = 0; i < a.Length; i++)
            {
                PartData d = data.parts[i];
                Sprite Cut(RectI r) => Sprite.Create(tex, new Rect(r.x, r.y, r.w, r.h), new Vector2(d.px, d.py), data.ppu, 0, SpriteMeshType.FullRect);
                a[i] = new PartArt { D = d, Fill = Cut(d.fill), Line = Cut(d.line) };
            }
            ArtCache[slot] = a;
            return a;
        }

        private static Transform Node(string name, Transform parent, float x, float y)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, 0f);
            return t;
        }

        private const float SpinY = 0.44f;
        private const float WeaponScale = 0.9f;

        private float _ppu;

        private void Build(string key, PartArt[] art, int order, float footY)
        {
            _ppu = art[0].Fill.pixelsPerUnit;
            Key = key;
            _footY = footY;
            _gait = GaitFor(key);
            _seed = Random.value * 20f;
            _time = _seed;
            _group = gameObject.AddComponent<SortingGroup>();
            _group.sortingOrder = order;

            _spin = Node("Spin", transform, 0f, SpinY);
            _body = Node("Body", _spin, 0f, -SpinY);
            _hips = Node("Hips", _body, 0f, 0f);

            var nodes = new Dictionary<string, Transform> { ["hips"] = _hips };
            var abs = new Dictionary<string, Vector2> { ["hips"] = Vector2.zero };
            var made = new HashSet<int>();
            // 父节点可能写在后面，循环到全部挂好为止
            for (int guard = 0; guard < 8 && made.Count < art.Length; guard++)
                for (int i = 0; i < art.Length; i++)
                {
                    PartData d = art[i].D;
                    if (made.Contains(i) || !nodes.TryGetValue(d.parent, out Transform parent)) continue;
                    made.Add(i);
                    bool fore = d.name.StartsWith("farm");
                    Vector2 at = fore ? Vector2.zero : new Vector2(d.x, d.y);
                    Vector2 local = fore ? new Vector2(_map[d.parent].Len, 0f) : at - abs[d.parent];
                    Transform t = Node(d.name, parent, local.x, local.y);
                    var p = new Part { Name = d.name, T = t, Rest = local, Len = d.len, Order = d.order, View = d.view, D = DangleFor(key, d.name) };
                    p.Line = MakeRenderer("line", t, art[i].Line);
                    p.Fill = MakeRenderer("fill", t, art[i].Fill);
                    p.Glow = d.name == "core" || d.name == "eyes" || d.name == "flame" || d.name == "sigil" || d.name == "lamp";
                    if (p.Glow && AtmosphereController.Instance != null) p.Fill.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
                    p.Mat = p.Fill.sharedMaterial;
                    SetOrder(p, d.order);
                    if (!d.show) t.gameObject.SetActive(false);
                    if (d.view == 2) { p.Fill.enabled = p.Line.enabled = false; _hasBack = true; }
                    _parts.Add(p);
                    _map[d.name] = p;
                    nodes[d.name] = t;
                    abs[d.name] = at;
                    if (d.show && d.view != 2 && !fore && !d.name.StartsWith("arm") && d.name != "flame" && d.name != "sword" && d.name != "wrench") Top = Mathf.Max(Top, at.y + (1f - d.py) * d.fill.h / _ppu);
                }

            Part Get(string n) => _map.TryGetValue(n, out Part p) ? p : null;
            _pTorso = Get("torso"); _pHead = Get("head"); _skirt = Get("skirt");
            _torso = _pTorso.T; _head = _pHead.T;
            _uF = Get("uarmF"); _fF = Get("farmF"); _uB = Get("uarmB"); _fB = Get("farmB");
            _legF = Get("legF"); _legB = Get("legB"); _lid = Get("lid"); _act = Get("act");

            if (HasArms)
            {
                _gun = Node("Gun", _body, 0.2f, 0.5f);
                _gunArt = Node("Art", _gun, 0f, 0f);
                _gunSr = _gunArt.gameObject.AddComponent<SpriteRenderer>();
                _gunSr.sortingOrder = 88;
                Transform f = Node("Flash", _gun, 0.9f, 0f);
                _flashSr = f.gameObject.AddComponent<SpriteRenderer>();
                _flashSr.sprite = PixelArtFactory.GetMuzzleFlashSprite();
                _flashSr.sortingOrder = 130;
                _flashSr.enabled = false;
                if (AtmosphereController.Instance != null) _flashSr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
                _gun.gameObject.SetActive(false);
            }
        }

        private static SpriteRenderer MakeRenderer(string n, Transform t, Sprite s)
        {
            var sr = Node(n, t, 0f, 0f).gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            return sr;
        }

        /// <summary>身体各部件的描边全部压在最底层，动起来也不会互相切出黑线；身前的手臂例外，它的描边要压住枪。</summary>
        private static void SetOrder(Part p, int order)
        {
            p.Fill.sortingOrder = order * 4;
            p.Line.sortingOrder = order >= 20 ? order / 2 * 8 - 1 : order * 4 - 400;
        }

        private void TurnBack(bool back)
        {
            if (!_hasBack || Back == back) return;
            Back = back;
            foreach (Part p in _parts) if (p.View != 0) p.Fill.enabled = p.Line.enabled = p.View == (back ? 2 : 1);
            _squash.V += 0.9f;
        }

        // ---------------------------------------------------------------- 武器
        public void SetWeapon(WeaponDefinition def, bool swing = true)
        {
            if (!HasArms) return;
            _gun.gameObject.SetActive(def != null);
            Aiming = def != null;
            if (def == null) return;
            Sprite s = PixelArtFactory.GetWeaponSprite(def);
            _gunSr.sprite = s;
            _hold = WeaponHold.For(def);
            Vector2 size = s.rect.size;
            Vector2 At(Vector2 uv) => (Vector2.Scale(uv, size) - s.pivot) / s.pixelsPerUnit;
            Vector2 grip = At(_hold.Grip);
            _gunArt.localPosition = -grip;
            _foreLocal = At(_hold.Fore) - grip;
            _muzzleLocal = At(_hold.Muzzle) - grip;
            _flashSr.transform.localPosition = _muzzleLocal;
            if (swing) { _gunScale = 0.55f; _gunSwing.X = -105f; _gunSwing.V = 0f; }
        }

        /// <summary>枪口离角色中心的距离，子弹从这里出膛。</summary>
        public float MuzzleDistance(Vector2 origin) => _gun != null && _gun.gameObject.activeSelf ? Vector2.Distance(origin, MuzzleWorld) : 0.55f;
        public Vector2 MuzzleWorld => _gun != null ? (Vector2)_gun.TransformPoint(_muzzleLocal) : (Vector2)transform.position;
        public Vector2 EjectWorld => _gun != null ? (Vector2)_gun.TransformPoint(_muzzleLocal * 0.35f + Vector2.up * 0.06f) : (Vector2)transform.position;

        public void Kick(float power, Color flash, int muzzle = -1)
        {
            float p = power * _hold.Kick;
            _draw = 1f;
            _kickX.V -= 5.2f * p;
            _kickA.V += Random.Range(330f, 460f) * p;
            _leanSp.V -= 120f * p * Mathf.Sign(AimDir.x * _faceTarget);
            _shoveX.V -= AimDir.x * 1.5f * p;
            _shoveY.V -= AimDir.y * 1.1f * p;
            _squash.V -= 0.6f * p;
            if (_flashSr == null || flash.a <= 0f) return;
            _flashSr.enabled = true;
            _flashFrames = muzzle >= 0 ? ShotArt.Get("muz_" + muzzle) : null;
            _flashSr.sprite = _flashFrames != null ? _flashFrames[0] : PixelArtFactory.GetMuzzleFlashSprite();
            _flashSr.color = _flashFrames != null ? Color.white : Color.Lerp(flash, Color.white, 0.55f);
            float s = Random.Range(0.85f, 1.35f) * Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(power - 0.4f));
            _flashSr.transform.localScale = new Vector3(s * 1.15f, s * (Random.value < 0.5f ? 1f : -1f), 1f);
            _flashSr.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
            if (_flashFrames != null) _flashSr.transform.localScale *= 0.78f;
            _flashTimer = _flashFrames != null ? 0.08f : 0.05f;
        }

        // ---------------------------------------------------------------- 事件
        public void White(float seconds) => _whiteTimer = Mathf.Max(_whiteTimer, seconds);
        public void Punch(float amount) => _squash.V += amount;

        /// <summary>姿势定格、闭眼，交给 HeroFall 演倒下。</summary>
        public void Fall(Color ember)
        {
            enabled = false;
            TurnBack(false); // 倒下时让人看见脸
            if (_flashSr != null) _flashSr.enabled = false;
            if (_lid != null) _lid.T.gameObject.SetActive(true);
            HeroFall.Play(this, _gun, _face < 0f ? -1f : 1f, ember);
        }

        public void Dim(bool white, Color tint)
        {
            foreach (Part p in _parts)
            {
                p.Fill.sharedMaterial = white ? GameFeel.Solid : p.Mat;
                p.Fill.color = white ? Color.white : tint;
            }
        }
        public void Shove(Vector2 v) { _shoveX.V += v.x; _shoveY.V += v.y; }
        public void Hop(float v) { if (_hop <= 0.001f) _hopV = v; }
        public void PopIn() => _spawn = 0f;

        private float _sink = -1f;
        private int _sinkOrder;

        /// <summary>踩空下坠，0 到 1；负数表示回到地面上。</summary>
        public void Sink(float t)
        {
            if (_sink < 0f && t >= 0f) { _sinkOrder = _group.sortingOrder; _group.sortingOrder = SortingOrders.VoidBg + 9; }
            if (_sink >= 0f && t < 0f) _group.sortingOrder = _sinkOrder;
            _sink = t;
            float b = t < 0f ? 1f : 1f - 0.9f * t;
            TintColor = new Color(b, b, b, t > 0.85f ? 0f : 1f);
        }

        /// <summary>没人搭理时面朝的方向（铁匠朝着铁砧）。</summary>
        public int Home = 1;
        public void FaceInstant(int dir) { Home = dir < 0 ? -1 : 1; _faceTarget = dir < 0 ? -1 : 1; _face = _faceTarget; }

        public void BeginRoll(Vector2 dir)
        {
            _roll = 0f;
            _rollDir = dir;
            _squash.X = -0.16f;
            _squash.V = 4.4f;
        }

        public void SetRoll(float p) => _roll = p;

        public void EndRoll()
        {
            _roll = -1f;
            JumpHeight = 0f;
            _squash.X = -0.24f;
            _squash.V = 1.2f;
            _kickA.X = -34f;
            _gunHidden = 0f;
        }

        /// <summary>在原地留下一个单色剪影，淡出。</summary>
        public RigGhost LeaveGhost(Color color, float life, Vector2 offset = default, bool hold = false)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Texture tex = null;
            foreach (Part p in _parts)
            {
                if (!p.T.gameObject.activeInHierarchy || !p.Line.enabled) continue;
                Sprite s = p.Line.sprite;
                tex = s.texture;
                int b = verts.Count;
                Matrix4x4 m = p.Line.transform.localToWorldMatrix;
                foreach (Vector2 v in s.vertices) verts.Add(m.MultiplyPoint3x4(v) + (Vector3)offset);
                uvs.AddRange(s.uv);
                foreach (ushort t in s.triangles) tris.Add(b + t);
            }
            if (tex == null) return null;
            if (!GhostMats.TryGetValue(tex, out Material mat) || mat == null)
                GhostMats[tex] = mat = new Material(Resources.Load<Shader>("Shaders/SolidSprite")) { mainTexture = tex };
            return RigGhost.Spawn(verts, uvs, tris, mat, color, life, hold);
        }

        // ---------------------------------------------------------------- 每帧摆姿势
        public void Drive(Vector2 velocity) { Velocity = velocity; _velFrame = Time.frameCount; }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_whiteTimer > 0f || _white) TickWhite();
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f) _flashSr.enabled = false;
                else if (_flashFrames != null) _flashSr.sprite = _flashFrames[Mathf.Clamp((int)((0.08f - _flashTimer) / 0.0267f), 0, _flashFrames.Length - 1)];
            }
            if (dt <= 0f) return;
            _time += dt;
            _lastDt = dt;
            if (Time.frameCount - _velFrame > 2) Velocity = Vector2.zero;
            _vel = Spring.Damp(_vel, Velocity, 26f, dt);

            foreach (Part p in _parts) { p.Ang = 0f; p.Pos = Vector2.zero; p.Scale = Vector2.one; }

            TickFacing(dt);
            float speed01 = Mathf.Clamp01(_vel.magnitude / RefSpeed);
            _moveW = Spring.Damp(_moveW, speed01, 16f, dt);
            _calm = speed01 < 0.05f && !Firing && _roll < 0f ? Mathf.Min(1f, _calm + dt * 1.6f) : Mathf.Max(0f, _calm - dt * 6f);

            TickLocomotion(dt);
            if (_calm > 0f) TickPersona(dt, _calm);
            _hips.localPosition = new Vector3(0f, Spring.Damp(_hips.localPosition.y, _hipsLift, 12f, dt), 0f);
            _hipsLift = 0f;
            TickRoll(dt);
            TickBlink(dt);
            _actHold = false;
            TickDangles(dt);

            if (_hopV != 0f || _hop > 0f)
            {
                _hopV -= 26f * dt;
                _hop += _hopV * dt;
                if (_hop <= 0f) { _hop = 0f; _hopV = 0f; _squash.V -= 1.6f; }
            }
            if (_spawn < 1f) _spawn = Mathf.Min(1f, _spawn + dt * 4.5f);

            float q = Mathf.Clamp(_squash.Step(0f, 420f, 22f, dt), -0.34f, 0.30f);
            float grow = _spawn < 1f ? 1f + 2.7f * Mathf.Pow(_spawn - 1f, 3f) + 1.7f * Mathf.Pow(_spawn - 1f, 2f) : 1f;
            if (_sink >= 0f) grow *= Mathf.Lerp(1f, 0.26f, _sink * (2f - _sink));
            float fx = Mathf.Abs(_face) < 0.38f ? 0.38f * Mathf.Sign(_face) : _face; // 转身不经过“一张纸的侧面”
            _body.localScale = new Vector3(fx * (1f - q * 0.75f) * grow, (1f + q) * grow, 1f);
            _spin.localPosition = new Vector3(_shoveX.Step(0f, 520f, 30f, dt), SpinY + _shoveY.Step(0f, 520f, 30f, dt), 0f);
            transform.localPosition = new Vector3(0f, _footY + JumpHeight + _hop - (_sink > 0f ? 2f * _sink * _sink : 0f), transform.parent != null ? transform.parent.position.y * 0.001f : 0f);

            foreach (Part p in _parts)
            {
                if (p.Name[1] == 'a' && p.Name.Length == 5 && HasArms) continue; // 手臂由 PoseArms 摆
                p.T.localPosition = p.Rest + p.Pos;
                p.T.localRotation = Quaternion.Euler(0f, 0f, p.Ang + p.Sway.X);
                p.T.localScale = new Vector3(p.Scale.x, p.Scale.y, 1f);
            }
            if (HasArms) { PoseGun(dt); PoseArms(dt); }
            if (TintColor != _shownTint) ApplyTint();
        }

        private void TickFacing(float dt)
        {
            if (_roll < 0f)
            {
                if (Aiming)
                {
                    if (AimDir.x * _faceTarget < -0.07f) _faceTarget = -_faceTarget;
                }
                else if (Mathf.Abs(_vel.x) > 0.4f) _faceTarget = _vel.x < 0f ? -1 : 1;
                else if (LookTarget != null)
                {
                    float dx = LookTarget.position.x - transform.position.x;
                    float reach = Key == "npc_blacksmith" ? 2.7f : 6f;
                    if (Mathf.Abs(dx) > 0.35f && Mathf.Abs(dx) < reach && Mathf.Abs(LookTarget.position.y - transform.position.y) < 4.5f) _faceTarget = dx < 0f ? -1 : 1;
                }
            }
            if (_hasBack && _roll < 0f)
            {
                Vector2 look = Aiming ? AimDir : _vel.sqrMagnitude > 0.6f ? _vel : Vector2.down;
                float rise = Mathf.Atan2(look.y, Mathf.Abs(look.x)) * Mathf.Rad2Deg;
                if (rise > 44f) TurnBack(true);
                else if (rise < 33f) TurnBack(false);
            }
            float before = _face;
            _face = Mathf.MoveTowards(Spring.Damp(_face, _faceTarget, 20f, dt), _faceTarget, dt * 1.5f);
            if (before * _face < 0f) _squash.V += 1.1f; // 转身时轻微弹起
        }

        private void TickLocomotion(float dt)
        {
            float mw = _moveW, dist = _vel.magnitude;
            float vxL = Mathf.Clamp(_vel.x * _faceTarget / RefSpeed, -1.3f, 1.3f);
            float vyL = Mathf.Clamp(_vel.y / RefSpeed, -1.3f, 1.3f);
            float back = vxL < -0.15f ? -1f : 1f; // 倒着走时步态反放

            float old = _phase;
            _phase += dist * _gait.Stride * back * dt;
            float s = Mathf.Sin(_phase), c = Mathf.Cos(_phase);
            if (mw > 0.35f && _roll < 0f && Mathf.FloorToInt(old / Mathf.PI) != Mathf.FloorToInt(_phase / Mathf.PI)) Footstep();

            float sway = Mathf.Lerp(0.45f, 1f, Mathf.Abs(vxL)); // 竖直走时腿摆小一点，抬高一点
            if (_legF != null)
            {
                _legF.Ang += s * _gait.Swing * mw * sway;
                _legB.Ang -= s * _gait.Swing * mw * sway;
                float lift = Mathf.Lerp(0.11f, 0.075f, Mathf.Abs(vxL)) * mw;
                _legF.Pos.y += Mathf.Max(0f, c * back) * lift;
                _legB.Pos.y += Mathf.Max(0f, -c * back) * lift;
            }

            float breathe = Mathf.Sin(_time * 2.1f);
            float bob = (Mathf.Abs(c) - 0.45f) * _gait.Bob * mw;
            float lean = _leanSp.Step(-vxL * _gait.Lean, 240f, 20f, dt);
            float bodyY = _bobSp.Step(bob, 900f, 42f, dt);

            _pTorso.Pos.y += bodyY + breathe * 0.007f * (1f - mw);
            _pTorso.Ang += lean + s * 2.6f * mw;
            _pTorso.Scale = new Vector2(1f - breathe * 0.008f * (1f - mw), 1f + breathe * 0.016f * (1f - mw));
            if (_skirt != null) { _skirt.Pos.y += bodyY * 0.8f; _skirt.Ang += lean * 0.5f; }

            // 头比身体慢半拍，并朝瞄准方向微微抬低
            float pitch = Aiming ? Mathf.Clamp(Mathf.Atan2(AimDir.y, Mathf.Abs(AimDir.x) + 0.35f) * Mathf.Rad2Deg, -70f, 70f) * 0.17f : 0f;
            _pHead.Pos.y += _headLag.Step(-bodyY * 0.6f + Mathf.Sin(_time * 2.1f - 0.7f) * 0.007f * (1f - mw), 300f, 18f, dt);
            _pHead.Ang += -lean * 0.65f - s * 1.4f * mw + pitch;
            if (Talking) _pHead.Ang += Mathf.Sin(_time * 9f) * 1.6f + Mathf.Sin(_time * 5.3f) * 1.4f;
        }

        private void Footstep()
        {
            _stepSide = 1 - _stepSide;
            Vector2 foot = (Vector2)transform.position + new Vector2((_stepSide == 0 ? 0.08f : -0.08f) * _faceTarget, 0.02f);
            ParticleField.Dust(foot, -_vel, Key == "hero_5" ? 4 : 2, 50f, 0.9f, new Color(0.42f, 0.38f, 0.40f, 0.75f), Key == "hero_5" ? 0.13f : 0.09f);
        }

        private void TickDangles(float dt)
        {
            float vxL = _vel.x * _faceTarget / RefSpeed, vyL = _vel.y / RefSpeed, wind = 1f + _moveW * 1.6f;
            // 腾空时往下带的气流把头发、披风往上掀
            float air = _roll >= 0f ? 1.6f : 0f;
            foreach (Part p in _parts)
            {
                if (!p.D.Any) continue;
                float target = p.D.Idle * (1f - _moveW) + p.D.Vx * (vxL + air) + p.D.Vy * vyL
                             + Mathf.Sin(_time * p.D.Freq * (1f + _moveW * 1.5f) + p.Order) * p.D.Flutter * wind;
                p.Sway.Step(target, p.D.K, p.D.C, dt);
                p.Sway.X = Mathf.Clamp(p.Sway.X, -75f, 75f);
            }
        }

        private void TickBlink(float dt)
        {
            bool act = _act != null && (Firing || Angry || _actHold || _roll >= 0f);
            if (_act != null && _act.T.gameObject.activeSelf != act) _act.T.gameObject.SetActive(act);
            _blink -= dt;
            if (_map.TryGetValue("eyes", out Part eyes)) // 机兵没有眼皮，用熄灯代替眨眼
            {
                bool on = _blink > 0.1f || act;
                if (eyes.T.gameObject.activeSelf != on) eyes.T.gameObject.SetActive(on);
            }
            else if (_lid != null)
            {
                bool shut = _blink < 0.12f && !act;
                if (_lid.T.gameObject.activeSelf != shut) _lid.T.gameObject.SetActive(shut);
            }
            if (_blink <= 0f) _blink = Random.value < 0.18f ? 0.28f : Random.Range(1.8f, 4.6f); // 偶尔连眨两下
        }

        private void TickWhite()
        {
            _whiteTimer -= GameFeel.RealDt;
            bool want = _whiteTimer > 0f;
            if (want == _white) return;
            _white = want;
            foreach (Part p in _parts)
            {
                p.Fill.sharedMaterial = want ? GameFeel.Solid : p.Mat;
                p.Fill.color = want ? Color.white : TintColor;
            }
        }

        private void ApplyTint()
        {
            _shownTint = TintColor;
            if (_white) return;
            foreach (Part p in _parts) { p.Fill.color = TintColor; p.Line.color = new Color(1f, 1f, 1f, TintColor.a); }
            if (_gunSr != null) _gunSr.color = TintColor;
        }

        // ---------------------------------------------------------------- 翻滚：真的蜷身翻一圈
        private void TickRoll(float dt)
        {
            if (_roll < 0f)
            {
                _spin.localRotation = Quaternion.identity;
                return;
            }
            float p = _roll;
            float tuck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.20f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.96f, p)));
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.90f, p));
            float dir = Mathf.Abs(_rollDir.x) > 0.15f ? Mathf.Sign(_rollDir.x) : _faceTarget;
            _spin.localRotation = Quaternion.Euler(0f, 0f, -360f * turn * dir);
            JumpHeight = 4f * 0.46f * p * (1f - p);

            _pHead.Pos += new Vector2(0.05f, -0.13f) * tuck;
            _pHead.Ang -= 26f * tuck;
            _pTorso.Ang -= 14f * tuck;
            _pTorso.Pos.y -= 0.03f * tuck;
            if (_legF != null)
            {
                _legF.Ang += 78f * tuck; _legB.Ang += 98f * tuck;
                _legF.Pos += new Vector2(0.03f, 0.09f) * tuck; _legB.Pos += new Vector2(0.02f, 0.11f) * tuck;
            }
            if (_skirt != null) { _skirt.Ang += 30f * tuck; _skirt.Scale.y *= 1f - 0.22f * tuck; }
            _gunHidden = tuck;
        }

        // ---------------------------------------------------------------- 持枪
        private void PoseGun(float dt)
        {
            if (!_gun.gameObject.activeSelf) return;
            float want = Mathf.Atan2(AimDir.y, AimDir.x * _faceTarget) * Mathf.Rad2Deg; // 身体已镜像，枪始终在“朝右”的空间里
            _gunAng = Mathf.LerpAngle(want, _gunAng, Mathf.Exp(-34f * dt));
            if (!_gunUp && want > 42f) _gunUp = true;
            else if (_gunUp && want < 32f) _gunUp = false;

            float reload = 0f, reloadDip = 0f;
            if (Reload >= 0f)
            {
                reload = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, Reload)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, Reload)));
                reloadDip = Mathf.Sin(Reload * 26f) * 2.4f * reload;
            }
            float kick = Mathf.Clamp(_kickX.Step(0f, 520f, 27f, dt), -0.20f, 0.06f);
            float rise = Mathf.Clamp(_kickA.Step(0f, 330f, 21f, dt), -60f, 38f);
            float swing = _gunSwing.Step(0f, 210f, 20f, dt);
            _gunScale = Spring.Damp(_gunScale, 1f, 18f, dt);

            float ang = _gunAng + rise + swing + reload * 34f + reloadDip;
            Vector2 d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
            Vector2 aim = new Vector2(Mathf.Cos(_gunAng * Mathf.Deg2Rad), Mathf.Sin(_gunAng * Mathf.Deg2Rad));
            // 手臂前伸是个扁椭圆：平举伸得远，朝上朝下收得近
            Vector2 chest = new Vector2(0.03f + 0.05f * Mathf.Abs(aim.y), 0.53f);
            Vector2 grip = chest + new Vector2(aim.x * _hold.Reach, aim.y * (_hold.Reach + 0.02f)) + d * kick;
            grip.y += _hips.localPosition.y + _pTorso.Pos.y * 0.85f + Mathf.Sin(_time * 2.1f - 0.5f) * 0.008f * (1f - _moveW) - Mathf.Abs(Mathf.Sin(_phase)) * 0.022f * _moveW;
            grip.x += Mathf.Sin(_phase) * 0.018f * _moveW;
            grip -= new Vector2(-aim.y, aim.x) * (_muzzleLocal.y * WeaponScale * 0.72f); // 枪管贴着瞄准线，握把自然落到腰侧
            grip += new Vector2(-0.07f, -0.05f) * reload;

            if (_gunHidden > 0f) // 翻滚时把枪抱在怀里一起转
            {
                grip = Vector2.Lerp(grip, new Vector2(0.10f, 0.42f), _gunHidden);
                ang = Mathf.LerpAngle(ang, -62f, _gunHidden);
            }
            _gun.localPosition = grip;
            _gun.localRotation = Quaternion.Euler(0f, 0f, ang);
            float sc = _gunScale * WeaponScale * (1f - 0.18f * _gunHidden);
            _gun.localScale = new Vector3(sc, sc, 1f);
            _gunSr.sortingOrder = Back ? 28 : _gunUp || _gunHidden > 0.4f ? 34 : 88; // 背对镜头时，枪在身体前面，也就是画面里的后面
        }

        private void PoseArms(float dt)
        {
            bool armed = _gun.gameObject.activeSelf;
            _draw = Spring.Damp(_draw, 0f, 7f, dt);
            float s = Mathf.Sin(_phase) * _moveW, idle = Mathf.Sin(_time * 2.1f - 0.9f) * 0.012f;
            Vector2 shF = _uF.Rest, shB = _uB.Rest;
            Vector2 handF, handB; // 躯干局部坐标
            bool foreFront = false;

            if (armed)
            {
                handF = _torso.InverseTransformPoint(_gun.position);
                if (_hold.TwoHanded)
                {
                    handB = _torso.InverseTransformPoint(_gun.TransformPoint(_foreLocal));
                    foreFront = true;
                    if (_hold.Bow) // 弓：远侧手握弓臂，近侧手拉弦；射出后手随弦弹开，再慢慢拉满
                    {
                        Vector2 riser = handF;
                        handF = _torso.InverseTransformPoint(_gun.TransformPoint(_foreLocal + Vector2.right * (_draw * 0.26f)));
                        handB = riser;
                    }
                    if (Reload >= 0f) // 换弹：左手从护木挪到腰间取弹，再拍回去
                    {
                        float k = Mathf.Sin(Mathf.Clamp01(Reload) * Mathf.PI);
                        handB = Vector2.Lerp(handB, new Vector2(0.12f, 0.02f), Mathf.Clamp01(k * 1.4f));
                    }
                }
                else handB = shB + new Vector2(0.05f + s * -0.10f, -0.33f + idle);
            }
            else
            {
                handF = shF + new Vector2(0.06f + s * 0.17f, -0.37f + Mathf.Abs(s) * 0.05f + idle) + ArmOffsetF;
                handB = shB + new Vector2(0.03f - s * 0.17f, -0.37f + Mathf.Abs(s) * 0.05f + idle) + ArmOffsetB;
            }
            if (_gunHidden > 0f)
            {
                handF = Vector2.Lerp(handF, new Vector2(0.16f, -0.02f), _gunHidden);
                handB = Vector2.Lerp(handB, new Vector2(0.20f, 0.04f), _gunHidden);
            }

            Reach(_uF, _fF, handF);
            Reach(_uB, _fB, handB);

            bool up = armed && _gunUp;
            _uF.Fill.sortingOrder = Back ? 30 : up ? 36 : 104; _fF.Fill.sortingOrder = Back ? 29 : up ? 37 : 108;
            _uF.Line.sortingOrder = _fF.Line.sortingOrder = Back ? 27 : up ? 35 : 103;
            bool front = foreFront && !up && !Back && _gunHidden < 0.4f;
            _fB.Fill.sortingOrder = front ? 86 : 12;
            _fB.Line.sortingOrder = front ? 85 : -390;
        }

        /// <summary>没拿武器时，个性动作可以把手从自然下垂的位置挪开。</summary>
        private Vector2 ArmOffsetF, ArmOffsetB;
        private float _draw;

        /// <summary>两段手臂的反向运动学：给定手的位置，算出肩和肘的角度，肘部朝下弯。</summary>
        private static void Reach(Part upper, Part fore, Vector2 hand)
        {
            Vector2 to = hand - upper.Rest;
            float l1 = upper.Len, l2 = fore.Len, d = Mathf.Max(0.02f, to.magnitude);
            float stretch = Mathf.Clamp(d / ((l1 + l2) * 0.995f), 1f, 1.4f);
            float a = l1 * stretch, b = l2 * stretch;
            float baseAng = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float up = baseAng - Mathf.Acos(cos) * Mathf.Rad2Deg;
            Vector2 elbow = upper.Rest + new Vector2(Mathf.Cos(up * Mathf.Deg2Rad), Mathf.Sin(up * Mathf.Deg2Rad)) * a;
            float fw = Mathf.Atan2(hand.y - elbow.y, hand.x - elbow.x) * Mathf.Rad2Deg;
            upper.T.localPosition = upper.Rest;
            upper.T.localRotation = Quaternion.Euler(0f, 0f, up);
            upper.T.localScale = new Vector3(stretch, 1f, 1f);
            fore.T.localPosition = new Vector3(l1, 0f, 0f);
            fore.T.localRotation = Quaternion.Euler(0f, 0f, fw - up);
        }

        // ---------------------------------------------------------------- 每个人自己的小动作
        private float Beat(float period) => Mathf.Repeat(_time - _seed, period) / period;
        private static float Bump(float t, float a, float b) => t <= a || t >= b ? 0f : Mathf.Sin((t - a) / (b - a) * Mathf.PI);
        private static float Hold(float t, float a, float b, float c, float d) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c, d, t)));
        private Part P(string n) => _map.TryGetValue(n, out Part p) ? p : null;

        /// <summary>周期动作走过 at 这一刻时返回 true，只触发一次，用来配火星和白气。</summary>
        private bool Crossed(float period, float at)
        {
            float now = Beat(period), prev = Mathf.Repeat(_time - _lastDt - _seed, period) / period;
            return prev < at && now >= at;
        }

        private void TickPersona(float dt, float w)
        {
            ArmOffsetF = ArmOffsetB = Vector2.zero;
            float t;
            switch (Key)
            {
                case "hero_0": // 烬川：站不住，左右换重心；每隔几秒活动一下黄铜肩膀，喷一口余烬
                    t = Beat(5.2f);
                    _pTorso.Pos.x += Mathf.Sin(_time * 1.2f) * 0.012f * w;
                    _pTorso.Ang += Mathf.Sin(_time * 1.2f) * 1.2f * w;
                    float roll = Bump(t, 0.62f, 0.82f);
                    P("pad").Ang += roll * 26f * w; P("pad").Pos.y += roll * 0.045f * w;
                    _pHead.Ang -= roll * 7f * w;
                    ArmOffsetF = new Vector2(0.05f, 0.09f) * roll * w;
                    if (Crossed(5.2f, 0.72f)) for (int i = 0; i < 5; i++) ParticleField.Mote(P("pad").T.position, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.5f, 1.2f)), new Color(1f, 0.6f, 0.22f), 0.06f, Random.Range(0.4f, 0.9f));
                    break;

                case "hero_1": // 璇玑：几乎不落地，长发像在水里；星冠轻轻明灭
                    float drift = Mathf.Sin(_time * 1.35f);
                    _hipsLift = (0.030f + drift * 0.022f) * w;
                    _pHead.Ang += Mathf.Sin(_time * 0.8f) * 2.2f * w;
                    P("top").Scale = Vector2.one * (1f + Mathf.Sin(_time * 3.1f) * 0.035f * w);
                    t = Beat(2.6f);
                    ArmOffsetF = new Vector2(0.10f + drift * 0.02f, 0.10f + drift * 0.03f) * w;
                    if (Crossed(2.6f, 0.5f)) ParticleField.Mote((Vector2)_head.position + Random.insideUnitCircle * 0.45f + Vector2.up * 0.2f, new Vector2(0f, 0.25f), new Color(0.95f, 0.88f, 0.62f), 0.07f, 1.1f);
                    break;

                case "hero_2": // 商羽：脚尖打着拍子，头跟着点，停不下来
                    t = Beat(0.62f);
                    float tap = Bump(t, 0f, 0.42f);
                    _legF.Ang += tap * 13f * w; _legF.Pos.y += tap * 0.018f * w;
                    _pHead.Ang -= Bump(t, 0.05f, 0.6f) * 4.6f * w;
                    _pTorso.Ang += Mathf.Sin(_time * Mathf.PI / 0.62f) * 1.5f * w;
                    ArmOffsetF = new Vector2(0.09f, 0.06f + tap * 0.03f) * w;
                    break;

                case "hero_4": // 白芷：踮脚看药瓶，扶眼镜；呼出一口白气
                    t = Beat(6.4f);
                    float push = Hold(t, 0.52f, 0.58f, 0.66f, 0.72f);
                    ArmOffsetF = new Vector2(0.17f, 0.52f) * push * w;
                    _pHead.Ang += (Mathf.Sin(_time * 0.9f) * 1.8f - push * 5f) * w;
                    _pTorso.Pos.y += Bump(t, 0.1f, 0.3f) * 0.022f * w;
                    if (push > 0.7f) _actHold = true;
                    if (Crossed(6.4f, 0.36f)) for (int i = 0; i < 4; i++) ParticleField.Mote(_head.TransformPoint(new Vector3(0.24f, 0.10f, 0f)), new Vector2(_faceTarget * Random.Range(0.25f, 0.6f), Random.Range(0.05f, 0.3f)), new Color(0.78f, 0.92f, 0.98f, 0.8f), 0.085f, Random.Range(0.5f, 0.9f));
                    break;

                case "hero_5": // 零号：伺服电机，一格一格地转头；肩上的花在晃，胸口的炉随呼吸亮暗
                    float scan = Mathf.Round(Mathf.Sin(_time * 0.55f) * 3f) / 3f;
                    _servo = Mathf.MoveTowards(_servo, scan, dt * 4f);
                    _pHead.Ang += _servo * 6f * w;
                    _pHead.Pos.x += _servo * 0.022f * w;
                    P("core").Scale = Vector2.one * (1f + Mathf.Sin(_time * 2.4f) * 0.11f);
                    t = Beat(4.4f);
                    if (Crossed(4.4f, 0.8f)) { _squash.V -= 0.5f; ParticleField.Dust((Vector2)_torso.position, new Vector2(-_faceTarget, 0.4f), 5, 20f, 1.3f, new Color(0.75f, 0.82f, 0.80f, 0.7f), 0.10f); }
                    ArmOffsetF = new Vector2(0f, Mathf.Round(Mathf.Sin(_time * 1.4f) * 2f) * 0.008f) * w;
                    break;

                case "npc_blacksmith": // 赤锤婆婆：抡锤打铁，四下一组，打完歇口气
                    t = Beat(6.6f);
                    float swing = 0f; int blow = -1;
                    bool guest = LookTarget != null && Near(2.7f); // 有客人就收锤，转身说话
                    if (!guest) { _faceTarget = Home; w = 1f; }
                    for (int i = 0; i < 4 && !guest; i++)
                    {
                        float a = 0.04f + i * 0.16f;
                        if (t < a || t > a + 0.16f) continue;
                        float u = (t - a) / 0.16f;
                        swing = u < 0.62f ? Mathf.SmoothStep(0f, 1f, u / 0.62f) * 24f : (u < 0.74f ? Mathf.Lerp(24f, -58f, (u - 0.62f) / 0.12f) : Mathf.SmoothStep(-58f, 0f, (u - 0.74f) / 0.26f));
                        blow = i;
                    }
                    P("armF").Ang += swing;
                    _pTorso.Ang += -swing * 0.10f; _pHead.Ang += swing * 0.05f;
                    P("armB").Ang += Mathf.Max(0f, -swing) * 0.05f;
                    if (blow >= 0 && Crossed(6.6f, 0.04f + blow * 0.16f + 0.118f))
                    {
                        _squash.V -= 1.9f;
                        Vector2 at = _body.TransformPoint(new Vector3(0.62f, 0.46f, 0f));
                        ParticleField.Sparks(at, Vector2.up, 9, 80f, 4.4f, new Color(1f, 0.62f, 0.2f), 0.05f, 0.32f);
                        AtmosphereController.Flash(at, new Color(1f, 0.6f, 0.25f), 2.6f, 0.9f, 0.14f);
                    }
                    float wipe = Hold(t, 0.72f, 0.78f, 0.86f, 0.93f);
                    P("armF").Ang += wipe * 30f; _pHead.Ang -= wipe * 6f;
                    break;

                case "npc_chronicler": // 司马烬：手指沿竹简逐字摸读，读到要紧处天眼亮一下
                    t = Beat(5.4f);
                    float read = t < 0.78f ? t / 0.78f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.78f) / 0.22f);
                    P("armF").Pos.x += read * 0.17f; P("armF").Pos.y -= read * 0.02f; P("armF").Ang += read * 6f;
                    _pHead.Ang += Mathf.Lerp(3f, -5f, read) + Mathf.Sin(_time * 0.7f) * 1.5f;
                    P("scroll").Pos.y += Mathf.Sin(_time * 1.4f) * 0.008f;
                    P("sigil").Scale = Vector2.one * (1f + Mathf.Max(0f, Mathf.Sin(_time * 1.8f)) * 0.22f);
                    if (Crossed(5.4f, 0.6f)) for (int i = 0; i < 3; i++) ParticleField.Mote(P("scroll").T.position, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.4f, 0.8f)), new Color(0.45f, 0.92f, 0.95f), 0.055f, Random.Range(0.6f, 1.1f));
                    break;

                case "npc_merchant": // 万宝掌柜：算盘珠子一颗一颗地拨，肚子跟着颤
                    t = Beat(2.8f);
                    int click = Mathf.FloorToInt(t * 9f);
                    P("beads").Pos.x = click < 6 ? (click % 2 == 0 ? 0.022f : -0.022f) : 0f;
                    P("beads").Pos.y = click < 6 ? (click % 3 - 1) * 0.012f : 0f;
                    P("handF").Pos.x = click < 6 ? click * 0.045f : 0f;
                    P("armF").Ang += Mathf.Sin(_time * 2.2f) * 1.4f;
                    _pTorso.Scale = new Vector2(1f + Mathf.Sin(_time * 2.5f) * 0.020f, 1f - Mathf.Sin(_time * 2.5f) * 0.018f);
                    _pHead.Ang += click < 6 ? Mathf.Sin(_time * 6f) * 1.4f : 0f;
                    float laugh = Bump(Beat(9.5f), 0.80f, 0.94f);
                    _pHead.Ang += laugh * 7f; _pTorso.Pos.y += Mathf.Abs(Mathf.Sin(_time * 16f)) * 0.022f * laugh;
                    break;

                case "npc_priestess": // 夜阑：慢，像在水底；紫焰跳动，杯中酒一晃
                    float slow = Mathf.Sin(_time * 0.9f);
                    _hipsLift = 0.016f + slow * 0.014f;
                    Part fl = P("flame");
                    fl.Scale = new Vector2(1f + Mathf.Sin(_time * 11f) * 0.07f, 1f + Mathf.Sin(_time * 8.3f + 1f) * 0.13f);
                    fl.Ang += Mathf.Sin(_time * 6.1f) * 5f;
                    P("armB").Ang += slow * 1.8f;
                    float offer = Hold(Beat(8f), 0.55f, 0.66f, 0.80f, 0.92f);
                    P("armF").Ang += slow * 2f + offer * 15f; P("armF").Pos.x += offer * 0.05f;
                    _pHead.Ang += slow * 1.6f - offer * 5f;
                    if (Random.value < dt * 3.2f) ParticleField.Mote((Vector2)fl.T.position + Random.insideUnitCircle * 0.08f + Vector2.up * 0.15f, new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.5f, 1f)), new Color(0.80f, 0.52f, 1f), 0.055f, Random.Range(0.5f, 1f));
                    break;

                case "npc_veteran": // 铁叔：重心从一条腿换到另一条，过一阵喝口酒
                    float shift = Mathf.Sin(_time * 0.75f);
                    _pTorso.Pos.x += shift * 0.016f; _pTorso.Ang += shift * 1.4f; _pHead.Ang -= shift * 1.8f;
                    float drink = Hold(Beat(8.6f), 0.60f, 0.68f, 0.80f, 0.88f);
                    P("armF").Ang += drink * 46f; P("armF").Pos += new Vector2(0.01f, 0.05f) * drink;
                    _pHead.Ang += drink * 13f; _pHead.Pos.x -= drink * 0.02f;
                    break;

                case "npc_tinker": // 鲁机：踮脚晃，东张西望，头灯接触不良
                    _pTorso.Pos.y += Mathf.Abs(Mathf.Sin(_time * 3.4f)) * 0.030f;
                    t = Beat(4f);
                    _servo = Mathf.MoveTowards(_servo, t < 0.3f ? 1f : (t < 0.55f ? -1f : 0f), dt * 7f);
                    _pHead.Ang += _servo * 6f; _pHead.Pos.x += _servo * 0.018f;
                    P("armB").Ang += Mathf.Sin(_time * (LookTarget != null && Near(3.2f) ? 11f : 2.6f)) * (Near(3.2f) ? 20f : 5f) + (Near(3.2f) ? 24f : 0f);
                    P("armF").Ang += Mathf.Sin(_time * 3.4f) * 5f;
                    bool lit = Beat(3.3f) < 0.86f || Mathf.Sin(_time * 60f) > 0f;
                    Part lamp = P("lamp");
                    lamp.Fill.color = lit ? TintColor : new Color(0.55f, 0.52f, 0.42f);
                    break;
            }
        }

        private float _hipsLift, _servo, _lastDt;
        private bool _actHold;
        private bool Near(float r) => LookTarget != null && ((Vector2)(LookTarget.position - transform.position)).sqrMagnitude < r * r;
    }
}
