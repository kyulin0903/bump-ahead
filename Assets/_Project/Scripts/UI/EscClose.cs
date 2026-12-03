using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class EscClose : MonoBehaviour
    {
        static readonly List<EscClose> Open = new List<EscClose>();
        static int usedFrame = -1;
        Action close;

        public static void Add(Component window, Action close) => window.gameObject.AddComponent<EscClose>().close = close;

        void OnEnable() => Open.Add(this);

        void OnDisable() => Open.Remove(this);

        void Update()
        {
            // 한 번의 입력은 마지막에 열린 창에만 적용
            if (!GameInput.Escape || usedFrame == Time.frameCount || Open.Count == 0 || Open[Open.Count - 1] != this) return;
            usedFrame = Time.frameCount;
            close();
        }
    }
}
