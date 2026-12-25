using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 怪登场：先在地上画一笔圈，画满了才从里面出来，看得见也来得及躲。出来的样子看它是什么做的：
    /// 铁和石头从上面砸下来，活物从地里钻出来，纸翻着面展开，冰和玻璃长出来，灵体飘下来。
    /// </summary>
    public class MobEntrance
    {
        private const float Show = 0.42f;

        private readonly EnemyController _mob;
        private readonly Transform _vis, _shadow;
        private readonly SpriteRenderer _ring;
        private readonly Sprite[] _art;
        private readonly char _stuff;
        private readonly float _wait, _size;
        private readonly bool _elite;
        private Color _tone;
        private float _t;
        private bool _out, _landed;

        /// <summary>还没露面：打不着，也不会被瞄上。</summary>
        public bool Hidden => _t < _wait;

        public MobEntrance(EnemyController mob, Transform vis, float wait)
        {
            _mob = mob;
            _vis = vis;
            _wait = wait;
            _elite = mob.IsElite;
            _stuff = MobStuff.Of(mob.Definition);
            _size = mob.transform.lossyScale.x;
            _shadow = mob.transform.Find("MobShadow");
            _art = ShotArt.Get("enso");
            _tone = Color.Lerp(Color.Lerp(mob.Definition.EyeOrCoreColor, Color.white, 0.25f), new Color(1f, 0.42f, 0.44f), 0.45f);
            _ring = new GameObject("Enso").AddComponent<SpriteRenderer>();
            _ring.sprite = _art[0];
            _ring.sortingOrder = SortingOrders.Shadow - 1;
            _ring.transform.position = mob.transform.position + Vector3.down * 0.5f * _size;
            _ring.transform.localScale = Vector3.one * (_size * (_elite ? 1.35f : 1.05f));
            _ring.flipX = Random.value < 0.5f;
            _vis.gameObject.SetActive(false);
            if (_shadow != null) _shadow.gameObject.SetActive(false);
        }

        /// <summary>登场走一帧，走完返回 true。</summary>
        public bool Tick(float dt)
        {
            _t += dt;
            float k = Mathf.Clamp01(_t / _wait);
            _ring.sprite = _art[Mathf.Min(_art.Length - 1, (int)(k * _art.Length))];
            float fade = Mathf.Clamp01((_t - _wait) / 0.34f);
            _ring.color = new Color(_tone.r, _tone.g, _tone.b, 0.85f * (1f - fade));
            _ring.transform.localScale = Vector3.one * (_size * (_elite ? 1.35f : 1.05f) * (1f + 0.35f * fade));
            if (!Hidden && !_out) Emerge();
            if (_t < _wait + Show) return false;
            Finish();
            return true;
        }

        public void Finish()
        {
            if (!_out) Emerge();
            _t = _wait + Show;
            Pose();
            if (_ring != null) Object.Destroy(_ring.gameObject);
        }

        private bool Heavy => _stuff == 'M' || _stuff == 'S' || _stuff == 'W';

        private void Emerge()
        {
            _out = true;
            _vis.gameObject.SetActive(true);
            if (_shadow != null) _shadow.gameObject.SetActive(true);
            if (!Heavy) Thump();
        }

        /// <summary>落地或破土的那一下。</summary>
        private void Thump()
        {
            _landed = true;
            Vector2 foot = _mob.transform.position + Vector3.down * 0.5f * _size;
            Color body = _mob.Definition.BodyColor;
            ParticleField.Dust(foot, Vector2.up, _elite ? 12 : 6, 180f, _elite ? 3f : 2f, new Color(0.6f, 0.55f, 0.55f, 0.8f), 0.15f);
            if (_stuff == 'I' || _stuff == 'C' || _stuff == 'E') ParticleField.Sparks(foot, Vector2.up, 8, 80f, 5f, Color.Lerp(_mob.Definition.EyeOrCoreColor, Color.white, 0.5f), 0.06f, 0.3f);
            else if (!Heavy) ParticleField.Chunks(foot + Vector2.up * 0.2f, Vector2.up, 4, 70f, 2.4f, Color.Lerp(body, Color.black, 0.4f), new Color(0.3f, 0.26f, 0.3f), 0.09f, 0.2f, 0.7f, 3.4f);
            if (Heavy) CameraRig2D.Instance?.Kick(Vector2.down, _elite ? 0.09f : 0.03f);
            if (_elite) CameraRig2D.Instance?.AddShake(0.12f);
            ProceduralAudioManager.Instance?.PlayBody(_mob.Definition, _elite ? 0.5f : 0.26f);
        }

        /// <summary>在平常的动作上再叠一层登场的姿势。</summary>
        public void Pose()
        {
            if (Hidden || _vis == null) return;
            float u = Mathf.Clamp01((_t - _wait) / Show), sx = 1f, sy = 1f, x = 0f, y = 0f, rot = 0f;
            float b = u - 1f, back = 1f + 2.7f * b * b * b + 1.7f * b * b;
            switch (_stuff)
            {
                case 'M': case 'S': case 'W':
                    const float fall = 0.42f;
                    if (u < fall) { float f = u / fall; y = 3.4f * (1f - f * f); sy = 1.12f; sx = 0.92f; }
                    else
                    {
                        if (!_landed) Thump();
                        float q = Mathf.Sin((u - fall) / (1f - fall) * Mathf.PI * 2f) * Mathf.Exp(-(u - fall) * 5f) * 0.34f;
                        sy = 1f - q; sx = 1f + q * 0.8f; y = -q * 0.5f;
                    }
                    if (_shadow != null) _shadow.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, u / fall);
                    break;
                case 'P':
                    sx = Mathf.Cos((1f - u) * (1f - u) * Mathf.PI * 3f); y = 0.7f * (1f - u) * (1f - u);
                    break;
                case 'I': case 'C':
                    sx = sy = Mathf.Max(0.05f, back); y = -(1f - sy) * 0.5f;
                    break;
                case 'E':
                    y = 0.9f * (1f - u) * (1f - u); x = Mathf.Sin(u * 9f) * 0.22f * (1f - u); sx = Mathf.Max(0.05f, back) * (1f + 0.2f * Mathf.Sin(u * 14f) * (1f - u)); sy = 1f + 0.35f * (1f - u);
                    break;
                default:
                    sy = Mathf.Max(0.05f, back); sx = 1f + 0.35f * (1f - u) * Mathf.Cos(u * 12f); y = -(1f - sy) * 0.55f; rot = Mathf.Sin(u * 16f) * 9f * (1f - u);
                    break;
            }
            _vis.localPosition += new Vector3(x, y, 0f);
            _vis.localScale = new Vector3(_vis.localScale.x * sx, _vis.localScale.y * sy, 1f);
            if (rot != 0f) _vis.localRotation *= Quaternion.Euler(0f, 0f, rot);
        }
    }
}
