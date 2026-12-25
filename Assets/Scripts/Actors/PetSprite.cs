using UnityEngine;

namespace CrucibleOfEchoes
{
    /// <summary>灵宠的身子：扇翅膀、绕着主人飞、转头看准星，开火时往后一缩。</summary>
    public class PetSprite : MonoBehaviour
    {
        public const int Count = 10;

        private Sprite[] _frames;
        private SpriteRenderer _sr;
        private Transform _art, _shadow;
        private Vector2 _vel, _kick;
        private float _t, _squash, _face = 1f;

        public static PetSprite Attach(GameObject go, int typeId)
        {
            go.transform.SetParent(null); // 不随主人翻滚变形，自己慢半拍跟上
            var pet = go.AddComponent<PetSprite>();
            pet._frames = ShotArt.Get("pet" + typeId % Count);
            pet._art = new GameObject("Art").transform;
            pet._art.SetParent(go.transform, false);
            pet._sr = pet._art.gameObject.AddComponent<SpriteRenderer>();
            pet._sr.sprite = pet._frames[0];
            var sh = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            sh.sprite = PixelArtFactory.GetShadowOvalSprite();
            sh.color = new Color(0f, 0f, 0f, 0.45f);
            sh.sortingOrder = SortingOrders.Shadow;
            pet._shadow = sh.transform;
            pet._shadow.SetParent(go.transform, false);
            pet._shadow.localPosition = new Vector3(0f, -0.62f, 0f);
            pet._t = Random.value * 5f;
            if (PlayerController.Instance != null) go.transform.position = PlayerController.Instance.transform.position;
            return pet;
        }

        public void Follow(Vector2 owner, float angle, float dt)
        {
            _t += dt;
            // 椭圆轨道，绕到身后时排在主人后面
            Vector2 slot = owner + new Vector2(Mathf.Cos(angle) * 1.2f, Mathf.Sin(angle) * 0.78f + 0.34f);
            Vector2 at = transform.position;
            if ((slot - at).sqrMagnitude > 64f) at = slot; // 换房间时直接跟过来
            at = Vector2.SmoothDamp(at, slot, ref _vel, 0.16f, 40f, dt);
            transform.position = at;

            Vector2 look = PlayerController.Instance != null && PlayerController.Instance.Rig != null ? PlayerController.Instance.Rig.AimDir : Vector2.right;
            _face = Mathf.MoveTowards(_face, look.x < 0f ? -1f : 1f, dt * 12f);
            _kick = Vector2.Lerp(_kick, Vector2.zero, 1f - Mathf.Exp(-11f * dt));
            _squash = Mathf.Lerp(_squash, 0f, 1f - Mathf.Exp(-9f * dt));
            _art.localPosition = _kick + new Vector2(0f, Mathf.Sin(_t * 3.4f) * 0.07f);
            _art.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(-_vel.x * 2.6f, -20f, 20f));
            _art.localScale = new Vector3((Mathf.Abs(_face) < 0.12f ? 0.12f : _face) * (1f + _squash), 1f - _squash, 1f) * 0.78f;
            _sr.sprite = _frames[(int)(_t * 9f) % _frames.Length];
            _sr.sortingOrder = Mathf.Sin(angle) > 0f ? SortingOrders.ActorBase - 1 : SortingOrders.ActorBase + 5;
            float lift = 1f - Mathf.Sin(_t * 3.4f) * 0.12f;
            _shadow.localScale = new Vector3(0.42f, 0.34f, 1f) * lift;
        }

        public void Shoot(Vector2 dir)
        {
            _kick = -dir * 0.22f;
            _squash = 0.24f;
        }
    }
}
