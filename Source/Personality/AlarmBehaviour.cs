namespace BumpAhead
{
    public class AlarmBehaviour : PersonalityBehaviour
    {
        const float RingTime = 1.4f;
        const float KickInterval = 0.2f;
        const float KickPower = 1.3f;
        const float WarnTime = 2f;

        bool warning, silenced, muffled;
        float ringing, kick;
        int next;

        void Warn()
        {
            if (warning || silenced) return;
            warning = true;
            Item.Ringing = true;
        }

        void Ring()
        {
            warning = false;
            if (silenced) { Stop("알람 정지"); return; }
            if (Contacts.TouchesCushion(Item, Drive.Items)) { Stop("알람 차단"); return; }
            ringing = RingTime;
            kick = 0f;
            Item.Ringing = true;
            Item.ShowExcited = true;
            Sfx.Play(Sound.Alarm);
            Drive.Notify("알람", NoteKind.Warn, Item);
            Drive.CountAlarm(Item);
            Drive.MakeNoise(this);
        }

        // 알람 예고와 울림
        public override void Tick(float dt)
        {
            if (Item.State == CargoState.Lost) return;
            float remaining = Drive.Balance.alarmFirst + next * Drive.Balance.alarmInterval - Drive.Clock;
            if (remaining <= 0f)
            {
                next++;
                muffled = false;
                Ring();
            }
            else if (remaining <= WarnTime && !muffled)
            {
                // 매트리스에 닿은 알람은 흔들리는 순간 바로 꺼짐
                if (!silenced && Contacts.TouchesCushion(Item, Drive.Items))
                {
                    muffled = true;
                    Stop("알람 차단");
                }
                else Warn();
            }

            if (Item.State == CargoState.Held && (warning || ringing > 0f))
            {
                if (ringing > 0f) Stop("알람 정지");
                else
                {
                    silenced = true;
                    Item.Ringing = false;
                }
                return;
            }
            if (ringing <= 0f) return;
            ringing -= dt;
            kick -= dt;
            if (kick <= 0f)
            {
                kick = KickInterval;
                Kick(Item, KickPower);
                foreach (var n in Contacts.Neighbors(Item, Drive.Items)) Kick(n, KickPower);
            }
            if (ringing <= 0f) Stop(null);
        }

        void Stop(string message)
        {
            ringing = 0f;
            warning = false;
            silenced = false;
            Item.Ringing = false;
            Item.ShowExcited = false;
            if (message != null) Drive.Notify(message, NoteKind.Good, Item);
        }
    }
}
