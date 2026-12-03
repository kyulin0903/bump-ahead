using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BumpAhead
{
    // 휠로만 움직이는 스크롤 영역(끌기는 짐 이동에 쓰므로 막음)
    public class WheelScroll : ScrollRect
    {
        public Func<bool> Locked;
        public Image Thumb;
        float thumbTrack;

        public void Setup(float trackHeight, float thumbWidth)
        {
            thumbTrack = trackHeight;
            if (Thumb == null) return;
            Thumb.rectTransform.sizeDelta = new Vector2(thumbWidth, 10f);
        }

        public override void OnScroll(PointerEventData data)
        {
            if (Locked != null && Locked()) return;
            base.OnScroll(data);
        }

        public override void OnInitializePotentialDrag(PointerEventData eventData) { }
        public override void OnBeginDrag(PointerEventData eventData) { }
        public override void OnDrag(PointerEventData eventData) { }
        public override void OnEndDrag(PointerEventData eventData) { }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (Thumb == null) return;
            float view = viewport.rect.height, all = content.rect.height;
            bool show = all > view + 1f;
            Thumb.enabled = show;
            if (!show) return;
            float height = Mathf.Max(24f, thumbTrack * view / all);
            Thumb.rectTransform.sizeDelta = new Vector2(Thumb.rectTransform.sizeDelta.x, height);
            Thumb.rectTransform.anchoredPosition = new Vector2(Thumb.rectTransform.anchoredPosition.x,
                -(thumbTrack - height) * (1f - verticalNormalizedPosition));
        }
    }
}
