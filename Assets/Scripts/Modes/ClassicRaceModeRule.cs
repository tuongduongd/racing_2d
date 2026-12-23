using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Classic lap-based race strategy: player completes TotalLaps via LapCheckpointManager,
    /// wins at 1st place, and receives prize money via CarUpgradeSystem.CalculatePrizeMoney.
    /// </summary>
    public sealed class ClassicRaceModeRule : IRaceModeRule
    {
        private GameManager _gm;
        private WaypointTrack _track;
        private Car _playerCar;
        private Car _boundDurabilityCar;
        private bool _isRaceEnded;
        private bool _isPlayerVictory;

        public GameModeType ModeType => GameModeType.ClassicRace;
        public bool IsPlayerWrecked { get; private set; }

        public bool IsRaceEnded
        {
            get
            {
                RefreshFromLapManager();
                return _isRaceEnded;
            }
        }

        public bool IsPlayerVictory
        {
            get
            {
                RefreshFromLapManager();
                return _isPlayerVictory;
            }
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
            Reset();
        }

        public void Tick(float dt)
        {
            RefreshFromLapManager();
        }

        public int CalculateRewardMoney(float mapRewardMultiplier)
        {
            if (IsPlayerWrecked)
            {
                return 0;
            }
            float safeMultiplier = Mathf.Clamp(mapRewardMultiplier, 1f, 3f);
            int position = ResolvePlayerFinishPosition();
            int basePrize = CarUpgradeSystem.CalculatePrizeMoney(position);
            return Mathf.RoundToInt(basePrize * safeMultiplier);
        }

        public void Reset()
        {
            IsPlayerWrecked = false;
            _isRaceEnded = false;
            _isPlayerVictory = false;
        }

        public void UnbindEvents()
        {
            if (_boundDurabilityCar != null)
            {
                _boundDurabilityCar.Durability.VehicleWrecked -= OnPlayerVehicleWrecked;
                _boundDurabilityCar = null;
            }
        }

        private void OnPlayerVehicleWrecked()
        {
            if (_isRaceEnded) return;
            IsPlayerWrecked = true;
            _isRaceEnded = true;
            _isPlayerVictory = false;
        }

        private void RefreshFromLapManager()
        {
            if (IsPlayerWrecked)
            {
                _isRaceEnded = true;
                _isPlayerVictory = false;
                return;
            }

            LapCheckpointManager lapManager = _gm != null ? _gm.LapManager : null;
            Car player = _playerCar != null ? _playerCar : (_gm != null ? _gm.PlayerCar : null);
            if (lapManager == null || player == null)
            {
                _isRaceEnded = false;
                _isPlayerVictory = false;
                return;
            }

            RacerProgress progress = lapManager.GetProgress(player);
            if (progress != null && progress.IsFinished)
            {
                _isRaceEnded = true;
                _isPlayerVictory = progress.FinishPosition == 1;
            }
            else
            {
                _isRaceEnded = false;
                _isPlayerVictory = false;
            }
        }

        private int ResolvePlayerFinishPosition()
        {
            LapCheckpointManager lapManager = _gm != null ? _gm.LapManager : null;
            Car player = _playerCar != null ? _playerCar : (_gm != null ? _gm.PlayerCar : null);
            if (lapManager == null || player == null)
            {
                return 1;
            }

            RacerProgress progress = lapManager.GetProgress(player);
            if (progress != null && progress.IsFinished && progress.FinishPosition > 0)
            {
                return progress.FinishPosition;
            }

            int livePos = lapManager.GetPosition(player);
            return livePos > 0 ? livePos : 1;
        }
    }
}
