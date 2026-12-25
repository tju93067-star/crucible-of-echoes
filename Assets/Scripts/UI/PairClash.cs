using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>凑成合璧的那一下：两把枪从两边冲过来，在正中撞出火星。名字只在“显示文字”打开时出现。</summary>
    public class PairClash : MonoBehaviour
    {
        private static PairClash _i;
        private RectTransform _band, _left, _right;
        private Image _bandArt, _a, _b;
        private Text _name;
        private CanvasGroup _group;
        private float _age = 9f;
        private bool _hit;
        private const float Meet = 0.20f, Stay = 1.25f;

        public static bool Showing => _i != null && _i.gameObject.activeSelf;

        public static void Create(Transform canvas)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            RectTransform rt = CrucibleUIBuilder.CreateRect("PairClash", canvas, mid, mid, mid, new Vector2(0f, 268f), new Vector2(1100f, 340f));
            _i = rt.gameObject.AddComponent<PairClash>();
            _i._group = rt.gameObject.AddComponent<CanvasGroup>();
            _i._group.blocksRaycasts = false;
            _i._group.interactable = false;
            _i._bandArt = CrucibleUIBuilder.CreateSpriteIcon("Band", rt, Resources.Load<Sprite>("UI/clash"), mid, mid, mid, Vector2.zero, new Vector2(1100f, 340f), false);
            _i._band = _i._bandArt.rectTransform;
            _i._a = CrucibleUIBuilder.CreateSpriteIcon("GunA", rt, null, mid, mid, mid, Vector2.zero, new Vector2(360f, 180f));
            _i._b = CrucibleUIBuilder.CreateSpriteIcon("GunB", rt, null, mid, mid, mid, Vector2.zero, new Vector2(360f, 180f));
            _i._left = _i._a.rectTransform;
            _i._right = _i._b.rectTransform;
            _i._name = CrucibleUIBuilder.CreateText("Name", rt, "", 46, new Color(0.97f, 0.93f, 0.85f), TextAnchor.MiddleCenter, FontStyle.Bold, mid, mid, mid, new Vector2(0f, -136f), new Vector2(700f, 70f));
            _i._name.font = CrucibleUIBuilder.GetTitleFont();
            rt.localScale = Vector3.one * 0.82f;
            rt.gameObject.SetActive(false);
        }

        public static void Show(WeaponDefinition a, WeaponDefinition b)
        {
            GunPairs.Pair p = GunPairs.Of(b.Id);
            if (_i == null || p == null) return;
            _i._age = 0f;
            _i._hit = false;
            _i._a.sprite = PixelArtFactory.GetWeaponSprite(a);
            _i._b.sprite = PixelArtFactory.GetWeaponSprite(b);
            _i._name.text = ScreenText.On ? p.NameCn : "";
            _i.gameObject.SetActive(true);
            _i.Paint();
        }

        private void Update()
        {
            _age += Time.unscaledDeltaTime;
            if (_age > Meet + Stay + 0.25f) { gameObject.SetActive(false); return; }
            if (!_hit && _age >= Meet)
            {
                _hit = true;
                ProceduralAudioManager.Instance?.PlaySfx("crit_hit", 0.9f, 0.7f);
                ProceduralAudioManager.Instance?.PlaySfx("explosion", 0.35f, 1.4f);
                CameraRig2D.Instance?.AddShake(0.22f);
            }
            Paint();
        }

        private void Paint()
        {
            float run = Mathf.Clamp01(_age / Meet), after = Mathf.Max(0f, _age - Meet), gone = Mathf.Clamp01((_age - Meet - Stay) / 0.25f);
            // 冲过来 → 撞上弹开一点 → 稳住
            float x = _age < Meet ? Mathf.Lerp(900f, 128f, run * run) : 196f - 68f * Mathf.Exp(-after * 9f) * Mathf.Cos(after * 26f);
            float tilt = _age < Meet ? 4f : 14f + 10f * Mathf.Exp(-after * 7f) * Mathf.Sin(after * 30f);
            _left.anchoredPosition = new Vector2(-x - 260f * gone * gone, 10f);
            _right.anchoredPosition = new Vector2(x + 260f * gone * gone, 10f);
            _left.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _right.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            _right.localScale = new Vector3(-1f, 1f, 1f);
            float open = _age < Meet ? 0f : 1f - Mathf.Exp(-after * 22f);
            _band.localScale = new Vector3(0.35f + 0.65f * open, (0.15f + 0.85f * open) * (1f + 0.30f * Mathf.Exp(-after * 10f)) * (1f - gone), 1f);
            _bandArt.enabled = _age >= Meet;
            _bandArt.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.8f), Mathf.Exp(-after * 8f));
            _name.color = new Color(0.97f, 0.93f, 0.85f, open);
            _group.alpha = 1f - gone;
        }
    }
}
