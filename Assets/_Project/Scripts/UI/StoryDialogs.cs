using System;
using UnityEngine;

namespace BumpAhead
{
    public static class StoryDialogs
    {
        // 칭호 단계별 동네의 반응
        static readonly (string who, string line)[] Voices =
        {
            ("동네 할아버지", "그 집 양반, 짐을 참 얌전히 나르더군."),
            ("이웃", "이사는 그 집에 맡기라고들 해요."),
            ("가게 주인", "시내에서도 이름이 자주 들려요."),
            ("동네 사람들", "이삿짐은 역시 그 집이지요."),
        };

        public static void Town(Transform canvas, Action done)
        {
            int tier = ReputationRank.Tier(Career.Reputation);
            var root = Dialogs.Shade(canvas, "Town", 0.85f);
            UIKit.Panel(root, 392, 32, 896, 880);
            UIKit.Icon(root, Art.Get("cut_town"), 420, 58, 840, 474);
            var (who, line) = Voices[Mathf.Clamp(tier - 1, 0, Voices.Length - 1)];
            var titleLabel = UIKit.Label(root, ReputationRank.Title(Career.Reputation), 420, 556, 840, 48, 32, UIKit.Gold, TextAnchor.MiddleCenter);
            UIKit.Label(root, who, 420, 618, 840, 30, 24, UIKit.Soft, TextAnchor.MiddleCenter);
            UIKit.Label(root, $"\"{line}\"", 420, 654, 840, 44, 32, null, TextAnchor.MiddleCenter);
            UIKit.Label(root, $"의뢰를 한 번에 {Career.MaxOrders}건까지 받습니다.", 420, 726, 840, 36, 24, UIKit.Mint,
                TextAnchor.MiddleCenter);
            // 새 칭호 표시: 그림 모서리의 이름표와 칭호 문구 등장
            var badge = UIKit.Group(root, "NewTitle", 440, 76, 190, 52);
            UIKit.Box(badge, 0, 0, 190, 52, UIKit.Gold);
            UIKit.Label(badge, "새 칭호", 0, 0, 190, 52, 32, UIKit.Ink, TextAnchor.MiddleCenter);
            Reveal.Pop(badge, 1.2f, true, Sound.Pop);
            Reveal.Slam(titleLabel, 0.9f, Sound.Place);
            Confirm(root, done);
            root.gameObject.AddComponent<FadeIn>();
        }

        public static void Letter(Transform canvas, Action done)
        {
            var root = Dialogs.Shade(canvas, "Letter", 0.85f);
            UIKit.Panel(root, 392, 32, 896, 880, "ui_paper");
            UIKit.Icon(root, Art.Get("cut_letter"), 420, 58, 840, 474);
            UIKit.Label(root, "아내의 편지", 420, 548, 840, 40, 32, Paper.Title, TextAnchor.MiddleCenter);
            UIKit.Label(root, "병원비를 벌써 절반이나 모았다니 놀랐어요.\n끼니 거르지 말고, 무거운 짐은 천천히 들어요.\n" +
                "퇴원하면 우리 집에도 금붕어를 키워요.", 440, 598, 800, 132, 32, UIKit.Ink, TextAnchor.MiddleCenter);
            UIKit.Label(root, "아내가", 900, 740, 320, 32, 24, Paper.Faded, TextAnchor.MiddleRight);
            Confirm(root, done);
            root.gameObject.AddComponent<FadeIn>();
        }

        static void Confirm(RectTransform root, Action done)
        {
            void Close()
            {
                BoardDialogs.Close(root.gameObject);
                done();
            }
            UIKit.Button(root, "확인", 690, 794, 300, 80, Close, "ui_green", 32).name = "StoryOk";
            EscClose.Add(root, Close, Close);
        }
    }
}
