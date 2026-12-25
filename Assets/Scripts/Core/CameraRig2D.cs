using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 2D俯视角动态瞄准偏移相机与震屏控制器（复刻经典双摇杆射击的准星前瞻视野感）。
    /// </summary>
    public class CameraRig2D : MonoBehaviour
    {
        public static CameraRig2D Instance { get; private set; }

        public float BaseOrthoSize = 6.8f;
        public float AimLookAhead = 1.65f;
        public float SmoothSpeed = 9.5f;

        private Camera _cam;
        private float _trauma;
        private Vector3 _base;
        private bool _hasBase;
        private Spring _kickX, _kickY;
        private Vector2 _aim;
        private Vector3 _roomAnchor;
        private Vector2? _focus;
        private float _focusOrtho;

        /// <summary>镜头推到某处（首领亮相用）；传空值放回主角身上。</summary>
        public void Focus(Vector2? at, float ortho = 0f) { _focus = at; _focusOrtho = ortho; }

        private float _targetOrthoSize = 6.8f;
        /// <summary>炉龙那一段：拉远，镜头基本钉在房间中央，龙头和脚下都看得见。</summary>
        public static bool Wide;
        private float Ortho => Wide ? 9.7f : _targetOrthoSize;

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                _cam.orthographic = true;
                _cam.orthographicSize = BaseOrthoSize;
                _cam.backgroundColor = new Color(0.05f, 0.04f, 0.08f, 1f);
                _cam.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        public void SnapInstantToRoom(RoomController room)
        {
            if (room == null) return;
            _roomAnchor = room.WorldCenter;
            _targetOrthoSize = room.Type == RoomType.BossCrucible ? 8.3f : BaseOrthoSize;
            if (_cam != null) _cam.orthographicSize = _targetOrthoSize;
            Vector3 start = PlayerController.Instance != null ? PlayerController.Instance.transform.position : _roomAnchor;
            _base = new Vector3(start.x, start.y, -10f);
            _hasBase = true;
            _kickX = _kickY = default;
            transform.position = _base;
        }

        public void SmoothFocusRoom(RoomController room)
        {
            if (room == null) return;
            _roomAnchor = room.WorldCenter;
            _targetOrthoSize = room.Type == RoomType.BossCrucible ? 8.3f : BaseOrthoSize;
        }

        public void SnapOrFocusRoom(RoomController room) => SmoothFocusRoom(room);

        public void AddShake(float amount)
        {
            _trauma = Mathf.Min(1f, _trauma + amount * 1.7f);
            if (amount > 0.05f) Keys.Rumble(amount * 1.8f, 0.10f + amount * 0.35f);
        }

        /// <summary>朝一个方向猛推一下再弹回：开枪、命中、落地都用它，比随机乱抖更有力度也更不晃眼。</summary>
        public void Kick(Vector2 dir, float amount)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            dir = dir.normalized * (amount * 42f * GameSettings.ShakeGain);
            _kickX.V = Mathf.Clamp(_kickX.V + dir.x, -9f, 9f);
            _kickY.V = Mathf.Clamp(_kickY.V + dir.y, -9f, 9f);
        }

        /// <summary>镜头不往墙外多跑，画面尽量留给房间；房间比画面小就居中。</summary>
        private Vector3 Frame(Vector3 want)
        {
            RoomController room = DungeonGenerator.Instance != null ? DungeonGenerator.Instance.CurrentRoom : null;
            if (room == null || GameManager.Instance.State == GameManager.AppScreenState.TitleSanctuary) return want;
            const float margin = 2.0f;
            float h = Ortho, w = h * _cam.aspect;
            float dx = Mathf.Max(0f, room.WidthTiles * 0.5f + margin - w), dy = Mathf.Max(0f, room.HeightTiles * 0.5f + margin - h);
            want.x = Mathf.Clamp(want.x, _roomAnchor.x - dx, _roomAnchor.x + dx);
            want.y = Mathf.Clamp(want.y, _roomAnchor.y - dy, _roomAnchor.y + dy);
            return want;
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            float udt = Mathf.Min(GameFeel.RealDt, 0.05f);
            if (!_hasBase) { _base = transform.position; _hasBase = true; }

            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _focus.HasValue ? _focusOrtho : Ortho, 1f - Mathf.Exp(-6f * GameFeel.RealDt));

            Vector3 target = _roomAnchor;
            if (PlayerController.Instance != null && GameManager.Instance != null &&
                (GameManager.Instance.IsInRun || GameManager.Instance.State == GameManager.AppScreenState.TitleSanctuary))
            {
                Vector3 p = PlayerController.Instance.transform.position;
                Vector3 aimOffset = Vector3.zero;
                if (GameHUD.Instance == null || !GameHUD.Instance.IsDialogueOpen)
                {
                    Vector3 sp = Input.mousePosition;
                    Vector2 norm = new Vector2((sp.x / Mathf.Max(1f, Screen.width)) - 0.5f, (sp.y / Mathf.Max(1f, Screen.height)) - 0.5f);
                    if (ScriptedInput.On) norm = ScriptedInput.Aim.normalized * 0.3f;
                    else if (Keys.UsingPad) norm = Keys.PadLook * 0.32f;
                    _aim = Spring.Damp(_aim, Vector2.ClampMagnitude(norm, 0.75f), 9f, udt); // 准星甩得再快，视野也是滑过去的
                    aimOffset = new Vector3(_aim.x, _aim.y, 0f) * (AimLookAhead * 1.6f);
                }

                bool freeFollow = GameManager.Instance.State == GameManager.AppScreenState.TitleSanctuary ||
                                  (DungeonGenerator.Instance != null && DungeonGenerator.Instance.IsPlayerInCorridor);
                bool boss = !freeFollow && BossController.ActiveBosses.Count > 0; // 首领战镜头靠向房间中央，双方都看得见
                target = freeFollow ? (p + aimOffset * 0.55f) : (boss ? Vector3.Lerp(p + aimOffset * 0.6f, _roomAnchor + Vector3.up * (Wide ? 1.25f : 0.7f), Wide ? 0.88f : 0.66f) : Vector3.Lerp(p + aimOffset, _roomAnchor, 0.20f));
                if (!freeFollow) target = Frame(target);
            }

            if (_focus.HasValue) target = _focus.Value;
            target.z = -10f;
            _base = Spring.Damp(_base, target, _focus.HasValue ? 7f : SmoothSpeed, udt);

            // 抖动只叠加在最终画面上，不写回跟随位置，镜头不会被抖偏
            Vector3 view = _base;
            view.x += _kickX.Step(0f, 380f, 30f, udt);
            view.y += _kickY.Step(0f, 380f, 30f, udt);
            if (_trauma > 0.001f)
            {
                float amp = _trauma * _trauma * 0.55f * GameSettings.ShakeGain, n = Time.unscaledTime * 24f;
                view.x += (Mathf.PerlinNoise(n, 3.7f) - 0.5f) * 2f * amp;
                view.y += (Mathf.PerlinNoise(8.1f, n) - 0.5f) * 2f * amp;
                _trauma = Mathf.Max(0f, _trauma - udt * 1.9f);
            }

            // 对齐到屏幕像素：地砖不会在镜头移动时忽宽忽窄地闪
            float px = _cam.pixelHeight / (_cam.orthographicSize * 2f);
            view.x = Mathf.Round(view.x * px) / px;
            view.y = Mathf.Round(view.y * px) / px;
            view.z = -10f;
            transform.position = view;
        }
    }
}
