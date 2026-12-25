using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 键盘鼠标和手柄的统一入口。界面照旧按键盘键位来问，这里顺带看手柄上对应的键：
    /// A 确认/交谈，B 翻滚/返回，X 换弹，Y 法器，LB 技能，RB 引爆残影，LT 翻滚，RT 开火，
    /// 十字键左右换枪，按右摇杆开关文字，按左摇杆换主角，菜单键暂停，视图键图鉴。
    /// 最近用的是哪种设备，提示图标和瞄准方式就跟着哪种。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Keys : MonoBehaviour
    {
        public static bool UsingPad { get; private set; }
        public static bool PlayStation { get; private set; }
        /// <summary>设备切换了，按键图标要换一套。</summary>
        public static event Action Changed;

        public static Vector2 PadMove { get; private set; }
        public static Vector2 PadLook { get; private set; }
        /// <summary>菜单方向：按一下走一格，按住会连续走。</summary>
        public static Vector2Int PadNav { get; private set; }
        public static bool PadFire { get; private set; }
        public static bool PadDash { get; private set; }
        public static bool PadPrev { get; private set; }

        private static int _eaten = -1;
        private static Vector2 _aim = Vector2.right;
        private static float _rumble, _rumbleTime;
        private Vector2Int _held;
        private float _repeat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            UsingPad = PlayStation = PadFire = PadDash = PadPrev = false;
            PadMove = PadLook = Vector2.zero;
            PadNav = Vector2Int.zero;
            Changed = null;
            _eaten = -1;
            _rumble = _rumbleTime = 0f;
            var go = new GameObject("Keys");
            DontDestroyOnLoad(go);
            go.AddComponent<Keys>();
        }

        /// <summary>这一帧的按键已经用掉了，别的界面不要再响应。</summary>
        public static void Eat() => _eaten = Time.frameCount;

        /// <summary>翻滚只认空格本身，不认手柄的确认键。</summary>
        public static bool DashKey => Time.frameCount != _eaten && Input.GetKeyDown(KeyCode.Space);

        public static bool Down(KeyCode k) => Time.frameCount != _eaten && (Input.GetKeyDown(k) || PadDown(k));

