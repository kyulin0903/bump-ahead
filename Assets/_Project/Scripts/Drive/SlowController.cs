namespace BumpAhead
{
    public class SlowController
    {
        readonly BalanceData balance;
        float delay, active;

        public int Remaining { get; private set; }
        public int Used { get; private set; }
        public bool Active => active > 0f;
        public bool Busy => delay > 0f || active > 0f;
        public float NetDelay => Used * balance.slowTimeCost;

        public SlowController(BalanceData balance, int limit)
        {
            this.balance = balance;
            Remaining = limit;
        }

        // 감속 요청
        public bool TrySlow()
        {
            if (Remaining <= 0 || Busy) return false;
            Remaining--;
            Used++;
            delay = balance.slowDelay;
            return true;
        }

        public bool Tick(float dt)
        {
            if (delay > 0f)
            {
                delay -= dt;
                if (delay > 0f) return false;
                active = balance.slowDuration;
                return true;
            }
            if (active > 0f) active -= dt;
            return false;
        }

        public float Factor(HazardData hazard) => Active ? hazard.slowFactor : 1f;
    }
}
