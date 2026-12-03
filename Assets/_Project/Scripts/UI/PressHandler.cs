using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BumpAhead
{
    public class PressHandler : MonoBehaviour, IPointerDownHandler
    {
        public Action Pressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Pressed?.Invoke();
        }
    }
}
