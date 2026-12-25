using System.Collections.Generic;
using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>画面外还有敌人时，在屏幕边上指个方向。人多的时候不指，只剩三只以内才出现；首领一直指。</summary>
    public class FoeCompass : MonoBehaviour
    {
        private const float Inset = 0.95f;
        private readonly List<SpriteRenderer> _arrows = new List<SpriteRenderer>();
        private Sprite _sprite;
        private int _used;

        public static void Create(Transform parent)
        {
            var go = new GameObject("FoeCompass");
            go.transform.SetParent(parent, false);
            go.AddComponent<FoeCompass>()._sprite = Resources.Load<Sprite>("UI/ic_arrow");
        }

        private void LateUpdate()
        {
            _used = 0;
            Camera cam = Camera.main;
            if (cam != null && !BossIntro.IsOpen && GameManager.Instance != null && GameManager.Instance.IsInRun)
            {
                int alive = 0;
                foreach (EnemyController e in EnemyController.ActiveEnemies) if (e != null && !e.IsDead) alive++;
                if (alive <= 3)
                    foreach (EnemyController e in EnemyController.ActiveEnemies) if (e != null && !e.IsDead) Point(cam, e.transform.position);
                foreach (BossController b in BossController.ActiveBosses) if (b != null && !b.IsDead) Point(cam, b.transform.position);
            }
            for (int i = _used; i < _arrows.Count; i++) _arrows[i].enabled = false;
        }

        private void Point(Camera cam, Vector2 foe)
        {
            Vector2 mid = cam.transform.position, d = foe - mid;
            float hh = cam.orthographicSize, hw = hh * cam.aspect;
            if (Mathf.Abs(d.x) < hw + 0.3f && Mathf.Abs(d.y) < hh + 0.3f) return;
            if (_used == _arrows.Count)
            {
                var sr = new GameObject("Arrow").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform, false);
                sr.sprite = _sprite;
                sr.sortingOrder = SortingOrders.FloatingText - 1;
                if (AtmosphereController.Instance != null) sr.sharedMaterial = AtmosphereController.Instance.UnlitSprite;
                _arrows.Add(sr);
            }
            SpriteRenderer a = _arrows[_used++];
            float k = Mathf.Min((hw - Inset) / Mathf.Max(0.01f, Mathf.Abs(d.x)), (hh - Inset) / Mathf.Max(0.01f, Mathf.Abs(d.y)));
            Vector2 dir = d.normalized;
            a.transform.position = mid + d * k + dir * (Mathf.Sin(Time.time * 6f) * 0.10f);
            a.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            a.transform.localScale = Vector3.one * (0.85f / Mathf.Max(0.01f, _sprite.bounds.size.x));
            a.color = new Color(1f, 0.36f, 0.46f, 0.92f);
            a.enabled = true;
        }
    }
}
