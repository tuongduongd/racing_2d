using System;
using System.Collections.Generic;
using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Quản lý hệ thống Cảnh sát truy đuổi người chơi trong cuộc đua:
    /// Hỗ trợ tối đa 3 xe cảnh sát qua pool tái sử dụng (zero GC trong tick),
    /// nhận cấu hình sóng truy đuổi từ PursuitWaveConfig, điều khiển đèn còi xanh-đỏ,
    /// tính khoảng cách áp sát người chơi và phát sự kiện PoliceEngaged chuẩn xác.
    /// </summary>
    public class PoliceChaseController : MonoBehaviour
    {
        public const int MaxPoliceUnits = 3;

        public static readonly Color PoliceBikeBlue = new Color(0.10f, 0.28f, 0.72f);
        public static readonly Color SirenRedColor = new Color(1.00f, 0.16f, 0.16f);
        public static readonly Color SirenBlueColor = new Color(0.16f, 0.58f, 1.00f);

        [Header("Cấu hình Cảnh Sát Truy Đuổi")]
        [SerializeField] private bool enablePoliceChase = true;
        [SerializeField] private float spawnBehindPlayerMeters = 24f;
        [SerializeField] private float warningRangeMeters = 42f;
        [SerializeField] private float policeSpeedBonus = 4.5f;
        [SerializeField] private float sirenFlashFrequency = 9f;

        [Header("Tham chiếu tự động hoặc gán tay")]
        [SerializeField] private Car policeCar;
        [SerializeField] private PoliceRacerDriver policeDriver;

        private readonly List<Car> _policeUnitPool = new List<Car>(MaxPoliceUnits);
        private readonly List<PoliceRacerDriver> _policeDriverPool = new List<PoliceRacerDriver>(MaxPoliceUnits);
        private readonly List<Car> _activePoliceCars = new List<Car>(MaxPoliceUnits);
        private readonly List<GameObject> _ownedUnitObjects = new List<GameObject>(MaxPoliceUnits);
        private readonly bool[] _unitWasInWarningRange = new bool[MaxPoliceUnits];

        private Car _playerCar;
        private WaypointTrack _track;
        private VehicleStatsAsset _defaultStats;
        private PursuitWaveConfig _activeWaveConfig;
        private int _desiredActiveUnits = 1;
        private float _sirenTimer;
        private float _distanceToPlayer = 999f;
        private bool _isPursuing;

        public event Action<Car> PoliceEngaged;

        public bool EnablePoliceChase
        {
            get => enablePoliceChase;
            set => enablePoliceChase = value;
        }

        public Car PoliceCar => policeCar;
        public PoliceRacerDriver PoliceDriver => policeDriver;
        public IReadOnlyList<Car> ActivePoliceCars => _activePoliceCars;
        public IReadOnlyList<Car> PooledPoliceCars => _policeUnitPool;
        public int ActivePoliceUnitCount => _activePoliceCars.Count;
        public PursuitWaveConfig ActiveWaveConfig => _activeWaveConfig;
        public bool IsPursuing => enablePoliceChase && _isPursuing && HasAnyActivePoliceCar();
        public float DistanceToPlayer => _distanceToPlayer;
        public bool IsPlayerInWarningRange => IsPursuing && _distanceToPlayer <= warningRangeMeters;
        public bool IsSirenRedPhase => Mathf.FloorToInt(_sirenTimer * sirenFlashFrequency) % 2 == 0;
        public Color CurrentSirenColor => IsSirenRedPhase ? SirenRedColor : SirenBlueColor;

        private void OnDestroy()
        {
            for (int i = _ownedUnitObjects.Count - 1; i >= 0; i--)
            {
                GameObject owned = _ownedUnitObjects[i];
                if (owned != null && owned != gameObject)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(owned);
                    }
                    else
                    {
                        DestroyImmediate(owned);
                    }
                }
            }
            _ownedUnitObjects.Clear();
        }

        public bool IsPoliceCar(Car car)
        {
            if (car == null) return false;
            if (car == policeCar) return true;
            for (int i = 0; i < _policeUnitPool.Count; i++)
            {
                if (_policeUnitPool[i] == car) return true;
            }
            return false;
        }

        public void ApplyMapSettings(TrackDefinition def)
        {
            if (def == null) return;
            enablePoliceChase = def.EnablePoliceChase;
            policeSpeedBonus = def.PoliceSpeedBonus;
            warningRangeMeters = def.PoliceWarningRangeMeters;
        }

        public Car EnsurePoliceUnit(Car playerCar, WaypointTrack track, VehicleStatsAsset defaultStats = null)
        {
            _playerCar = playerCar;
            _track = track;
            if (defaultStats != null) _defaultStats = defaultStats;

            if (!enablePoliceChase) return null;

            if (policeCar == null)
            {
                PoliceRacerDriver existingDriver = FindAnyObjectByType<PoliceRacerDriver>();
                if (existingDriver != null)
                {
                    policeDriver = existingDriver;
                    policeCar = existingDriver.GetComponent<Car>();
                }
            }

            if (policeCar == null)
            {
                GameObject policeObj = new GameObject("PoliceCar_Unit01");
                _ownedUnitObjects.Add(policeObj);
                policeCar = policeObj.AddComponent<Car>();
                policeDriver = policeObj.AddComponent<PoliceRacerDriver>();
            }
            else if (policeDriver == null)
            {
                policeDriver = policeCar.GetComponent<PoliceRacerDriver>();
                if (policeDriver == null) policeDriver = policeCar.gameObject.AddComponent<PoliceRacerDriver>();
            }

            ConfigurePoliceUnitInstance(policeCar, policeDriver, playerCar, defaultStats, policeSpeedBonus, "CẢNH SÁT");
            RegisterUnitInPool(policeCar, policeDriver);
            if (!_activePoliceCars.Contains(policeCar))
            {
                _activePoliceCars.Add(policeCar);
            }

            return policeCar;
        }

        public void PrewarmPolicePool(
            Car playerCar,
            WaypointTrack track,
            VehicleStatsAsset defaultStats = null,
            int maxUnits = MaxPoliceUnits)
        {
            _playerCar = playerCar;
            _track = track;
            if (defaultStats != null) _defaultStats = defaultStats;

            if (!enablePoliceChase) return;

            EnsurePoliceUnit(playerCar, track, _defaultStats);

            int targetCount = Mathf.Clamp(maxUnits, 1, MaxPoliceUnits);
            for (int i = _policeUnitPool.Count; i < targetCount; i++)
            {
                string unitName = $"PoliceCar_Unit0{i + 1}";
                GameObject policeObj = new GameObject(unitName);
                _ownedUnitObjects.Add(policeObj);

                Car unitCar = policeObj.AddComponent<Car>();
                PoliceRacerDriver unitDriver = policeObj.AddComponent<PoliceRacerDriver>();

                ConfigurePoliceUnitInstance(
                    unitCar,
                    unitDriver,
                    playerCar,
                    _defaultStats,
                    policeSpeedBonus,
                    $"CẢNH SÁT #{i + 1}");

                RegisterUnitInPool(unitCar, unitDriver);

                if (i >= _desiredActiveUnits)
                {
                    unitDriver.IsChaseActive = false;
                    policeObj.SetActive(false);
                }
                else if (!_activePoliceCars.Contains(unitCar))
                {
                    _activePoliceCars.Add(unitCar);
                }
            }
        }

        public void ApplyWaveConfig(
            PursuitWaveConfig config,
            Car playerCar = null,
            WaypointTrack track = null,
            VehicleStatsAsset defaultStats = null)
        {
            if (config == null) return;

            if (playerCar != null) _playerCar = playerCar;
            if (track != null) _track = track;
            if (defaultStats != null) _defaultStats = defaultStats;

            _activeWaveConfig = config;
            _desiredActiveUnits = Mathf.Clamp(config.MaxPoliceUnits, 1, MaxPoliceUnits);
            policeSpeedBonus = config.PoliceSpeedBonus;
            spawnBehindPlayerMeters = config.SpawnBehindDistanceMeters;
            enablePoliceChase = true;

            if (_policeUnitPool.Count < _desiredActiveUnits)
            {
                PrewarmPolicePool(_playerCar, _track, _defaultStats, MaxPoliceUnits);
            }

            _activePoliceCars.Clear();
            for (int i = 0; i < _policeUnitPool.Count; i++)
            {
                Car unitCar = _policeUnitPool[i];
                PoliceRacerDriver unitDriver = i < _policeDriverPool.Count ? _policeDriverPool[i] : null;
                if (unitCar == null || unitDriver == null) continue;

                bool shouldActivate = i < _desiredActiveUnits;
                if (shouldActivate)
                {
                    bool wasInactive = !unitCar.gameObject.activeSelf || !unitDriver.IsChaseActive;
                    if (!unitCar.gameObject.activeSelf)
                    {
                        unitCar.gameObject.SetActive(true);
                    }

                    float flankSide = i == 0 ? 0f : (i == 1 ? -1f : 1f);
                    string officerName = i == 0 ? "CẢNH SÁT" : $"CẢNH SÁT #{i + 1}";
                    ConfigurePoliceUnitInstance(
                        unitCar,
                        unitDriver,
                        _playerCar,
                        _defaultStats,
                        config.PoliceSpeedBonus,
                        officerName);
                    unitDriver.ApplyWaveTuning(config.InterceptRangeMeters, flankSide);

                    _activePoliceCars.Add(unitCar);

                    if (wasInactive)
                    {
                        if (_track != null && _track.WaypointCount >= 2)
                        {
                            PlaceUnitBehindPlayer(unitCar, unitDriver, _playerCar, _track, i, flankSide);
                        }

                        float unitDist = ComputeDistanceToPlayer(unitCar, _playerCar, _track);
                        _unitWasInWarningRange[i] = unitDist <= warningRangeMeters;
                        if (_isPursuing)
                        {
                            PoliceEngaged?.Invoke(unitCar);
                        }
                    }
                }
                else
                {
                    unitDriver.IsChaseActive = false;
                    if (i < _unitWasInWarningRange.Length)
                    {
                        _unitWasInWarningRange[i] = false;
                    }
                    if (unitCar.gameObject.activeSelf)
                    {
                        unitCar.gameObject.SetActive(false);
                    }
                }
            }

            _distanceToPlayer = GetClosestDistanceToPlayer(_playerCar, _track);
        }

        public void ResetPoliceOnGrid(Car playerCar, WaypointTrack track)
        {
            _playerCar = playerCar;
            _track = track;
            _sirenTimer = 0f;

            if (!enablePoliceChase || track == null || track.WaypointCount < 2)
            {
                _isPursuing = false;
                return;
            }

            if (policeCar != null && _policeUnitPool.Count == 0)
            {
                EnsurePoliceUnit(playerCar, track, _defaultStats);
            }

            if (!HasAnyActivePoliceCar() && policeCar == null)
            {
                _isPursuing = false;
                return;
            }

            RebuildActivePoliceListIfNeeded();

            for (int i = 0; i < _activePoliceCars.Count; i++)
            {
                Car unitCar = _activePoliceCars[i];
                PoliceRacerDriver unitDriver = FindDriverForUnit(unitCar);
                if (unitCar == null || unitDriver == null) continue;

                if (!unitCar.gameObject.activeSelf)
                {
                    unitCar.gameObject.SetActive(true);
                }

                float flankSide = i == 0 ? 0f : (i == 1 ? -1f : 1f);
                string officerName = i == 0 ? "CẢNH SÁT" : $"CẢNH SÁT #{i + 1}";
                unitDriver.ConfigurePolice(playerCar, officerName);
                PlaceUnitBehindPlayer(unitCar, unitDriver, playerCar, track, i, flankSide);
            }

            _isPursuing = true;
            _distanceToPlayer = GetClosestDistanceToPlayer(_playerCar, _track);

            for (int i = 0; i < _activePoliceCars.Count; i++)
            {
                Car unitCar = _activePoliceCars[i];
                if (unitCar == null) continue;
                float dist = ComputeDistanceToPlayer(unitCar, _playerCar, _track);
                if (i < _unitWasInWarningRange.Length)
                {
                    _unitWasInWarningRange[i] = dist <= warningRangeMeters;
                }
                PoliceEngaged?.Invoke(unitCar);
            }
        }

        public void TickPursuit(float dt)
        {
            if (!IsPursuing) return;
            _sirenTimer += dt;
            ReengageDistantUnits();
            UpdatePursuitMetrics(dt);
        }

        private void ReengageDistantUnits()
        {
            if (_playerCar == null || _track == null || _track.TotalLength <= 300f) return;

            float totalLen = _track.TotalLength;
            float playerDist = _playerCar.TrackDistance;

            for (int i = 0; i < _activePoliceCars.Count; i++)
            {
                Car unitCar = _activePoliceCars[i];
                PoliceRacerDriver unitDriver = FindDriverForUnit(unitCar);
                if (unitCar == null || unitDriver == null || !unitCar.gameObject.activeInHierarchy || !unitDriver.IsChaseActive)
                {
                    continue;
                }

                float signedDelta = PoliceRacerDriver.SignedTrackDelta(unitCar.TrackDistance, playerDist, totalLen);
                if (Mathf.Abs(signedDelta) > 180f)
                {
                    float flankSide = i == 0 ? 0f : (i == 1 ? -1f : 1f);
                    PlaceUnitBehindPlayer(unitCar, unitDriver, _playerCar, _track, i, flankSide);
                    unitCar.Physics.SetVelocity(unitCar.Physics.Forward * Mathf.Max(18f, _playerCar.Physics.Speed * 0.95f));
                }
            }
        }

        public float GetClosestDistanceToPlayer(Car playerOverride = null, WaypointTrack trackOverride = null)
        {
            Car targetPlayer = playerOverride != null ? playerOverride : _playerCar;
            WaypointTrack targetTrack = trackOverride != null ? trackOverride : _track;
            if (targetPlayer == null) return 999f;

            float minDist = 999f;
            bool checkedAny = false;

            for (int i = 0; i < _activePoliceCars.Count; i++)
            {
                Car unitCar = _activePoliceCars[i];
                if (unitCar == null || !unitCar.gameObject.activeInHierarchy) continue;

                float dist = ComputeDistanceToPlayer(unitCar, targetPlayer, targetTrack);
                if (!checkedAny || dist < minDist)
                {
                    minDist = dist;
                    checkedAny = true;
                }
            }

            if (!checkedAny && policeCar != null && policeCar.gameObject.activeInHierarchy)
            {
                minDist = ComputeDistanceToPlayer(policeCar, targetPlayer, targetTrack);
            }

            return minDist;
        }

        private void UpdatePursuitMetrics(float dt)
        {
            if (_playerCar == null)
            {
                _distanceToPlayer = 999f;
                return;
            }

            float minDist = 999f;
            bool checkedAny = false;

            if (_activePoliceCars.Count > 0)
            {
                for (int i = 0; i < _activePoliceCars.Count; i++)
                {
                    Car unitCar = _activePoliceCars[i];
                    if (unitCar == null || !unitCar.gameObject.activeInHierarchy) continue;

                    float unitDist = ComputeDistanceToPlayer(unitCar, _playerCar, _track);
                    if (!checkedAny || unitDist < minDist)
                    {
                        minDist = unitDist;
                        checkedAny = true;
                    }

                    EvaluateWarningEngagementEdge(i, unitCar, unitDist);
                }
            }
            else if (policeCar != null && policeCar.gameObject.activeInHierarchy)
            {
                minDist = ComputeDistanceToPlayer(policeCar, _playerCar, _track);
                checkedAny = true;
                EvaluateWarningEngagementEdge(0, policeCar, minDist);
            }

            _distanceToPlayer = checkedAny ? minDist : 999f;
        }

        private void EvaluateWarningEngagementEdge(int unitSlot, Car unitCar, float unitDist)
        {
            if (unitSlot < 0 || unitSlot >= _unitWasInWarningRange.Length || unitCar == null) return;

            if (unitDist <= warningRangeMeters)
            {
                if (!_unitWasInWarningRange[unitSlot])
                {
                    _unitWasInWarningRange[unitSlot] = true;
                    PoliceEngaged?.Invoke(unitCar);
                }
            }
            else if (unitDist > warningRangeMeters * 1.15f)
            {
                _unitWasInWarningRange[unitSlot] = false;
            }
        }

        private float ComputeDistanceToPlayer(Car unitCar, Car targetPlayer, WaypointTrack targetTrack)
        {
            if (unitCar == null || targetPlayer == null) return 999f;
            return Vector2.Distance(unitCar.Physics.Position, targetPlayer.Physics.Position);
        }

        private void PlaceUnitBehindPlayer(
            Car unitCar,
            PoliceRacerDriver unitDriver,
            Car playerCar,
            WaypointTrack track,
            int unitIndex,
            float flankSide)
        {
            float playerDist = playerCar != null ? playerCar.TrackDistance : 0f;
            float backOffset = spawnBehindPlayerMeters + unitIndex * 4.5f;
            float spawnDist = track.WrapDistance(playerDist - backOffset);
            TrackSample sample = track.SampleAtDistance(spawnDist);
            Vector2 tangent = sample.tangent.sqrMagnitude > 0.0001f
                ? sample.tangent.normalized
                : track.GetTrackDirection(0);
            Vector2 right = new Vector2(tangent.y, -tangent.x);
            float lateral = flankSide * Mathf.Min(2.4f, track.TrackWidth * 0.22f);
            float heading = Mathf.Atan2(tangent.y, tangent.x);

            unitCar.Initialize(unitDriver, sample.position + right * lateral, heading, track);
        }

        private static void ConfigurePoliceUnitInstance(
            Car unitCar,
            PoliceRacerDriver unitDriver,
            Car playerCar,
            VehicleStatsAsset defaultStats,
            float speedBonus,
            string officerName)
        {
            if (unitCar == null || unitDriver == null) return;

            if (defaultStats != null)
            {
                unitCar.SetBaseStatsAsset(defaultStats);
            }

            // Tăng nhẹ tốc độ tối đa, gia tốc và bám đường cho xe đặc chủng cảnh sát qua Structural Decorator
            IVehicleStatsProvider baseProvider = new BaseVehicleStatsProvider(unitCar.BaseStats.ToPure());
            IVehicleStatsProvider interceptorProvider = new PoliceInterceptorDecorator(baseProvider, speedBonus);
            unitCar.Physics.ConfigureStats(VehicleStats.FromPure(interceptorProvider.GetStats()));

            unitCar.ConfigureIdentity(false, PoliceBikeBlue);
            unitDriver.ConfigurePolice(playerCar, officerName);
        }

        private void RegisterUnitInPool(Car unitCar, PoliceRacerDriver unitDriver)
        {
            if (unitCar == null || unitDriver == null) return;
            for (int i = 0; i < _policeUnitPool.Count; i++)
            {
                if (_policeUnitPool[i] == unitCar) return;
            }
            _policeUnitPool.Add(unitCar);
            _policeDriverPool.Add(unitDriver);
        }

        private PoliceRacerDriver FindDriverForUnit(Car unitCar)
        {
            for (int i = 0; i < _policeUnitPool.Count; i++)
            {
                if (_policeUnitPool[i] == unitCar && i < _policeDriverPool.Count)
                {
                    return _policeDriverPool[i];
                }
            }
            return unitCar != null ? unitCar.GetComponent<PoliceRacerDriver>() : null;
        }

        private bool HasAnyActivePoliceCar()
        {
            if (_activePoliceCars.Count > 0)
            {
                for (int i = 0; i < _activePoliceCars.Count; i++)
                {
                    if (_activePoliceCars[i] != null && _activePoliceCars[i].gameObject.activeSelf)
                    {
                        return true;
                    }
                }
            }
            return policeCar != null && policeCar.gameObject.activeSelf;
        }

        private void RebuildActivePoliceListIfNeeded()
        {
            if (_activePoliceCars.Count > 0) return;

            for (int i = 0; i < _policeUnitPool.Count && i < _desiredActiveUnits; i++)
            {
                if (_policeUnitPool[i] != null)
                {
                    _activePoliceCars.Add(_policeUnitPool[i]);
                }
            }

            if (_activePoliceCars.Count == 0 && policeCar != null)
            {
                _activePoliceCars.Add(policeCar);
            }
        }
    }
}
