using System.Collections;
using UnityEngine;

namespace SolarFlight
{
    /// <summary>
    /// Lightweight unscaled fade + slide used by every menu panel. Hidden panels
    /// deactivate themselves so they can never intercept touches or draw over
    /// other screens.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class MenuPanelAnimator : MonoBehaviour
    {
        public RectTransform content;
        public float fadeDuration = 0.2f;
        public float slideDistance = 42f;

        private CanvasGroup _group;
        private Vector2 _contentBase;
        private Coroutine _routine;
        private bool _contentCaptured;

        private void Awake()
        {
            EnsureGroup();
            CaptureContent();
        }

        private void EnsureGroup()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
        }

        private void CaptureContent()
        {
            if (_contentCaptured || content == null) return;
            _contentBase = content.anchoredPosition;
            _contentCaptured = true;
        }

        public void Show(bool instant = false)
        {
            EnsureGroup();
            CaptureContent();
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            gameObject.SetActive(true);
            _group.blocksRaycasts = true;
            _group.interactable = true;

            if (instant || fadeDuration <= 0f)
            {
                SetState(1f, _contentBase);
                return;
            }

            _routine = StartCoroutine(Animate(1f, _contentBase));
        }

        public void Hide(bool instant = false)
        {
            EnsureGroup();
            CaptureContent();
            if (!gameObject.activeSelf) return;

            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            _group.blocksRaycasts = false;
            _group.interactable = false;

            if (instant || fadeDuration <= 0f)
            {
                SetState(0f, _contentBase - new Vector2(0f, slideDistance));
                gameObject.SetActive(false);
                return;
            }

            _routine = StartCoroutine(Animate(0f, _contentBase - new Vector2(0f, slideDistance), true));
        }

        public void SetVisibleInstant(bool visible)
        {
            EnsureGroup();
            CaptureContent();
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            gameObject.SetActive(visible);
            if (visible)
            {
                _group.blocksRaycasts = true;
                _group.interactable = true;
                SetState(1f, _contentBase);
            }
            else
            {
                _group.blocksRaycasts = false;
                _group.interactable = false;
                SetState(0f, _contentBase - new Vector2(0f, slideDistance));
            }
        }

        private IEnumerator Animate(float targetAlpha, Vector2 targetPosition, bool hideWhenDone = false)
        {
            float startAlpha = _group.alpha;
            Vector2 startPosition = content != null ? content.anchoredPosition : Vector2.zero;
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, fadeDuration);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = t * t * (3f - 2f * t);
                _group.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                if (content != null)
                {
                    content.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, t);
                }
                yield return null;
            }

            SetState(targetAlpha, targetPosition);
            _routine = null;
            if (hideWhenDone) gameObject.SetActive(false);
        }

        private void SetState(float alpha, Vector2 position)
        {
            _group.alpha = alpha;
            if (content != null) content.anchoredPosition = position;
        }
    }
}