#if ENABLE_INPUT_SYSTEM
        private static bool PadDown(KeyCode k)
        {
            Gamepad g = Gamepad.current;
            if (g == null) return false;
            switch (k)
            {
                case KeyCode.Return:
                case KeyCode.Space:
                case KeyCode.E: return g.buttonSouth.wasPressedThisFrame;
                case KeyCode.Escape: return g.startButton.wasPressedThisFrame || (g.buttonEast.wasPressedThisFrame && MenuUp);
                case KeyCode.Tab: return g.selectButton.wasPressedThisFrame;
                case KeyCode.M: return !MenuUp && g.dpad.up.wasPressedThisFrame;
                case KeyCode.R: return g.buttonWest.wasPressedThisFrame;
                case KeyCode.F: return g.buttonNorth.wasPressedThisFrame;
                case KeyCode.X: return g.rightShoulder.wasPressedThisFrame;
                case KeyCode.LeftShift: return g.leftShoulder.wasPressedThisFrame;
                case KeyCode.H: return g.rightStickButton.wasPressedThisFrame;
                case KeyCode.C: return g.leftStickButton.wasPressedThisFrame;
                case KeyCode.Q: return !MenuUp && g.dpad.right.wasPressedThisFrame;
                case KeyCode.UpArrow: return PadNav.y > 0;
                case KeyCode.DownArrow: return PadNav.y < 0;
                case KeyCode.LeftArrow: return PadNav.x < 0;
                case KeyCode.RightArrow: return PadNav.x > 0;
                default: return false;
            }
        }

        private void Update()
        {
            Gamepad g = Gamepad.current;
            if (g == null)
            {
                PadMove = PadLook = Vector2.zero;
                PadNav = Vector2Int.zero;
                PadFire = PadDash = PadPrev = false;
                if (UsingPad) Use(false);
                return;
            }

            PadMove = Dead(g.leftStick.ReadValue(), 0.2f);
            PadLook = Dead(g.rightStick.ReadValue(), 0.25f);
            PadFire = g.rightTrigger.ReadValue() > 0.35f;
            PadDash = g.leftTrigger.wasPressedThisFrame || (g.buttonEast.wasPressedThisFrame && !MenuUp);
            PadPrev = !MenuUp && g.dpad.left.wasPressedThisFrame;
            Navigate(g);

            Mouse m = Mouse.current;
            Keyboard k = Keyboard.current;
            bool desk = (m != null && (m.delta.ReadValue().sqrMagnitude > 9f || m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) || (k != null && k.anyKey.wasPressedThisFrame);
            if (PadMove != Vector2.zero || PadLook != Vector2.zero || PadFire || AnyButton(g)) Use(true, g);
            else if (desk) Use(false);

            if (_rumbleTime > 0f && (_rumbleTime -= Time.unscaledDeltaTime) <= 0f) { _rumble = 0f; g.SetMotorSpeeds(0f, 0f); }
        }

        private void Navigate(Gamepad g)
        {
            Vector2 s = g.leftStick.ReadValue();
            Vector2Int d = Vector2Int.zero;
            if (g.dpad.up.isPressed) d.y = 1;
            else if (g.dpad.down.isPressed) d.y = -1;
            else if (g.dpad.left.isPressed) d.x = -1;
            else if (g.dpad.right.isPressed) d.x = 1;
            else if (s.magnitude > 0.55f) d = Mathf.Abs(s.x) > Mathf.Abs(s.y) ? new Vector2Int(s.x > 0f ? 1 : -1, 0) : new Vector2Int(0, s.y > 0f ? 1 : -1);
            PadNav = Vector2Int.zero;
            if (d != _held) { _held = d; _repeat = 0.36f; PadNav = d; }
            else if (d != Vector2Int.zero && (_repeat -= Time.unscaledDeltaTime) <= 0f) { _repeat = 0.11f; PadNav = d; }
        }

        private static bool AnyButton(Gamepad g)
        {
            foreach (InputControl c in g.allControls)
                if (c is ButtonControl b && !c.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }

        private static void Use(bool pad, Gamepad g = null)
        {
            bool ps = pad && (g is UnityEngine.InputSystem.DualShock.DualShockGamepad);
            if (UsingPad == pad && (!pad || PlayStation == ps)) return;
            UsingPad = pad;
            if (pad) PlayStation = ps;
            Changed?.Invoke();
        }

        /// <summary>手柄震动，跟“震动”设置走。</summary>
        public static void Rumble(float power, float seconds)
        {
            if (!UsingPad || Gamepad.current == null || GameSettings.Shake <= 0 || power < _rumble) return;
            _rumble = power;
            _rumbleTime = seconds;
            float k = Mathf.Clamp01(power) * GameSettings.Shake / GameSettings.Max;
            Gamepad.current.SetMotorSpeeds(k * 0.8f, k * 0.6f);
        }

        private static void Still() => Gamepad.current?.SetMotorSpeeds(0f, 0f);
#else
        private static bool PadDown(KeyCode k) => false;
        public static void Rumble(float power, float seconds) { }
        private static void Still() { }
#endif

        private void OnApplicationFocus(bool focus) { if (!focus) Still(); }
        private void OnApplicationQuit() => Still();

        private void LateUpdate()
        {
            bool show = ScriptedInput.On || !(Reticle.Shown || UsingPad);
            if (Cursor.visible != show) Cursor.visible = show;
        }

        private static Vector2 Dead(Vector2 v, float dead)
        {
            float m = v.magnitude;
            return m < dead ? Vector2.zero : v / m * Mathf.Clamp01((m - dead) / (0.95f - dead));
        }

        private static bool MenuUp => HeroSelectScreen.IsOpen || BossIntro.IsOpen || GameHUD.MenuOpen || (GameHUD.Instance != null && (GameHUD.Instance.IsDialogueOpen || GameHUD.Instance.ShowCodexOverlay)) || RunOver;
        private static bool RunOver => GameManager.Instance != null && (GameManager.Instance.State == GameManager.AppScreenState.RunVictory || GameManager.Instance.State == GameManager.AppScreenState.RunDefeat);

        // ---------------------------------------------------------------- 手柄瞄准
        /// <summary>准星离主角多远。</summary>
        public static float AimReach { get; private set; } = 4.5f;

        /// <summary>
        /// 右摇杆指哪打哪，离敌人很近时轻轻吸过去；右摇杆松开时自动瞄最近的敌人，没有敌人就朝走的方向。
        /// </summary>
        public static Vector2 Aim(Vector2 from)
        {
            bool stick = PadLook.sqrMagnitude > 0.0025f;
            Vector2 want = stick ? PadLook.normalized : (PadMove.sqrMagnitude > 0.04f ? PadMove.normalized : _aim);
            float best = float.MaxValue, reach = 4.5f;
            Vector2 lock_ = want;
            bool found = false;
            void Try(Vector2 at)
            {
                Vector2 d = at - from;
                float len = d.magnitude;
                if (len < 0.2f || len > 11f) return;
                float off = Vector2.Angle(want, d);
                if (stick && off > 16f) return;
                float score = stick ? off + len * 0.4f : len;
                if (score >= best) return;
                best = score;
                lock_ = d / len;
                reach = Mathf.Clamp(len, 2f, 8f);
                found = true;
            }
            foreach (EnemyController e in EnemyController.ActiveEnemies) if (e != null && !e.IsDead && !e.Hidden) Try(e.transform.position);
            foreach (BossController b in BossController.ActiveBosses) if (b != null && !b.IsDead) Try(b.transform.position);
            if (found) want = stick ? Vector2.Lerp(want, lock_, 0.7f).normalized : lock_;
            AimReach = Mathf.Lerp(AimReach, reach, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            return _aim = want;
        }

        /// <summary>按键的文字叫法，跟着最近用的设备走。</summary>
        public static string Word(string keyboard, string xbox, string playStation) => !UsingPad ? keyboard : PlayStation ? playStation : xbox;

        // ---------------------------------------------------------------- 按键图标
        /// <summary>把键盘键位的图标名换成手柄上对应的键。</summary>
        public static string IconFor(string key)
        {
            if (key[0] == '#') return (PlayStation ? "ps_" : "pad_") + key.Substring(1);
            if (!UsingPad) return key;
            string pad = key == "key_e" ? "a" : key == "key_x" ? "rb" : key == "key_h" ? "rs" : null;
            return pad == null ? key : (PlayStation ? "ps_" : "pad_") + pad;
        }
    }
}
