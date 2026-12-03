using UnityEngine;

namespace BumpAhead
{
    public class BalanceData : ScriptableObject
    {
        [Header("방지턱")]
        public float bumpHeight = 0.27f;
        public float bumpTilt = 4.5f;
        public float bumpTime = 0.24f;
        [Header("급제동")]
        public float brakeAccel = 10.5f;
        public float brakeTime = 0.55f;
        public float brakeTilt = 3.5f;
        public float restartAccel = 8.5f;
        public float restartTime = 0.5f;
        [Header("오르막")]
        public float uphillAngle = 6.5f;
        public float uphillAccel = 5f;
        public float uphillTime = 6f;
        [Header("자갈길")]
        // 구간 길이와 덜컹임 간격(경로 시간 기준)
        public float gravelLength = 4.5f;
        public float gravelStep = 0.24f;
        public float gravelHeight = 0.16f;
        public float gravelTilt = 3.2f;
        // 짐이 튀어 오르는 속도
        public float gravelHop = 1.1f;
        // 튀는 힘의 질량 지수(1이면 무게와 무관, 작을수록 무거운 짐이 덜 튐)
        public float hopMassExponent = 0.6f;
        public float gravelCue = 1.2f;
        [Header("흔들림")]
        public float jostleHeight = 0.07f;
        public float jostleInterval = 2.2f;

        [Header("끈")]
        public float strapStiffness = 70f;
        public float strapDamping = 9f;
        public float strapMaxAccel = 32f;
        public float strapSlipDistance = 1.2f;

        [Header("파손")]
        public float breakSpeed = 8.2f;
        public float crushDelay = 1.2f;

        [Header("손")]
        public float gripMax = 50f;
        public float gripBaseDrain = 12f;
        public float gripMassDrain = 4f;
        public float gripRecoverPerSecond = 11f;
        public float gripLockTime = 1f;
        public float dragThreshold = 0.2f;
        public float holdForce = 18f;
        public float dragForce = 12f;
        public float handMaxForce = 24f;
        // 이 질량 이상인 짐에 적용하는 손힘 한계
        public float heavyMass = 3f;
        public float heavyMaxForce = 40f;

        [Header("빚과 장비")]
        public int startDebt = 150000;
        public int hospitalBill = 1000000;
        public float gloveDrain = 0.7f;
        // 배속 1단계마다 늘어나는 이동 속도 배율, 위험 앞에서 1배로 돌아오는 시간과 위험 직후 1배로 두는 시간(경로 시간 기준)
        public float paceStep = 1f;
        public float bedFriction = 0.8f;
        public float matFriction = 1.3f;

        [Header("감속")]
        public float slowDelay = 0.2f;
        public float slowDuration = 3f;
        public float slowTimeCost = 2f;
        public float brakeCue = 0.7f;

        [Header("배달")]
        public float houseSettle = 1.8f;
        public float pressureGrace = 3f;
        public float paddingImpact = 1.3f;
        public float paddingCrush = 1.6f;

        [Header("알람")]
        public float alarmFirst = 14f;
        public float alarmInterval = 21f;

        [Header("정산")]
        public int requestBonus = 10000;
        public int timeBonusMax = 10000;
        public int timeBonusPerSecond = 1000;
        public int rescueBonus = 3000;
        public float forecastTime = 3f;
    }
}
