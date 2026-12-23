using System;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Summary payload emitted when a Wanted Pursuit session ends (busted or terminated).
    /// </summary>
    public struct PursuitResult
    {
        public bool IsBusted;
        public bool IsDefeatedByKicks;
        public bool IsWrecked;
        public float DistanceSurvivedMeters;
        public float SurvivalTimeSeconds;
        public int MaxWantedLevel;
        public int FinalWantedLevel;
        public int PoliceKicksCount;
        public int PoliceHitsTaken;
        public int MaxPoliceHitsAllowed;
        public int RewardMoney;
    }

    /// <summary>
    /// Behavioral Strategy implementing "Bão Đêm & Truy Nã" (Wanted Pursuit):
    /// endless survival tracking distance, survival time, police kicks, 3 escalating heat levels
    /// via PursuitWaveFactory, pin-down Busted meter [0..1], and Observer C# events.
    /// Designed for zero GC allocations inside Tick(float dt).
    /// </summary>
    public sealed class WantedPursuitModeRule : IRaceModeRule
    {
        public const float DefaultHeat2DistanceMeters = 600f;
        public const float DefaultHeat3DistanceMeters = 1400f;
        public const float DefaultPoliceKickHeatBonusMeters = 150f;
        public const float DefaultBustRangeMeters = 6.5f;
        public const float DefaultBustSpeedThreshold = 12.0f;
        public const float DefaultBustDurationSeconds = 3.0f;
        public const float DefaultBustDecayRatePerSecond = 0.6f;
        public const float DefaultDistanceRewardPerMeter = 0.25f;
        public const int DefaultWantedStarBonus = 150;
        public const int DefaultPoliceKickBonus = 75;
        public const int DefaultMaxPoliceHitsTaken = 3;

        private GameManager _gm;
        private WaypointTrack _track;
        private Car _playerCar;
        private PoliceChaseController _policeController;
        private TrackObstacleSystem _obstacleSystem;

        private float _heat2DistanceMeters = DefaultHeat2DistanceMeters;
        private float _heat3DistanceMeters = DefaultHeat3DistanceMeters;
        private float _kickBonusMeters = DefaultPoliceKickHeatBonusMeters;

        private float _bustRangeMeters = DefaultBustRangeMeters;
        private float _bustSpeedThreshold = DefaultBustSpeedThreshold;
        private float _bustDurationSeconds = DefaultBustDurationSeconds;
        private float _bustDecayRatePerSecond = DefaultBustDecayRatePerSecond;

        private Vector2 _lastWorldPosition;
        private float _lastTrackDistance;
        private bool _subscribedToKickEvent;
        private Car _boundDurabilityCar;

        public GameModeType ModeType => GameModeType.WantedPursuit;
        public float DistanceSurvivedMeters { get; private set; }
        public float SurvivalTimeSeconds { get; private set; }
        public int PoliceKicksCount { get; private set; }
        public int PoliceHitsTaken { get; private set; }
        public int MaxPoliceHitsAllowed { get; private set; } = DefaultMaxPoliceHitsTaken;
        public bool IsDefeatedByPoliceKicks { get; private set; }
        public bool IsPlayerWrecked { get; private set; }
        public float BonusWantedMeters { get; private set; }
        public float EffectiveWantedDistance => DistanceSurvivedMeters + BonusWantedMeters;
        public int WantedLevel { get; private set; } = 1;
        public int MaxWantedLevelReached { get; private set; } = 1;
        public float BustProgress { get; private set; }
        public bool IsPlayerBusted { get; private set; }
        public bool IsRaceEnded { get; private set; }
        public bool IsPlayerVictory { get; private set; }
        public PursuitWaveConfig CurrentWaveConfig { get; private set; }

        public event Action<int> WantedLevelChanged;
        public event Action<float> BustProgressChanged;
        public event Action<int, int> PlayerHitByPolice;
        public event Action<PursuitResult> PursuitEnded;

        public void ConfigureEscalationThresholds(
            float heat2DistanceMeters,
            float heat3DistanceMeters,
            float kickBonusMeters = DefaultPoliceKickHeatBonusMeters)
        {
            _heat2DistanceMeters = Mathf.Max(50f, heat2DistanceMeters);
            _heat3DistanceMeters = Mathf.Max(_heat2DistanceMeters + 50f, heat3DistanceMeters);
            _kickBonusMeters = Mathf.Max(0f, kickBonusMeters);
        }

        public void ConfigureBustRules(
            float bustRangeMeters,
            float bustSpeedThreshold,
            float bustDurationSeconds = DefaultBustDurationSeconds,
            float bustDecayRatePerSecond = DefaultBustDecayRatePerSecond)
        {
            _bustRangeMeters = Mathf.Max(1f, bustRangeMeters);
            _bustSpeedThreshold = Mathf.Max(0.5f, bustSpeedThreshold);
            _bustDurationSeconds = Mathf.Max(0.25f, bustDurationSeconds);
            _bustDecayRatePerSecond = Mathf.Max(0.05f, bustDecayRatePerSecond);
        }

        public void BindPoliceController(PoliceChaseController policeController)
        {
            _policeController = policeController;
        }

        public void Initialize(GameManager gm, WaypointTrack track, Car playerCar)
        {
            UnbindEvents();

            _gm = gm;
            _track = track;
            _playerCar = playerCar != null ? playerCar : (gm != null ? gm.PlayerCar : null);
            if (_playerCar != null)
            {
                _boundDurabilityCar = _playerCar;
                _boundDurabilityCar.Durability.VehicleWrecked += OnPlayerVehicleWrecked;
            }
            if (gm != null)
            {
                if (gm.PoliceController != null) _policeController = gm.PoliceController;
                if (gm.ObstacleSystem != null) _obstacleSystem = gm.ObstacleSystem;
                gm.RacerKicked += OnRacerKicked;
                _subscribedToKickEvent = true;
            }

            if (_policeController != null)
            {
                _policeController.EnablePoliceChase = true;
                _policeController.PrewarmPolicePool(_playerCar, _track);
            }

            Reset();
        }

        public void Reset()
        {
            DistanceSurvivedMeters = 0f;
            SurvivalTimeSeconds = 0f;
            PoliceKicksCount = 0;
            PoliceHitsTaken = 0;
            IsDefeatedByPoliceKicks = false;
            IsPlayerWrecked = false;
            BonusWantedMeters = 0f;
            WantedLevel = 1;
            MaxWantedLevelReached = 1;
            BustProgress = 0f;
            IsPlayerBusted = false;
            IsRaceEnded = false;
            IsPlayerVictory = false;

            if (_playerCar != null)
            {
                _lastWorldPosition = _playerCar.Physics.Position;
                _lastTrackDistance = _playerCar.TrackDistance;
            }
            else
            {
                _lastWorldPosition = Vector2.zero;
                _lastTrackDistance = 0f;
            }

            ApplyWaveForLevel(1);
        }

        public void Tick(float dt)
        {
            if (IsRaceEnded || dt <= 0f)
            {
                return;
            }

            SurvivalTimeSeconds += dt;
            AccumulateSurvivedDistance(dt);
            EvaluateWantedEscalation();
            EvaluateBustProgress(dt);
        }

        public void RecordPoliceKick()
        {
            if (IsRaceEnded) return;
            PoliceKicksCount++;
            BonusWantedMeters += _kickBonusMeters;
            EvaluateWantedEscalation();
        }

        public void RecordPlayerKickedByPolice()
        {
            if (IsRaceEnded) return;
            PoliceHitsTaken++;
            int maxAllowed = Mathf.Max(1, MaxPoliceHitsAllowed);
            PlayerHitByPolice?.Invoke(PoliceHitsTaken, maxAllowed);

            if (PoliceHitsTaken >= maxAllowed)
            {
                TriggerPursuitDefeat(defeatedByKicks: true);
            }
        }

        public void AddSurvivedDistance(float meters)
        {
            if (IsRaceEnded || meters <= 0f) return;
            DistanceSurvivedMeters += meters;
            EvaluateWantedEscalation();
        }

        public int CalculateRewardMoney(float mapRewardMultiplier)
        {
            float clampedMultiplier = Mathf.Clamp(mapRewardMultiplier, 1f, 3f);
            int distanceReward = Mathf.RoundToInt(Mathf.Max(0f, DistanceSurvivedMeters) * DefaultDistanceRewardPerMeter);
            int starReward = Mathf.Clamp(MaxWantedLevelReached, 1, 3) * DefaultWantedStarBonus;
            int kickReward = Mathf.Max(0, PoliceKicksCount) * DefaultPoliceKickBonus;
            return Mathf.RoundToInt((distanceReward + starReward + kickReward) * clampedMultiplier);
        }

        public int AwardAndSaveReward(CarUpgradeSystem upgradeSystem, float mapRewardMultiplier = 1.0f)
        {
            int reward = CalculateRewardMoney(mapRewardMultiplier);
            if (upgradeSystem != null)
            {
                upgradeSystem.AddMoney(reward);
                upgradeSystem.Save();
            }
            return reward;
        }

        private void AccumulateSurvivedDistance(float dt)
        {
            if (_playerCar == null) return;

            Vector2 currentPos = _playerCar.Physics.Position;
            float currentTrackDist = _playerCar.TrackDistance;
            float worldDelta = Vector2.Distance(_lastWorldPosition, currentPos);
            float trackDelta = (_track != null && _track.TotalLength > 1f)
                ? PoliceRacerDriver.SignedTrackDelta(_lastTrackDistance, currentTrackDist, _track.TotalLength)
                : 0f;

            _lastWorldPosition = currentPos;
            _lastTrackDistance = currentTrackDist;

            if (worldDelta > 0.0001f || Mathf.Abs(trackDelta) > 0.0001f)
            {
                float stepMeters = trackDelta > 0f ? trackDelta : worldDelta;
                if (stepMeters > 0f)
                {
                    DistanceSurvivedMeters += stepMeters;
                }
            }
            else if (_playerCar.Physics.Speed > 0.001f)
            {
                // Supports pure Tick(dt) simulations where velocity is set directly without StepPhysics.
                DistanceSurvivedMeters += _playerCar.Physics.Speed * dt;
            }
        }

        private void EvaluateWantedEscalation()
        {
            float effective = EffectiveWantedDistance;
            int targetLevel = effective >= _heat3DistanceMeters
                ? 3
                : (effective >= _heat2DistanceMeters ? 2 : 1);

            while (WantedLevel < targetLevel)
            {
                WantedLevel++;
                if (WantedLevel > MaxWantedLevelReached)
                {
                    MaxWantedLevelReached = WantedLevel;
                }

                ApplyWaveForLevel(WantedLevel);
                WantedLevelChanged?.Invoke(WantedLevel);
            }
        }

        private void EvaluateBustProgress(float dt)
        {
            float closestPoliceDist = ResolveClosestPoliceDistance();
            float playerSpeed = _playerCar != null ? _playerCar.Physics.Speed : 0f;
            bool isPinned = closestPoliceDist <= _bustRangeMeters && playerSpeed <= _bustSpeedThreshold;

            float prevBust = BustProgress;
            if (isPinned)
            {
                float fillStep = dt / Mathf.Max(0.1f, _bustDurationSeconds);
                BustProgress = Mathf.Clamp01(BustProgress + fillStep);
                if (BustProgress >= 1f - 0.0001f)
                {
                    BustProgress = 1f;
                }
            }
            else
            {
                BustProgress = Mathf.Max(0f, BustProgress - _bustDecayRatePerSecond * dt);
                if (BustProgress <= 0.0001f)
                {
                    BustProgress = 0f;
                }
            }

            if (!Mathf.Approximately(prevBust, BustProgress))
            {
                BustProgressChanged?.Invoke(BustProgress);
            }

            if (BustProgress >= 1f)
            {
                TriggerPursuitDefeat(defeatedByKicks: false);
            }
        }

        private void TriggerPursuitDefeat(bool defeatedByKicks, bool wrecked = false)
        {
            if (IsRaceEnded) return;

            IsPlayerWrecked = wrecked;
            IsPlayerBusted = !wrecked;
            IsDefeatedByPoliceKicks = !wrecked && defeatedByKicks;
            IsRaceEnded = true;
            IsPlayerVictory = false;

            float rewardMult = 1f;
            if (_gm != null && _gm.MapManager != null && _gm.MapManager.SelectedMap != null)
            {
                rewardMult = _gm.MapManager.SelectedMap.RewardMultiplier;
            }

            int reward = CalculateRewardMoney(rewardMult);
            PursuitEnded?.Invoke(new PursuitResult
            {
                IsBusted = !wrecked,
                IsDefeatedByKicks = !wrecked && defeatedByKicks,
                IsWrecked = wrecked,
                DistanceSurvivedMeters = DistanceSurvivedMeters,
                SurvivalTimeSeconds = SurvivalTimeSeconds,
                MaxWantedLevel = MaxWantedLevelReached,
                FinalWantedLevel = WantedLevel,
                PoliceKicksCount = PoliceKicksCount,
                PoliceHitsTaken = PoliceHitsTaken,
                MaxPoliceHitsAllowed = MaxPoliceHitsAllowed,
                RewardMoney = reward
            });
        }

        private void OnPlayerVehicleWrecked()
        {
            TriggerPursuitDefeat(defeatedByKicks: false, wrecked: true);
        }

        private float ResolveClosestPoliceDistance()
        {
            if (_policeController == null || _playerCar == null)
            {
                return 999f;
            }
            return _policeController.GetClosestDistanceToPlayer(_playerCar, _track);
        }

        private void ApplyWaveForLevel(int heatLevel)
        {
            PursuitWaveFactory factory = PursuitWaveFactory.ForHeatLevel(heatLevel);
            CurrentWaveConfig = factory.ConfigurePursuitGroup(
                _policeController,
                _playerCar,
                _track,
                _obstacleSystem);

            if (_gm != null)
            {
                _gm.SyncActivePoliceCars();
            }
        }

        private void OnRacerKicked(Car attacker, Car victim, Vector2 hitPoint)
        {
            if (attacker == null || victim == null) return;

            bool attackerIsPolice = (_policeController != null && _policeController.IsPoliceCar(attacker)) ||
                                    attacker.Driver is PoliceRacerDriver;
            bool victimIsPolice = (_policeController != null && _policeController.IsPoliceCar(victim)) ||
                                  victim.Driver is PoliceRacerDriver;

            if (attacker == _playerCar && victimIsPolice)
            {
                RecordPoliceKick();
            }
            else if (victim == _playerCar && attackerIsPolice)
            {
                RecordPlayerKickedByPolice();
            }
        }

        public void UnbindEvents()
        {
            if (_boundDurabilityCar != null)
            {
                _boundDurabilityCar.Durability.VehicleWrecked -= OnPlayerVehicleWrecked;
                _boundDurabilityCar = null;
            }
            if (_subscribedToKickEvent && _gm != null)
            {
                _gm.RacerKicked -= OnRacerKicked;
            }
            _subscribedToKickEvent = false;
        }
    }
}
