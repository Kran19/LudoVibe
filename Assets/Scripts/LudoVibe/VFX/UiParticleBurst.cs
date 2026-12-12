using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Pooled palette-colored UI particle burst system for captures, finishes, coin rewards, and victories.
    /// Zero per-event Instantiate/Destroy; every particle shrinks smoothly to zero over its short lifetime.
    /// </summary>
    public sealed class UiParticleBurst : MonoBehaviour
    {
        private sealed class ParticleSlot
        {
            public RectTransform Rect;
            public UnityEngine.UI.Image Img;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
            public float MaxLife;
            public float BaseSize;
            public float SpinSpeed;
            public Color BaseColor;
            public bool Active;
        }

        private readonly List<ParticleSlot> _pool = new List<ParticleSlot>(64);
        private RectTransform _container;
        private int _activeCount;

        public int ActiveParticleCount => _activeCount;
        public int PoolSize => _pool.Count;

        public void Initialize(RectTransform container, int poolCapacity = 56)
        {
            _container = container;
            Sprite circle = LudoArtFactory.GetCircleSprite();

            for (int i = 0; i < poolCapacity; i++)
            {
                var go = new GameObject($"Pfx_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.transform.SetParent(container, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(18f, 18f);

                var img = go.GetComponent<UnityEngine.UI.Image>();
                img.sprite = circle;
                img.raycastTarget = false;
                img.color = Palette.GoldBright;
                go.SetActive(false);

                _pool.Add(new ParticleSlot { Rect = rt, Img = img, Active = false });
            }
        }

        public void EmitNormalized(Vector2 normalizedPos, Color primaryColor, int count = 28)
        {
            if (_container == null) return;
            Rect r = _container.rect;
            Vector2 localPos = new Vector2(
                Mathf.Lerp(r.xMin, r.xMax, normalizedPos.x),
                Mathf.Lerp(r.yMin, r.yMax, normalizedPos.y));
            EmitLocal(localPos, primaryColor, count);
        }

        public void EmitLocal(Vector2 localPos, Color primaryColor, int count = 28)
        {
            Color[] colors = { primaryColor, Palette.GoldBright, Palette.NeonBlue, Palette.HighlightRed, Palette.HighlightGreen };
            int spawned = 0;
            for (int i = 0; i < _pool.Count && spawned < count; i++)
            {
                var p = _pool[i];
                if (p.Active) continue;

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(180f, 520f);
                p.Active = true;
                p.Pos = localPos;
                p.Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed + 160f);
                p.MaxLife = Random.Range(0.55f, 0.95f);
                p.Life = p.MaxLife;
                p.BaseSize = Random.Range(22f, 38f);
                p.SpinSpeed = Random.Range(-360f, 360f);
                p.BaseColor = colors[spawned % colors.Length];

                p.Rect.anchoredPosition = p.Pos;
                p.Rect.sizeDelta = new Vector2(p.BaseSize, p.BaseSize);
                p.Rect.localScale = Vector3.one;
                p.Img.color = p.BaseColor;
                p.Img.gameObject.SetActive(true);

                spawned++;
                _activeCount++;
            }
        }

        private void Update()
        {
            if (_activeCount <= 0) return;
            float dt = Time.unscaledDeltaTime;
            int alive = 0;

            for (int i = 0; i < _pool.Count; i++)
            {
                var p = _pool[i];
                if (!p.Active) continue;

                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    p.Active = false;
                    p.Img.gameObject.SetActive(false);
                    continue;
                }

                alive++;
                p.Vel.y -= 680f * dt;
                p.Pos += p.Vel * dt;
                float u = Mathf.Clamp01(p.Life / p.MaxLife);
                p.Rect.anchoredPosition = p.Pos;
                p.Rect.localScale = Vector3.one * u;
                p.Rect.Rotate(0f, 0f, p.SpinSpeed * dt);
                var c = p.BaseColor;
                c.a = u;
                p.Img.color = c;
            }

            _activeCount = alive;
        }
    }
}
