using UnityEngine;
using UnityEngine.UI;

namespace CrucibleOfEchoes
{
    /// <summary>首领放绝招时从右侧刷出的一道墨痕，露一下脸；招名只在“显示文字”打开时出现。</summary>
    public class UltCutIn : MonoBehaviour
    {
        private static UltCutIn _i;
        private static readonly string[] Names = { "千锤落炉", "断弦", "狂草·火", "死亡四拍", "磁极转子", "坍缩", "步步生菇", "鸳鸯锅", "金雨鼠夹", "立碑问罪", "停钟", "点名", "开膛", "开门" };

        private RectTransform _strip;
        private Image _art;
        private Text _name;
        private CanvasGroup _group;
        private float _age = 9f;

        public static void Create(Transform canvas)
        {
            Vector2 right = new Vector2(1f, 0.5f), mid = new Vector2(0.5f, 0.5f);
            RectTransform rt = CrucibleUIBuilder.CreateRect("UltCutIn", canvas, right, right, right, new Vector2(0f, 236f), new Vector2(880f, 240f));
            _i = rt.gameObject.AddComponent<UltCutIn>();
            _i._group = rt.gameObject.AddComponent<CanvasGroup>();
            _i._group.blocksRaycasts = false;
            _i._strip = CrucibleUIBuilder.CreateRect("Strip", rt, right, right, right, Vector2.zero, new Vector2(880f, 240f));
            _i._art = CrucibleUIBuilder.CreateSpriteIcon("Art", _i._strip, null, mid, mid, mid, Vector2.zero, new Vector2(880f, 240f), false);
            _i._name = CrucibleUIBuilder.CreateText("Name", _i._strip, "", 60, new Color(0.97f, 0.93f, 0.85f), TextAnchor.MiddleRight, FontStyle.Bold, mid, mid, mid, new Vector2(-190f, 0f), new Vector2(420f, 90f));
            _i._name.font = CrucibleUIBuilder.GetTitleFont();
            _i._name.lineSpacing = 1f;
            rt.localScale = Vector3.one * 0.84f;
            rt.gameObject.SetActive(false);
        }

        public static void Show(BossDefinition d)
        {
            if (_i == null) return;
            _i._age = 0f;
            _i._art.sprite = Resources.Load<Sprite>("UI/cut_" + d.Id);
            _i._name.text = ScreenText.On ? Names[d.Id] : "";
            _i.gameObject.SetActive(true);
            _i.Paint();
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > 1.25f) { gameObject.SetActive(false); return; }
            Paint();
        }

        private void Paint()
        {
            float inn = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.16f), 3f), outt = Mathf.Clamp01((_age - 1.0f) / 0.22f);
            _strip.anchoredPosition = new Vector2(900f * (1f - inn) + 900f * outt * outt - 26f * _age + 30f, 0f);
            float punch = 1f + 0.35f * Mathf.Pow(1f - Mathf.Clamp01((_age - 0.08f) / 0.2f), 2f);
            _strip.localScale = new Vector3(1f, 0.75f + 0.25f * inn, 1f) * (1f + (punch - 1f) * 0.25f);
            _group.alpha = 1f - outt;
        }
    }
}
