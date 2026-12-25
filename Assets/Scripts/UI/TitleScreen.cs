using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>标题画面：版画分层景深，跟着鼠标微动；选“出征”时镜头推进炉门。</summary>
    public class TitleScreen : MonoBehaviour
    {
        public static TitleScreen Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.gameObject.activeSelf;

        private static readonly Vector2 Home = new Vector2(960f, 540f), Gate = new Vector2(1406f, 470f);

        private RectTransform _rt;
        private LivingPortrait _scene;
        private SlashMenu _menu, _fresh, _again; // 有没打完的一趟时，最上面多一项“继续”
        private RectTransform _where;
        private Image _cover;
        private CanvasGroup _menuGroup;
        private bool _leaving;

        public static void Create(Transform canvas)
        {
            RectTransform rt = CrucibleUIBuilder.StretchRect("TitleScreen", canvas);
            Instance = rt.gameObject.AddComponent<TitleScreen>();
            Instance.Build(rt);
            rt.gameObject.SetActive(false);
        }

        private void Build(RectTransform rt)
        {
            _rt = rt;
            rt.gameObject.AddComponent<Image>().color = new Color(0.075f, 0.040f, 0.080f, 1f);
            _scene = LivingPortrait.Create(CrucibleUIBuilder.StretchRect("Scene", rt));
            _scene.Focus = Home;
            // 立绘是独立画布，压在它上面的东西也各自独立一层
            RectTransform front = CrucibleUIBuilder.StretchRect("Front", rt);
            front.gameObject.AddComponent<Canvas>();
            RectTransform menus = CrucibleUIBuilder.StretchRect("Menus", front);
            _menuGroup = menus.gameObject.AddComponent<CanvasGroup>();
            _fresh = SlashMenu.Create(menus, new Vector2(118f, -196f), 88f, 54, ("出征", Begin), ("设置", () => Sub(false)), ("按键", () => Sub(true)), ("退出", Quit));
            _again = SlashMenu.Create(menus, new Vector2(118f, -196f), 88f, 54, ("继续", Resume), ("出征", Begin), ("设置", () => Sub(false)), ("按键", () => Sub(true)), ("退出", Quit));
            _where = _again.Attach(0, new Vector2(176f, 0f), new Vector2(220f, 84f));
            _menu = _fresh;
            _cover = CrucibleUIBuilder.StretchRect("Cover", front).gameObject.AddComponent<Image>();
            _cover.raycastTarget = false;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            _leaving = false;
            _menuGroup.alpha = 1f;
            RunSave left = RunSave.Now;
            _menu = left != null ? _again : _fresh;
            _fresh.gameObject.SetActive(left == null);
            _again.gameObject.SetActive(left != null);
            if (left != null) ShowWhere(left);
            _scene.Focus = Home;
            _scene.Show("title");
            _scene.Replay();
            _menu.Active = true;
            _menu.Restart(1.35f);
            StopAllCoroutines();
            StartCoroutine(Arrive());
        }

        /// <summary>“继续”旁边画出是谁、停在哪一层，不用读字。</summary>
        private void ShowWhere(RunSave left)
        {
            RunSummary.Clear(_where);
            RunSummary.Icon(_where, HeroArt.Body(left.Hero, 0, -1, false), new Vector2(-62f, 6f), new Vector2(74f, 82f));
            RunSummary.Icon(_where, Resources.Load<Sprite>("UI/badge" + left.Chamber), new Vector2(22f, 0f), new Vector2(76f, 76f));
        }

        private void Resume()
        {
            if (_leaving) return;
            _leaving = true;
            _menu.Active = false;
            GameManager.Instance.ResumeRun();
            StartCoroutine(GiveWay());
        }

        /// <summary>黑幕合拢、那一层搭好以后，标题画面才撤走。</summary>
        private IEnumerator GiveWay()
        {
            while (!GameManager.Instance.IsInRun) yield return null;
            gameObject.SetActive(false);
        }

        private void Sub(bool keys)
        {
            _menu.gameObject.SetActive(false);
            _scene.LogoAlpha = 0f;
            SettingsPanel.Open(keys, () => { _menu.gameObject.SetActive(true); _scene.LogoAlpha = 1f; });
        }

        private static void Quit()
        {
            GameManager.Instance?.SaveProgress();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private float Cover => Mathf.Max(_rt.rect.width / 1920f, _rt.rect.height / 1080f) * 1.02f;

        private void Update()
        {
            if (!_leaving) _scene.Zoom = Cover;
            _scene.Look = GameHUD.PointerLook();
        }

        private IEnumerator Arrive()
        {
            _scene.LogoAlpha = 0f;
            bool boom = false;
            for (float t = 0f; t < 1.4f; t += Mathf.Min(GameFeel.RealDt, 0.05f))
            {
                if (t > 0.1f && (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Keys.Down(KeyCode.Return))) { t = 1.4f; _menu.ShowNow(); }
                _cover.color = new Color(0.02f, 0.01f, 0.03f, 1f - Mathf.Clamp01(t / 0.9f));
                float k = Mathf.Clamp01((t - 0.75f) / 0.32f), e = 1f - (1f - k) * (1f - k) * (1f - k);
                _scene.LogoAlpha = e;
                _scene.LogoScale = 1.35f - 0.35f * e;
                if (k > 0.55f && !boom) { boom = true; ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.45f, 0.6f); }
                yield return null;
            }
            _cover.color = Color.clear;
            _scene.LogoAlpha = 1f;
            _scene.LogoScale = 1f;
        }

        public void Begin()
        {
            if (_leaving) return;
            _leaving = true;
            _menu.Active = false;
            StopAllCoroutines();
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            ProceduralAudioManager.Instance?.PlaySfx("echo_pulse", 0.8f, 0.8f);
            float from = Cover;
            for (float t = 0f; t < 1f; t += Mathf.Min(GameFeel.RealDt, 0.05f) / 0.85f)
            {
                float e = t * t * (3f - 2f * t);
                _scene.Zoom = from * (1f + 2.6f * e * e);
                _scene.Focus = Vector2.Lerp(Home, Gate, Mathf.Clamp01(e * 1.5f));
                _scene.LogoAlpha = _menuGroup.alpha = 1f - Mathf.Clamp01(t * 3.5f);
                Color hot = Color.Lerp(new Color(1f, 0.50f, 0.12f), new Color(1f, 0.95f, 0.82f), Mathf.Clamp01((t - 0.6f) * 3f));
                _cover.color = new Color(hot.r, hot.g, hot.b, Mathf.Clamp01((t - 0.45f) / 0.45f));
                yield return null;
            }
            HeroSelectScreen.Instance?.Open();
            int layer = transform.GetSiblingIndex();
            transform.SetAsLastSibling();
            _scene.gameObject.SetActive(false);
            _menu.gameObject.SetActive(false);
            GetComponent<Image>().enabled = false;
            for (float t = 0f; t < 1f; t += Mathf.Min(GameFeel.RealDt, 0.05f) / 0.45f)
            {
                _cover.color = new Color(1f, 0.93f, 0.80f, 1f - t);
                yield return null;
            }
            _scene.gameObject.SetActive(true);
            _menu.gameObject.SetActive(true);
            GetComponent<Image>().enabled = true;
            transform.SetSiblingIndex(layer); // 放回原来的层次，不然换层的黑幕会被标题盖住
            gameObject.SetActive(false);
        }
    }
}
