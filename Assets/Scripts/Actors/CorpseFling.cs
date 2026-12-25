using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 重重一击打死的怪整个飞出去：撞上别的怪会把它们撞开，撞墙就散架，飞过破洞就掉下去。
    /// </summary>
    public class CorpseFling : MonoBehaviour
    {
        private const float Drag = 2.6f, MaxTime = 0.62f;
        private static int _live;

        private MobRig _rig;
        private MonsterDefinition _def;
        private RoomController _room;
        private Vector2 _vel;
        private float _t, _spin, _size, _radius, _force, _dust;
        private int _hits;
        private readonly List<EnemyController> _met = new List<EnemyController>(4);

        public static int Flown { get; private set; }
        public static int Bowled { get; private set; }

        public static bool Take(MobRig rig, EnemyController e, Vector2 dir, float speed)
        {
            if (_live >= 6 || e.OwnerRoom == null) return false;
            var go = new GameObject("CorpseFling");
            go.transform.position = e.transform.position;
            go.transform.localScale = e.transform.lossyScale;
            go.AddComponent<SortingGroup>().sortingOrder = SortingOrders.ActorBase + 4;
            var c = go.AddComponent<CorpseFling>();
            c._rig = rig;
            c._def = e.Definition;
            c._room = e.OwnerRoom;
            c._vel = dir * speed;
            c._spin = (dir.x < 0f ? 1f : -1f) * Random.Range(380f, 620f);
            c._size = e.transform.lossyScale.x;
            c._radius = e.HitRadius * 0.8f;
            c._force = e.MaxHp * 0.22f;
            rig.Ride(go.transform);
            _live++;
            Flown++;
            return true;
        }

        private void OnDestroy() => _live--;

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.034f);
            if (dt <= 0f) return;
            _t += dt;
            _rig.Dead(_t < 0.06f, Color.Lerp(Color.white, new Color(0.62f, 0.56f, 0.64f), _t * 3f));
            Vector2 at = transform.position, step = _vel * dt;
            int cuts = Mathf.Max(1, Mathf.CeilToInt(step.magnitude / 0.18f));
            for (int i = 0; i < cuts; i++)
            {
                Vector2 to = at + step / cuts;
                if (_room == null || _room.IsWallAtWorld(to)) { Slam(at); return; }
                at = to;
            }
            transform.position = at;
            transform.Rotate(0f, 0f, _spin * dt);
            _vel *= Mathf.Exp(-Drag * dt);
            if ((_dust -= dt) <= 0f)
            {
                _dust = 0.035f;
                ParticleField.Dust(at + Vector2.down * 0.35f, -_vel, 2, 40f, 1.2f, new Color(0.5f, 0.46f, 0.5f, 0.7f), 0.12f);
            }
            Bowl(at);
            if (enabled && (_t > MaxTime || _vel.sqrMagnitude < 12f)) Land(at);
        }

        private void Bowl(Vector2 at)
        {
            for (int i = EnemyController.ActiveEnemies.Count - 1; i >= 0 && i < EnemyController.ActiveEnemies.Count; i--)
            {
                EnemyController e = EnemyController.ActiveEnemies[i];
                if (e == null || e.IsDead || e.Hidden || _met.Contains(e)) continue;
                float r = e.HitRadius + _radius;
                if (((Vector2)e.transform.position - at).sqrMagnitude > r * r) continue;
                _met.Add(e);
                Bowled++;
                Vector2 dir = Vector2.Lerp(_vel.normalized, ((Vector2)e.transform.position - at).normalized, 0.45f).normalized;
                ParticleField.Sparks((Vector2)e.transform.position - dir * e.HitRadius, dir, 7, 60f, 7f, new Color(1f, 0.92f, 0.7f), 0.07f, 0.2f);
                e.ApplyHit(_force, dir, 9f, PayloadEffect.None, PayloadEffect.None, false);
                _vel *= 0.62f;
                if (++_hits >= 3) { Break(_vel * 0.3f, 1.1f); return; }
            }
        }

        private void Land(Vector2 at)
        {
            if (_room != null && _room.HoleAt(at + Vector2.down * RoomController.FootDrop))
            {
                _rig.Drop(_vel);
                ProceduralAudioManager.Instance?.PlaySfx("mob_fall", 0.6f);
                Destroy(gameObject);
                return;
            }
            Break(_vel * 0.35f, 0.9f);
        }

        /// <summary>拍在墙上：碎得更狠，往回弹。</summary>
        private void Slam(Vector2 at)
        {
            Vector2 n = Vector2.zero;
            if (_room == null || _room.IsWallAtWorld(at + new Vector2(Mathf.Sign(_vel.x) * 0.3f, 0f))) n.x = -Mathf.Sign(_vel.x);
            if (_room == null || _room.IsWallAtWorld(at + new Vector2(0f, Mathf.Sign(_vel.y) * 0.3f))) n.y = -Mathf.Sign(_vel.y);
            if (n == Vector2.zero) n = -_vel.normalized;
            float hard = Mathf.Clamp01(_vel.magnitude / 13f);
            ParticleField.Chunks(at, n, 8, 70f, 4.6f, _def.BodyColor, Color.Lerp(_def.BodyColor, Color.black, 0.55f), 0.14f, 0.5f, 1.4f, 3f);
            ParticleField.Dust(at, n, 7, 80f, 2.6f, new Color(0.6f, 0.55f, 0.55f, 0.85f), 0.16f);
            CameraRig2D.Instance?.Kick(-n, 0.06f + 0.08f * hard);
            Break(n * (2.2f + 2f * hard), 1.35f);
        }

        private void Break(Vector2 push, float power)
        {
            ProceduralAudioManager.Instance?.PlayDeath(_def, 0.5f);
            ParticleField.Chunks(transform.position, push, 6, 90f, 4f, _def.BodyColor, _def.EyeOrCoreColor, 0.12f, 0.4f, 1.3f, 3.2f);
            MobStuff.Mark(_def, (Vector2)transform.position + Vector2.down * 0.3f, _size);
            _rig.Shatter(push, power);
            enabled = false;
            Destroy(gameObject);
        }
    }
}
