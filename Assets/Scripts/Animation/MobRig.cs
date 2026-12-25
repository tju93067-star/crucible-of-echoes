using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 怪物的分件骨架：手脚头各动各的，端枪的瞄着你，箱子张嘴，图腾点头。整个身子的起伏和受击仍由 CreatureMotion 管。
    /// 每层十二只共用一张图集，编号就是层数和职能位。
    /// </summary>
    public class MobRig
    {
        [Serializable] private class Pack { public PartRig.RigData[] rigs; }

        private static readonly Dictionary<int, PartRig.Art[]> Cache = new Dictionary<int, PartRig.Art[]>();
        private static readonly Dictionary<int, Sprite> Icons = new Dictionary<int, Sprite>();

        private const float FootY = -0.56f;

        private readonly PartRig _rig;
        private readonly Transform _node;
        private Transform _owner;
        private readonly SortingGroup _group;
        private readonly bool _elite;
        private readonly float _seed;
        private float _time, _walk, _face = 1f, _want = 1f;
        private Vector2 _prev, _vel, _look;

        public float Windup;
        /// <summary>精英描边的颜色，跟着纹章走。</summary>
        public Color Tone = new Color(1f, 0.72f, 0.20f);

        public static Sprite Icon(MonsterDefinition def)
        {
            if (Icons.TryGetValue(def.Id, out Sprite s) && s != null) return s;
            var tex = Resources.Load<Texture2D>($"Rigs/mobs_{(int)def.Chamber}_icon");
            if (tex == null) return null;
            return Icons[def.Id] = Sprite.Create(tex, new Rect((def.Id - 1) % 12 * 192, 0, 192, 192), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static PartRig.Art Load(MonsterDefinition def)
        {
            int c = (int)def.Chamber, slot = (def.Id - 1) % 12;
            if (!Cache.TryGetValue(c, out PartRig.Art[] set) || set[0].Fill[0] == null)
            {
                var tex = Resources.Load<Texture2D>($"Rigs/mobs_{c}");
                var json = Resources.Load<TextAsset>($"Rigs/mobs_{c}");
                if (tex == null || json == null) return null;
                Pack p = JsonUtility.FromJson<Pack>(json.text);
                set = new PartRig.Art[p.rigs.Length];
                for (int i = 0; i < set.Length; i++) set[i] = PartRig.Cut(tex, p.rigs[i]);
                Cache[c] = set;
            }
            return set[slot];
        }

        public static MobRig Create(Transform owner, Transform body, MonsterDefinition def, bool elite)
        {
            PartRig.Art art = Load(def);
            return art != null ? new MobRig(owner, body, art, elite) : null;
        }

        private MobRig(Transform owner, Transform body, PartRig.Art art, bool elite)
        {
            _owner = owner;
            _elite = elite;
            _node = PartRig.Node("Rig", body, new Vector2(0f, FootY));
            _group = _node.gameObject.AddComponent<SortingGroup>();
            _rig = new PartRig(_node, art);
            if (elite) _rig.GlowOutline();
            _seed = UnityEngine.Random.value * 20f;
            _time = _seed;
            _prev = owner.position;
            Tick(0.001f, false, Color.white, false);
        }

        public void Release() => _rig.Release();
        public void Hit(float strength) => _rig.Jolt(strength);

        public void Tick(float dt, bool white, Color tint, bool stunned)
        {
            _rig.Paint(white, tint);
            if (_elite) _rig.OutlineColor(Color.Lerp(Tone, Color.white, 0.22f + 0.22f * Mathf.Sin(Time.time * 5f)));
            if (dt <= 0f) return;
            if (!stunned) _time += dt;
            Vector2 pos = _owner.position, v = (pos - _prev) / dt;
            _prev = pos;
            if (v.sqrMagnitude > 400f) v = Vector2.zero;
            _vel = Spring.Damp(_vel, v, 14f, dt);
            float move = Mathf.Clamp01(_vel.magnitude / 1.4f);
            _walk += dt * (3.5f + _vel.magnitude * 2.4f) * move;

            Vector2 to = PlayerController.Instance != null ? (Vector2)PlayerController.Instance.transform.position - pos : Vector2.right;
            if (Mathf.Abs(to.x) > 0.25f) _want = Mathf.Sign(to.x);
            _face = Mathf.MoveTowards(_face, _want, dt * 11f);
            _look = Spring.Damp(_look, to.sqrMagnitude > 0.01f ? to.normalized : Vector2.right, 10f, dt);

            _node.localScale = new Vector3(Mathf.Sign(_face) * Mathf.Max(0.3f, Mathf.Abs(_face)), 1f, 1f);
            // 站得靠下的挡在前面
            bool front = PlayerController.Instance != null && pos.y < PlayerController.Instance.transform.position.y - 0.02f;
            _group.sortingOrder = SortingOrders.ActorBase + (front ? 2 : -3);
            _node.position = new Vector3(_node.position.x, _node.position.y, pos.y * 0.01f);

            _rig.Tick(new PartRig.Frame
            {
                T = _time, Time = _time, Seed = _seed, Walk = _walk, Move = move, Vx = _vel.x * Mathf.Sign(_face), Vy = _vel.y,
                Windup = Windup, CanFlip = true, Look = _look * 0.7f
            }, dt);
        }

        /// <summary>整具身子交给别的物体带着走，比如被打飞。</summary>
        public void Ride(Transform holder)
        {
            _owner = holder;
            _node.SetParent(holder, true);
            _group.sortingOrder = 0;
        }

        public void Dead(bool white, Color tint) => _rig.Paint(white, tint);

        /// <summary>掉进破洞，整个人沉到地板下面。</summary>
        public void Drop(Vector2 push)
        {
            _rig.Paint(false, Color.white);
            Plunge.Take(_node, push, c => _rig.Paint(false, c));
        }

        /// <summary>倒下：朝子弹去的方向散成零件。</summary>
        public void Shatter(Vector2 push, float power)
        {
            var go = new GameObject("MobRemains");
            go.transform.position = _owner.position;
            go.AddComponent<SortingGroup>().sortingOrder = SortingOrders.ActorBase - 6;
            float scale = _owner.lossyScale.y;
            _rig.Paint(true, Color.white);
            _rig.Break(go.transform, _owner.position, _owner.position.y + FootY * scale, push, power);
            go.AddComponent<MobRemains>().Rig = _rig;
        }
    }

    public class MobRemains : MonoBehaviour
    {
        public PartRig Rig;
        private float _age;

        private void Update()
        {
            _age += GameFeel.RealDt * 0.2f + Time.deltaTime * 0.8f; // 顿帧里也慢慢走
            Rig.Paint(_age < 0.05f, Color.Lerp(Color.white, new Color(0.55f, 0.5f, 0.58f), (_age - 0.4f) * 1.5f));
            Rig.TickBreak(_age, 1.5f, Mathf.Min(Time.deltaTime, 0.05f));
            if (_age > 1.5f) Destroy(gameObject);
        }
    }
}
