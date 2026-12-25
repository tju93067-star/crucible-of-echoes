using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrucibleOfEchoes
{
    /// <summary>
    /// 光照与氛围总控：压低环境光，让火把、篝火、角色和弹幕成为画面里的光源；按楼层调色并开启泛光与暗角。
    /// </summary>
    public class AtmosphereController : MonoBehaviour
    {
        public static AtmosphereController Instance { get; private set; }

        private class Flicker { public Light2D Light; public float Base; public float Seed; }
        private class FlashLight { public Light2D Light; public float Peak; public float Life; public float MaxLife; }

        private readonly List<Flicker> _flickers = new List<Flicker>();
        private readonly List<FlashLight> _flashes = new List<FlashLight>();
        private Light2D _global;
        private Light2D _playerLight;
        private ColorAdjustments _grade;
        private Material _unlit;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
                if (l.lightType == Light2D.LightType.Global) _global = l;
            if (_global == null)
            {
                _global = new GameObject("GlobalLight").AddComponent<Light2D>();
                _global.lightType = Light2D.LightType.Global;
            }

            BuildPostProcessing();
            _playerLight = CreatePoint(transform, Vector3.zero, new Color(1f, 0.90f, 0.76f), 7.5f, 0.26f);
            var air = new GameObject("RoomAir");
            air.transform.SetParent(transform, false);
            air.AddComponent<RoomAir>();
            var deep = new GameObject("Abyss");
            deep.transform.SetParent(transform, false);
            deep.AddComponent<Abyss>();
        }

        private void BuildPostProcessing()
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.92f;
            bloom.intensity.value = 0.70f;
            bloom.scatter.value = 0.62f;
            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.value = 0.30f;
            vig.smoothness.value = 0.55f;
            vig.color.value = new Color(0.03f, 0.01f, 0.06f);
            _grade = profile.Add<ColorAdjustments>(true);
            _grade.postExposure.value = 0.12f;
            _grade.contrast.value = 12f;
            _grade.saturation.value = 8f;

            Volume v = gameObject.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10f;
            v.sharedProfile = profile;

            Camera cam = Camera.main;
            if (cam != null) cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        public Material UnlitSprite
        {
            get
            {
                if (_unlit == null) _unlit = new Material(Resources.Load<Shader>("Shaders/UnlitSprite2D"));
                return _unlit;
            }
        }

        private static Light2D CreatePoint(Transform parent, Vector3 worldPos, Color color, float radius, float intensity)
        {
            GameObject go = new GameObject("PointLight");
            go.transform.SetParent(parent);
            go.transform.position = worldPos;
            Light2D l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.pointLightInnerRadius = radius * 0.08f;
            l.pointLightOuterRadius = radius;
            l.falloffIntensity = 0.62f;
            return l;
        }

        public static void AddFire(Transform parent, Vector3 worldPos, Color color, float radius, float intensity)
        {
            if (Instance == null) return;
            Light2D l = CreatePoint(parent, worldPos, color, radius, intensity);
            Instance._flickers.Add(new Flicker { Light = l, Base = intensity, Seed = Random.value * 50f });
        }

        /// <summary>跟着角色走的灯，亮度由持有者控制；枪口火光反复复用同一盏，不再每枪新建。</summary>
        public static Light2D CreateCarried(Transform parent, float radius)
        {
            Light2D l = CreatePoint(parent, parent.position, Color.white, radius, 0f);
            l.name = "CarriedLight";
            return l;
        }

        public static void Flash(Vector3 worldPos, Color color, float radius, float intensity, float life)
        {
            if (Instance == null || Instance._flashes.Count > 12) return;
            Light2D l = CreatePoint(Instance.transform, worldPos, color, radius, intensity);
            Instance._flashes.Add(new FlashLight { Light = l, Peak = intensity, Life = life, MaxLife = life });
        }

        private void LateUpdate()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || _global == null) return;

            Color ambient = new Color(1f, 0.90f, 0.82f);
            float level = 0.74f;
            if (gm.IsInRun)
            {
                PixelArtFactory.GetChamberPalette(gm.CurrentChamber, out _, out _, out _, out Color trim);
                ambient = Color.Lerp(Color.white, trim, 0.20f);
                level = 0.86f;
            }
            _global.color = ambient;
            _global.intensity = level;

            PlayerController p = PlayerController.Instance;
            _playerLight.enabled = gm.IsInRun && p != null && p.gameObject.activeInHierarchy;
            if (p != null) _playerLight.transform.position = p.transform.position;

            for (int i = _flickers.Count - 1; i >= 0; i--)
            {
                Flicker f = _flickers[i];
                if (f.Light == null) { _flickers.RemoveAt(i); continue; }
                f.Light.intensity = f.Base * (0.86f + 0.22f * Mathf.PerlinNoise(f.Seed, Time.time * 3.4f));
            }
            for (int i = _flashes.Count - 1; i >= 0; i--)
            {
                FlashLight f = _flashes[i];
                f.Life -= Time.deltaTime;
                if (f.Life <= 0f || f.Light == null)
                {
                    if (f.Light != null) Destroy(f.Light.gameObject);
                    _flashes.RemoveAt(i);
                    continue;
                }
                f.Light.intensity = f.Peak * (f.Life / f.MaxLife);
            }
        }
    }

    /// <summary>世界空间文字：按目标高度换算缩放，并让底板贴合文字宽度。</summary>
    public static class WorldText
    {
        public static void Fit(TextMesh tm, float worldHeight, SpriteRenderer plate = null)
        {
            tm.text = StripEmoji(tm.text);
            tm.fontSize = 40;
            tm.characterSize = 0.25f;
            Vector3 parent = tm.transform.parent != null ? tm.transform.parent.lossyScale : Vector3.one;
            tm.transform.localScale = new Vector3(worldHeight / Mathf.Max(0.01f, parent.x), worldHeight / Mathf.Max(0.01f, parent.y), 1f);
            if (plate == null) return;

            float width = 0f;
            foreach (char c in tm.text) width += c > 0x2E7F ? 1.02f : 0.58f;
            Vector3 pp = plate.transform.parent != null ? plate.transform.parent.lossyScale : Vector3.one;
            plate.transform.localScale = new Vector3((width * worldHeight + 0.36f) / pp.x, (worldHeight + 0.24f) / pp.y, 1f);
        }

        private static string StripEmoji(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
                if (!char.IsSurrogate(c) && c != '\uFE0F' && !(c >= '\u2600' && c <= '\u27BF')) sb.Append(c);
            return sb.ToString().Trim();
        }
    }
}
