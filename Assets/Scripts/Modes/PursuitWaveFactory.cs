using UnityEngine;

namespace RacingGame
{
    /// <summary>
    /// Immutable wave configuration product created by PursuitWaveFactory subclasses.
    /// </summary>
    public sealed class PursuitWaveConfig
    {
        public int HeatLevel { get; }
        public int MaxPoliceUnits { get; }
        public int PoliceUnitCount => MaxPoliceUnits;
        public float PursuitSpeedMultiplier { get; }
        public float PoliceSpeedBonus { get; }
        public int HardBarrierCount { get; }
        public float BarrierDensityMultiplier { get; }
        public float InterceptRangeMeters { get; }
        public float SpawnBehindDistanceMeters { get; }
        public string WaveName { get; }

        public PursuitWaveConfig(
            int heatLevel,
            int maxPoliceUnits,
            float pursuitSpeedMultiplier,
            float policeSpeedBonus,
            int hardBarrierCount,
            float barrierDensityMultiplier,
            float interceptRangeMeters,
            float spawnBehindDistanceMeters,
            string waveName)
        {
            HeatLevel = Mathf.Clamp(heatLevel, 1, 3);
            MaxPoliceUnits = Mathf.Clamp(maxPoliceUnits, 1, PoliceChaseController.MaxPoliceUnits);
            PursuitSpeedMultiplier = Mathf.Max(0.5f, pursuitSpeedMultiplier);
            PoliceSpeedBonus = Mathf.Max(0f, policeSpeedBonus);
            HardBarrierCount = Mathf.Max(0, hardBarrierCount);
            BarrierDensityMultiplier = Mathf.Max(0.5f, barrierDensityMultiplier);
            InterceptRangeMeters = Mathf.Max(10f, interceptRangeMeters);
            SpawnBehindDistanceMeters = Mathf.Max(8f, spawnBehindDistanceMeters);
            WaveName = string.IsNullOrEmpty(waveName) ? $"Heat {HeatLevel}" : waveName;
        }
    }

    /// <summary>
    /// Creational GoF Factory Method Abstract Creator for spawning/configuring Wanted Pursuit waves
    /// without coupling wave composition logic to GameManager.
    /// </summary>
    public abstract class PursuitWaveFactory
    {
        private static readonly Heat1PatrolFactory Heat1Creator = new Heat1PatrolFactory();
        private static readonly Heat2InterceptFactory Heat2Creator = new Heat2InterceptFactory();
        private static readonly Heat3RoadblockFactory Heat3Creator = new Heat3RoadblockFactory();

        public abstract int TargetHeatLevel { get; }

        /// <summary>
        /// Factory Method implemented by concrete heat-level creators.
        /// </summary>
        public abstract PursuitWaveConfig CreateWaveConfig();

        /// <summary>
        /// Resolves the appropriate Concrete Creator for a given Wanted heat level (1..3).
        /// Reuses cached creator instances for zero GC allocations.
        /// </summary>
        public static PursuitWaveFactory ForHeatLevel(int level)
        {
            return level switch
            {
                <= 1 => Heat1Creator,
                2 => Heat2Creator,
                _ => Heat3Creator
            };
        }

        /// <summary>
        /// Standard template operation invoking CreateWaveConfig() and configuring the pooled pursuit units
        /// (and Heat 3 roadblock barrier density when an obstacle system & track are provided).
        /// </summary>
        public PursuitWaveConfig ConfigurePursuitGroup(
            PoliceChaseController policeController,
            Car playerCar,
            WaypointTrack track,
            TrackObstacleSystem obstacleSystem = null,
            VehicleStatsAsset defaultStats = null)
        {
            PursuitWaveConfig config = CreateWaveConfig();

            if (policeController != null)
            {
                policeController.ApplyWaveConfig(config, playerCar, track, defaultStats);
            }

            if (config.HeatLevel >= 3 && obstacleSystem != null && obstacleSystem.EnableObstacles && track != null && track.TotalLength > 100f)
            {
                ApplyHeat3Roadblocks(config, playerCar, track, obstacleSystem);
            }

            return config;
        }

