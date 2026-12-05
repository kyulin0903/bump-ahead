using System;
using System.Collections.Generic;
using UnityEngine;

namespace BumpAhead
{
    public class EscClose : MonoBehaviour
    {
        static readonly List<EscClose> Open = new List<EscClose>();
        static int usedFrame = -1;
        Action close, accept;

        // accept가 있으면 확인 하나뿐인 창이므로 Enter, Space로도 누름
        public static void Add(Component window, Action close, Action accept = null)
        {
            var esc = window.gameObject.AddComponent<EscClose>();
            esc.close = close;
            esc.accept = accept;
        }

        void OnEnable() => Open.Add(this);

        void OnDisable() => Open.Remove(this);

        void Update()
        {
            // 한 번의 입력은 마지막에 열린 창에만 적용
            bool esc = GameInput.Escape, ok = accept != null && GameInput.Accept;
            if (!(esc || ok) || usedFrame == Time.frameCount || Open.Count == 0 || Open[Open.Count - 1] != this) return;
            usedFrame = Time.frameCount;
            if (esc) close(); else accept();
        }
    }
}
