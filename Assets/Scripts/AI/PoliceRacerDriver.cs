using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// AI điều khiển xe Cảnh Sát (kế thừa từ Driver).
    /// Dùng dẫn đường mượt theo hành lang Bezier (SampleCorridorSmoothPath),
    /// bám đuổi mượt không giật ga-phanh, ép làn có hysteresis chống lắc ngang,
    /// và không tự teleport khi đang ghìm người chơi chạy chậm.
    /// </summary>
    public class PoliceRacerDriver : Driver
    {
        private static readonly float[] PoliceProbeOffsets = { 10f, 22f, 38f, 58f };

        [Header("Pursuit Navigation")]
        [SerializeField] private int targetWaypoint = 1;
        [SerializeField] private float waypointReachRadius = 14f;
        [SerializeField] private float maxSteerAngleDeg = 42f;

        [Header("Police Intercept Tuning")]
        [SerializeField] private float interceptRangeMeters = 28f;
        [SerializeField] private float strikeRangeLongitudinal = 3.2f;
        [SerializeField] private float strikeRangeLateral = 3.4f;
        [SerializeField] private float minCornerSpeed = 24f;
        [SerializeField] private float stuckSpeedThreshold = 2.5f;
        [SerializeField] private float stuckTimeout = 2.0f;

        private Car _targetPlayer;
        private float _stuckTimer;
        private bool _chaseActive = true;
        private float _preferredFlankSide;
        private float _lockedFlankSide = 1f;
        private float _smoothedTargetLateral;

        public override bool UsesAiOffRoadRecovery => true;
        public Car TargetPlayer => _targetPlayer;
        public int TargetWaypointIndex => targetWaypoint;
        public float InterceptRangeMeters => interceptRangeMeters;
        public bool IsChaseActive
        {
            get => _chaseActive;
            set => _chaseActive = value;
        }

        private void Awake()
        {
            SetDriverName("CẢNH SÁT");
        }

        public void ConfigurePolice(Car targetPlayer, string officerName = "CẢNH SÁT")
        {
            SetDriverName(officerName);
            _targetPlayer = targetPlayer;
            _chaseActive = true;
        }

        public void ApplyWaveTuning(float newInterceptRangeMeters, float preferredFlankSide = 0f)
        {
            interceptRangeMeters = Mathf.Max(10f, newInterceptRangeMeters);
            _preferredFlankSide = preferredFlankSide;
            if (Mathf.Abs(preferredFlankSide) > 0.1f)
            {
                _lockedFlankSide = Mathf.Sign(preferredFlankSide);
            }
        }

        public void SetTargetPlayer(Car targetPlayer)
        {
            _targetPlayer = targetPlayer;
        }

        public override void OnReset()
        {
            targetWaypoint = 1;
            _stuckTimer = 0f;
            _smoothedTargetLateral = 0f;
            _lockedFlankSide = Mathf.Abs(_preferredFlankSide) > 0.1f ? Mathf.Sign(_preferredFlankSide) : 1f;
        }

        public override VehicleInput DecideInput(Car car, WaypointTrack track)
        {
            if (car == null || track == null || track.WaypointCount < 2 || !_chaseActive)
            {
                return default;
            }

            float dt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            int wpCount = track.WaypointCount;
            float totalLen = Mathf.Max(1f, track.TotalLength);

            float dzToPlayer = 0f;
            float absDz = 999f;
            float absLatDelta = 999f;
            if (_targetPlayer != null && track.TotalLength > 1f)
            {
                dzToPlayer = SignedTrackDelta(car.TrackDistance, _targetPlayer.TrackDistance, totalLen);
                absDz = Mathf.Abs(dzToPlayer);
                absLatDelta = Mathf.Abs(_targetPlayer.LateralOffset - car.LateralOffset);
            }

            // 1. Stuck recovery (NEVER teleport while actively pinning/pacing a slow player nearby)
            bool pinningPlayerNearby = _targetPlayer != null && absDz <= 10f && absLatDelta <= 8f;
            if (car.Physics.Speed < stuckSpeedThreshold && !pinningPlayerNearby)
            {
                _stuckTimer += dt;
                if (_stuckTimer >= stuckTimeout)
                {
                    int recoverIdx = car.CurrentWaypointIndex;
                    Vector2 recoverPos = track.GetWaypoint(recoverIdx);
                    Vector2 recoverDir = track.GetTrackDirection(recoverIdx);
                    float recoverHeading = Mathf.Atan2(recoverDir.y, recoverDir.x);
                    car.ResetToTrackPoint(recoverPos, recoverHeading, track);
                    targetWaypoint = (recoverIdx + 1) % wpCount;
                    _stuckTimer = 0f;
                    return new VehicleInput(1f, 0f, 0f);
                }
            }
            else
            {
                _stuckTimer = 0f;
            }

            // 2. Sync waypoint index cleanly
            targetWaypoint = ((car.CurrentWaypointIndex + 1) % wpCount + wpCount) % wpCount;
            Vector2 wpPos = track.GetWaypoint(targetWaypoint);
            if (Vector2.Distance(car.Physics.Position, wpPos) <= waypointReachRadius)
            {
                targetWaypoint = (targetWaypoint + 1) % wpCount;
            }

            // 3. Smooth lateral intercept with flank-side hysteresis (prevents side-to-side twitching)
            float desiredTargetLateral = 0f;
            bool shouldKick = false;

            if (_targetPlayer != null && track.TotalLength > 1f && absDz <= interceptRangeMeters)
            {
                float blend = Mathf.Clamp01(1f - (absDz / interceptRangeMeters));

                float sideSign;
                if (Mathf.Abs(_preferredFlankSide) > 0.1f)
                {
                    sideSign = Mathf.Sign(_preferredFlankSide);
                }
                else
                {
                    float latDiff = car.LateralOffset - _targetPlayer.LateralOffset;
                    if (Mathf.Abs(latDiff) > 1.5f)
                    {
                        _lockedFlankSide = Mathf.Sign(latDiff);
                    }
                    sideSign = _lockedFlankSide;
                }

                float laneGap = Mathf.Clamp(track.LaneWidth * 0.35f, 1.1f, 1.8f);
                float desiredSideOffset = _targetPlayer.LateralOffset + sideSign * laneGap;
                desiredTargetLateral = Mathf.Lerp(0f, desiredSideOffset, blend);

                float scaledStrikeLat = Mathf.Clamp(strikeRangeLateral * (track.LaneWidth / 4f), 2.2f, 4.4f);
                if (absDz <= strikeRangeLongitudinal && absLatDelta <= scaledStrikeLat && car.CanKick &&
                    _targetPlayer.Physics.Speed > WantedPursuitModeRule.DefaultBustSpeedThreshold)
                {
                    shouldKick = true;
                }
            }

            _smoothedTargetLateral = Mathf.Lerp(_smoothedTargetLateral, desiredTargetLateral, 1f - Mathf.Exp(-5.5f * dt));

            // 4. Corridor-filleted smooth spline guidance (matching AIRacerDriver, eliminates corner jerk)
            float speed = car.Physics.Speed;
            float forwardSpeed = Mathf.Max(0f, car.Physics.ForwardSpeed);
            float speedRatio = Mathf.Clamp01(speed / Mathf.Max(10f, car.Physics.MaxSpeed));
            float currentS = car.TrackDistance;

            AIRacerDriver.SampleCorridorSmoothPath(track, currentS, out _, out Vector2 currentTangent, out _);

            float nearCornerDeg = 0f;
            float weightedCornerSeverity = 0f;
            float maxHorizonAngle = 0f;
            float brakingHorizon = Mathf.Clamp(forwardSpeed * 1.45f, 28f, 92f);

            for (int i = 0; i < PoliceProbeOffsets.Length; i++)
            {
                float d = PoliceProbeOffsets[i];
                if (d > brakingHorizon && i > 1) break;

                AIRacerDriver.SampleCorridorSmoothPath(track, (currentS + d) % totalLen, out _, out Vector2 aheadTan, out float cornerAngleHere);
                float angleDeg = Vector2.Angle(currentTangent, aheadTan);
                float combinedTurn = Mathf.Max(angleDeg, cornerAngleHere * 0.90f);

                if (d <= 24f) nearCornerDeg = Mathf.Max(nearCornerDeg, combinedTurn);
                maxHorizonAngle = Mathf.Max(maxHorizonAngle, combinedTurn);

                float distWeight = Mathf.Clamp01(1f - Mathf.Max(0f, d - 12f) / Mathf.Max(20f, brakingHorizon));
                float normalizedTurn = Mathf.Clamp01(combinedTurn / 90f);
                weightedCornerSeverity = Mathf.Max(weightedCornerSeverity, normalizedTurn * Mathf.Lerp(0.55f, 1.0f, distWeight));
            }

            float cornerTighten = Mathf.Clamp01(nearCornerDeg / 75f);
            float lookAheadDist = Mathf.Lerp(11f, 23f, speedRatio) * Mathf.Lerp(1f, 0.55f, cornerTighten);

            AIRacerDriver.SampleCorridorSmoothPath(track, (currentS + lookAheadDist) % totalLen, out Vector2 smoothPos, out Vector2 smoothTan, out _);
            Vector2 smoothRight = new Vector2(smoothTan.y, -smoothTan.x);

            float safeEdgeMargin = Mathf.Min(0.55f, track.LaneWidth * 0.16f);
            float safeMaxOffset = Mathf.Max(0.5f, track.TrackWidth * 0.5f - safeEdgeMargin);
            float clampedLat = Mathf.Clamp(_smoothedTargetLateral, -safeMaxOffset, safeMaxOffset);
            float effectiveLat = Mathf.Abs(car.LateralOffset) > safeMaxOffset ? clampedLat * 0.4f : clampedLat;
            Vector2 aimPoint = smoothPos + smoothRight * effectiveLat;

            Vector2 toTarget = (aimPoint - car.Physics.Position).normalized;
            float angleErrorDeg = SignedAngleRad(car.Physics.Forward, toTarget) * Mathf.Rad2Deg;
            float steer = Mathf.Clamp(-angleErrorDeg / Mathf.Max(5f, maxSteerAngleDeg), -1f, 1f);

            // 5. Smooth continuous speed modulation (no bang-bang catch-up rubber-banding)
            float catchUpFactor = 1.0f;
            if (_targetPlayer != null)
            {
                catchUpFactor = Mathf.Lerp(0.84f, 1.08f, Mathf.InverseLerp(-14f, 14f, dzToPlayer));
            }

            float desiredTopSpeed = car.Physics.MaxSpeed * catchUpFactor;
            if (_targetPlayer != null && absDz <= 7f &&
                _targetPlayer.Physics.Speed <= WantedPursuitModeRule.DefaultBustSpeedThreshold + 4f)
            {
                float paceTarget = Mathf.Max(minCornerSpeed * 0.35f, _targetPlayer.Physics.Speed + 3.5f);
                float paceBlend = Mathf.Clamp01(1f - (absDz / 7f));
                desiredTopSpeed = Mathf.Lerp(desiredTopSpeed, paceTarget, paceBlend * 0.85f);
            }

            float severeCornerBlend = Mathf.Clamp01((maxHorizonAngle - 55f) / 35f);
            float cornerFactor = Mathf.Lerp(weightedCornerSeverity * 0.85f, weightedCornerSeverity, severeCornerBlend);
            float cornerTargetSpeed = Mathf.Lerp(desiredTopSpeed, minCornerSpeed, Mathf.Clamp01(cornerFactor));

            float throttle = 0f;
            float brake = 0f;

            if (forwardSpeed > cornerTargetSpeed + 6f)
            {
                brake = Mathf.Clamp01((forwardSpeed - cornerTargetSpeed) / 16f);
            }
            else if (forwardSpeed > cornerTargetSpeed + 1.2f)
            {
                throttle = 0.22f;
            }
            else
            {
                float steerPenalty = Mathf.Lerp(1f, 0.72f, Mathf.Abs(steer) * 0.5f);
                throttle = Mathf.Clamp01(catchUpFactor * steerPenalty);
            }

            return new VehicleInput(throttle, brake, steer, shouldKick);
        }

        public static float SignedTrackDelta(float fromDistance, float toDistance, float totalLength)
        {
            if (totalLength <= 0.01f) return toDistance - fromDistance;
            float dz = toDistance - fromDistance;
            if (dz < -totalLength * 0.5f) dz += totalLength;
            if (dz > totalLength * 0.5f) dz -= totalLength;
            return dz;
        }

        private static float SignedAngleRad(Vector2 from, Vector2 to)
        {
            float cross = from.x * to.y - from.y * to.x;
            float dot = Vector2.Dot(from, to);
            return Mathf.Atan2(cross, dot);
        }
    }
}