        private static void ApplyHeat3Roadblocks(
            PursuitWaveConfig config,
            Car playerCar,
            WaypointTrack track,
            TrackObstacleSystem obstacleSystem)
        {
            int existingBarriers = 0;
            var obstacles = obstacleSystem.Obstacles;
            for (int i = 0; i < obstacles.Count; i++)
            {
                if (obstacles[i] != null && obstacles[i].Kind == ObstacleKind.RoadBarrier)
                {
                    existingBarriers++;
                }
            }

            int barriersToAdd = Mathf.Max(0, config.HardBarrierCount - existingBarriers);
            if (barriersToAdd <= 0) return;

            float totalLength = track.TotalLength;
            float playerDist = playerCar != null ? playerCar.TrackDistance : 0f;
            float step = totalLength / barriersToAdd;
            int laneCount = Mathf.Max(1, track.LaneCount);

            for (int i = 0; i < barriersToAdd; i++)
            {
                float candidateDist = track.WrapDistance(playerDist + 65f + i * step);
                float signedDelta = Mathf.Abs(PoliceRacerDriver.SignedTrackDelta(playerDist, candidateDist, totalLength));
                if (signedDelta < 45f)
                {
                    candidateDist = track.WrapDistance(candidateDist + 55f);
                }

                if (track.TryGetFeatureAtDistance(candidateDist, out TrackFeatureKind featureKind, out _) &&
                    (featureKind == TrackFeatureKind.Tunnel || featureKind == TrackFeatureKind.Overpass))
                {
                    continue;
                }

                int laneIdx = i % laneCount;
                float lateral = track.GetLaneCenterOffset(laneIdx);
                obstacleSystem.AddManualObstacle(ObstacleKind.RoadBarrier, candidateDist, lateral);
            }
        }
    }

    /// <summary>
    /// Concrete Creator for Heat 1: 1 patrol police bike keeping pressure on the player.
    /// </summary>
    public sealed class Heat1PatrolFactory : PursuitWaveFactory
    {
        public override int TargetHeatLevel => 1;

        public override PursuitWaveConfig CreateWaveConfig()
        {
            return new PursuitWaveConfig(
                heatLevel: 1,
                maxPoliceUnits: 1,
                pursuitSpeedMultiplier: 1.05f,
                policeSpeedBonus: 4.2f,
                hardBarrierCount: 4,
                barrierDensityMultiplier: 1.0f,
                interceptRangeMeters: 26f,
                spawnBehindDistanceMeters: 24f,
                waveName: "Heat 1 - Patrol");
        }
    }

    /// <summary>
    /// Concrete Creator for Heat 2: 2 intercept units flanking the player from both sides.
    /// </summary>
    public sealed class Heat2InterceptFactory : PursuitWaveFactory
    {
        public override int TargetHeatLevel => 2;

        public override PursuitWaveConfig CreateWaveConfig()
        {
            return new PursuitWaveConfig(
                heatLevel: 2,
                maxPoliceUnits: 2,
                pursuitSpeedMultiplier: 1.15f,
                policeSpeedBonus: 5.8f,
                hardBarrierCount: 8,
                barrierDensityMultiplier: 1.35f,
                interceptRangeMeters: 34f,
                spawnBehindDistanceMeters: 20f,
                waveName: "Heat 2 - Intercept");
        }
    }

    /// <summary>
    /// Concrete Creator for Heat 3: 3 interceptor police bikes plus dense solid roadblock barriers.
    /// </summary>
    public sealed class Heat3RoadblockFactory : PursuitWaveFactory
    {
        public override int TargetHeatLevel => 3;

        public override PursuitWaveConfig CreateWaveConfig()
        {
            return new PursuitWaveConfig(
                heatLevel: 3,
                maxPoliceUnits: 3,
                pursuitSpeedMultiplier: 1.28f,
                policeSpeedBonus: 7.6f,
                hardBarrierCount: 14,
                barrierDensityMultiplier: 1.85f,
                interceptRangeMeters: 42f,
                spawnBehindDistanceMeters: 16f,
                waveName: "Heat 3 - Roadblock");
        }
    }
}
