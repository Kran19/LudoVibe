using UnityEngine;
using UnityEngine.EventSystems;

namespace LudoVibe
{
    /// <summary>
    /// Tactile hover and press scale feedback for every interactive button.
    /// </summary>
    public sealed class UiButtonJuice : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _targetScale = Vector3.one;
        private bool _hover;
        private bool _down;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _targetScale = _baseScale;
        }

        private void OnEnable()
        {
            _hover = false;
            _down = false;
            _targetScale = _baseScale;
            transform.localScale = _baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hover = true;
            RefreshTarget();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hover = false;
            _down = false;
            RefreshTarget();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _down = true;
            RefreshTarget();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _down = false;
            RefreshTarget();
        }

        private void RefreshTarget()
        {
            float mul = _down ? 0.94f : (_hover ? 1.04f : 1f);
            _targetScale = _baseScale * mul;
        }

        private void Update()
        {
            if ((transform.localScale - _targetScale).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Mathf.Clamp01(Time.unscaledDeltaTime * 22f));
            }
        }
    }
}
