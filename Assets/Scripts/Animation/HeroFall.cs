using UnityEngine;
using UnityEngine.Rendering;

namespace CrucibleOfEchoes
{
    /// <summary>主角倒下：人向后仰倒、枪脱手落地，随后身上的余烬慢慢飘走。下一趟开始时自行消失。</summary>
    public class HeroFall : MonoBehaviour
    {
        private ActorRig _rig;
        private Transform _gun;
        private Vector3 _from;
        private Vector2 _gunV;
        private float _face, _t, _floor, _gunSpin, _spark;
        private bool _landed, _gunLanded;
        private Color _ember;

        public static void Play(ActorRig rig, Transform gun, float face, Color ember)
        {
            var go = new GameObject("HeroFall");
            go.transform.position = rig.transform.position;
            go.AddComponent<SortingGroup>().sortingOrder = SortingOrders.ActorBase + 2;
            rig.transform.SetParent(go.transform, true);
            var f = go.AddComponent<HeroFall>();
            f._rig = rig;
            f._face = face;
            f._from = rig.transform.position;
            f._floor = rig.transform.position.y;
            f._ember = ember;
            if (gun != null && gun.gameObject.activeSelf)
            {
                gun.SetParent(go.transform, true);
                f._gun = gun;
                f._gunV = new Vector2(face * 2.6f, 6.4f);
                f._gunSpin = -face * 620f;
            }
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.AppScreenState.RunDefeat) { Destroy(gameObject); return; }
            float dt = Mathf.Min(GameFeel.RealDt, 0.05f);
            _t += dt;

            // 第一段抛起后仰，第二段落地小弹
            float a = Mathf.Clamp01((_t - 0.10f) / 0.50f), b = Mathf.Clamp01((_t - 0.60f) / 0.22f);
            float x = -_face * (0.95f * (1f - (1f - a) * (1f - a)) + 0.16f * b);
            float y = 4f * a * (1f - a) * 0.75f + 4f * b * (1f - b) * 0.15f + 0.16f * a;
            _rig.transform.position = _from + new Vector3(x, y, 0f);
            _rig.transform.localRotation = Quaternion.Euler(0f, 0f, _face * (88f * a * a * (3f - 2f * a) - 7f * 4f * b * (1f - b)));

            if (a >= 1f && !_landed)
            {
                _landed = true;
                CameraRig2D.Instance?.AddShake(0.30f);
                ParticleField.Dust(_from + new Vector3(-_face * 1.4f, 0f, 0f), Vector2.up, 14, 80f, 2.4f, new Color(0.62f, 0.56f, 0.60f, 0.7f), 0.20f);
                ProceduralAudioManager.Instance?.PlaySfx("player_hurt", 0.5f, 0.6f);
            }

            if (_gun != null && !_gunLanded && _t > 0.08f)
            {
                _gunV.y -= 22f * dt;
                _gun.position += (Vector3)(_gunV * dt);
                _gun.Rotate(0f, 0f, _gunSpin * dt);
                if (_gun.position.y <= _floor && _gunV.y < 0f)
                {
                    _gunV = new Vector2(_gunV.x * 0.4f, -_gunV.y * 0.32f);
                    _gunSpin *= 0.35f;
                    if (_gunV.y < 0.9f) { _gunLanded = true; _gun.rotation = Quaternion.Euler(0f, 0f, _face > 0f ? -8f : 188f); }
                }
            }

            _rig.Dim(_t < 0.09f, Color.Lerp(Color.white, new Color(0.34f, 0.30f, 0.44f), Mathf.Clamp01((_t - 0.9f) / 1.3f)));
            if (_t < 0.9f) return;
            _spark -= dt;
            if (_spark > 0f) return;
            _spark = _t < 4f ? 0.045f : 0.16f;
            Vector2 at = (Vector2)_from + new Vector2(-_face * Random.Range(0.4f, 1.9f), Random.Range(0.1f, 0.5f));
            ParticleField.Mote(at, new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.9f, 2.2f)), Color.Lerp(_ember, new Color(1f, 0.72f, 0.3f), Random.value), Random.Range(0.05f, 0.12f), Random.Range(0.9f, 1.8f));
        }
    }
}
